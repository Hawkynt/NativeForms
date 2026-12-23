using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// The client area of an MDI container: the workspace the child forms live in, each with a caption and frame
/// of its own that moves, resizes, minimizes, maximizes and closes it. Created by
/// <see cref="Form.IsMdiContainer"/>, docked to fill the container behind its other controls; the child forms
/// are its <see cref="Control.Controls"/>.
/// </summary>
/// <remarks>
/// The workspace is owner-drawn on every backend, through <see cref="Drawing.IGraphics"/> in the platform
/// theme, so the same MDI application runs on Win32, GTK and Cocoa — GTK and Cocoa have no MDI of their own.
/// The rules are the platform MDI's: activating a child brings it to the front; while the active child is
/// maximized, the child activated next takes the maximized state over; closing the active child activates the
/// one behind it; a maximized child hands its caption buttons to the container's menu bar.
/// </remarks>
[DesignerBrowsable(false)]
public sealed class MdiClient : OwnerDrawnControl {
  /// <summary>The shown children, front to back.</summary>
  private readonly List<Form> _zOrder = [];

  /// <summary>Creates an empty workspace, docked to fill its form.</summary>
  public MdiClient() => this.Dock = DockStyle.Fill;

  /// <summary>The workspace holds the keyboard when the active child has nothing to focus, so no inactive
  /// child keeps typing; Tab never stops on it.</summary>
  protected override bool Focusable => true;

  /// <inheritdoc/>
  private protected override bool DefaultTabStop => false;

  /// <summary>The active child, or <see langword="null"/>.</summary>
  internal Form? ActiveChild { get; private set; }

  /// <summary>The child forms, in the order they joined.</summary>
  public Form[] MdiChildren {
    get {
      if (this.ChildrenOrNull is not { Count: > 0 } children)
        return [];

      var count = 0;
      for (var i = 0; i < children.Count; ++i)
        if (children[i] is Form)
          ++count;

      var result = new Form[count];
      count = 0;
      for (var i = 0; i < children.Count; ++i)
        if (children[i] is Form form)
          result[count++] = form;

      return result;
    }
  }

  /// <summary>The shown children, front to back — the activation order Ctrl+F6 walks.</summary>
  internal IReadOnlyList<Form> ZOrder => _zOrder;

  /// <summary>The form this workspace fills.</summary>
  private Form? Container => this.Parent as Form;

  /// <summary>The workspace background: the classic application-workspace grey, from the theme's own colours.</summary>
  private static Color WorkspaceColor(Drawing.ITheme theme) {
    var back = theme.ControlBackground;
    var dark = theme.ControlText;
    return Color.FromArgb(
        (back.R * 3 + dark.R) / 4,
        (back.G * 3 + dark.G) / 4,
        (back.B * 3 + dark.B) / 4);
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var back = this.ExplicitBackColor;
    e.Graphics.FillRectangle(back.IsEmpty ? WorkspaceColor(this.Theme) : back, new(0, 0, this.Width, this.Height));
  }

  /// <inheritdoc/>
  /// <remarks>A form added straight to the workspace becomes a child there, shown when it is visible.</remarks>
  private protected override void OnChildAdded(Control child) {
    base.OnChildAdded(child);
    if (child is not Form form)
      return;

    if (form.MdiFrame is null)
      form.AdoptMdiClient(this);

    if (form.IsVisibleLocal)
      this.ShowChild(form);
  }

  /// <inheritdoc/>
  /// <remarks>A child that leaves the workspace hands the activation to the one behind it.</remarks>
  private protected override void OnChildRemoved(Control child) {
    base.OnChildRemoved(child);
    if (child is not Form form)
      return;

    if (_zOrder.Remove(form))
      this.ActivateNext(form, form.WindowState == FormWindowState.Maximized);

    form.ForgetMdiParent();
  }

  /// <summary>After <paramref name="leaving"/> stopped being shown: the child behind it becomes active, inheriting a maximized state.</summary>
  private void ActivateNext(Form leaving, bool inheritMaximized) {
    if (!ReferenceEquals(this.ActiveChild, leaving))
      return;

    var next = _zOrder.Count > 0 ? _zOrder[0] : null;
    if (next is null) {
      this.SetActive(null);
      return;
    }

    if (inheritMaximized && next.WindowState != FormWindowState.Maximized && next.MaximizeBox)
      this.ApplyState(next, FormWindowState.Maximized);

    this.Activate(next, focus: true);
  }

  /// <inheritdoc/>
  private protected override void OnChildVisibilityChanged(Control child) {
    base.OnChildVisibilityChanged(child);
    if (child is not Form form || form.MdiFrame is null)
      return;

    if (form.IsVisibleLocal) {
      this.ShowChild(form);
      return;
    }

    if (!_zOrder.Remove(form))
      return;

    this.ActivateNext(form, form.WindowState == FormWindowState.Maximized);
  }

  /// <summary>Opens a child that became visible: placed on its first show, stacked on top, loaded and activated.</summary>
  private void ShowChild(Form form) {
    var frame = form.MdiFrame!;
    if (_zOrder.Contains(form))
      return;

    if (!frame.Placed) {
      frame.Placed = true;
      this.Place(form);
    }

    _zOrder.Add(form);

    // A maximized active child hands its state to the child that opens on top of it.
    if (this.ActiveChild is { WindowState: FormWindowState.Maximized } && form.MaximizeBox && form.WindowState == FormWindowState.Normal)
      this.ApplyState(form, FormWindowState.Maximized);
    else if (form.WindowState != FormWindowState.Normal)
      this.ApplyState(form, form.WindowState, force: true);

    this.RaiseLoad(form);
    this.Activate(form, focus: true);
  }

  /// <summary>Puts a child where it first opens: centred when it asks for that, cascaded below the others when it sits at the origin.</summary>
  private void Place(Form form) {
    var area = this.ClientRectangle;
    if (form.StartPosition is FormStartPosition.CenterParent or FormStartPosition.CenterScreen) {
      form.Location = new((area.Width - form.Width) / 2, (area.Height - form.Height) / 2);
      return;
    }

    if (form.Location != Point.Empty)
      return;

    const int Step = MdiChildFrame.CaptionHeight + MdiChildFrame.BorderWidth;
    var slot = _zOrder.Count;
    var rows = Math.Max(1, (area.Height - form.Height) / Step + 1);
    var offset = slot % rows * Step;
    form.Location = new(offset, offset);
  }

  /// <summary>The workspace rectangle, in the workspace's coordinates.</summary>
  private Rectangle ClientRectangle => new(0, 0, this.Width, this.Height);

  /// <summary>Raises a child's <see cref="Form.Load"/> once it is realized and shown, once per realization.</summary>
  internal void RaiseLoad(Form form) {
    if (form.MdiFrame is not { Loaded: false } frame || !form.IsHandleCreated || !form.IsVisibleLocal)
      return;

    frame.Loaded = true;
    form.RaiseMdiLoad();
  }

  /// <summary>Activates <paramref name="child"/>: to the front, caption highlighted, keyboard inside (when <paramref name="focus"/>), event raised.</summary>
  internal void Activate(Form child, bool focus) {
    if (!_zOrder.Contains(child))
      return;

    var previous = this.ActiveChild;

    // Only one child is maximized at a time: the state moves with the activation.
    if (previous is { WindowState: FormWindowState.Maximized } && !ReferenceEquals(previous, child)
        && (child.WindowState == FormWindowState.Maximized || child.MaximizeBox)) {
      this.ApplyState(previous, FormWindowState.Normal);
      this.ApplyState(child, FormWindowState.Maximized);
    }

    this.BringToFront(child);
    if (!ReferenceEquals(previous, child))
      this.SetActive(child);

    if (focus && !child.HasMdiFocus)
      child.FocusMdiContent();
  }

  /// <summary>Records the new active child, repaints both captions and tells the container.</summary>
  private void SetActive(Form? child) {
    var previous = this.ActiveChild;
    if (ReferenceEquals(previous, child))
      return;

    this.ActiveChild = child;
    previous?.Invalidate();
    child?.Invalidate();
    this.Container?.NotifyMdiChildActivated(previous, child);
  }

  /// <summary>Moves <paramref name="child"/> to the front of the stacking order, natively too.</summary>
  private void BringToFront(Form child) {
    var index = _zOrder.IndexOf(child);
    if (index > 0) {
      _zOrder.RemoveAt(index);
      _zOrder.Insert(0, child);
    }

    if (this.Peer is IContainerPeer container && child.Peer is { } peer)
      container.BringChildToFront(peer);
  }

  /// <summary>Re-applies the stacking order after the workspace (re)realized its children in collection order.</summary>
  protected override void OnHandleCreated(EventArgs e) {
    base.OnHandleCreated(e);
    if (this.Peer is not IContainerPeer container)
      return;

    for (var i = _zOrder.Count - 1; i >= 0; --i)
      if (_zOrder[i].Peer is { } peer)
        container.BringChildToFront(peer);

    for (var i = 0; i < _zOrder.Count; ++i)
      this.RaiseLoad(_zOrder[i]);
  }

  /// <summary>Activates the next (or previous) shown child in the stacking order — Ctrl+F6 and Ctrl+Shift+F6.</summary>
  internal bool ActivateNextChild(bool forward) {
    if (_zOrder.Count < 2)
      return false;

    if (forward) {
      // The front child goes to the back, and the one behind it comes forward.
      var front = _zOrder[0];
      _zOrder.RemoveAt(0);
      _zOrder.Add(front);
      this.Activate(_zOrder[0], focus: true);
    } else
      this.Activate(_zOrder[^1], focus: true);

    return true;
  }

  /// <summary>Applies a window state a child's <see cref="Form.WindowState"/> was assigned.</summary>
  internal void SetChildState(Form child, FormWindowState state) {
    if (!_zOrder.Contains(child)) {
      // Not shown yet: the state applies when it opens.
      child.SetMdiWindowState(state);
      return;
    }

    if (child.WindowState == state)
      return;

    if (state == FormWindowState.Maximized && this.ActiveChild is { WindowState: FormWindowState.Maximized } other && !ReferenceEquals(other, child))
      this.ApplyState(other, FormWindowState.Normal);

    this.ApplyState(child, state);
    if (state != FormWindowState.Minimized)
      this.Activate(child, focus: true);
    else
      this.Container?.RefreshMdiWindowLists();
  }

  /// <summary>Moves a child into <paramref name="state"/>: saves or restores its bounds and lays it out.</summary>
  private void ApplyState(Form child, FormWindowState state, bool force = false) {
    var frame = child.MdiFrame!;
    var old = child.WindowState;
    if (old == state && !force)
      return;

    if ((old == FormWindowState.Normal || force) && frame.RestoreBounds.IsEmpty)
      frame.RestoreBounds = child.Bounds;

    child.SetMdiWindowState(state);
    switch (state) {
      case FormWindowState.Maximized:
        child.Bounds = this.ClientRectangle;
        break;
      case FormWindowState.Minimized:
        this.ArrangeIcons();
        break;
      default:
        if (!frame.RestoreBounds.IsEmpty)
          child.Bounds = frame.RestoreBounds;

        frame.RestoreBounds = Rectangle.Empty;
        break;
    }

    // The frame changed shape: the content moves inside it, and the visibility veto of a minimized child flips.
    child.PushChildPeerBounds();
    child.PushPeerVisibleTree();
    child.PerformLayout(child, nameof(Form.WindowState));
    child.Invalidate();
    if (old == FormWindowState.Minimized)
      this.ArrangeIcons();

    if (ReferenceEquals(child, this.ActiveChild))
      this.Container?.RefreshMdiWindowLists();
  }

  /// <summary>Arranges the child forms as <paramref name="layout"/> says.</summary>
  public void LayoutMdi(MdiLayout layout) {
    if (layout == MdiLayout.ArrangeIcons) {
      this.ArrangeIcons();
      return;
    }

    // The platform restores a maximized child before it cascades or tiles.
    for (var i = 0; i < _zOrder.Count; ++i)
      if (_zOrder[i].WindowState == FormWindowState.Maximized)
        this.ApplyState(_zOrder[i], FormWindowState.Normal);

    var windows = new List<Form>(_zOrder.Count);
    foreach (var child in _zOrder)
      if (child.WindowState == FormWindowState.Normal)
        windows.Add(child);

    if (windows.Count == 0)
      return;

    var area = this.ClientRectangle;
    if (this.HasIcons()) {
      var iconRows = this.IconRows();
      var reserved = iconRows * MdiChildFrame.MinimizedHeight;
      area = this.IconsOnTop ? new(0, reserved, area.Width, Math.Max(0, area.Height - reserved)) : new(0, 0, area.Width, Math.Max(0, area.Height - reserved));
    }

    switch (layout) {
      case MdiLayout.Cascade:
        Cascade(windows, area);
        break;
      case MdiLayout.TileHorizontal:
        Tile(windows, area, sideBySide: false);
        break;
      case MdiLayout.TileVertical:
        Tile(windows, area, sideBySide: true);
        break;
    }

    if (this.ActiveChild is { } active)
      this.BringToFront(active);
  }

  /// <summary>
  /// Overlaps the children back to front, each a caption lower and to the right of the one before, sized so
  /// the last one still fits — the active child ends on top.
  /// </summary>
  private static void Cascade(List<Form> windows, Rectangle area) {
    const int Step = MdiChildFrame.CaptionHeight + MdiChildFrame.BorderWidth;
    var count = windows.Count;
    var width = Math.Max(area.Width - (Step * (count - 1)), area.Width * 2 / 3);
    var height = Math.Max(area.Height - (Step * (count - 1)), area.Height * 2 / 3);
    var fit = Math.Max(1, Math.Min((area.Width - width) / Step, (area.Height - height) / Step) + 1);
    for (var i = 0; i < count; ++i) {
      var child = windows[count - 1 - i];
      var offset = i % fit * Step;
      child.Bounds = new(area.X + offset, area.Y + offset, width, height);
    }
  }

  /// <summary>
  /// Tiles the children in a grid over <paramref name="area"/>, front child first: side by side in columns
  /// (<paramref name="sideBySide"/>) or stacked in rows. Up to three share one row or column; more form a
  /// near-square grid whose last lines take the extra windows.
  /// </summary>
  private static void Tile(List<Form> windows, Rectangle area, bool sideBySide) {
    var count = windows.Count;
    var lines = count <= 3 ? count : (int)Math.Ceiling(Math.Sqrt(count));
    var index = 0;
    for (var line = 0; line < lines; ++line) {
      // The remainder goes to the last lines, as the platform tiles.
      var perLine = (count / lines) + (line >= lines - (count % lines) ? 1 : 0);
      var lineStart = sideBySide ? area.X + (area.Width * line / lines) : area.Y + (area.Height * line / lines);
      var lineEnd = sideBySide ? area.X + (area.Width * (line + 1) / lines) : area.Y + (area.Height * (line + 1) / lines);
      for (var cell = 0; cell < perLine; ++cell, ++index) {
        var cellStart = sideBySide ? area.Y + (area.Height * cell / perLine) : area.X + (area.Width * cell / perLine);
        var cellEnd = sideBySide ? area.Y + (area.Height * (cell + 1) / perLine) : area.X + (area.Width * (cell + 1) / perLine);
        windows[index].Bounds = sideBySide
            ? new(lineStart, cellStart, lineEnd - lineStart, cellEnd - cellStart)
            : new(cellStart, lineStart, cellEnd - cellStart, lineEnd - lineStart);
      }
    }
  }

  /// <summary>Whether minimized children line up along the top edge.</summary>
  private bool IconsOnTop => this.Container is { MdiChildrenMinimizedAnchorBottom: false };

  /// <summary>Whether any shown child is minimized.</summary>
  private bool HasIcons() {
    foreach (var child in _zOrder)
      if (child.WindowState == FormWindowState.Minimized)
        return true;

    return false;
  }

  /// <summary>How many rows the minimized children take.</summary>
  private int IconRows() {
    var icons = 0;
    foreach (var child in _zOrder)
      if (child.WindowState == FormWindowState.Minimized)
        ++icons;

    var perRow = Math.Max(1, this.Width / MdiChildFrame.MinimizedWidth);
    return (icons + perRow - 1) / perRow;
  }

  /// <summary>Lines the minimized children up along the bottom (or top) edge, left to right in the order they joined, wrapping inwards.</summary>
  internal void ArrangeIcons() {
    var perRow = Math.Max(1, this.Width / MdiChildFrame.MinimizedWidth);
    var slot = 0;
    var children = this.ChildrenOrNull;
    if (children is null)
      return;

    for (var i = 0; i < children.Count; ++i) {
      if (children[i] is not Form { WindowState: FormWindowState.Minimized } child || !_zOrder.Contains(child))
        continue;

      var row = slot / perRow;
      var column = slot % perRow;
      var y = this.IconsOnTop ? row * MdiChildFrame.MinimizedHeight : this.Height - ((row + 1) * MdiChildFrame.MinimizedHeight);
      child.Bounds = new(column * MdiChildFrame.MinimizedWidth, y, MdiChildFrame.MinimizedWidth, MdiChildFrame.MinimizedHeight);
      ++slot;
    }
  }

  /// <inheritdoc/>
  /// <remarks>A maximized child follows the workspace's size, and the minimized ones keep to its edge.</remarks>
  private protected override void OnBoundsChanged() {
    base.OnBoundsChanged();
    foreach (var child in _zOrder)
      if (child.WindowState == FormWindowState.Maximized)
        child.Bounds = this.ClientRectangle;

    this.ArrangeIcons();
  }
}
