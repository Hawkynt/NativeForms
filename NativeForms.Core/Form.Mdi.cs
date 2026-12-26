using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

// The multiple-document interface: a container form hosts child forms inside its client area, the
// WinForms way. The container's side is an MdiClient docked into it; a child's side lives in a lazily
// created MdiChildFrame, so an ordinary form carries one null reference for all of this.
public partial class Form {
  /// <summary>The child-form state — frame, restore bounds, drag — or <see langword="null"/> for a form that is no MDI child.</summary>
  private MdiChildFrame? _mdiFrame;

  /// <summary>Whether minimized children line up along the top edge instead of the bottom one.</summary>
  private bool _mdiIconsOnTop;

  /// <summary>The key <see cref="MdiChildActivate"/>'s handlers are stored under in the sparse event list.</summary>
  private static readonly object _mdiChildActivateEvent = new();

  /// <summary>
  /// Whether this form is an MDI container: its client area becomes an <see cref="NativeForms.MdiClient"/>
  /// that hosts the forms whose <see cref="MdiParent"/> is this one. Turning it on docks the client area
  /// behind the other controls (a menu bar, a status bar keep their edges); turning it off closes no
  /// child but takes the client area, and with it every child, off the form.
  /// </summary>
  /// <exception cref="InvalidOperationException">The form is itself an MDI child.</exception>
  public bool IsMdiContainer {
    get => this.MdiClient is not null;
    set {
      if (value == this.IsMdiContainer)
        return;

      if (value && this.IsMdiChild)
        throw new InvalidOperationException("An MDI child form cannot be an MDI container.");

      if (value)
        this.Controls.Insert(0, new MdiClient());
      else if (this.MdiClient is { } client) {
        foreach (var child in client.MdiChildren)
          child.MdiParent = null;

        this.Controls.Remove(client);
      }
    }
  }

  /// <summary>
  /// The client area of an MDI container, or <see langword="null"/> for any other form — the control the
  /// child forms are hosted in.
  /// </summary>
  [DesignerBrowsable(false)]
  public MdiClient? MdiClient {
    get {
      if (this.ChildrenOrNull is not { } children)
        return null;

      for (var i = 0; i < children.Count; ++i)
        if (children[i] is MdiClient client)
          return client;

      return null;
    }
  }

  /// <summary>
  /// The MDI container this form is a child of, or <see langword="null"/>. Assigning hosts the form inside
  /// the container's client area: it keeps its <see cref="ClientSize"/> and gets a caption and frame of its
  /// own around it, and it stays hidden until <see cref="Show()"/> (or <see cref="Control.Visible"/>) shows it.
  /// </summary>
  /// <exception cref="ArgumentException">The value is not an MDI container, or is this form.</exception>
  [DesignerBrowsable(false)]
  public Form? MdiParent {
    get => _mdiFrame?.Parent;
    set {
      if (ReferenceEquals(value, this.MdiParent))
        return;

      if (ReferenceEquals(value, this))
        throw new ArgumentException("A form cannot be its own MDI parent.", nameof(value));

      if (value is not null && value.MdiClient is null)
        throw new ArgumentException("The form specified as the MDI parent is not an MDI container.", nameof(value));

      if (value is not null && this.IsMdiContainer)
        throw new ArgumentException("An MDI container cannot be the child of another one.", nameof(value));

      if (_mdiFrame is { } frame)
        frame.Detach(this);

      if (value?.MdiClient is not { } client) {
        _mdiFrame = null;
        return;
      }

      _mdiFrame = new(client);
      _mdiFrame.Join(this);
    }
  }

  /// <summary>Whether this form is hosted inside an MDI container (<see cref="MdiParent"/> is set).</summary>
  [DesignerBrowsable(false)]
  public bool IsMdiChild => _mdiFrame is not null;

  /// <summary>The child forms of this MDI container, in the order they joined it; empty for any other form.</summary>
  [DesignerBrowsable(false)]
  public Form[] MdiChildren => this.MdiClient?.MdiChildren ?? [];

  /// <summary>
  /// The active child of this MDI container — the one whose caption is highlighted and that holds the
  /// keyboard — or <see langword="null"/> when there is none or this is no MDI container.
  /// </summary>
  [DesignerBrowsable(false)]
  public Form? ActiveMdiChild => this.MdiClient?.ActiveChild;

  /// <summary>
  /// Whether minimized MDI children line up along the bottom edge of the client area (the default) or
  /// along its top edge.
  /// </summary>
  public bool MdiChildrenMinimizedAnchorBottom {
    get => !_mdiIconsOnTop;
    set {
      if (value != _mdiIconsOnTop)
        return;

      _mdiIconsOnTop = !value;
      this.MdiClient?.ArrangeIcons();
    }
  }

  /// <summary>Raised on an MDI container when its <see cref="ActiveMdiChild"/> changes, to a child or to none.</summary>
  public event EventHandler? MdiChildActivate {
    add => this.AddHandler(_mdiChildActivateEvent, value);
    remove => this.RemoveHandler(_mdiChildActivateEvent, value);
  }

  /// <summary>Raises <see cref="MdiChildActivate"/>.</summary>
  protected virtual void OnMdiChildActivate(EventArgs e) => this.RaiseEvent(_mdiChildActivateEvent, e);

  /// <summary>
  /// Arranges the child forms of this MDI container: cascades or tiles the restored ones, or lines up the
  /// minimized ones. A maximized child is restored first, as the platform's own MDI does. A no-op on a form
  /// that is no MDI container.
  /// </summary>
  public void LayoutMdi(MdiLayout value) => this.MdiClient?.LayoutMdi(value);

  /// <summary>
  /// Activates a child form of this MDI container: brings it to the front, highlights its caption, moves the
  /// keyboard into it and raises <see cref="MdiChildActivate"/>. Ignored for a form that is not a shown
  /// child of this container.
  /// </summary>
  public void ActivateMdiChild(Form? form) {
    if (form is not null && ReferenceEquals(form.MdiParent, this))
      this.MdiClient?.Activate(form, focus: true);
  }

  /// <summary>The container's side of an activation change: the menus follow the new child, then the event fires.</summary>
  internal void NotifyMdiChildActivated(Form? previous, Form? current) {
    this.MergeMdiMenus(previous, current);
    this.OnMdiChildActivate(EventArgs.Empty);
  }

  /// <summary>
  /// The menu bar of this form — its first <see cref="MenuStrip"/> among the controls directly on it, which is
  /// where a Windows Forms designer puts the main menu — or <see langword="null"/>.
  /// </summary>
  internal MenuStrip? MainMenu {
    get {
      if (this.ChildrenOrNull is not { } children)
        return null;

      for (var i = 0; i < children.Count; ++i)
        if (children[i] is MenuStrip strip)
          return strip;

      return null;
    }
  }

  /// <summary>
  /// Follows an activation with the menus: the previous child's menu items go back to it, the new child's
  /// join this container's menu bar (and its own bar steps aside while they are away), the window lists are
  /// rebuilt and the bar repaints for the maximized-child buttons.
  /// </summary>
  private void MergeMdiMenus(Form? previous, Form? current) {
    if (this.MainMenu is { } target) {
      if (previous?._mdiFrame is { MergedMenu: not null } previousFrame)
        RevertMdiMenu(target, previousFrame);

      if (current?._mdiFrame is { } frame && current.MainMenu is { Items.Count: > 0 } source)
        MergeMdiMenu(source, target, frame);
    }

    this.RefreshMdiWindowLists();
  }

  /// <summary>
  /// The one place a child's menu bar merges into the container's: its top-level items move to the end of the
  /// container's bar — the Windows Forms default (<c>MergeAction.Append</c>) — and the child's bar hides.
  /// </summary>
  private static void MergeMdiMenu(MenuStrip source, MenuStrip target, MdiChildFrame frame) {
    var items = new ToolStripItem[source.Items.Count];
    for (var i = 0; i < items.Length; ++i)
      items[i] = source.Items[i];

    source.Items.Clear();
    target.Items.AddRange(items);
    frame.MergedMenu = source;
    frame.MergedItems = items;
    frame.HideMenu(source);
  }

  /// <summary>Takes a child's merged items back out of the container's bar, in their order. The child's bar stays
  /// hidden while the child lives in the container, as its items only ever show up in the container's bar.</summary>
  private static void RevertMdiMenu(MenuStrip target, MdiChildFrame frame) {
    var source = frame.MergedMenu!;
    foreach (var item in frame.MergedItems ?? []) {
      target.Items.Remove(item);
      source.Items.Add(item);
    }

    frame.MergedMenu = null;
    frame.MergedItems = null;
  }

  /// <summary>Rebuilds the window list of every menu bar on this container and repaints them.</summary>
  internal void RefreshMdiWindowLists() {
    if (this.MainMenu is { } menu)
      menu.RefreshMdiState(this);
  }

  /// <summary>The frame part of this MDI child, or <see langword="null"/>.</summary>
  internal MdiChildFrame? MdiFrame => _mdiFrame;

  /// <summary>The window state as the MDI client sets it, without routing it back through <see cref="WindowState"/>'s setter.</summary>
  internal void SetMdiWindowState(FormWindowState state) {
    if (_windowState == state)
      return;

    _windowState = state;
    this.RaiseSizeEvents();
  }

  /// <summary>Shows an MDI child inside its container — or, when it is shown already, activates it.</summary>
  private void ShowMdiChild() {
    if (!this.IsVisibleLocal) {
      this.Visible = true;
      return;
    }

    if (this.Parent is MdiClient client)
      client.Activate(this, focus: true);
  }

  /// <summary>
  /// Closes an MDI child: <see cref="FormClosing"/> may veto; otherwise it leaves its container, the child
  /// behind it becomes active, and <see cref="FormClosed"/> follows. Returns whether it closed.
  /// </summary>
  internal bool CloseMdiChild(CloseReason reason) {
    var args = new FormClosingEventArgs(reason);
    this.OnFormClosing(args);
    if (args.Cancel)
      return false;

    var container = this.MdiParent;
    this.Parent?.Controls.Remove(this);

    _mdiFrame = null;
    this.OnFormClosed(new FormClosedEventArgs(reason));
    container?.RefreshMdiWindowLists();
    return true;
  }

  /// <summary>An MDI container about to close asks every child first; returns whether any of them vetoed.</summary>
  private bool MdiChildrenVetoClose() {
    if (this.MdiClient is not { } client)
      return false;

    var veto = false;
    foreach (var child in client.MdiChildren) {
      var args = new FormClosingEventArgs(CloseReason.MdiFormClosing);
      child.OnFormClosing(args);
      veto |= args.Cancel;
    }

    return veto;
  }

  /// <summary>An MDI container that closed tells its children they closed with it.</summary>
  private void NotifyMdiChildrenClosed() {
    if (this.MdiClient is not { } client)
      return;

    foreach (var child in client.MdiChildren)
      child.OnFormClosed(new FormClosedEventArgs(CloseReason.MdiFormClosing));
  }

  /// <summary>The MDI keys of a child form (and of its container, for the active child): Ctrl+F4 closes it, Ctrl+F6 and Ctrl+Shift+F6 walk to the next and previous child.</summary>
  private bool ProcessMdiKey(Keys keyData) {
    if ((this.Parent as MdiClient ?? this.MdiClient) is not { } client)
      return false;

    switch (keyData) {
      case Keys.F4 | Keys.Control:
        return (_mdiFrame is not null ? this : client.ActiveChild)?.CloseMdiChild(CloseReason.UserClosing) is not null;
      case Keys.F6 | Keys.Control:
        return client.ActivateNextChild(forward: true);
      case Keys.F6 | Keys.Control | Keys.Shift:
        return client.ActivateNextChild(forward: false);
      default:
        return false;
    }
  }

  /// <summary>Raises <see cref="Load"/> for an MDI child that opened inside its container.</summary>
  internal void RaiseMdiLoad() => this.OnLoad(EventArgs.Empty);

  /// <summary>Moves the keyboard into an MDI child that was activated: its last focused control, else its first tab stop.</summary>
  internal void FocusMdiContent() {
    if (_activeControl is { CanFocus: true } wish)
      wish.Focus();
    else if (!this.MoveFocus(null, forward: true))
      (this.Parent as MdiClient)?.Focus();
  }

  /// <summary>Whether one of this form's controls holds the keyboard.</summary>
  internal bool HasMdiFocus => _activeControl is { Focused: true };

  /// <summary>Moves every child peer to where <see cref="GetChildPeerBounds"/> now puts it — after an MDI child's frame changed shape.</summary>
  internal void PushChildPeerBounds() {
    if (this.ChildrenOrNull is not { } children)
      return;

    for (var i = 0; i < children.Count; ++i)
      children[i].PushPeerBounds();
  }

  /// <summary>Frees this form from its MDI container after it left there, without the size conversion a reassignment does.</summary>
  internal void ForgetMdiParent() {
    _mdiFrame?.ShowMenu();
    _mdiFrame = null;
  }

  /// <summary>Makes this form a child of <paramref name="client"/>, which it was added to directly.</summary>
  internal void AdoptMdiClient(MdiClient client) {
    _mdiFrame = new(client);
    _mdiFrame.Adopt(this);
  }

  /// <summary>
  /// The area an MDI child reports as its <see cref="DisplayRectangle"/>: the area inside its caption and frame,
  /// measured from that area's corner; <see langword="null"/> for a form outside a container.
  /// </summary>
  private Rectangle? MdiDisplayRectangle {
    get {
      if (_mdiFrame is null)
        return null;

      var client = this.ClientSize;
      var padding = this.Padding;
      return new Rectangle(padding.Left, padding.Top, Math.Max(0, client.Width - padding.Horizontal), Math.Max(0, client.Height - padding.Vertical));
    }
  }

  /// <summary>Moves a child's peer bounds past an MDI child's caption and frame; unchanged outside a container.</summary>
  private Rectangle OffsetIntoMdiFrame(Rectangle bounds) {
    if (_mdiFrame is null)
      return bounds;

    var insets = _mdiFrame.Insets(this);
    bounds.Offset(insets.Left, insets.Top);
    return bounds;
  }

  /// <inheritdoc/>
  /// <remarks>A minimized MDI child is its caption alone: its controls are hidden.</remarks>
  private protected override bool GetChildPeerVisible(Control child)
      => (_mdiFrame is null || _windowState != FormWindowState.Minimized) && base.GetChildPeerVisible(child);

  /// <inheritdoc/>
  public override void Invalidate() {
    _mdiFrame?.Invalidate();
    this.NotifyInvalidated(this.ClientRectangle);
  }

  /// <inheritdoc/>
  public override void Invalidate(Rectangle region) {
    _mdiFrame?.Invalidate();
    this.NotifyInvalidated(region);
  }

  /// <inheritdoc/>
  protected override void OnTextChanged(EventArgs e) {
    base.OnTextChanged(e);
    if (_mdiFrame is not { } frame)
      return;

    frame.Invalidate();
    frame.Parent?.RefreshMdiWindowLists();
  }
}
