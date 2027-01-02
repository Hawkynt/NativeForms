using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A top-level window. Maps to a native window on every platform; its <see cref="Control.Text"/> is
/// the title-bar caption and its <see cref="Control.Controls"/> are laid out in the client area.
/// Shown modelessly through <see cref="Application.Run(Form)"/> or modally through
/// <see cref="ShowDialog(IWin32Window?)"/>.
/// </summary>
/// <remarks>
/// Window-management state — border style, window state, size limits, icon, top-most, opacity — is
/// buffered in managed fields until the form is realized, flushed into the peer when the native
/// window is created, and forwarded live afterwards. Native changes (the user resizing the window or
/// clicking the caption buttons) flow back into <see cref="Control.Bounds"/> and
/// <see cref="WindowState"/> without echoing. A form can also be an MDI container
/// (<see cref="IsMdiContainer"/>) whose child forms (<see cref="MdiParent"/>) live inside its client area,
/// each with an owner-drawn caption and frame — the same on every backend; see <see cref="NativeForms.MdiClient"/>.
/// </remarks>
[DesignerBrowsable(false)]
public partial class Form : Control, IContainerControl {
  private IWindowPeer? _window;

  /// <summary>Creates a form.</summary>
  public Form() => this.ChildSpacingCore = this.DefaultChildSpacing;

  /// <summary>The backend whose theme notifications the shown form follows, kept for the unsubscribe
  /// (the control's own backend reference is gone by the time it unrealizes).</summary>
  private IPlatformBackend? _themeSource;

  /// <summary>The display scale the form last saw, to tell a scale change from a colour change.</summary>
  private double _dpiScale;
  private Control? _activeControl;
  private ModalPhase _modal;

  /// <summary>How far <see cref="ShowDialog(IWin32Window?)"/> got. The peers outlive the window only while its loop runs.</summary>
  private enum ModalPhase : byte { None, Loading, Running }

  /// <summary>The modal dialog whose loop runs innermost on this thread, or <see langword="null"/>.</summary>
  [ThreadStatic]
  private static Form? _innermostModal;

  /// <summary>The modal dialog whose loop runs innermost on this thread: the one a native callback's exception ends.</summary>
  internal static Form? InnermostModal => _innermostModal;
  private FormWindowState _windowState;
  private CloseReason _closeReason;

  /// <summary>The reason the close in progress was asked for, kept from <see cref="FormClosing"/> for <see cref="FormClosed"/>.</summary>
  private CloseReason _closingReason;

  /// <summary>The forms whose native window is open, so a peer can be mapped back to its form; null until the first one.</summary>
  private static List<Form>? _openWindows;

  /// <summary>
  /// The form's native window peer, or <see langword="null"/> before the form is shown. A backend that
  /// is handed a window peer as an owner (a message box, a common dialog) maps it back to the form
  /// with <see cref="FromWindowPeer"/>.
  /// </summary>
  public IWindowPeer? WindowPeer => _window;

  /// <summary>
  /// The open form whose native window is <paramref name="peer"/>, or <see langword="null"/> for
  /// <see langword="null"/>, a window no form owns, or the window of a form that has closed.
  /// </summary>
  public static Form? FromWindowPeer(IWindowPeer? peer) {
    if (peer is null || _openWindows is not { } forms)
      return null;

    foreach (var form in forms)
      if (ReferenceEquals(form._window, peer))
        return form;

    return null;
  }

  /// <summary>The open form whose window peer's <see cref="IControlPeer.NativeHandle"/> is
  /// <paramref name="handle"/> — for a backend that meets its windows as native objects (an event's window).</summary>
  internal static Form? FromNativeWindow(nint handle) {
    if (handle == 0 || _openWindows is not { } forms)
      return null;

    foreach (var form in forms)
      if (form._window?.NativeHandle == handle)
        return form;

    return null;
  }

  /// <summary>The open forms, in the order they opened, for <see cref="Application.OpenForms"/>.</summary>
  internal static IReadOnlyList<Form> OpenWindows() => _openWindows ?? (IReadOnlyList<Form>)[];

  private void TrackOpenWindow(bool open) {
    if (open) {
      var forms = _openWindows ??= [];
      if (!forms.Contains(this))
        forms.Add(this);
    } else
      _openWindows?.Remove(this);
  }

  /// <summary>
  /// Whether closing this form, when it is the <see cref="ApplicationContext.MainForm"/> of the running loop (the
  /// form <see cref="Application.Run(Form)"/> shows), calls <see cref="ApplicationContext"/>'s
  /// <c>OnMainFormClosed</c>, which ends the loop. Kept from before <see cref="ApplicationContext"/>: false on the
  /// main form keeps the loop running after it closed, until <see cref="Application.ExitThread"/> or
  /// <see cref="Application.Exit()"/>. A form shown beside the main form closes alone whatever this says.
  /// </summary>
  /// <remarks>
  /// Assign before the form is shown; it is read once, when the window peer is created.
  /// </remarks>
  public bool QuitsOnClose { get; set; } = true;


  /// <summary>
  /// Raised after the form is realized and before it is first shown — the moment initialization
  /// code that needs live peers (measuring, focusing) traditionally runs. Fires on every show:
  /// once per <see cref="Application.Run(Form)"/>, <see cref="Show()"/> or <see cref="ShowDialog(IWin32Window?)"/>,
  /// since the form unrealizes between them.
  /// </summary>
  public event EventHandler? Load;

  /// <summary>
  /// Raised before the form closes — by the native close button, <see cref="Close"/>, or a modal
  /// verdict — carrying the <see cref="CloseReason"/>. Set
  /// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> to veto and keep the window open.
  /// </summary>
  public event EventHandler<FormClosingEventArgs>? FormClosing;

  /// <summary>Raised after the form closed, carrying the <see cref="CloseReason"/> its <see cref="FormClosing"/> had.</summary>
  public event EventHandler<FormClosedEventArgs>? FormClosed;

  /// <summary>
  /// Raised when the user starts moving or resizing the window by its frame. <see cref="Control.LocationChanged"/>
  /// and <see cref="Control.Resize"/> follow while the window moves, and <see cref="ResizeEnd"/> when it is
  /// released. Programmatic moves raise neither. Reported by the Win32 backend and inferred by the GTK backend
  /// from the window's moves while the pointer button is held; on a platform that does neither (macOS) neither
  /// event is raised.
  /// </summary>
  public event EventHandler? ResizeBegin;

  /// <summary>Raised when the user releases the window after a move or resize begun with <see cref="ResizeBegin"/>.</summary>
  public event EventHandler? ResizeEnd;

  /// <summary>Whether the user is moving or resizing the window right now — between <see cref="ResizeBegin"/>
  /// and <see cref="ResizeEnd"/>.</summary>
  internal bool IsInMoveSizeLoop { get; private set; }

  /// <summary>
  /// The verdict this form reports from <see cref="ShowDialog(IWin32Window?)"/>. Setting a value other than
  /// <see cref="DialogResult.None"/> while the form is shown modally closes it — the WinForms
  /// contract a <see cref="Button.DialogResult"/> click relies on.
  /// </summary>
  public DialogResult DialogResult {
    get => field;
    set {
      field = value;
      if (value != DialogResult.None && _modal == ModalPhase.Running)
        this.Close();
    }
  }

  /// <summary>
  /// The button Enter clicks through the form's dialog-key chain (honoring its
  /// <see cref="IButtonControl.DialogResult"/>): a <see cref="Button"/> or a control of the application's own that
  /// implements <see cref="IButtonControl"/>, as in Windows Forms. Unless the focused control claims Enter for itself — an
  /// open drop-down, a grid edit. The chain sees keys from owner-drawn surfaces; a focused native
  /// text widget consumes its keys inside the widget, where no preview exists yet.
  /// </summary>
  public IButtonControl? AcceptButton {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.UpdateDefaultButton();
    }
  }

  /// <summary>
  /// The button Escape clicks through the form's dialog-key chain. As in WinForms, assigning it
  /// gives the button a <see cref="DialogResult.Cancel"/> result when it still has none. The routing
  /// sees keys from owner-drawn surfaces and from native text boxes (through the peer key seam), and
  /// a focused control may claim Escape (to close its own drop-down or cancel its edit) first.
  /// </summary>
  public IButtonControl? CancelButton {
    get => field;
    set {
      field = value;
      if (value is { DialogResult: DialogResult.None })
        value.DialogResult = DialogResult.Cancel;
    }
  }

  /// <summary>
  /// Where the form is placed when it is shown. Centering is computed in the core against
  /// <see cref="IPlatformBackend.GetScreenSize"/> (or the owner's bounds) and written into
  /// <see cref="Control.Bounds"/> just before realization.
  /// </summary>
  public FormStartPosition StartPosition { get; set; }

  /// <summary>The frame the native window wears. Defaults to <see cref="FormBorderStyle.Sizable"/>.</summary>
  public FormBorderStyle FormBorderStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _window?.SetBorderStyle(value);
      this.UpdateSizeGrip();
    }
  } = FormBorderStyle.Sizable;

  /// <summary>
  /// Whether the window is shown normally, minimized or maximized. Two-way: assigning drives the
  /// native window, and native state changes (the caption buttons) flow back in without echoing,
  /// raising <see cref="Control.Resize"/>/<see cref="Control.SizeChanged"/>.
  /// </summary>
  public FormWindowState WindowState {
    get => _windowState;
    set {
      if (_windowState == value)
        return;

      if (this.Parent is MdiClient client && _mdiFrame is not null) {
        client.SetChildState(this, value);
        return;
      }

      this.KeepRestoreBounds(value);
      _windowState = value;
      _window?.SetWindowState(value);
    }
  }

  /// <summary>The bounds the form returns to from minimized or maximized; read only while it is not <see cref="FormWindowState.Normal"/>.</summary>
  private Rectangle _restoreBounds;

  /// <summary>
  /// The bounds the form has while <see cref="WindowState"/> is <see cref="FormWindowState.Normal"/>, and the
  /// ones it returns to while it is minimized or maximized — what an application saves to reopen its window
  /// where the user left it. Bounds set while the form is minimized or maximized become them. The core takes
  /// them as the window leaves the normal state, so every backend reports the new state before the new
  /// bounds: Win32 from the window's style before <c>WM_MOVE</c>, GTK from the window's state flags before
  /// <c>configure-event</c>, macOS from <c>isMiniaturized</c>/<c>isZoomed</c> before a moved or resized frame.
  /// </summary>
  [DesignerBrowsable(false)]
  public Rectangle RestoreBounds {
    get {
      if (_windowState == FormWindowState.Normal)
        return this.Bounds;

      if (_mdiFrame is { RestoreBounds: { IsEmpty: false } mdi })
        return mdi;

      return _restoreBounds;
    }
  }

  /// <summary>Takes the bounds the form leaves the normal state with as its <see cref="RestoreBounds"/>.</summary>
  private void KeepRestoreBounds(FormWindowState next) {
    if (_windowState == FormWindowState.Normal && next != FormWindowState.Normal)
      _restoreBounds = this.Bounds;
  }

  /// <inheritdoc/>
  /// <remarks>A minimized or maximized form keeps the bounds as its <see cref="RestoreBounds"/>.</remarks>
  protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified) {
    if (_windowState != FormWindowState.Normal && _mdiFrame is null)
      _restoreBounds = new(
          (specified & BoundsSpecified.X) != 0 ? x : _restoreBounds.X,
          (specified & BoundsSpecified.Y) != 0 ? y : _restoreBounds.Y,
          (specified & BoundsSpecified.Width) != 0 ? width : _restoreBounds.Width,
          (specified & BoundsSpecified.Height) != 0 ? height : _restoreBounds.Height);

    base.SetBoundsCore(x, y, width, height, specified);
  }

  /// <summary>
  /// Whether the caption shows a minimize button. On GTK the value is advisory — the window
  /// manager owns the caption buttons.
  /// </summary>
  public bool MinimizeBox {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _window?.SetMinimizeBox(value);
      if (this.HelpButton)
        _window?.SetHelpButton(this.ShowsHelpButton);
    }
  } = true;

  /// <summary>
  /// Whether the caption shows a maximize button. On GTK the value is advisory — the window
  /// manager owns the caption buttons.
  /// </summary>
  public bool MaximizeBox {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _window?.SetMaximizeBox(value);
      if (this.HelpButton)
        _window?.SetHelpButton(this.ShowsHelpButton);
    }
  } = true;

  /// <inheritdoc/>
  /// <remarks><see cref="Control.MinimumSize"/> is also the smallest size the user can resize the
  /// form to; assigning it grows the current size immediately and raises <see cref="MinimumSizeChanged"/>.</remarks>
  private protected override void OnMinimumSizeChanged() {
    this.ApplySizeLimits();
    this.OnMinimumSizeChanged(EventArgs.Empty);
  }

  /// <inheritdoc/>
  /// <remarks><see cref="Control.MaximumSize"/> is also the largest size the user can resize the
  /// form to; assigning it clamps the current size immediately and raises <see cref="MaximumSizeChanged"/>.</remarks>
  private protected override void OnMaximumSizeChanged() {
    this.ApplySizeLimits();
    this.OnMaximumSizeChanged(EventArgs.Empty);
  }

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>The form fits its children plus its padding; <see cref="Control.MinimumSize"/> and <see cref="Control.MaximumSize"/> still bound it.</remarks>
  [DesignerBrowsable(true)]
  public override bool AutoSize {
    get => base.AutoSize;
    set => base.AutoSize = value;
  }

  /// <inheritdoc cref="Control.AutoSizeChanged"/>
  public new event EventHandler? AutoSizeChanged {
    add => base.AutoSizeChanged += value;
    remove => base.AutoSizeChanged -= value;
  }

  /// <summary>
  /// The <see cref="Control.Margin"/> of children none was assigned: zero (<see cref="ContainerSpacing.None"/>, the
  /// default) or the one Windows Forms starts them with (<see cref="ContainerSpacing.WindowsForms"/>), which converted
  /// forms use. It counts where the form sizes itself to its children.
  /// </summary>
  public ContainerSpacing ChildSpacing {
    get => this.ChildSpacingCore;
    set => this.ChildSpacingCore = value;
  }

  /// <summary>The <see cref="ChildSpacing"/> a new form of this class starts with. Read by the constructor.</summary>
  protected virtual ContainerSpacing DefaultChildSpacing => ContainerSpacing.None;

  /// <summary>
  /// The order children stack and dock in: the last one is on top, and a filling child
  /// takes what the others leave (<see cref="ContainerChildOrder.LastOnTop"/>, the default), or both as in Windows Forms
  /// (<see cref="ContainerChildOrder.WindowsForms"/>), which converted containers use where it shows.
  /// </summary>
  public ContainerChildOrder ChildOrder {
    get => this.ChildOrderCore;
    set => this.ChildOrderCore = value;
  }

  /// <summary>
  /// How the auto-sized form follows its content: <see cref="AutoSizeMode.GrowOnly"/> (the default,
  /// as in Windows Forms) grows to fit and never shrinks, <see cref="AutoSizeMode.GrowAndShrink"/> fits
  /// exactly. Has no effect while <see cref="AutoSize"/> is off.
  /// </summary>
  public AutoSizeMode AutoSizeMode {
    get => this.GetAutoSizeMode();
    set => this.SetAutoSizeModeAndRelayout(value);
  }

  /// <inheritdoc/>
  /// <remarks>The children's extent plus the padding, as the anchor/dock engine lays them out.</remarks>
  private protected override Size GetPreferredSizeCore(Size proposedSize) => this.MeasureChildren();

  /// <summary>
  /// The form that owns this one, or <see langword="null"/>. An owned form stays above its owner and is
  /// minimized with it — a floating tool window, a find dialog. Ownership may change while the form is
  /// shown; a form cannot own itself, directly or through a chain of owners.
  /// </summary>
  /// <exception cref="ArgumentException">The value would make the form own itself.</exception>
  [DesignerBrowsable(false)]
  public Form? Owner {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      for (var owner = value; owner is not null; owner = owner.Owner)
        if (ReferenceEquals(owner, this))
          throw new ArgumentException("A form cannot own itself, directly or through its owners.", nameof(value));

      var previous = field;
      field = value;
      if (previous is not null && _ownedForms.Get(previous) is { } left)
        left.Remove(this);
      if (value is not null) {
        var owned = _ownedForms.Get(value);
        if (owned is null)
          _ownedForms.Set(value, owned = []);
        owned.Add(this);
      }

      _window?.SetOwner(value?.WindowPeer);
    }
  }

  /// <summary>
  /// The form's location relative to the working area of its screen (the part task bars and docks leave free),
  /// as Windows Forms' <c>DesktopLocation</c>; assigning places it there.
  /// </summary>
  [DesignerBrowsable(false)]
  public Point DesktopLocation {
    get {
      var area = Screen.GetWorkingArea(this);
      var location = this.Location;
      return new(location.X - area.X, location.Y - area.Y);
    }
    set => this.SetDesktopLocation(value.X, value.Y);
  }

  /// <summary>The form's bounds relative to the working area of its screen; assigning places it there.</summary>
  [DesignerBrowsable(false)]
  public Rectangle DesktopBounds {
    get {
      var area = Screen.GetWorkingArea(this);
      var bounds = this.Bounds;
      return new(bounds.X - area.X, bounds.Y - area.Y, bounds.Width, bounds.Height);
    }
    set => this.SetDesktopBounds(value.X, value.Y, value.Width, value.Height);
  }

  /// <summary>Moves the form to <paramref name="x"/>, <paramref name="y"/> of its screen's working area.</summary>
  public void SetDesktopLocation(int x, int y) {
    var area = Screen.GetWorkingArea(this);
    this.Location = new(area.X + x, area.Y + y);
  }

  /// <summary>Places the form at <paramref name="x"/>, <paramref name="y"/> of its screen's working area, at the given size.</summary>
  public void SetDesktopBounds(int x, int y, int width, int height) {
    var area = Screen.GetWorkingArea(this);
    this.Bounds = new(area.X + x, area.Y + y, width, height);
  }

  /// <summary>Centers the form in the working area of the screen it is on, as <see cref="FormStartPosition.CenterScreen"/> does at show time.</summary>
  protected void CenterToScreen() => this.CenterIn(Screen.GetWorkingArea(this));

  /// <summary>Centers the form over its <see cref="Owner"/>, or without one in the working area of its screen.</summary>
  protected void CenterToParent() => this.CenterIn(this.Owner is { } owner ? owner.Bounds : Screen.GetWorkingArea(this));

  private void CenterIn(Rectangle area) {
    var size = this.Size;
    this.Location = new(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2);
  }

  /// <summary>The forms owned by this one, in sparse slots: most forms own none.</summary>
  private static readonly AttachedProperty<List<Form>?> _ownedForms = new();

  /// <summary>The forms whose <see cref="Owner"/> is this one, in the order they got it.</summary>
  [DesignerBrowsable(false)]
  public Form[] OwnedForms => _ownedForms.Get(this) is { Count: > 0 } owned ? [.. owned] : [];

  /// <summary>Makes this form the owner of <paramref name="ownedForm"/>, as assigning its <see cref="Owner"/> does.</summary>
  /// <exception cref="ArgumentException">The ownership would form a cycle.</exception>
  public void AddOwnedForm(Form? ownedForm) {
    if (ownedForm is not null)
      ownedForm.Owner = this;
  }

  /// <summary>Releases <paramref name="ownedForm"/> when this form owns it; any other form is left as it is.</summary>
  public void RemoveOwnedForm(Form? ownedForm) {
    if (ownedForm is not null && ReferenceEquals(ownedForm.Owner, this))
      ownedForm.Owner = null;
  }

  /// <summary>Whether the form runs as a dialog now, inside <see cref="ShowDialog(IWin32Window?)"/>.</summary>
  [DesignerBrowsable(false)]
  public bool Modal => _modal != ModalPhase.None;

  /// <summary>
  /// Whether showing the form leaves the keyboard with the window that has it, as a notification or a tool
  /// window does: override to return <see langword="true"/>. Win32 shows the window with <c>SW_SHOWNOACTIVATE</c>,
  /// GTK maps it without the focus, Cocoa orders it front without making it key.
  /// </summary>
  protected virtual bool ShowWithoutActivation => false;

  private void ShowWindow(IWindowPeer window) {
    if (this.ShowWithoutActivation)
      window.ShowWithoutActivation();
    else
      window.Show();
  }

  /// <summary>Keeps the window above all normal windows.</summary>
  public bool TopMost {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _window?.SetTopMost(value);
    }
  }

  /// <summary>
  /// Whether a right-to-left form mirrors its layout, off by default as in Windows Forms. When it is on
  /// and <see cref="Control.RightToLeft"/> resolves to <see cref="NativeForms.RightToLeft.Yes"/>, the
  /// client area runs from the right: a child at <c>Left = 10</c> sits 10 pixels from the right edge, a
  /// control docked or anchored left sits at the right, and the containers inside follow. The logical
  /// <see cref="Control.Bounds"/> stay as set. Controls with a <c>RightToLeftLayout</c> of their own
  /// (tree, list, tab strip, gauges, date controls) decide their own surface. Without it, only the text
  /// direction changes.
  /// </summary>
  /// <remarks>The toolkit mirrors the client area itself on every backend; the title bar keeps the
  /// arrangement the window manager gives it.</remarks>
  public bool RightToLeftLayout {
    get => this.RightToLeftLayoutValue;
    set => this.SetRightToLeftLayout(value);
  }

  /// <summary>Raised after <see cref="RightToLeftLayout"/> changed.</summary>
  public event EventHandler? RightToLeftLayoutChanged {
    add => this.AddHandler(RightToLeftLayoutChangedEvent, value);
    remove => this.RemoveHandler(RightToLeftLayoutChangedEvent, value);
  }

  /// <summary>Raises <see cref="RightToLeftLayoutChanged"/>.</summary>
  protected virtual void OnRightToLeftLayoutChanged(EventArgs e) => this.RaiseEvent(RightToLeftLayoutChangedEvent, e);

  /// <inheritdoc/>
  private protected override bool SupportsRightToLeftLayout => true;

  /// <inheritdoc/>
  private protected override void RaiseRightToLeftLayoutChanged() => this.OnRightToLeftLayoutChanged(EventArgs.Empty);

  /// <summary>
  /// The window's overall opacity, clamped to 0 (invisible) … 1 (opaque). On Linux the effect
  /// needs a compositing window manager.
  /// </summary>
  public double Opacity {
    get => field;
    set {
      value = Math.Clamp(value, 0d, 1d);
      if (field == value)
        return;

      field = value;
      _window?.SetOpacity(value);
    }
  } = 1d;

  /// <summary>
  /// Replaces the caption/taskbar icon from 32-bit ARGB pixels (row-major, length =
  /// width * height) — the same decoder-free pipeline as <see cref="ImageList"/> and
  /// <see cref="NotifyIcon.SetIcon"/>. <see cref="Icon"/> then holds the pixels as a decoded image.
  /// </summary>
  /// <exception cref="ArgumentException">The pixel count does not match the dimensions.</exception>
  public void SetIcon(int width, int height, ReadOnlySpan<int> argb) {
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(width, 0);
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(height, 0);
    if (argb.Length != width * height)
      throw new ArgumentException($"Expected {width * height} pixels ({width}×{height}), got {argb.Length}.", nameof(argb));

    this.Icon = new Drawing.AnimatedImage(new Drawing.DecodedImage(width, height, [new Drawing.ImageFrame(argb.ToArray(), 0)]));
  }

  /// <summary>
  /// The child control that holds keyboard focus, tracked from peer focus events. Assigning
  /// focuses the control when it can take focus; assigned before the form is shown, it becomes
  /// the initial focus instead of the first control in tab order — the WinForms contract.
  /// </summary>
  [DesignerBrowsable(false)]
  public Control? ActiveControl {
    get => _activeControl;
    set {
      // A control that can take the focus now gets it the way the user would give it, so the record
      // follows the peer's report, with the container crossings and the validation of the control the
      // focus leaves; otherwise the wish is kept for the first show.
      if (value is { CanFocus: true } && ReferenceEquals(value.FindForm(), this)) {
        var previous = _activeControl;
        value.Focus();

        // A platform that moves the focus later (an inactive GTK window) has not reported it yet: keep
        // the wish, unless validation refused the move.
        if (!value.Focused && ReferenceEquals(_activeControl, previous) && !ReferenceEquals(_cancelledClick, value))
          _activeControl = value;

        return;
      }

      _activeControl = value;
    }
  }

  /// <inheritdoc/>
  bool IContainerControl.ActivateControl(Control active) {
    this.ActiveControl = active;
    return ReferenceEquals(this.ActiveControl, active);
  }

  /// <summary>
  /// Adopts a focus gain reported by a child's peer: records it as <see cref="ActiveControl"/> and
  /// fires the container-chain crossings — <see cref="Control.Leave"/> on containers that no longer
  /// host focus (innermost first), then <see cref="Control.Enter"/> on the newly entered ones
  /// (outermost first, the WinForms order). The gaining control raises its own Enter/GotFocus pair
  /// afterwards; the losing control already raised LostFocus/Leave from its own peer event.
  /// Before any of that the control the focus left is validated (<see cref="Control.Validating"/>);
  /// when that cancels and keeps the focus, the focus has been put back and this returns
  /// <see langword="false"/>, so the gaining control announces nothing.
  /// </summary>
  internal bool NotifyFocusGained(Control gained) {
    if (ReferenceEquals(gained, this))
      return true; // window-level focus is activation, not a child focus change

    if (!ReferenceEquals(_tabArrival, gained))
      _tabArrival = null;

    var previous = _activeControl;
    if (!this.ValidateOnFocusChange(previous, gained))
      return false;

    _activeControl = gained;
    ContainerActivation.FocusChanged(this, gained);
    this.ScrollIntoViewOnFocus(gained);

    // The keyboard arriving in an MDI child activates it, wherever the click or Tab came from.
    if (this.Parent is MdiClient client)
      client.Activate(this, focus: false);

    if (previous is null || ReferenceEquals(previous, gained))
      return true;

    for (var parent = previous.Parent; parent is not null && !ReferenceEquals(parent, this); parent = parent.Parent)
      if (!parent.IsAncestorOf(gained))
        parent.RaiseLeave();

    EnterContainerChain(gained.Parent, previous);
    return true;

    void EnterContainerChain(Control? container, Control left) {
      if (container is null || ReferenceEquals(container, this))
        return;

      EnterContainerChain(container.Parent, left);
      if (!container.IsAncestorOf(left))
        container.RaiseEnter();
    }
  }

  /// <summary>
  /// Reconciles focus after a visibility change: when the <see cref="ActiveControl"/> has been
  /// hidden or disabled out from under focus — a switched-away <see cref="TabPage"/>, a collapsed
  /// <see cref="Expander"/> or a directly hidden control — it surrenders focus to the next focusable
  /// tab stop, exactly like Windows Forms. If nothing else can take focus the record is cleared and
  /// the control abandons its <see cref="Control.Focused"/> flag, so a later click places focus
  /// fresh rather than finding the platform's focus stranded on an unmapped widget.
  /// </summary>
  internal void ReconcileActiveControlVisibility() {
    if (_activeControl is not { } active || (active.Visible && active.Enabled))
      return;

    this.MoveFocus(active, forward: true);

    // MoveFocus re-points ActiveControl through the gaining control's peer focus event; if it is
    // still the hidden one, no other tab stop could take it.
    if (!ReferenceEquals(_activeControl, active))
      return;

    _activeControl = null;
    active.AbandonFocus();
  }

  /// <summary>
  /// The form-level dialog-key chain, run by the focused control before its own key
  /// handling: registered menu shortcuts, Alt+mnemonics, Tab/Shift+Tab navigation, Enter → the
  /// focused button or else the <see cref="AcceptButton"/>, and Escape → <see cref="CancelButton"/>. Returns whether the key
  /// was consumed. A control that needs one of these keys claims it via
  /// <see cref="Control.IsInputKey"/> and handles it itself. Platform widgets offer their keys here
  /// before they act on them (<see cref="Control.OfferWidgetKey"/>).
  /// </summary>
  internal bool ProcessDialogKey(Control source, KeyEventArgs e) {
    var keyData = e.KeyData;
    if (source.PreviewClaimsKey(keyData))
      return false;

    // Windows Forms' preprocessing: ProcessCmdKey up the parent chain, then IsInputKey, then ProcessDialogKey.
    if (source.PreprocessKey(keyData, out var input))
      return true;
    if (input)
      return false;

    if (this.DispatchMenuShortcut(keyData))
      return true;

    // An MDI child's keys reach its container's menu bar too, where its own menu is merged.
    if (this.MdiParent is { } container && DispatchMenuShortcut(container, keyData))
      return true;

    if ((keyData & Keys.Modifiers) == Keys.Alt && this.ProcessMnemonic(keyData & Keys.KeyCode))
      return true;

    if ((keyData & Keys.Modifiers) == Keys.Alt && this.MdiParent is { } parent && parent.ProcessMnemonic(keyData & Keys.KeyCode))
      return true;

    if (this.ProcessMdiKey(keyData))
      return true;

    switch (keyData) {
      case Keys.Tab:
      case Keys.Tab | Keys.Shift: {
        // Windows Forms asks each container around the control, innermost first, then the form (ProcessTabKey).
        var forward = (keyData & Keys.Shift) == 0;
        _tabSource = source;
        try {
          for (var around = source.Parent; around is not null && !ReferenceEquals(around, this); around = around.Parent)
            if (around is UserControl user ? user.TabKey(forward) : around is SplitContainer split && split.TabKey(forward))
              return true;

          this.ProcessTabKey(forward);
        } finally {
          _tabSource = null;
        }
        return true;
      }

      // Windows Forms walks the arrows through the focused control's parent; here only a radio
      // button does, within its group — elsewhere the arrows stay the controls' own.
      case Keys.Left or Keys.Up or Keys.Right or Keys.Down:
      case Keys.Left | Keys.Shift or Keys.Up | Keys.Shift or Keys.Right | Keys.Shift or Keys.Down | Keys.Shift:
        return source is RadioButton radio && radio.ProcessArrowKey(forward: (keyData & Keys.KeyCode) is Keys.Right or Keys.Down);

      case Keys.Tab | Keys.Control:
      case Keys.Tab | Keys.Control | Keys.Shift:
        // Windows Forms switches pages from anywhere inside the tab control, not only when its
        // header has focus — the shortcut belongs to the container the user is working in.
        // Without one, Ctrl+Tab walks the MDI children, as Ctrl+F6 does.
        return CycleEnclosingTabControl(source, forward: (keyData & Keys.Shift) == 0)
            || (this.Parent is MdiClient client && client.ActivateNextChild(forward: (keyData & Keys.Shift) == 0));

      // Windows Forms does not look at Shift here, and neither do its controls when they claim Enter or Escape.
      case Keys.Enter | Keys.Shift or Keys.Escape | Keys.Shift when source.ClaimsInput(keyData & Keys.KeyCode):
        return false;

      // A focused button is the default button while it has the focus (UpdateDefaultButton).
      case Keys.Enter or Keys.Enter | Keys.Shift:
        return PerformDialogClick(source as IButtonControl ?? this.AcceptButton);

      case Keys.Escape or Keys.Escape | Keys.Shift:
        return PerformDialogClick(this.CancelButton);

      case Keys.F1:
        return RequestHelp(source);

      case Keys.F10:
        return this.OpenMainMenu();

      default:
        return false;
    }
  }

  /// <summary>
  /// F1 as the window sees it, before any control does: the backends call this from their top-level
  /// key hook, so help is asked for whatever has the focus, a browser too. The key runs the same dialog-key chain a focused owner-drawn
  /// control runs — a control claiming F1 keeps it, an F1 menu shortcut wins, and help is asked for
  /// last — starting at the <see cref="ActiveControl"/>, or at the form when nothing has the focus.
  /// Returns whether the key was consumed; an unconsumed F1 goes on to the focused widget.
  /// </summary>
  internal bool ProcessHelpKey() => this.ProcessDialogKey(_activeControl ?? this, new KeyEventArgs(Keys.F1, KeyModifiers.None));

  /// <summary>Asks <paramref name="source"/> for help (see <see cref="Control.HelpRequested"/>), placing
  /// the request just below the control. Returns whether anyone in its parent chain took it.</summary>
  private static bool RequestHelp(Control source) {
    var e = new HelpEventArgs(source.IsHandleCreated ? source.PointToScreen(new(0, source.Height)) : Point.Empty);
    source.RaiseHelpRequested(e);
    return e.Handled;
  }

  /// <summary>
  /// Advances the innermost <see cref="TabControl"/> containing <paramref name="source"/> by one page,
  /// wrapping. Reports whether one was found — a Ctrl+Tab with no tab control above it is not ours, so
  /// it is left for whatever else might want it rather than swallowed.
  /// </summary>
  private static bool CycleEnclosingTabControl(Control source, bool forward) {
    for (var control = source; control is not null; control = control.Parent) {
      if (control is not TabControl tabs)
        continue;

      var count = tabs.TabPages.Count;
      if (count == 0)
        return false;

      tabs.SelectedIndex = ((tabs.SelectedIndex + (forward ? 1 : -1)) % count + count) % count;
      return true;
    }

    return false;
  }

  /// <summary>The <see cref="Control.SelectNextControl"/> walk inside <paramref name="container"/>, which is this form or a control on it.</summary>
  internal bool SelectWithin(Control container, Control? control, bool forward, bool tabStopOnly, bool nested, bool wrap)
      => this.MoveFocus(control, forward, tabStopOnly, wrap, byTabKey: _tabSource is not null,
        within: nested && ReferenceEquals(container, this) ? null : container, nested: nested);

  /// <summary>The control a Tab or Shift+Tab went down on while the containers' and the form's <see cref="ProcessTabKey"/> run.</summary>
  private Control? _tabSource;

  /// <summary>
  /// Moves the focus to the next (or previous) control in tab order, wrapping around the form, as Windows Forms'
  /// <c>Form.ProcessTabKey</c>; Tab and Shift+Tab call it once no <see cref="UserControl"/> or
  /// <see cref="SplitContainer"/> around the focused control took the key. <see langword="true"/> when the focus
  /// moved; the key is consumed either way. Override to walk the form another way.
  /// </summary>
  protected virtual bool ProcessTabKey(bool forward) => this.MoveFocus(_tabSource ?? _activeControl, forward, byTabKey: _tabSource is not null);

  /// <summary>
  /// Shows the default button for the control that has the focus, as Windows Forms' <c>Form.UpdateDefaultButton</c>:
  /// a focused <see cref="Button"/> is the default while it has the focus, the <see cref="AcceptButton"/> otherwise.
  /// Called whenever the focus moves to another control and when <see cref="AcceptButton"/> changes.
  /// </summary>
  protected virtual void UpdateDefaultButton() => this.ShowDefaultButton(_activeControl is IButtonControl focused && ReferenceEquals(_activeControl.FindForm(), this) ? focused : this.AcceptButton);

  /// <summary>The button the form shows as its default: the focused button or the <see cref="AcceptButton"/>.</summary>
  private IButtonControl? _defaultButton;

  /// <summary>Makes <paramref name="button"/> the default, telling it and the previous one through <see cref="IButtonControl.NotifyDefault"/>.</summary>
  private void ShowDefaultButton(IButtonControl? button) {
    if (ReferenceEquals(_defaultButton, button))
      return;

    _defaultButton?.NotifyDefault(false);
    _defaultButton = button;
    button?.NotifyDefault(true);
  }

  internal void ActiveControlChanged() => this.UpdateDefaultButton();

  /// <summary>Clicks a dialog button when it is present, visible and enabled.</summary>
  private static bool PerformDialogClick(IButtonControl? button) {
    if (button is null or Control { Visible: false } or Control { Enabled: false })
      return false;

    button.PerformClick();
    return true;
  }

  /// <summary>A shortcut chord goes to the <see cref="MainMenuStrip"/> first, then to every strip on the form.</summary>
  private bool DispatchMenuShortcut(Keys keyData)
      => this.MainMenuStrip is { Enabled: true } main && main.ProcessShortcut(keyData) || DispatchMenuShortcut(this, keyData);

  /// <summary>Depth-first dispatch of a shortcut chord to every <see cref="MenuStrip"/>, <see cref="Ribbon"/> and
  /// <see cref="MenuButton"/> hosted on the form.</summary>
  private static bool DispatchMenuShortcut(Control parent, Keys keyData) {
    if (parent.ChildrenOrNull is not { } children)
      return false;

    for (var i = 0; i < children.Count; ++i) {
      var child = children[i];
      if (child is MenuStrip strip && strip.ProcessShortcut(keyData))
        return true;

      if (child is Ribbon ribbon && ribbon.ProcessShortcut(keyData))
        return true;

      if (child is MenuButton menuButton && menuButton.ProcessShortcut(keyData))
        return true;

      if (DispatchMenuShortcut(child, keyData))
        return true;
    }

    return false;
  }

  /// <summary>
  /// Alt+letter/digit handling: opens the matching <see cref="MenuStrip"/> top-level menu, or — for
  /// a <see cref="Label"/> mnemonic — focuses the next tab stop after the label, the WinForms label
  /// contract. Buttons, check boxes and radio buttons follow the same tab order.
  /// </summary>
  internal bool ProcessMnemonic(Keys keyCode) {
    if (keyCode is not ((>= Keys.A and <= Keys.Z) or (>= Keys.D0 and <= Keys.D9)))
      return false;

    var mnemonic = (char)keyCode;
    return this.MainMenuStrip is { Visible: true, Enabled: true } main && main.OpenMnemonic(mnemonic)
        || OpenMenuMnemonic(this, mnemonic) || this.ActivateMnemonic(mnemonic, this);
  }

  /// <summary>A form is not typed into while no control on it has the focus.</summary>
  protected override bool IsInputChar(char charCode) => false;

  /// <summary>
  /// A character the focused control does not take activates its mnemonic on this form without Alt, as in Windows Forms;
  /// Space never does. A menu or tool strip answers a plain letter only while the keyboard is on it.
  /// </summary>
  protected override bool ProcessDialogChar(char charCode) => this.ActivateMnemonic(charCode, this) || base.ProcessDialogChar(charCode);

  /// <summary>Finds the first <see cref="MenuStrip"/> whose top-level mnemonic matches and opens that menu.</summary>
  private static bool OpenMenuMnemonic(Control parent, char mnemonic) {
    if (parent.ChildrenOrNull is not { } children)
      return false;

    for (var i = 0; i < children.Count; ++i) {
      var child = children[i];
      if (child is MenuStrip strip && strip.OpenMnemonic(mnemonic))
        return true;

      if (OpenMenuMnemonic(child, mnemonic))
        return true;
    }

    return false;
  }

  /// <summary>The control the Tab key is moving the focus to, until it reports the focus or another
  /// control does. Kept as the target rather than as a moment, because a platform may report the
  /// focus after the move returned.</summary>
  private Control? _tabArrival;

  /// <summary>Whether <paramref name="control"/> is taking the focus from the Tab key — a radio button
  /// entered that way selects nothing, one entered any other way selects itself (Windows Forms).</summary>
  internal bool IsTabArrival(Control control) => ReferenceEquals(_tabArrival, control);

  /// <summary>Scratch list the focus walks reuse, so a Tab press or mnemonic allocates nothing
  /// once warm. Safe to share: every walk stops touching it the moment it moves focus.</summary>
  private List<Control>? _tabOrder;

  /// <summary>Rebuilds the flattened tab order into the reused scratch list.</summary>
  private List<Control> BuildTabOrder() {
    var order = _tabOrder ??= [];
    order.Clear();
    AppendInTabOrder(this, order);
    return order;
  }

  /// <summary>
  /// Activates the next button, check box or radio button in <paramref name="container"/> whose caption marks
  /// <paramref name="character"/>, or the tab stop after a label or the first one inside a group box that does. The search starts after the focused control,
  /// so controls sharing a mnemonic take turns, as in Windows Forms.
  /// </summary>
  internal bool ActivateMnemonic(char character, Control container) {
    if (character == ' ' || char.IsControl(character))
      return false;

    var mnemonic = char.ToUpperInvariant(character);
    var order = this.BuildTabOrder();
    var start = _activeControl is { } active ? order.IndexOf(active) + 1 : 0;
    for (var step = 0; step < order.Count; ++step) {
      var i = (start + step) % order.Count;
      var control = order[i];
      if (!ReferenceEquals(container, this) && !container.IsAncestorOf(control))
        continue;
      if (!control.Visible || !control.Enabled)
        continue;
      if (control.ProcessMnemonic(mnemonic))
        return true;
      if (control is Button { UseMnemonic: true } or CheckBox { UseMnemonic: true } or RadioButton { UseMnemonic: true }
          && Drawing.Mnemonics.CharOf(control.Text) == mnemonic) {
        if (control is not Button)
          control.Focus(); // the letter of a push button leaves the focus where it is

        control.PerformClick();
        return true;
      }
      if (control is GroupBox && Drawing.Mnemonics.CharOf(control.Text) == mnemonic) {
        this.MoveFocus(null, forward: true, wrap: false, within: control);
        return true; // taken even with nothing inside to focus
      }
      if (control is not Label label || label.Mnemonic != mnemonic)
        continue;

      if (label.MnemonicTarget is { } target) {
        if (target.CanFocus)
          target.Focus();
        return true;
      }

      // The label itself never takes focus: move on to the next tab stop, wrapping around.
      for (var j = 1; j < order.Count; ++j) {
        var candidate = order[(i + j) % order.Count];
        if (candidate.StopsTab && candidate.CanFocus) {
          candidate.Focus();
          return true;
        }
      }

      return false;
    }

    return false;
  }

  /// <summary>
  /// Moves focus to the next (or previous) tab stop relative to <paramref name="from"/>, wrapping
  /// around the form. <see langword="null"/> starts from the top — the initial-focus walk.
  /// </summary>
  /// <remarks>
  /// With a <paramref name="within"/> container, only the controls inside it count (only its own children unless
  /// <paramref name="nested"/>), and a <paramref name="from"/> outside it starts from its top.
  /// </remarks>
  internal bool MoveFocus(Control? from, bool forward, bool tabStopOnly = true, bool wrap = true, bool byTabKey = false, Control? within = null, bool nested = true) {
    _tabArrival = null;
    var order = this.BuildTabOrder();
    var count = order.Count;
    if (count == 0)
      return false;

    var start = from is null || within is not null && !within.IsAncestorOf(from) ? forward ? -1 : count : order.IndexOf(from);
    var step = forward ? 1 : -1;
    for (var i = 1; i <= count; ++i) {
      var index = start + (step * i);
      if (!wrap && (index < 0 || index >= count))
        return false;

      var candidate = order[((index % count) + count) % count];
      if ((tabStopOnly && !candidate.StopsTab) || !candidate.CanFocus)
        continue;
      if (within is not null && (nested ? !within.IsAncestorOf(candidate) : !ReferenceEquals(candidate.Parent, within)))
        continue;

      if (byTabKey)
        _tabArrival = candidate;

      candidate.SelectDirected(forward);
      return true;
    }

    return false;
  }

  /// <summary>
  /// Flattens <paramref name="parent"/>'s subtree depth-first in tab order: siblings ascend by
  /// <see cref="Control.TabIndex"/> (a stable sort, so ties keep insertion order) and every child
  /// is followed immediately by its own subtree — the WinForms traversal. Invisible or disabled
  /// subtrees are skipped wholesale: their children cannot receive focus either.
  /// </summary>
  private static void AppendInTabOrder(Control parent, List<Control> order) {
    if (parent.ChildrenOrNull is not { Count: > 0 } children)
      return;

    var count = children.Count;

    Span<int> indices = count <= 64 ? stackalloc int[count] : new int[count];
    for (var i = 0; i < count; ++i)
      indices[i] = i;

    // Stable insertion sort by TabIndex; sibling lists are small.
    for (var i = 1; i < count; ++i) {
      var current = indices[i];
      var key = children[current].TabIndex;
      var j = i - 1;
      for (; j >= 0 && children[indices[j]].TabIndex > key; --j)
        indices[j + 1] = indices[j];

      indices[j + 1] = current;
    }

    for (var i = 0; i < count; ++i) {
      var child = children[indices[i]];

      // The MDI children keep their own tab orders: Tab never walks from the container into one of them.
      if (!child.Visible || !child.Enabled || child is MdiClient)
        continue;

      order.Add(child);
      AppendInTabOrder(child, order);
    }
  }

  /// <summary>
  /// Gives a freshly shown form its initial focus, exactly like WinForms: the buffered
  /// <see cref="ActiveControl"/> wish when it can take focus, otherwise the first tab stop.
  /// </summary>
  private void ApplyInitialFocus() {
    if (_activeControl is { CanFocus: true } wish) {
      wish.Focus();
      return;
    }

    // An MDI container's keyboard goes to its active child, not to whichever child comes first.
    if (this.ActiveMdiChild is { } child) {
      child.FocusMdiContent();
      return;
    }

    this.MoveFocus(null, forward: true);
  }

  /// <remarks>An MDI child is no native window: it realizes onto a canvas inside its container's client
  /// area and draws its own caption and frame there. A form that is not <see cref="TopLevel"/> realizes onto a
  /// canvas in its parent as well.</remarks>
  private protected override IControlPeer CreatePeer(IPlatformBackend backend)
      => this.IsHostedInParent ? backend.CreateCanvas() : backend.CreateWindow();

  /// <summary>Raises <see cref="Load"/>.</summary>
  protected virtual void OnLoad(EventArgs e) => this.Load?.Invoke(this, e);

  /// <summary>Raises <see cref="FormClosing"/>.</summary>
  protected virtual void OnFormClosing(FormClosingEventArgs e) => this.FormClosing?.Invoke(this, e);

  /// <summary>Raises <see cref="FormClosed"/>.</summary>
  protected virtual void OnFormClosed(FormClosedEventArgs e) => this.FormClosed?.Invoke(this, e);

  /// <summary>
  /// Called before <see cref="OnFormClosing"/> with the same arguments, so setting <c>Cancel</c> keeps the form open:
  /// the override point of Windows Forms' obsolete <c>Closing</c> event, which NativeForms raises as
  /// <see cref="FormClosing"/>.
  /// </summary>
  protected virtual void OnClosing(System.ComponentModel.CancelEventArgs e) { }

  /// <summary>Called before <see cref="OnFormClosed"/>: the override point of Windows Forms' obsolete <c>Closed</c> event.</summary>
  protected virtual void OnClosed(EventArgs e) { }

  private void RaiseClosing(FormClosingEventArgs e) {
    this.OnClosing(e);
    this.OnFormClosing(e);
  }

  private void RaiseClosed(FormClosedEventArgs e) {
    this.OnClosed(e);
    this.OnFormClosed(e);
  }

  /// <summary>Raises <see cref="ResizeBegin"/>.</summary>
  protected virtual void OnResizeBegin(EventArgs e) => this.ResizeBegin?.Invoke(this, e);

  /// <summary>Raises <see cref="ResizeEnd"/>.</summary>
  protected virtual void OnResizeEnd(EventArgs e) => this.ResizeEnd?.Invoke(this, e);

  private void OnPeerMoveSizeStarted(object? sender, EventArgs e) {
    this.IsInMoveSizeLoop = true;
    this.OnResizeBegin(EventArgs.Empty);
  }

  /// <summary>The window started or stopped showing a cue: every control on it hears it, the form first.</summary>
  private void OnPeerUICuesChanged(object? sender, UICuesEventArgs e) {
    if ((e.Cues & UICues.Changed) != 0)
      this.BroadcastChangeUICues(e);
  }

  private void OnPeerMoveSizeEnded(object? sender, EventArgs e) {
    if (!this.IsInMoveSizeLoop)
      return;

    this.IsInMoveSizeLoop = false;
    this.OnResizeEnd(EventArgs.Empty);
  }

  /// <inheritdoc/>
  private protected override void OnBackgroundImageSettingsChanged() => this.PushBackgroundImage();

  /// <summary>Hands the background image to the window, an animated one as its current frame.</summary>
  private void PushBackgroundImage() {
    if (_window is not { } window)
      return;

    var image = this.BackgroundImage;
    if (image is AnimatedImage animated)
      image = this.Backend is { } backend ? animated.FrameImage(backend, animated.CurrentFrameIndex(Environment.TickCount64)) : null;

    if (image is not null)
      this.PushBackgroundImageArea();
    window.SetBackgroundImage(image, this.BackgroundImageLayout);
  }

  /// <summary>Tells the window what the background image lies under: the content while the form scrolls.</summary>
  private void PushBackgroundImageArea()
      => _window?.SetBackgroundImageArea(this.IsScrolling ? _scroller!.BackgroundArea : Rectangle.Empty);

  /// <summary>Wires the window peer and flushes the buffered window-management state into it.</summary>
  private protected override void OnRealized(IControlPeer peer) {
    if (peer is not IWindowPeer window) {
      if (peer is ICanvasPeer canvas && _mdiFrame is { } frame && this.Backend is { } host)
        frame.Attach(this, canvas, host);
      else if (peer is ICanvasPeer hosted && _hosted)
        this.AttachHosted(hosted);

      if (peer is ICanvasPeer surface)
        surface.MouseWheel += this.OnPeerMouseWheel;

      return;
    }

    _window = window;
    this.TrackOpenWindow(true);
    Application.ThemeChanged += this.OnApplicationThemeChanged;
    if (this.Backend is { } backend) {
      _themeSource = backend;
      _dpiScale = backend.GetDpiScale();
      backend.ThemeChanged += this.OnBackendThemeChanged;
    }

    ExternalDropBridge.Attach(window, this);
    // The running ApplicationContext ends the loop, not the window: a context may outlive its main form.
    window.SetQuitsOnClose(false);
    window.CloseRequested += this.OnPeerCloseRequested;
    window.Closed += this.OnPeerClosed;
    window.BoundsChangedByUser += this.OnPeerBoundsChanged;
    window.WindowStateChanged += this.OnPeerWindowStateChanged;
    window.MoveSizeStarted += this.OnPeerMoveSizeStarted;
    window.MoveSizeEnded += this.OnPeerMoveSizeEnded;
    window.MouseWheel += this.OnPeerMouseWheel;
    this.HookWindowNotices(window, attach: true);
    window.UICuesChanged += this.OnPeerUICuesChanged;
    window.SetBorderStyle(this.FormBorderStyle);
    window.SetMinimizeBox(this.MinimizeBox);
    window.SetMaximizeBox(this.MaximizeBox);
    window.SetSizeLimits(this.MinimumSize, this.MaximumSize);
    window.SetWindowState(_windowState);
    window.SetTopMost(this.TopMost);
    if (this.Owner?.WindowPeer is { } ownerWindow)
      window.SetOwner(ownerWindow);

    window.SetOpacity(this.Opacity);
    this.FlushWindowSettings(window);
    if (this.BackgroundImage is not null)
      this.PushBackgroundImage();

    // The DPI scale is known from here on, and with it the logical width the breakpoints compare.
    this.UpdateBreakpoint();
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    _mdiFrame?.Release();
    if (_hosted)
      this.DetachHosted();

    if (_window is not { } window)
      return;

    ExternalDropBridge.Detach(window);
    window.CloseRequested -= this.OnPeerCloseRequested;
    window.Closed -= this.OnPeerClosed;
    window.BoundsChangedByUser -= this.OnPeerBoundsChanged;
    window.WindowStateChanged -= this.OnPeerWindowStateChanged;
    window.MoveSizeStarted -= this.OnPeerMoveSizeStarted;
    window.MoveSizeEnded -= this.OnPeerMoveSizeEnded;
    window.MouseWheel -= this.OnPeerMouseWheel;
    this.HookWindowNotices(window, attach: false);
    this.IsInMoveSizeLoop = false;
    this.TrackOpenWindow(false);
    Application.ThemeChanged -= this.OnApplicationThemeChanged;
    if (_themeSource is { } backend) {
      backend.ThemeChanged -= this.OnBackendThemeChanged;
      _themeSource = null;
    }

    _window = null;
    _activeControl = null;
    this.ResetValidationState();
  }

  /// <summary>The application theme changed: the native widgets of this window take its colours, or
  /// give them back.</summary>
  private void OnApplicationThemeChanged(object? sender, EventArgs e) {
    this.ReapplyThemeColors();
    this.RaiseSystemColorsChanged();
  }

  /// <summary>
  /// The desktop theme changed. Every backend reports a display-scale change this way too (from the
  /// toolkit's side the metrics go stale alike), so the scale tells the two apart: a new scale raises
  /// <see cref="Control.DpiChangedBeforeParent"/> and then <see cref="Control.DpiChangedAfterParent"/>
  /// across the form's controls, anything else <see cref="Control.SystemColorsChanged"/>.
  /// </summary>
  private void OnBackendThemeChanged(object? sender, EventArgs e) {
    if (_themeSource is not { } backend)
      return;

    var scale = backend.GetDpiScale();
    if (scale == _dpiScale) {
      this.RaiseSystemColorsChanged();
      return;
    }

    var oldDpi = (int)Math.Round(96 * _dpiScale);
    var newDpi = (int)Math.Round(96 * scale);
    _dpiScale = scale;
    this.RescaleConstantsForDpi(oldDpi, newDpi);
    this.RaiseDpiChangedOnDescendants(after: false, oldDpi, newDpi);
    this.RaiseDpiChangedOnDescendants(after: true, oldDpi, newDpi);
  }

  /// <summary>
  /// Closes the form as the native close button would, running the <see cref="FormClosing"/> veto
  /// with <see cref="CloseReason.ProgrammaticClosing"/> first. A no-op before realization; on a
  /// modal form this ends the <see cref="ShowDialog(IWin32Window?)"/> loop.
  /// </summary>
  public void Close() {
    if (_mdiFrame is not null) {
      this.CloseMdiChild(CloseReason.ProgrammaticClosing);
      return;
    }

    if (_hosted) {
      this.CloseHosted(CloseReason.ProgrammaticClosing);
      return;
    }

    if (_window is not { } window)
      return;

    _closeReason = CloseReason.ProgrammaticClosing;
    try {
      window.Close();
    } finally {
      _closeReason = CloseReason.None;
    }
  }

  /// <summary>
  /// What the form scales its layout by when it opens on a display other than the one it was designed
  /// for: <see cref="AutoScaleMode.Dpi"/> compares the display's DPI with <see cref="AutoScaleDimensions"/>,
  /// <see cref="AutoScaleMode.Font"/> the form font's average character size. Defaults to
  /// <see cref="AutoScaleMode.None"/> — sizes are device pixels, as they always were.
  /// <see cref="AutoScaleMode.Inherit"/> has no parent to inherit from on a form and does not scale.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a defined mode.</exception>
  public AutoScaleMode AutoScaleMode {
    get => field;
    set => field = Enum.IsDefined(value) ? value : throw new ArgumentOutOfRangeException(nameof(value), value, null);
  }

  /// <summary>
  /// The dimensions the form was designed against — <c>96×96</c> for <see cref="AutoScaleMode.Dpi"/>
  /// at 100 %, or the design font's average character size for <see cref="AutoScaleMode.Font"/>
  /// (what a Windows Forms designer writes, e.g. <c>7×15</c>). Empty means "do not scale". After the
  /// form scaled, it holds <see cref="CurrentAutoScaleDimensions"/>, so the form never scales twice.
  /// </summary>
  public SizeF AutoScaleDimensions { get; set; }

  /// <summary>
  /// The dimensions of the display the form opens on, in the unit <see cref="AutoScaleMode"/> picks:
  /// <c>96 × scale</c> for <see cref="AutoScaleMode.Dpi"/>, the form font's average character width
  /// (the alphabet's width ÷ 52, rounded to a whole pixel as Windows Forms does) and line height for
  /// <see cref="AutoScaleMode.Font"/>. Empty without a
  /// backend or for a mode that does not scale.
  /// </summary>
  public SizeF CurrentAutoScaleDimensions => this.MeasureAutoScale(this.ScaleBackend);

  /// <summary>
  /// <see cref="CurrentAutoScaleDimensions"/> ÷ <see cref="AutoScaleDimensions"/>; 1×1 when either is
  /// empty.
  /// </summary>
  public SizeF AutoScaleFactor {
    get {
      var design = this.AutoScaleDimensions;
      var current = this.CurrentAutoScaleDimensions;
      return design.Width > 0 && design.Height > 0 && current.Width > 0 && current.Height > 0
          ? new(current.Width / design.Width, current.Height / design.Height)
          : new(1f, 1f);
    }
  }

  /// <summary>
  /// Scales the form and its controls by <see cref="AutoScaleFactor"/> now, then adopts the current
  /// dimensions. Runs by itself before the form is first realized; call it again after changing
  /// <see cref="AutoScaleDimensions"/> or adding a designed control tree at run time.
  /// </summary>
  public void PerformAutoScale() => this.PerformAutoScale(this.ScaleBackend);

  /// <summary>The backend the form measures against: its own once realized, else the running or registered one.</summary>
  private IPlatformBackend? ScaleBackend => this.Backend ?? Application.Current ?? BackendRegistry.TryResolve();

  /// <summary>Scales against <paramref name="backend"/>; nothing when the mode or the dimensions say not to.</summary>
  private void PerformAutoScale(IPlatformBackend? backend) {
    var design = this.AutoScaleDimensions;
    if (backend is null || design.Width <= 0 || design.Height <= 0)
      return;

    var current = this.MeasureAutoScale(backend);
    if (current.Width <= 0 || current.Height <= 0 || current == design)
      return;

    this.Scale(new SizeF(current.Width / design.Width, current.Height / design.Height));
    this.AutoScaleDimensions = current;
  }

  /// <summary>The current dimensions in the unit of <see cref="AutoScaleMode"/>.</summary>
  private SizeF MeasureAutoScale(IPlatformBackend? backend) {
    if (backend is null)
      return SizeF.Empty;

    switch (this.AutoScaleMode) {
      case AutoScaleMode.Dpi:
        var dpi = (float)(96d * backend.GetDpiScale());
        return new(dpi, dpi);
      case AutoScaleMode.Font:
        // The Windows Forms measure (ContainerControl.GetFontAutoScaleDimensions): the alphabet's width
        // over its 52 letters, rounded to a whole pixel with Math.Round's default (half to even), and
        // the line height. A fixed-pitch font's alphabet is 52 equal advances, so the rounded average
        // is the tmAveCharWidth Windows Forms reads for one.
        var size = backend.MeasureText(AutoScaleAlphabet, this.Font);
        return new((int)Math.Round(size.Width / (float)AutoScaleAlphabet.Length), size.Height);
      default:
        return SizeF.Empty;
    }
  }

  /// <summary>Scales a size component-wise; an empty size (no limit) stays empty.</summary>
  private static Size ScaleSize(Size size, SizeF factor)
      => size.IsEmpty ? size : new(ScaleLength(size.Width, factor.Width), ScaleLength(size.Height, factor.Height));

  /// <summary>What <see cref="AutoScaleMode.Font"/> measures the average character width over.</summary>
  private const string AutoScaleAlphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

  /// <inheritdoc/>
  /// <remarks>A form keeps its location — the desktop places it — and scales its size, its size limits and its padding.</remarks>
  protected override void ScaleControl(SizeF factor) {
    // The size is read before the limits move: raising MinimumSize grows a smaller form on the spot,
    // and that grown size must not be scaled a second time.
    var size = ScaleSize(this.Size, factor);
    this.MinimumSize = ScaleSize(this.MinimumSize, factor);
    this.MaximumSize = ScaleSize(this.MaximumSize, factor);
    this.Size = size;
    this.Padding = ScalePadding(this.Padding, factor);
  }

  /// <inheritdoc/>
  /// <remarks>An MDI child's client area leaves out the caption and frame it wears inside its container.</remarks>
  public override Rectangle ClientRectangle => new(Point.Empty, this.ClientSize);

  /// <summary>
  /// The client area — the space children are laid out into — which on every platform is also what
  /// <see cref="Control.Size"/> means for a form: the window peer adds the non-client frame itself
  /// (on Win32 the caption and borders measured at the window's DPI; on GTK the window manager's
  /// decorations). Windows Forms counts the frame in <c>Size</c>; here the two are equal.
  /// </summary>
  /// <remarks>An MDI child is the exception: its <see cref="Control.Size"/> includes the caption and frame it
  /// wears inside its container, the way Windows Forms counts them.</remarks>
  [DesignerBrowsable(true)]
  public override Size ClientSize {
    get {
      if (_mdiFrame is not { } frame)
        return this.Size;

      var insets = frame.Insets(this);
      return new(Math.Max(0, this.Width - insets.Horizontal), Math.Max(0, this.Height - insets.Vertical));
    }
    set => base.ClientSize = value;
  }

  /// <summary>The form's size for a client area of <paramref name="clientSize"/>: the same, but for an MDI child, whose caption and frame count in its size.</summary>
  protected override Size SizeFromClientSize(Size clientSize) {
    if (_mdiFrame is not { } frame)
      return clientSize;

    var insets = frame.Insets(this);
    return new(clientSize.Width + insets.Horizontal, clientSize.Height + insets.Vertical);
  }

  /// <summary>
  /// Shows this form modelessly on the running application's backend: the form realizes, appears,
  /// and the call returns immediately — the window then lives on the already-pumping message loop
  /// and closes through the usual <see cref="FormClosing"/>/<see cref="FormClosed"/> path.
  /// Showing an already-realized form just re-shows its window.
  /// </summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  public new void Show() {
    if (_mdiFrame is not null) {
      this.ShowMdiChild();
      return;
    }

    if (_hosted) {
      this.Visible = true;
      return;
    }

    if (_window is { } window) {
      this.ShowWindow(window);
      return;
    }

    var backend = Application.Current ?? throw new InvalidOperationException(
        "Form.Show needs a running message loop — call it while Application.Run is active.");
    this.RealizeWindow(backend);
  }

  /// <summary>
  /// Shows this form modelessly, owned by <paramref name="owner"/> (see <see cref="Owner"/>), as Windows Forms does: a
  /// control stands for its top-level form, another <see cref="IWin32Window"/> for the open form with its handle.
  /// </summary>
  /// <exception cref="InvalidOperationException">The form would own itself, is already visible, or no message loop is running.</exception>
  public void Show(IWin32Window? owner) {
    var form = owner.OwnerForm();
    if (ReferenceEquals(form, this))
      throw new InvalidOperationException("A form cannot be shown with itself as its owner.");
    if (this.Visible && _window is not null)
      throw new InvalidOperationException("A visible form cannot be shown with an owner; hide it first.");
    for (var chain = form; chain is not null; chain = chain.Owner)
      if (ReferenceEquals(chain, this))
        throw new InvalidOperationException("A form cannot be shown with a form it owns as its owner.");

    this.Owner = form;
    this.Show();
  }

  /// <summary>
  /// Shows this form modally: <paramref name="owner"/> (when given) is disabled while a nested
  /// native message loop runs, and the call blocks until the form closes. Returns
  /// <see cref="DialogResult"/> — <see cref="DialogResult.Cancel"/> when the form was closed
  /// without a verdict (close box, Alt+F4). The form unrealizes on return and can be shown again.
  /// </summary>
  /// <exception cref="InvalidOperationException">No application message loop is running.</exception>
  /// <remarks>As in Windows Forms the owner may be any <see cref="IWin32Window"/>: a control stands for its top-level
  /// form, another window for the open form with its handle.</remarks>
  public DialogResult ShowDialog(IWin32Window? owner = null)
      => this.ShowDialog(owner.OwnerForm(), Application.Current ?? throw new InvalidOperationException(
          "Form.ShowDialog needs a running backend — call it from inside Application.Run."));

  /// <summary>Shows this form modally on an explicit backend. Intended for tests.</summary>
  internal DialogResult ShowDialog(Form? owner, IPlatformBackend backend) {
    if (this.Modal)
      throw new InvalidOperationException("The form is already being shown modally.");

    if (_mdiFrame is not null)
      throw new InvalidOperationException("An MDI child form cannot be shown modally.");

    this.DialogResult = DialogResult.None;
    this.PerformAutoScale(backend);
    this.ApplyStartPosition(backend, owner);
    var window = this.RealizeAsWindow(backend);

    // Windows Forms marks the form modal before Load, and a Load that closes it or sets a verdict ends the dialog.
    _modal = ModalPhase.Loading;
    try {
      this.RaiseLoad(backend);
      if (this.DialogResult != DialogResult.None)
        this.Close();
    } finally {
      _modal = ModalPhase.None;
    }

    if (!ReferenceEquals(_window, window))
      return this.ModalVerdict();

    this.ApplyInitialFocus();
    _modal = ModalPhase.Running;
    this.UpdateSizeGrip();
    this.ScheduleShown(window, backend);
    var outer = _innermostModal;
    _innermostModal = this;
    Application.BeginModal();
    try {
      window.RunModal(owner?.WindowPeer);
    } finally {
      Application.EndModal();
      _innermostModal = outer;
      _modal = ModalPhase.None;
      this.DisposePeerTree();
    }

    // A native callback threw under ThrowException and closed the dialog: the exception surfaces here.
    Application.ThrowPendingNativeException();
    return this.ModalVerdict();
  }

  /// <summary>What <see cref="ShowDialog(IWin32Window?)"/> returns: <see cref="DialogResult.Cancel"/> for a dialog closed without a verdict.</summary>
  private DialogResult ModalVerdict() {
    if (this.DialogResult == DialogResult.None)
      this.DialogResult = DialogResult.Cancel;

    return this.DialogResult;
  }

  /// <summary>
  /// Realizes this form and its children against <paramref name="backend"/>, then shows it. Returns
  /// the native window peer that <see cref="Application.Run(Form)"/> hands to the message loop.
  /// Child realization happens inside <see cref="Control.RealizeSelf"/>, which walks the whole
  /// control tree depth-first.
  /// </summary>
  internal IWindowPeer RealizeWindow(IPlatformBackend backend) {
    this.PerformAutoScale(backend);
    this.ApplyStartPosition(backend, owner: null);
    var window = this.RealizeAsWindow(backend);
    this.RaiseLoad(backend);

    // Load closed the form, or ended the application: its window is gone already.
    if (!ReferenceEquals(_window, window))
      return window;

    this.ShowWindow(window);
    this.ApplyInitialFocus();
    this.ScheduleShown(window, backend);
    return window;
  }

  /// <summary>
  /// Raises <see cref="Load"/> as the message loop raises it in Windows Forms: an exception a handler
  /// throws goes to <see cref="Application.OnThreadException(Exception)"/> (unless the mode says to let
  /// it through), and the form goes on to show, as the original's does after the exception dialog.
  /// </summary>
  private void RaiseLoad(IPlatformBackend backend) {
    try {
      this.OnLoad(EventArgs.Empty);
    } catch (Exception exception) when (Application.CatchesThreadExceptions) {
      Application.OnThreadException(exception, backend);
    }
  }

  /// <summary>Realizes the control tree into a window peer (wired by <see cref="OnRealized"/>).</summary>
  private IWindowPeer RealizeAsWindow(IPlatformBackend backend) => (IWindowPeer)this.RealizeSelf(backend);

  /// <summary>
  /// Applies <see cref="StartPosition"/> by rewriting <see cref="Control.Bounds"/> before the
  /// window is realized: centering math happens here in the core, against the backend's screen
  /// size or the owner's bounds, so no peer ever sees the placement policy.
  /// </summary>
  private void ApplyStartPosition(IPlatformBackend backend, Form? owner) {
    if (this.StartPosition is FormStartPosition.WindowsDefaultLocation or FormStartPosition.WindowsDefaultBounds) {
      this.PlaceByDefault(backend);
      return;
    }

    var area = this.StartPosition switch {
      FormStartPosition.CenterScreen => new Rectangle(Point.Empty, backend.GetScreenSize()),
      FormStartPosition.CenterParent when owner is not null => owner.Bounds,
      FormStartPosition.CenterParent => new Rectangle(Point.Empty, backend.GetScreenSize()),
      _ => Rectangle.Empty,
    };

    if (area.IsEmpty)
      return;

    var size = this.Bounds.Size;
    this.Location = new(
        area.X + (area.Width - size.Width) / 2,
        area.Y + (area.Height - size.Height) / 2);
  }

  /// <summary>How many forms the desktop placed since the cascade last started over at the working area's corner.</summary>
  private static int _defaultLocations;

  /// <summary>Starts the default-location cascade over at the working area's corner. Intended for tests.</summary>
  internal static void ResetDefaultLocations() => _defaultLocations = 0;

  /// <summary>
  /// <see cref="FormStartPosition.WindowsDefaultLocation"/> and <see cref="FormStartPosition.WindowsDefaultBounds"/>:
  /// the next spot of the cascade down the primary working area, one caption and frame apart, and for the
  /// bounds three quarters of the working area as the size.
  /// </summary>
  private void PlaceByDefault(IPlatformBackend backend) {
    var area = PrimaryWorkingArea(backend);
    var size = this.StartPosition == FormStartPosition.WindowsDefaultBounds
        ? new Size(area.Width * 3 / 4, area.Height * 3 / 4)
        : this.Bounds.Size;
    var step = Math.Max(1, SystemInformation.CaptionHeight + SystemInformation.FrameBorderSize.Height);
    var offset = _defaultLocations * step;
    if (offset > 0 && (offset + size.Width > area.Width || offset + size.Height > area.Height))
      offset = _defaultLocations = 0;

    ++_defaultLocations;
    this.Bounds = new(area.X + offset, area.Y + offset, size.Width, size.Height);
  }

  /// <summary>The primary screen's working area as <paramref name="backend"/> reports it, or its whole screen.</summary>
  private static Rectangle PrimaryWorkingArea(IPlatformBackend backend) {
    if (backend.GetScreens() is { } screens)
      foreach (var screen in screens)
        if (screen.Primary)
          return screen.WorkingArea;

    return new(Point.Empty, backend.GetScreenSize());
  }

  /// <summary>
  /// Asks the form whether the application may close it for <paramref name="reason"/> (<see cref="Application.Exit()"/>
  /// or the end of the session): an MDI container's children hear <see cref="CloseReason.MdiFormClosing"/> first, then
  /// the form <paramref name="reason"/>.
  /// </summary>
  /// <returns><see langword="true"/> when a handler cancelled.</returns>
  internal bool VetoesExit(CloseReason reason) {
    var args = new FormClosingEventArgs(reason) { Cancel = this.MdiChildrenVetoClose() };

    // As a window's own close does, and Windows Forms' WM_QUERYENDSESSION: an invalid modeless form arrives cancelled.
    if (reason == CloseReason.WindowsShutDown && !this.Modal && !this.Validate(checkAutoValidate: true))
      args.Cancel = true;

    this.RaiseClosing(args);
    return args.Cancel;
  }

  /// <summary>Closes the window for <paramref name="reason"/> without asking: the veto (<see cref="VetoesExit"/>) is over.</summary>
  internal void CloseForExit(CloseReason reason) => this.CloseAsked(reason);

  /// <summary>
  /// Readies the window for an exit every form agreed to: Win32 destroys owned windows with their owner, so each lets
  /// its owner go first and closes in its own turn with <paramref name="reason"/>.
  /// </summary>
  internal void PrepareExit(CloseReason reason) {
    _closingReason = reason;
    if (this.Owner is not null)
      _window?.SetOwner(null);
  }

  /// <summary>
  /// Asks every owned form whether its owner may close, with <see cref="CloseReason.FormOwnerClosing"/>, as
  /// Windows Forms does before the owner's own <see cref="FormClosing"/>.
  /// </summary>
  /// <returns><see langword="true"/> when a handler cancelled.</returns>
  private bool OwnedFormsVetoClose() {
    if (_ownedForms.Get(this) is not { Count: > 0 } owned)
      return false;

    var veto = false;
    foreach (var form in owned.ToArray()) {
      if (form._window is null)
        continue;

      var args = new FormClosingEventArgs(CloseReason.FormOwnerClosing);
      form.RaiseClosing(args);
      veto |= args.Cancel;
    }

    return veto;
  }

  /// <summary>Closes the owned forms with their owner; each was asked already, so none is asked again.</summary>
  private void CloseOwnedForms() {
    if (_ownedForms.Get(this) is not { Count: > 0 } owned)
      return;

    foreach (var form in owned.ToArray())
      form.CloseAsked(CloseReason.FormOwnerClosing);
  }

  /// <summary>Closes the window for a <paramref name="reason"/> whose <see cref="FormClosing"/> veto the form already passed.</summary>
  private void CloseAsked(CloseReason reason) {
    if (_window is not { } window)
      return;

    _closeReason = reason;
    _closingReason = reason;
    try {
      window.Close();
    } finally {
      _closeReason = CloseReason.None;
    }
  }

  /// <summary>
  /// Runs the <see cref="FormClosing"/> veto for a close the peer announces before committing:
  /// the reason is <see cref="CloseReason.ProgrammaticClosing"/> while a <see cref="Close"/> call
  /// is on the stack, else the one the peer names (<see cref="WindowCloseRequestedEventArgs"/>), else
  /// <see cref="CloseReason.UserClosing"/> (the native close button, Alt+F4). Cancelling keeps the window open.
  /// </summary>
  private void OnPeerCloseRequested(object? sender, System.ComponentModel.CancelEventArgs e) {
    if (_closeReason is CloseReason.ApplicationExitCall or CloseReason.WindowsShutDown or CloseReason.FormOwnerClosing) {
      _closingReason = _closeReason;
      return;
    }

    var reason = _closeReason != CloseReason.None ? _closeReason
      : e is WindowCloseRequestedEventArgs { Reason: not CloseReason.None } request ? request.Reason
      : CloseReason.UserClosing;
    var args = new FormClosingEventArgs(reason) {
      // An MDI container asks its children first, an owner its owned forms; any one of them can keep it open.
      Cancel = this.MdiChildrenVetoClose() | this.OwnedFormsVetoClose(),
    };

    // Windows Forms validates a modeless form before it closes and hands the result to FormClosing
    // as a preset Cancel, which a handler may clear to close anyway; a modal form is not validated.
    if (!this.Modal && !this.Validate(checkAutoValidate: true))
      args.Cancel = true;

    this.RaiseClosing(args);
    e.Cancel = args.Cancel;

    // A refused verdict is forgotten, as in Windows Forms: the dialog closed later by its close box answers Cancel.
    if (args.Cancel && this.Modal)
      this.DialogResult = DialogResult.None;
    _closingReason = args.Cancel ? CloseReason.None : args.CloseReason;
    if (!args.Cancel)
      this.CloseOwnedForms();
  }

  /// <summary>Forwards the peer's close notification to <see cref="OnFormClosed"/> with the reason its closing had.</summary>
  private void OnPeerClosed(object? sender, EventArgs e) {
    this.TrackOpenWindow(false);
    this.NotifyMdiChildrenClosed();
    var reason = _closingReason == CloseReason.None ? CloseReason.UserClosing : _closingReason;
    _closingReason = CloseReason.None;
    this.RaiseClosed(new FormClosedEventArgs(reason));

    // A modeless window is gone once it closed, and the native children with it: the form lets its
    // peers go, as ShowDialog does after its loop, so nothing writes into destroyed widgets later (an
    // application theme change, a property set) and Show opens a new window. A modal window is only
    // hidden here; ShowDialog releases it when its loop returns.
    if (_modal != ModalPhase.Running)
      this.DisposePeerTree();
  }

  /// <summary>
  /// Adopts bounds the native window reports (a user resize or move) without echoing them back;
  /// a size change raises <see cref="Control.Resize"/>/<see cref="Control.SizeChanged"/> through
  /// the bounds sync.
  /// </summary>
  private void OnPeerBoundsChanged(object? sender, Rectangle bounds) => this.SetBoundsFromPeer(bounds);

  /// <summary>
  /// Syncs a native minimize/maximize/restore back into <see cref="WindowState"/>. Guarded by
  /// value comparison, so echoes of programmatic state writes never loop; a real change raises
  /// <see cref="Control.Resize"/>/<see cref="Control.SizeChanged"/> like WinForms does.
  /// </summary>
  private void OnPeerWindowStateChanged(object? sender, FormWindowState state) {
    if (_windowState == state)
      return;

    this.KeepRestoreBounds(state);
    _windowState = state;
    this.RaiseSizeEvents();
  }

  /// <summary>Clamps the current size to the limits and pushes both limits to the peer.</summary>
  private void ApplySizeLimits() {
    var minimum = this.MinimumSize;
    var maximum = this.MaximumSize;
    var size = this.Bounds.Size;
    var width = Math.Max(size.Width, minimum.Width);
    var height = Math.Max(size.Height, minimum.Height);
    if (maximum.Width > 0)
      width = Math.Min(width, maximum.Width);
    if (maximum.Height > 0)
      height = Math.Min(height, maximum.Height);

    this.Size = new(width, height);
    _window?.SetSizeLimits(minimum, maximum);
  }
}
