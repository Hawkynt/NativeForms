using IDataErrorInfo = System.ComponentModel.IDataErrorInfo;
using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// Marks controls that failed validation, the moral equivalent of
/// <c>System.Windows.Forms.ErrorProvider</c>: <see cref="SetError"/> puts an error icon beside the
/// control, hovering the icon shows the message as a tip, and assistive technology hears the message
/// with the control's description. An empty message takes the icon away again.
/// </summary>
/// <remarks>
/// <para>
/// The icon is a small owner-drawn surface in the control's own parent, outside the control's bounds,
/// so it is drawn the same way on every backend — no platform has a validation icon for an arbitrary
/// widget. It follows the control: it moves and resizes with it, hides and shows with it, and leaves
/// for the new parent when the control is moved to another container. Layout panels leave it out of
/// their flow and cells, and Tab never stops on it.
/// </para>
/// <para>
/// Behaviour follows the WinForms component (MIT): the icon sits <see cref="ErrorIconAlignment.MiddleRight"/>
/// of the control by default, a new or changed error blinks five times at <see cref="BlinkRate"/>
/// (250 ms) and then stays lit, and the same message set again does not blink unless
/// <see cref="BlinkStyle"/> is <see cref="ErrorBlinkStyle.AlwaysBlink"/>.
/// </para>
/// </remarks>
[DesignerProvideProperty("Error", typeof(Control))]
[DesignerProvideProperty("IconAlignment", typeof(Control))]
[DesignerProvideProperty("IconPadding", typeof(Control))]
public class ErrorProvider : Component {
  /// <summary>The standard icon's edge, in logical pixels.</summary>
  internal const int IconSize = 16;

  /// <summary>The blink phases a new error runs through: lit on even phases, dark on odd ones, so ten
  /// phases are five blinks that end lit.</summary>
  internal const int StartingBlinkPhase = 10;

  private const int _DefaultBlinkRate = 250;

  private readonly Dictionary<Control, Entry> _entries = [];
  private ToolTip? _toolTip;
  private Timer? _blinkTimer;
  private int _blinkRate = _DefaultBlinkRate;
  private ErrorBlinkStyle _blinkStyle = ErrorBlinkStyle.BlinkIfDifferentError;
  private IImage? _icon;
  private bool _rightToLeft;
  private bool _disposed;
  private Control? _containerControl;
  private object? _dataSource;
  private string? _dataMember;
  private BindingManagerBase? _errorManager;
  private bool _inSetErrorManager;

  /// <summary>Creates a provider; set <see cref="ContainerControl"/> and <see cref="DataSource"/> to show a data source's errors.</summary>
  public ErrorProvider() { }

  /// <summary>Creates an error provider that <paramref name="container"/> disposes along with itself.</summary>
  /// <param name="container">The owner, such as a form's <c>components</c>.</param>
  public ErrorProvider(IContainer container) : this() {
    ArgumentNullException.ThrowIfNull(container);
    container.Add(this);
  }

  /// <summary>Creates a provider whose <see cref="ContainerControl"/> is <paramref name="parentControl"/>, as WinForms' <c>ErrorProvider(ContainerControl)</c>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="parentControl"/> is <see langword="null"/>.</exception>
  public ErrorProvider(Control parentControl) {
    ArgumentNullException.ThrowIfNull(parentControl);
    _containerControl = parentControl;
    parentControl.BindingContextChanged += this.OnContainerBindingContextChanged;
  }

  /// <summary>
  /// The control (usually the form) whose <see cref="Control.BindingContext"/> finds the currency of
  /// <see cref="DataSource"/> and <see cref="DataMember"/>. Icons go into the parent of each control they mark
  /// whatever it is.
  /// </summary>
  public Control? ContainerControl {
    get => _containerControl;
    set {
      if (ReferenceEquals(_containerControl, value))
        return;

      _containerControl?.BindingContextChanged -= this.OnContainerBindingContextChanged;
      _containerControl = value;
      _containerControl?.BindingContextChanged += this.OnContainerBindingContextChanged;
      this.SetErrorManager(_dataSource, _dataMember, force: true);
    }
  }

  /// <summary>
  /// The data source whose current item's errors (<see cref="IDataErrorInfo"/>, or <see cref="ObservableObject"/>
  /// validation) show beside the controls bound to it, as in WinForms. Needs <see cref="ContainerControl"/>.
  /// </summary>
  public object? DataSource {
    get => _dataSource;
    set => this.SetErrorManager(value, _dataMember, force: false);
  }

  /// <summary>The list in <see cref="DataSource"/> whose errors show; <see langword="null"/> for the source itself.</summary>
  public string? DataMember {
    get => _dataMember;
    set => this.SetErrorManager(_dataSource, value ?? string.Empty, force: false);
  }

  /// <summary>Whether any control shows an error.</summary>
  public bool HasErrors {
    get {
      foreach (var entry in _entries.Values)
        if (entry.Error.Length > 0)
          return true;

      return false;
    }
  }

  /// <summary>Sets <see cref="DataSource"/> and <see cref="DataMember"/> at once.</summary>
  public void BindToDataAndErrors(object? newDataSource, string? newDataMember) => this.SetErrorManager(newDataSource, newDataMember, force: false);

  /// <summary>Reads the errors of the current item again, for a data source that changed them without telling.</summary>
  public void UpdateBinding() => this.ShowCurrentErrors();

  /// <summary>Whether the provider can mark <paramref name="extendee"/>: any control but a form.</summary>
  public bool CanExtend(object? extendee) => extendee is Control and not Form;

  private void OnContainerBindingContextChanged(object? sender, EventArgs e) => this.SetErrorManager(_dataSource, _dataMember, force: true);

  /// <summary>Follows the currency of the data source and member through the container's binding context (WinForms' <c>SetErrorManager</c>).</summary>
  private void SetErrorManager(object? newDataSource, string? newDataMember, bool force) {
    if (_inSetErrorManager)
      return;

    _inSetErrorManager = true;
    try {
      if (!force && ReferenceEquals(_dataSource, newDataSource) && _dataMember == newDataMember)
        return;

      _dataSource = newDataSource;
      _dataMember = newDataMember;
      this.Unwire(_errorManager);
      _errorManager = _containerControl?.BindingContext is { } context && newDataSource is not null ? context[newDataSource, newDataMember] : null;
      this.Wire(_errorManager);
      if (_errorManager is not null)
        this.ShowCurrentErrors();
    } finally {
      _inSetErrorManager = false;
    }
  }

  private void Wire(BindingManagerBase? manager) {
    if (manager is null)
      return;

    manager.CurrentChanged += this.OnErrorManagerChanged;
    manager.CurrentItemChanged += this.OnErrorManagerChanged;
    manager.BindingComplete += this.OnErrorManagerBindingComplete;
    manager.Bindings.Changed += this.ShowCurrentErrors;
  }

  private void Unwire(BindingManagerBase? manager) {
    if (manager is null)
      return;

    manager.CurrentChanged -= this.OnErrorManagerChanged;
    manager.CurrentItemChanged -= this.OnErrorManagerChanged;
    manager.BindingComplete -= this.OnErrorManagerBindingComplete;
    manager.Bindings.Changed -= this.ShowCurrentErrors;
  }

  private void OnErrorManagerChanged(object? sender, EventArgs e) => this.ShowCurrentErrors();

  private void OnErrorManagerBindingComplete(object? sender, BindingCompleteEventArgs e) {
    if (e.Binding?.Control is { } control)
      this.SetError(control, e.ErrorText ?? string.Empty);
  }

  /// <summary>
  /// Shows the current item's errors beside the bound controls, one message per control (several bindings of one
  /// control joined by line breaks), as WinForms' <c>ErrorManager_CurrentChanged</c>; an emptied list clears them.
  /// </summary>
  private void ShowCurrentErrors() {
    if (_errorManager is not { } manager)
      return;

    var bindings = manager.Bindings;
    if (manager.Count == 0) {
      foreach (var binding in bindings)
        if (binding.Control is { } bound)
          this.SetError(bound, string.Empty);

      return;
    }

    if (manager.Current is not (IDataErrorInfo or ObservableObject))
      return;

    // The same error shown again does not blink.
    foreach (var entry in _entries.Values)
      entry.BlinkPhase = 0;

    Dictionary<Control, string>? errors = null;
    foreach (var binding in bindings) {
      if (binding.Control is not { } control)
        continue;

      var error = binding.DataErrorText() ?? string.Empty;
      errors ??= [];
      errors[control] = errors.TryGetValue(control, out var earlier) && earlier.Length > 0 ? earlier + "\r\n" + error : error;
    }

    if (errors is null)
      return;

    foreach (var (control, error) in errors)
      this.SetError(control, error);
  }

  /// <summary>
  /// How often a blinking icon toggles, in milliseconds. Defaults to 250. Zero turns blinking off
  /// (<see cref="BlinkStyle"/> becomes <see cref="ErrorBlinkStyle.NeverBlink"/>).
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int BlinkRate {
    get => _blinkRate;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      _blinkRate = value;
      if (value == 0)
        this.BlinkStyle = ErrorBlinkStyle.NeverBlink;
      else if (_blinkTimer is { } timer)
        timer.Interval = value;
    }
  }

  /// <summary>
  /// When the icon blinks. Defaults to <see cref="ErrorBlinkStyle.BlinkIfDifferentError"/>; stays
  /// <see cref="ErrorBlinkStyle.NeverBlink"/> while <see cref="BlinkRate"/> is zero.
  /// </summary>
  public ErrorBlinkStyle BlinkStyle {
    get => _blinkStyle;
    set {
      if (_blinkRate == 0)
        value = ErrorBlinkStyle.NeverBlink;

      if (_blinkStyle == value)
        return;

      _blinkStyle = value;
      if (value == ErrorBlinkStyle.AlwaysBlink) {
        foreach (var entry in _entries.Values)
          if (entry.Error.Length > 0)
            this.StartBlinking(entry);
      } else if (value == ErrorBlinkStyle.NeverBlink)
        this.StopBlinking();
    }
  }

  /// <summary>
  /// Whether the provider is used in a right-to-left layout: the icon alignment is mirrored, so a
  /// <see cref="ErrorIconAlignment.MiddleRight"/> icon sits left of the control and a left one right of
  /// it. <see cref="GetIconAlignment"/> still returns what was set.
  /// Defaults to <see langword="false"/>, as in WinForms.
  /// </summary>
  public virtual bool RightToLeft {
    get => _rightToLeft;
    set {
      if (_rightToLeft == value)
        return;

      _rightToLeft = value;
      foreach (var (control, entry) in _entries)
        this.Place(control, entry);

      this.OnRightToLeftChanged(EventArgs.Empty);
    }
  }

  /// <summary>Raises <see cref="RightToLeftChanged"/>.</summary>
  /// <param name="e">No data.</param>
  protected virtual void OnRightToLeftChanged(EventArgs e) => this.RightToLeftChanged?.Invoke(this, e);

  /// <summary>Raised when <see cref="RightToLeft"/> changes.</summary>
  public event EventHandler? RightToLeftChanged;

  /// <summary>
  /// The image shown beside a control in error, at its own size, or <see langword="null"/> — the
  /// default — for the standard icon: a 16 px red disc with a white exclamation mark, scaled with the
  /// control's DPI. The provider does not own the image; dispose it after the provider.
  /// </summary>
  public IImage? Icon {
    get => _icon;
    set {
      if (ReferenceEquals(_icon, value))
        return;

      _icon = value;
      foreach (var (control, entry) in _entries)
        if (entry.Icon is { } icon) {
          this.Place(control, entry);
          icon.Invalidate();
        }
    }
  }

  /// <summary>
  /// Sets the error message of <paramref name="control"/>: a non-empty message shows the icon beside
  /// it (blinking per <see cref="BlinkStyle"/>) with the message as its tip; an empty or
  /// <see langword="null"/> message removes the icon. Works before the control is realized, or even
  /// before it has a parent — the icon appears once it has one.
  /// </summary>
  public void SetError(Control control, string? value) {
    ArgumentNullException.ThrowIfNull(control);
    value ??= string.Empty;
    if (!_entries.TryGetValue(control, out var entry)) {
      if (value.Length == 0)
        return;

      _entries[control] = entry = new();
    }

    // The same message again changes nothing — unless every setting is meant to blink.
    if (entry.Error == value && _blinkStyle != ErrorBlinkStyle.AlwaysBlink)
      return;

    var previous = entry.Error;
    entry.Error = value;
    if (value.Length == 0) {
      this.Withdraw(control, entry, previous);
      return;
    }

    if (previous.Length == 0)
      this.Hook(control);

    if (control.AccessibleErrorText is null || control.AccessibleErrorText == previous)
      control.AccessibleErrorText = value;

    this.Show(control, entry);
    if (_blinkStyle != ErrorBlinkStyle.NeverBlink)
      this.StartBlinking(entry);
  }

  /// <summary>The error message of <paramref name="control"/>, or an empty string.</summary>
  public string GetError(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    return _entries.TryGetValue(control, out var entry) ? entry.Error : string.Empty;
  }

  /// <summary>Where the icon goes relative to <paramref name="control"/>; moves a shown icon at once.</summary>
  public void SetIconAlignment(Control control, ErrorIconAlignment value) {
    ArgumentNullException.ThrowIfNull(control);
    var entry = this.EntryFor(control);
    entry.Alignment = value;
    if (entry.Icon is not null)
      this.Place(control, entry);
  }

  /// <summary>Where the icon goes relative to <paramref name="control"/>. Defaults to
  /// <see cref="ErrorIconAlignment.MiddleRight"/>.</summary>
  public ErrorIconAlignment GetIconAlignment(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    return _entries.TryGetValue(control, out var entry) ? entry.Alignment : ErrorIconAlignment.MiddleRight;
  }

  /// <summary>The gap in pixels between <paramref name="control"/> and its icon; moves a shown icon at once.</summary>
  public void SetIconPadding(Control control, int padding) {
    ArgumentNullException.ThrowIfNull(control);
    var entry = this.EntryFor(control);
    entry.Padding = padding;
    if (entry.Icon is not null)
      this.Place(control, entry);
  }

  /// <summary>The gap in pixels between <paramref name="control"/> and its icon. Defaults to 0.</summary>
  public int GetIconPadding(Control control) {
    ArgumentNullException.ThrowIfNull(control);
    return _entries.TryGetValue(control, out var entry) ? entry.Padding : 0;
  }

  /// <summary>Removes every error, icon and per-control setting, and stops following the controls.</summary>
  public void Clear() {
    foreach (var (control, entry) in _entries)
      if (entry.Error.Length > 0) {
        var previous = entry.Error;
        entry.Error = string.Empty;
        this.Withdraw(control, entry, previous);
      }

    _entries.Clear();
    this.StopBlinking();
  }

  /// <summary>Clears every error and releases the tip and the blink timer.</summary>
  protected override void Dispose(bool disposing) {
    this.Unwire(_errorManager);
    _errorManager = null;
    _containerControl?.BindingContextChanged -= this.OnContainerBindingContextChanged;
    this.Clear();
    _disposed = true;
    _toolTip?.Dispose();
    _toolTip = null;
    _blinkTimer?.Dispose();
    _blinkTimer = null;
  }

  /// <summary>Whether the icon of <paramref name="target"/> is lit in the current blink phase.</summary>
  internal bool IsLit(Control target) => !_entries.TryGetValue(target, out var entry) || entry.BlinkPhase % 2 == 0;

  /// <summary>An icon came to life (its form was shown): a blink that was waiting for it starts now.</summary>
  internal void OnIconRealized(ErrorProviderIcon icon) {
    foreach (var entry in _entries.Values)
      if (entry.BlinkPhase > 0) {
        this.ArmTimer(icon);
        return;
      }
  }

  private Entry EntryFor(Control control) {
    if (!_entries.TryGetValue(control, out var entry))
      _entries[control] = entry = new();

    return entry;
  }

  /// <summary>Puts the icon beside the control, creating it in the control's parent on first use.</summary>
  private void Show(Control control, Entry entry) {
    var icon = entry.Icon ??= new ErrorProviderIcon(this, control);
    icon.Text = entry.Error;
    (_toolTip ??= new()).SetToolTip(icon, entry.Error);
    this.Attach(control, entry);
  }

  /// <summary>Takes the icon away and stops following the control, whose error just became empty.</summary>
  private void Withdraw(Control control, Entry entry, string previous) {
    this.Unhook(control);
    if (control.AccessibleErrorText == previous)
      control.AccessibleErrorText = null;

    entry.BlinkPhase = 0;
    if (entry.Icon is not { } icon)
      return;

    entry.Icon = null;
    _toolTip?.SetToolTip(icon, null);
    icon.Parent?.Controls.Remove(icon);
  }

  /// <summary>Moves the icon into the control's current parent (or out, when it has none) and places it there.</summary>
  private void Attach(Control control, Entry entry) {
    if (entry.Icon is not { } icon)
      return;

    var parent = control.Parent;
    if (!ReferenceEquals(icon.Parent, parent)) {
      icon.Parent?.Controls.Remove(icon);
      if (parent is null)
        return;

      this.Place(control, entry);
      icon.Visible = control.IsVisibleLocal;
      parent.Controls.Add(icon);
      return;
    }

    this.Place(control, entry);
    icon.Visible = control.IsVisibleLocal;
  }

  /// <summary>Puts the icon where <see cref="Entry.Alignment"/> and <see cref="Entry.Padding"/> say —
  /// on the other side under <see cref="RightToLeft"/> — in the parent's coordinates; a left-hand icon
  /// never leaves the parent's left edge.</summary>
  private void Place(Control control, Entry entry) {
    if (entry.Icon is not { } icon)
      return;

    var size = _icon is { } image ? new Size(image.Width, image.Height) : new Size(control.LogicalToDevice(IconSize), control.LogicalToDevice(IconSize));
    var bounds = control.Bounds;
    var left = entry.Alignment is ErrorIconAlignment.TopLeft or ErrorIconAlignment.MiddleLeft or ErrorIconAlignment.BottomLeft;
    var x = left != this.RightToLeft
        ? Math.Max(0, bounds.Left - size.Width - entry.Padding)
        : bounds.Right + entry.Padding;
    var y = entry.Alignment switch {
      ErrorIconAlignment.TopLeft or ErrorIconAlignment.TopRight => bounds.Top,
      ErrorIconAlignment.BottomLeft or ErrorIconAlignment.BottomRight => bounds.Bottom - size.Height,
      _ => bounds.Top + ((bounds.Height - size.Height) / 2),
    };
    icon.Bounds = new(x, y, size.Width, size.Height);
  }

  private void StartBlinking(Entry entry) {
    if (_disposed || _blinkStyle == ErrorBlinkStyle.NeverBlink)
      return;

    entry.BlinkPhase = StartingBlinkPhase;
    entry.Icon?.Invalidate();
    this.ArmTimer(entry.Icon);
  }

  /// <summary>
  /// Runs the blink timer on the backend the icon is realized on. An icon that is not realized yet —
  /// its form is not shown — has nothing to blink on; it starts the timer itself once it is
  /// (<see cref="OnIconRealized"/>).
  /// </summary>
  private void ArmTimer(ErrorProviderIcon? icon) {
    if (_blinkTimer is { Enabled: true })
      return;

    if (_blinkTimer is null) {
      if (icon?.Backend is not { } backend)
        return;

      _blinkTimer = new(backend) { Interval = _blinkRate };
      _blinkTimer.Tick += this.OnBlinkTick;
    }

    _blinkTimer.Start();
  }

  /// <summary>Ends every blink with the icons lit.</summary>
  private void StopBlinking() {
    _blinkTimer?.Stop();
    foreach (var entry in _entries.Values)
      if (entry.BlinkPhase != 0) {
        entry.BlinkPhase = 0;
        entry.Icon?.Invalidate();
      }
  }

  /// <summary>Advances every blinking icon by one phase; the timer stops once none is left blinking.</summary>
  private void OnBlinkTick(object? sender, EventArgs e) {
    var blinking = false;
    foreach (var entry in _entries.Values) {
      if (entry.BlinkPhase == 0)
        continue;

      --entry.BlinkPhase;
      if (entry.BlinkPhase == 0 && _blinkStyle == ErrorBlinkStyle.AlwaysBlink && entry.Error.Length > 0)
        entry.BlinkPhase = StartingBlinkPhase;

      blinking |= entry.BlinkPhase > 0;
      entry.Icon?.Invalidate();
    }

    if (!blinking)
      _blinkTimer?.Stop();
  }

  /// <summary>Follows a control while it is in error: its bounds, its visibility and its parent.</summary>
  private void Hook(Control control) {
    control.LocationChanged += this.OnControlBoundsChanged;
    control.SizeChanged += this.OnControlBoundsChanged;
    control.VisibleFlagChanged += this.OnControlVisibleChanged;
    control.ParentChanged += this.OnControlParentChanged;
  }

  private void Unhook(Control control) {
    control.LocationChanged -= this.OnControlBoundsChanged;
    control.SizeChanged -= this.OnControlBoundsChanged;
    control.VisibleFlagChanged -= this.OnControlVisibleChanged;
    control.ParentChanged -= this.OnControlParentChanged;
  }

  private void OnControlBoundsChanged(object? sender, EventArgs e) {
    if (sender is Control control && _entries.TryGetValue(control, out var entry))
      this.Place(control, entry);
  }

  private void OnControlVisibleChanged(object? sender, EventArgs e) {
    if (sender is Control control && _entries.TryGetValue(control, out var entry) && entry.Icon is { } icon)
      icon.Visible = control.IsVisibleLocal;
  }

  private void OnControlParentChanged(object? sender, EventArgs e) {
    if (sender is Control control && _entries.TryGetValue(control, out var entry))
      this.Attach(control, entry);
  }

  /// <summary>What the provider knows about one control.</summary>
  private sealed class Entry {
    public string Error = string.Empty;
    public ErrorIconAlignment Alignment = ErrorIconAlignment.MiddleRight;
    public int Padding;
    public int BlinkPhase;
    public ErrorProviderIcon? Icon;
  }
}

/// <summary>
/// The icon an <see cref="ErrorProvider"/> puts beside a control in error: a passive owner-drawn surface
/// in the control's parent, named for assistive technology by the message it carries.
/// </summary>
internal sealed class ErrorProviderIcon : OwnerDrawnControl {
  private readonly ErrorProvider _owner;

  internal ErrorProviderIcon(ErrorProvider owner, Control target) {
    _owner = owner;
    this.Target = target;
  }

  /// <summary>The control this icon marks.</summary>
  internal Control Target { get; }

  /// <inheritdoc/>
  internal override bool IsLayoutExempt => true;

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.Graphic;

  /// <inheritdoc/>
  protected override void OnHandleCreated(EventArgs e) {
    base.OnHandleCreated(e);
    _owner.OnIconRealized(this);
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var bounds = new Rectangle(0, 0, this.Width, this.Height);
    g.FillRectangle(this.BackColor, bounds);
    if (!_owner.IsLit(this.Target))
      return;

    if (_owner.Icon is { } image)
      g.DrawImage(image, bounds);
    else
      PaintStandardIcon(g, bounds);
  }

  /// <summary>The standard icon: a red disc with a white exclamation mark, sized to <paramref name="bounds"/>.</summary>
  internal static void PaintStandardIcon(IGraphics g, Rectangle bounds) {
    var size = Math.Min(bounds.Width, bounds.Height);
    var disc = new Rectangle(bounds.X + ((bounds.Width - size) / 2), bounds.Y + ((bounds.Height - size) / 2), size, size);
    g.FillEllipse(GlyphRenderer.Warning, disc);

    var stroke = Math.Max(2, size / 8);
    var x = disc.X + ((size - stroke) / 2);
    var top = disc.Y + (size * 3 / 16);
    var barBottom = disc.Y + (size * 10 / 16);
    var dot = disc.Y + (size * 11 / 16);
    g.FillRectangle(Color.White, new Rectangle(x, top, stroke, barBottom - top));
    g.FillRectangle(Color.White, new Rectangle(x, dot, stroke, stroke));
  }
}
