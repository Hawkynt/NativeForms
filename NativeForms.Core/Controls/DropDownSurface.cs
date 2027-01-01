using System.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

/// <summary>
/// The parent of the controls a drop-down's <see cref="ToolStripControlHost"/> items host: the managed side of
/// the popup the menu engine opened, which holds their peers. It stays their <see cref="Control.Parent"/> while
/// the drop-down is closed, and has a peer only while it is open. It is on no form, so
/// <see cref="Control.FindForm"/> of a hosted control is <see langword="null"/> as in Windows Forms: the keyboard
/// going into a drop-down neither changes nor validates the form's active control. What a form does for its
/// controls with the keyboard — Tab, the key preprocessing, Escape — the surface does for the hosted ones.
/// </summary>
internal sealed partial class DropDownSurface : Control {
  private readonly ToolStripDropDown? _dropDown;
  private readonly Popup? _ownerPopup;
  private IPopupPeer? _popup;

  private DropDownSurface(ToolStripDropDown dropDown) => _dropDown = dropDown;

  private DropDownSurface(Popup ownerPopup) => _ownerPopup = ownerPopup;

  /// <summary>The drop-down the controls are hosted in, or <see langword="null"/> when hosting a <see cref="Popup"/>.</summary>
  internal ToolStripDropDown? DropDown => _dropDown;

  /// <summary>The window the open drop-down belongs to, which owns the popups of the hosted controls.</summary>
  internal IWindowPeer? OwnerWindow { get; private set; }

  /// <summary>The hosted control that has, or last had, the keyboard since the drop-down opened.</summary>
  internal Control? ActiveControl { get; private set; }

  private static DropDownSurface? _last;
  private static DropDownSurface? _entering;

  /// <summary>Whether a hosted control has the keyboard, or is being given it: the owner's focused control hears of its loss first.</summary>
  internal bool HasFocus => this.ActiveControl is { Focused: true } || ReferenceEquals(_entering, this);

  /// <summary>Notes that <paramref name="target"/> is about to get the focus; the result goes to <see cref="LeaveFocus"/>.</summary>
  internal static DropDownSurface? EnterFocus(Control target) {
    var outer = _entering;
    _entering = Of(target);
    return outer;
  }

  /// <summary>Ends what <see cref="EnterFocus"/> began.</summary>
  internal static void LeaveFocus(DropDownSurface? outer) => _entering = outer;

  /// <summary>The surface the controls <paramref name="items"/> host are on, or <see langword="null"/>.</summary>
  internal static DropDownSurface? For(IReadOnlyList<ToolStripItem> items) {
    for (var i = 0; i < items.Count; ++i)
      if (items[i] is ToolStripControlHost { Control.Parent: DropDownSurface surface })
        return surface;

    return null;
  }

  /// <summary>The hosted control with the keyboard in a drop-down of <paramref name="form"/>, or <see langword="null"/>.</summary>
  internal static Control? FocusedOver(Form form)
    => _last is { OwnerWindow: { } owner, ActiveControl: { Focused: true } active } && ReferenceEquals(owner, form.WindowPeer) ? active : null;

  /// <inheritdoc/>
  protected override bool Focusable => false;

  /// <summary>The surface <paramref name="control"/> is on, or <see langword="null"/> for a control that is in no drop-down.</summary>
  internal static DropDownSurface? Of(Control control) {
    for (var current = control; current is not null; current = current.Parent)
      if (current is DropDownSurface surface)
        return surface;

    return null;
  }

  /// <summary>Whether <paramref name="items"/> hosts a control.</summary>
  internal static bool Needed(IReadOnlyList<ToolStripItem> items) {
    for (var i = 0; i < items.Count; ++i)
      if (items[i] is ToolStripControlHost)
        return true;

    return false;
  }

  /// <summary>
  /// Puts the hosted controls of <paramref name="dropDown"/> on <paramref name="popup"/> and returns the surface
  /// holding them: the one from the last opening, which the hosted controls still name as their parent, else a new one.
  /// </summary>
  internal static DropDownSurface Open(ToolStripDropDown dropDown, IPlatformBackend backend, IPopupPeer popup, IWindowPeer? owner) {
    DropDownSurface? surface = null;
    var items = dropDown.Items;
    for (var i = 0; surface is null && i < items.Count; ++i)
      if (items[i] is ToolStripControlHost { Control.Parent: DropDownSurface { _popup: null } last } && ReferenceEquals(last._dropDown, dropDown))
        surface = last;

    surface ??= new(dropDown);
    surface._popup = popup;
    surface.OwnerWindow = owner;
    surface.ActiveControl = null;
    surface.Adopt();
    popup.HostsControls = true;
    surface.RealizeSelf(backend);
    return surface;
  }

  /// <summary>Puts <paramref name="child"/> on <paramref name="popup"/> for a <see cref="Popup"/> component and returns the hosting surface.</summary>
  internal static DropDownSurface Open(Popup ownerPopup, Control child, IPlatformBackend backend, IPopupPeer popup, IWindowPeer? owner) {
    var surface = new DropDownSurface(ownerPopup) {
      _popup = popup,
      OwnerWindow = owner,
      ActiveControl = null,
    };
    child.Location = Point.Empty;
    surface.Controls.Add(child);
    popup.HostsControls = true;
    surface.RealizeSelf(backend);
    return surface;
  }

  /// <summary>Makes the hosted controls children of the surface, and lets go of those whose item left the drop-down.</summary>
  internal void Adopt() {
    if (_dropDown is null)
      return;

    var items = _dropDown.Items;
    for (var i = this.Controls.Count - 1; i >= 0; --i)
      if (this.HostOf(this.Controls[i]) is null)
        this.Controls.RemoveAt(i);

    for (var i = 0; i < items.Count; ++i)
      if (items[i] is ToolStripControlHost host && !ReferenceEquals(host.Control.Parent, this)) {
        host.Placed = false;
        this.Controls.Add(host.Control);
      }
  }

  /// <summary>Takes the hosted controls' peers down with the popup, which the engine disposes.</summary>
  internal void Close() {
    this.DisposePeerTree();
    _popup = null;
    this.OwnerWindow = null;
    this.ActiveControl = null;
    if (ReferenceEquals(_last, this))
      _last = null;
    if (_dropDown is not null) {
      for (var i = 0; i < _dropDown.Items.Count; ++i)
        if (_dropDown.Items[i] is ToolStripControlHost host)
          host.Placed = false;
    } else {
      for (var i = this.Controls.Count - 1; i >= 0; --i)
        this.Controls.RemoveAt(i);
    }
  }

  private ToolStripControlHost? HostOf(Control child) {
    if (_dropDown is null)
      return null;

    for (var i = 0; i < _dropDown.Items.Count; ++i)
      if (_dropDown.Items[i] is ToolStripControlHost host && ReferenceEquals(host.Control, child))
        return host;

    return null;
  }

  /// <summary>Puts <paramref name="host"/>'s control into <paramref name="area"/>, or hides it for an empty one.</summary>
  internal static void Place(ToolStripControlHost host, Rectangle area) {
    var placed = area is { Width: > 0, Height: > 0 };
    if (placed)
      host.PlaceInDropDown(area);

    if (host.Placed == placed)
      return;

    host.Placed = placed;
    host.Control.PushPeerVisibleTree();
  }

  /// <inheritdoc/>
  private protected override bool GetChildPeerVisible(Control child)
    => child.IsVisibleLocal && (_dropDown is null || this.HostOf(child) is { Placed: true });

  private protected override IControlPeer CreatePeer(IPlatformBackend backend) => new PopupContents(_popup!);

  /// <summary>Takes note of the hosted control the keyboard went to.</summary>
  internal void NotifyFocusGained(Control gained) {
    this.ActiveControl = gained;
    _last = this;
  }

  /// <summary>
  /// The key preprocessing of <see cref="Form.ProcessDialogKey(Control, KeyEventArgs)"/> for a hosted control: the
  /// control's and its parents' <c>ProcessCmdKey</c> and <c>ProcessDialogKey</c>, the arrows of a radio group, Tab
  /// among the hosted controls, Enter on a hosted button, and Escape, which closes the drop-down unless it keeps itself open.
  /// </summary>
  private bool ProcessDialogKey(Control source, KeyEventArgs e) {
    var keyData = e.KeyData;
    if (source.PreviewClaimsKey(keyData))
      return false;
    if (source.PreprocessKey(keyData, out var input))
      return true;
    if (input)
      return false;
    if (_dropDown is not null && _dropDown.ProcessDialogKey(keyData))
      return true;

    switch (keyData) {
      case Keys.Tab or (Keys.Tab | Keys.Shift):
        this.SelectWithin(this, source, (keyData & Keys.Shift) == 0, tabStopOnly: true, nested: true, wrap: true);
        return true;
      case Keys.Left or Keys.Up or Keys.Right or Keys.Down:
        return source is RadioButton radio && radio.ProcessArrowKey(forward: keyData is Keys.Right or Keys.Down);
      case Keys.Enter when source is IButtonControl button:
        button.PerformClick();
        return true;
      case Keys.Escape when _dropDown is { IsOpen: true }:
        _dropDown.Close(ToolStripDropDownCloseReason.Keyboard);
        return !_dropDown.IsOpen;
      case Keys.Escape when _ownerPopup is { IsOpen: true, StaysOpen: false }:
        _ownerPopup.Close();
        return !_ownerPopup.IsOpen;
      default:
        return false;
    }
  }

  /// <summary>
  /// Offers a key that went down on <paramref name="source"/> to the dialog keys of the form it is on, or of the
  /// drop-down it is in. Returns whether the key was consumed.
  /// </summary>
  internal static bool OfferDialogKey(Control source, KeyEventArgs e)
    => source.FindForm() is { } form ? form.ProcessDialogKey(source, e) : Of(source) is { } surface && surface.ProcessDialogKey(source, e);

  /// <summary>The walk of <see cref="Control.SelectNextControl"/> inside <paramref name="container"/>, this surface or a control on it.</summary>
  internal bool SelectWithin(Control container, Control? from, bool forward, bool tabStopOnly, bool nested, bool wrap) {
    var start = from is not null && container.IsAncestorOf(from) ? from : null;
    var wrapped = false;
    for (var next = container.GetNextControl(start, forward); ; next = container.GetNextControl(next, forward)) {
      if (next is null) {
        if (!wrap || wrapped || start is null)
          return false;

        wrapped = true;
        if ((next = container.GetNextControl(null, forward)) is null)
          return false;
      }

      if (next.CanFocus && (!tabStopOnly || next.StopsTab) && (nested || ReferenceEquals(next.Parent, container))) {
        next.Focus();
        return true;
      }

      if (wrapped && ReferenceEquals(next, start))
        return false;
    }
  }

  /// <summary>
  /// The container the hosted controls' peers go into. It passes on what concerns the children only: the engine
  /// places, shows, paints and disposes the popup.
  /// </summary>
  private sealed partial class PopupContents(IPopupPeer popup) : IContainerPeer {
    public nint NativeHandle => popup.NativeHandle;
    public void AddChild(IControlPeer child) => popup.AddChild(child);
    public void RemoveChild(IControlPeer child) => popup.RemoveChild(child);
    public void BringChildToFront(IControlPeer child) => popup.BringChildToFront(child);
    public Point PointToScreen(Point clientPoint) => popup.PointToScreen(clientPoint);
    public void SetBounds(Rectangle bounds) { }
    public void SetText(string text) { }
    public void SetVisible(bool visible) { }
    public void SetEnabled(bool enabled) { }
    public void SetFont(Drawing.Font font) { }
    public void SetColors(Color foreColor, Color backColor) { }
    public void SetCursor(Cursor cursor) { }
    public void Focus() { }
    public void ShowToolTip(string? text) { }
    public void Dispose() { }

    public event EventHandler? GotFocus { add { } remove { } }
    public event EventHandler? LostFocus { add { } remove { } }
    public event EventHandler<MouseEventArgs>? PointerMove { add { } remove { } }
    public event EventHandler? PointerLeave { add { } remove { } }
    public event EventHandler<ContextMenuRequestedEventArgs>? ContextMenuRequested { add { } remove { } }
  }
}
