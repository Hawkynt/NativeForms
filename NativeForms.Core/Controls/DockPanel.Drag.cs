using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

[DesignerCategory("Containers and layout")]
public partial class DockPanel {
  private const int _DragThreshold = 4;
  private const int _GuideSize = 30;
  private const int _GuideGap = 5;
  private const int _PanelEdgeBand = 18;

  /// <summary>How far in from the panel's edge its outer guides begin — for tests.</summary>
  internal const int PanelGuideInset = _PanelEdgeBand;

  /// <summary>Where the pointer sits inside a torn-off pane's window, from its outer top-left: on its
  /// caption, so the window opens under the pointer the way it was carried out of the panel.</summary>
  internal static readonly Size TearOffGrab = new(40, 12);

  private enum Mode {
    None,
    Splitter,
    MaybeDrag,
    Dragging,
  }

  private Mode _mode;
  private DockSplitNode? _dragSplit;
  private int _splitGrab;

  private DockContent? _dragContent;
  private Point _dragStart;
  private DockDragOverlay? _overlay;
  private DockTabGroupNode? _dragGroup;
  private DockGuide _dropGuide;
  private DockTabGroupNode? _dropTarget;
  private Rectangle _previewRect;
  private Point _dragPoint;

  // The window of the pane the drag in flight tore off: it follows the pointer until the release, which
  // docks it back where the drag ends over the panel or leaves it floating (#58, #162).
  private DockFloatWindow? _carried;

  // Where the carried pane was before it was torn off, for Escape to put it back.
  private DockState _carriedFrom;
  private DockEdge _carriedEdge;

  // The floating window being dragged over the panel by its own caption, while its guides show (#59).
  private DockFloatWindow? _floatDrag;

  // Hover state (all value/ref, mutated only on real transitions so the pointer path stays quiet).
  private bool _sizingCursor;
  private DockTabGroupNode? _hotButtonGroup;
  private CaptionButton _hotButtonKind;
  private DockTabGroupNode? _hotTabGroup;
  private int _hotTabIndex = -1;
  private bool _hotTabClose;
  private DockContent? _hotAutoHide;

  // Hover predicates the painter reads.
  private bool HotButton(DockTabGroupNode g, CaptionButton k)
      => k != CaptionButton.None && ReferenceEquals(_hotButtonGroup, g) && _hotButtonKind == k;

  private bool HotTab(DockTabGroupNode g, int i) => ReferenceEquals(_hotTabGroup, g) && _hotTabIndex == i;

  private bool HotTabClose(DockTabGroupNode g, int i) => _hotTabClose && this.HotTab(g, i);

  /// <summary>Whether <paramref name="pt"/> is on the close button of tab <paramref name="index"/>.</summary>
  private bool IsOnTabClose(DockTabGroupNode group, int index, Point pt)
      => group.Contents[index].AllowClose && TabCloseRect(this.TabCell(group, index)).Contains(pt);

  private bool HotAutoHide(DockContent p) => ReferenceEquals(_hotAutoHide, p);

  // --- Mouse ------------------------------------------------------------------------------------

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    this.Focus();
    var pt = e.Location;
    if (e.Button == MouseButtons.Middle) {
      // A middle click anywhere on a tab closes it, as in browsers and Visual Studio.
      if (_mode == Mode.None && this.TabAt(pt) is { AllowClose: true } middle)
        this.Close(middle);
      return;
    }

    if (e.Button != MouseButtons.Left)
      return;

    // A click on the chrome outside the open fly-out dismisses it (its own tab toggles instead).
    if (_flyout is { } && !ReferenceEquals(this.AutoHideTabAt(pt), _flyout))
      this.HideFlyout();

    if (this.AutoHideTabAt(pt) is { } strip) {
      // Clicking (or hovering) an auto-hide tab flies its pane out and keeps it out; the pane
      // collapses again on a click outside it or on Escape — the Visual-Studio behaviour.
      this.ShowFlyout(strip);
      return;
    }

    if (this.SplitterAt(pt) is { } split) {
      _mode = Mode.Splitter;
      _dragSplit = split;
      _splitGrab = split.Orientation == Orientation.Vertical ? pt.X - split.Splitter.X : pt.Y - split.Splitter.Y;
      return;
    }

    if (this.GroupAt(pt) is { Active: { } active } group) {
      var button = this.CaptionButtonAt(group, active, pt);
      if (button != CaptionButton.None) {
        this.PerformCaptionButton(active, button);
        return;
      }

      if (group.CaptionBounds.Contains(pt)) {
        this.ActivateContent(active);
        this.BeginMaybeDrag(active, pt);
        return;
      }

      var tab = this.TabIndexAt(group, pt);
      if (tab >= 0) {
        var pane = group.Contents[tab];
        if (this.IsOnTabClose(group, tab, pt)) {
          this.Close(pane);
          return;
        }

        this.ActivateContent(pane);
        this.BeginMaybeDrag(pane, pt);
      }
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    var pt = e.Location;
    switch (_mode) {
      case Mode.Splitter:
        this.DragSplitter(pt);
        return;
      case Mode.MaybeDrag:
        if (Math.Abs(pt.X - _dragStart.X) > _DragThreshold || Math.Abs(pt.Y - _dragStart.Y) > _DragThreshold)
          this.BeginPaneDrag();
        else
          return;
        this.UpdatePaneDrag(pt);
        return;
      case Mode.Dragging:
        this.UpdatePaneDrag(pt);
        return;
      default:
        this.UpdateHover(pt);
        return;
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    switch (_mode) {
      case Mode.Splitter:
        _mode = Mode.None;
        _dragSplit = null;
        break;
      case Mode.Dragging when _floatDrag is null:
        this.UpdatePaneDrag(e.Location);
        this.CompletePaneDrag();
        break;
    }

    if (_floatDrag is null)
      _mode = Mode.None;
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    if (_mode != Mode.None)
      return;

    this.ClearSplitterCursor();
    if (_hotButtonGroup is null && _hotTabGroup is null && _hotAutoHide is null)
      return;

    _hotButtonGroup = null;
    _hotButtonKind = CaptionButton.None;
    _hotTabGroup = null;
    _hotTabIndex = -1;
    _hotTabClose = false;
    _hotAutoHide = null;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override bool IsInputKey(Keys keyData)
      => keyData is Keys.Escape || (keyData & Keys.KeyCode) is Keys.Tab or Keys.F4 && (keyData & Keys.Control) != 0;

  /// <inheritdoc/>
  protected override void OnKeyDown(KeyEventArgs e) {
    switch (e.KeyCode) {
      case Keys.Escape when _mode == Mode.Dragging && _carried is not null:
        this.CancelCarry();
        e.Handled = true;
        break;
      case Keys.Escape when _mode == Mode.Dragging:
        _dropGuide = DockGuide.None;
        this.CompletePaneDrag();
        e.Handled = true;
        break;
      case Keys.Escape when _flyout is not null:
        this.HideFlyout();
        e.Handled = true;
        break;
      case Keys.Tab when e.Control:
        this.CycleDocuments(!e.Shift);
        e.Handled = true;
        break;
      case Keys.F4 when e.Control && _active is { DockState: DockState.Document } document:
        this.Close(document);
        e.Handled = true;
        break;
    }
  }

  // --- Caption buttons --------------------------------------------------------------------------

  private void PerformCaptionButton(DockContent active, CaptionButton button) {
    switch (button) {
      case CaptionButton.Close:
        active.Close();
        break;
      case CaptionButton.Float:
        active.Float();
        break;
      case CaptionButton.Pin:
        active.ToggleAutoHide();
        break;
    }
  }

  // --- Hover ------------------------------------------------------------------------------------

  private void UpdateHover(Point pt) {
    this.UpdateSplitterCursor(pt);

    DockTabGroupNode? buttonGroup = null;
    var buttonKind = CaptionButton.None;
    DockTabGroupNode? tabGroup = null;
    var tabIndex = -1;
    var tabClose = false;

    if (this.GroupAt(pt) is { Active: { } active } group) {
      buttonKind = this.CaptionButtonAt(group, active, pt);
      if (buttonKind != CaptionButton.None)
        buttonGroup = group;
      else {
        tabIndex = this.TabIndexAt(group, pt);
        if (tabIndex >= 0) {
          tabGroup = group;
          tabClose = this.IsOnTabClose(group, tabIndex, pt);
        }
      }
    }

    var autoHide = this.AutoHideTabAt(pt);

    if (!ReferenceEquals(buttonGroup, _hotButtonGroup) || buttonKind != _hotButtonKind
        || !ReferenceEquals(tabGroup, _hotTabGroup) || tabIndex != _hotTabIndex || tabClose != _hotTabClose
        || !ReferenceEquals(autoHide, _hotAutoHide)) {
      _hotButtonGroup = buttonGroup;
      _hotButtonKind = buttonKind;
      _hotTabGroup = tabGroup;
      _hotTabIndex = tabIndex;
      _hotTabClose = tabClose;
      _hotAutoHide = autoHide;
      this.Invalidate();
    }

    // Hovering an auto-hide tab flies its pane out.
    if (autoHide is { } pane && !ReferenceEquals(_flyout, pane))
      this.ShowFlyout(pane);
  }

  private void UpdateSplitterCursor(Point pt) {
    var split = this.SplitterAt(pt);
    var over = split is not null;
    if (_sizingCursor == over)
      return;

    _sizingCursor = over;
    this.SetRegionCursor(over
        ? split!.Orientation == Orientation.Horizontal ? Cursors.SizeNS : Cursors.SizeWE
        : null);
  }

  private void ClearSplitterCursor() {
    if (!_sizingCursor)
      return;

    _sizingCursor = false;
    this.SetRegionCursor(null);
  }

  // --- Splitter drag ----------------------------------------------------------------------------

  private void DragSplitter(Point pt) {
    if (_dragSplit is not { } split)
      return;

    var bounds = split.Bounds;
    if (split.Orientation == Orientation.Vertical) {
      var avail = Math.Max(1, bounds.Width - SplitterThickness);
      var first = pt.X - _splitGrab - bounds.X;
      split.Ratio = ClampRatio((double)first / avail, avail);
    } else {
      var avail = Math.Max(1, bounds.Height - SplitterThickness);
      var first = pt.Y - _splitGrab - bounds.Y;
      split.Ratio = ClampRatio((double)first / avail, avail);
    }

    this.PerformLayout();
    this.PushPeerVisibleTree();
    this.Invalidate();
  }

  private static double ClampRatio(double ratio, int avail) {
    var min = avail > 0 ? (double)_MinRegion / avail : 0.1;
    min = Math.Min(min, 0.45);
    return Math.Clamp(ratio, min, 1 - min);
  }

  // --- Pane drag + overlay ----------------------------------------------------------------------

  private void BeginMaybeDrag(DockContent content, Point start) {
    _mode = Mode.MaybeDrag;
    _dragContent = content;
    _dragStart = start;
  }

  private void BeginPaneDrag() {
    _mode = Mode.Dragging;
    _dropGuide = DockGuide.None;
    _dropTarget = null;
    _previewRect = Rectangle.Empty;

    // The overlay surface is created only for the duration of the drag, so nothing is allocated at
    // rest; it is the last child, so it composites on top of every pane.
    _overlay = new DockDragOverlay(this) { Bounds = new Rectangle(0, 0, this.Width, this.Height) };
    this.Controls.Add(_overlay);
  }

  private void UpdatePaneDrag(Point pt) {
    _dragPoint = pt;
    if (_carried is { } carried)
      this.Carry(carried, pt);

    if (this.IsOutside(pt)) {
      // Off the panel there is nothing to dock to: the pane tears off into a window that follows the
      // pointer for the rest of the drag.
      if (_carried is null && _dragContent is { AllowFloat: true } content)
        this.BeginCarry(content, pt);

      _dragGroup = null;
      this.SetDrop(DockGuide.None, null, Rectangle.Empty);
    } else
      this.ComputeDropTarget(pt);

    _overlay?.Invalidate();
  }

  /// <summary>Tears <paramref name="content"/> off at <paramref name="pt"/> mid-drag; its window is carried from here on.</summary>
  private void BeginCarry(DockContent content, Point pt) {
    _carriedFrom = content.DockState;
    _carriedEdge = content.DockEdge;
    this.TearOff(content, pt);
    _carried = this.FloatWindowOf(content);
  }

  /// <summary>Keeps the carried window's caption under <paramref name="pt"/> (panel-client coordinates).</summary>
  private void Carry(DockFloatWindow window, Point pt) {
    var location = this.FloatLocationFor(pt);
    if (window.Location != location)
      window.Location = location;
  }

  /// <summary>Where a float window goes so its caption sits under <paramref name="pt"/> (panel-client coordinates).</summary>
  private Point FloatLocationFor(Point pt) {
    Point screen;
    try {
      screen = this.PointToScreen(pt);
    } catch (InvalidOperationException) {
      screen = pt;
    }

    return new(screen.X - TearOffGrab.Width, screen.Y - TearOffGrab.Height);
  }

  /// <summary>Escape during a drag that tore its pane off: the pane goes back to its edge or the document well.</summary>
  private void CancelCarry() {
    var content = _dragContent;
    var from = _carriedFrom;
    var edge = _carriedEdge;
    this.EndPaneDrag();
    if (content is null || content.DockState != DockState.Floating || !ReferenceEquals(content.DockPanel, this)) {
      this.Invalidate();
      return;
    }

    content.SetEdgeInternal(edge);
    this.SetContentState(content, from);
  }

  private bool IsOutside(Point pt) => pt.X < 0 || pt.Y < 0 || pt.X >= this.Width || pt.Y >= this.Height;

  private void ComputeDropTarget(Point pt) {
    _dragGroup = this.GroupAt(pt);
    var panel = new Rectangle(0, 0, this.Width, this.Height);

    // Outer guides: docking against the whole panel's edge takes priority near the border.
    if (_root is not null) {
      var edgeGuide = pt.X <= _PanelEdgeBand ? DockGuide.PanelLeft
          : pt.X >= this.Width - _PanelEdgeBand ? DockGuide.PanelRight
          : pt.Y <= _PanelEdgeBand ? DockGuide.PanelTop
          : pt.Y >= this.Height - _PanelEdgeBand ? DockGuide.PanelBottom
          : DockGuide.None;
      if (edgeGuide != DockGuide.None) {
        this.SetDrop(edgeGuide, null, this.PreviewFor(edgeGuide, null));
        return;
      }
    }

    if (_dragGroup is not { } group) {
      // Empty panel: any drop becomes a document.
      this.SetDrop(DockGuide.Center, null, panel);
      return;
    }

    var b = group.Bounds;
    var bandX = b.Width / 3;
    var bandY = b.Height / 3;
    var guide = pt.X < b.X + bandX && pt.X - b.X <= b.Bottom - pt.Y && pt.X - b.X <= pt.Y - b.Y ? DockGuide.Left
        : pt.X > b.Right - bandX && b.Right - pt.X <= b.Bottom - pt.Y && b.Right - pt.X <= pt.Y - b.Y ? DockGuide.Right
        : pt.Y < b.Y + bandY ? DockGuide.Top
        : pt.Y > b.Bottom - bandY ? DockGuide.Bottom
        : DockGuide.Center;

    this.SetDrop(guide, group, this.PreviewFor(guide, group));
  }

  /// <summary>Where a pane dropped on <paramref name="guide"/> lands: a quarter of the panel for the
  /// outer guides, half of <paramref name="group"/> for a directional one, the whole group for the centre.</summary>
  private Rectangle PreviewFor(DockGuide guide, DockTabGroupNode? group) {
    var w = this.Width;
    var h = this.Height;
    switch (guide) {
      case DockGuide.PanelLeft: return new(0, 0, w / 4, h);
      case DockGuide.PanelRight: return new(w - w / 4, 0, w / 4, h);
      case DockGuide.PanelTop: return new(0, 0, w, h / 4);
      case DockGuide.PanelBottom: return new(0, h - h / 4, w, h / 4);
    }

    if (group is null)
      return new(0, 0, w, h);

    var b = group.Bounds;
    return guide switch {
      DockGuide.Left => new(b.X, b.Y, b.Width / 2, b.Height),
      DockGuide.Right => new(b.X + b.Width / 2, b.Y, b.Width - b.Width / 2, b.Height),
      DockGuide.Top => new(b.X, b.Y, b.Width, b.Height / 2),
      DockGuide.Bottom => new(b.X, b.Y + b.Height / 2, b.Width, b.Height - b.Height / 2),
      _ => b,
    };
  }

  /// <summary>The centre of the guide diamond: the middle of the group under the pointer, or of the panel.</summary>
  private Point DiamondCenter()
      => _dragGroup is { } group
          ? new Point(group.Bounds.X + group.Bounds.Width / 2, group.Bounds.Y + group.Bounds.Height / 2)
          : new Point(this.Width / 2, this.Height / 2);

  /// <summary>The centre of a guide button, for painting and hit-testing alike.</summary>
  private Point GuideButtonCenter(DockGuide guide) {
    var h = _GuideSize / 2;
    var step = _GuideSize + _GuideGap;
    var c = this.DiamondCenter();
    return guide switch {
      DockGuide.Left => new(c.X - step, c.Y),
      DockGuide.Right => new(c.X + step, c.Y),
      DockGuide.Top => new(c.X, c.Y - step),
      DockGuide.Bottom => new(c.X, c.Y + step),
      DockGuide.PanelLeft => new(_PanelEdgeBand + h, this.Height / 2),
      DockGuide.PanelRight => new(this.Width - _PanelEdgeBand - h, this.Height / 2),
      DockGuide.PanelTop => new(this.Width / 2, _PanelEdgeBand + h),
      DockGuide.PanelBottom => new(this.Width / 2, this.Height - _PanelEdgeBand - h),
      _ => c,
    };
  }

  /// <summary>The guide button under <paramref name="pt"/> — the outer guides first, then the diamond —
  /// or <see cref="DockGuide.None"/>. A floating window docks only when released on a button, so it can
  /// still be moved freely over the panel.</summary>
  private DockGuide GuideButtonAt(Point pt) {
    for (var guide = DockGuide.PanelLeft; guide <= DockGuide.PanelBottom; ++guide)
      if (this.OnGuideButton(guide, pt))
        return guide;

    for (var guide = DockGuide.Left; guide <= DockGuide.Center; ++guide)
      if (this.OnGuideButton(guide, pt))
        return guide;

    return DockGuide.None;
  }

  private bool OnGuideButton(DockGuide guide, Point pt) {
    var c = this.GuideButtonCenter(guide);
    var h = _GuideSize / 2;
    return Math.Abs(pt.X - c.X) <= h && Math.Abs(pt.Y - c.Y) <= h;
  }

  private void SetDrop(DockGuide guide, DockTabGroupNode? target, Rectangle preview) {
    _dropGuide = guide;
    _dropTarget = target;
    _previewRect = preview;
  }

  private void CompletePaneDrag() {
    var content = _dragContent;
    var guide = _dropGuide;
    var target = _dropTarget;

    this.EndPaneDrag();

    if (content is null || guide == DockGuide.None) {
      this.Invalidate();
      return;
    }

    this.PerformDrop(content, guide, target);
  }

  /// <summary>Tears down the overlay and every piece of drag state, dropping nothing.</summary>
  private void EndPaneDrag() {
    if (_overlay is { } overlay) {
      this.Controls.Remove(overlay);
      _overlay = null;
    }

    _mode = Mode.None;
    _dragContent = null;
    _dragGroup = null;
    _floatDrag = null;
    _carried = null;
    _dropGuide = DockGuide.None;
    _dropTarget = null;
    _previewRect = Rectangle.Empty;
  }

  /// <summary>Floats <paramref name="content"/> with its window's caption under <paramref name="pt"/>
  /// (panel-client coordinates, outside the panel) — a pane carried out of the panel.</summary>
  private void TearOff(DockContent content, Point pt) {
    var location = this.FloatLocationFor(pt);
    this.SetContentState(content, DockState.Floating);
    if (this.FloatWindowOf(content) is { } window)
      window.Location = location;
  }

  // --- Floating window dragged over the panel (#59) ----------------------------------------------

  /// <summary>
  /// A floating window moved by its own caption: while the pointer is over the panel the overlay shows
  /// the guides, and the button under the pointer previews its landing place. Off the panel the guides
  /// go away. Only the buttons dock, so a window released anywhere else over the panel just moves.
  /// </summary>
  internal void OnFloatWindowMoving(DockFloatWindow window) {
    if (_mode != Mode.None && !ReferenceEquals(_floatDrag, window))
      return; // a drag of the panel's own is in flight.

    if (!this.TryCursorClientPoint(out var pt) || this.IsOutside(pt)) {
      if (ReferenceEquals(_floatDrag, window)) {
        this.EndPaneDrag();
        this.Invalidate();
      }

      return;
    }

    if (_floatDrag is null) {
      _floatDrag = window;
      _dragContent = window.Content;
      this.BeginPaneDrag();
    }

    _dragPoint = pt;
    _dragGroup = this.GroupAt(pt);
    var guide = this.GuideButtonAt(pt);
    if (guide == DockGuide.None)
      this.SetDrop(DockGuide.None, null, Rectangle.Empty);
    else
      this.SetDrop(guide, guide is >= DockGuide.Left and <= DockGuide.Center ? _dragGroup : null, this.PreviewFor(guide, _dragGroup));

    _overlay?.Invalidate();
  }

  /// <summary>The user released a floating window: dock it on the guide under the pointer, if any.</summary>
  internal void OnFloatWindowReleased(DockFloatWindow window) {
    if (!ReferenceEquals(_floatDrag, window))
      return;

    this.CompletePaneDrag();
  }

  private bool TryCursorClientPoint(out Point pt) {
    pt = default;
    if (!this.PeerReady || this.Backend?.GetCursorPosition() is not { } screen)
      return false;

    try {
      pt = this.PointToClient(screen);
      return true;
    } catch (InvalidOperationException) {
      return false;
    }
  }

  private void PerformDrop(DockContent content, DockGuide guide, DockTabGroupNode? target) {
    this.DetachFromCurrent(content);
    if (target is not null && !this.NodeInTree(target))
      target = null;

    switch (guide) {
      case DockGuide.PanelLeft:
      case DockGuide.PanelTop:
      case DockGuide.PanelRight:
      case DockGuide.PanelBottom:
        content.SetEdgeInternal(guide switch {
          DockGuide.PanelLeft => DockEdge.Left,
          DockGuide.PanelTop => DockEdge.Top,
          DockGuide.PanelRight => DockEdge.Right,
          _ => DockEdge.Bottom,
        });
        this.EnsureChildOfPanel(content);
        this.DockToEdgeInternal(content);
        content.SetStateInternal(DockState.Docked);
        break;
      case DockGuide.Center when target is null:
        this.EnsureChildOfPanel(content);
        this.AddToGroup(this.EnsureDocumentGroup(), content);
        content.SetStateInternal(DockState.Document);
        break;
      default:
        this.EnsureChildOfPanel(content);
        if (target is null) {
          this.AddToGroup(this.EnsureDocumentGroup(), content);
          content.SetStateInternal(DockState.Document);
        } else
          this.DockRelative(content, target, guide);
        break;
    }

    this.SetActive(content);
    this.CommitLayout();
  }

  // --- Fly-out ----------------------------------------------------------------------------------

  private void ShowFlyout(DockContent pane) {
    _flyout = pane;
    // The fly-out floats over the document area, so the manager's own well frame — painted under the
    // panes — cannot outline it. The pane draws its own single border instead, the way a real
    // auto-hide fly-out is boxed away from the content it covers.
    pane.BorderStyle = BorderStyle.FixedSingle;
    this.RaiseToTop(pane);
    this.SetActive(pane);
    this.CommitLayout();
  }

  private void HideFlyout() {
    if (_flyout is null)
      return;

    // Collapsing hands the active caption back to the docked tree, so nothing keeps reporting the
    // now-hidden fly-out pane as active.
    var wasActive = ReferenceEquals(_active, _flyout);
    _flyout.BorderStyle = BorderStyle.None; // re-docked panes take the manager's frame again
    _flyout = null;
    if (wasActive)
      this.SetActive(this.FirstTreeContent());
    this.CommitLayout();
  }

  private Rectangle FlyoutBounds(DockContent pane, Rectangle inner) {
    var t = this.AutoHideThickness;
    return pane.DockEdge switch {
      DockEdge.Left => new Rectangle(t, 0, Math.Min(300, Math.Max(_MinRegion, this.Width - t)), this.Height),
      DockEdge.Right => new Rectangle(this.Width - t - Math.Min(300, this.Width - t), 0, Math.Min(300, this.Width - t), this.Height),
      DockEdge.Top => new Rectangle(0, t, this.Width, Math.Min(300, Math.Max(_MinRegion, this.Height - t))),
      _ => new Rectangle(0, this.Height - t - Math.Min(300, this.Height - t), this.Width, Math.Min(300, this.Height - t)),
    };
  }

  // --- Ctrl+Tab ---------------------------------------------------------------------------------

  private void CycleDocuments(bool forward) {
    if (_documentGroup is not { } group || group.Contents.Count <= 1 || !this.NodeInTree(group))
      return;

    var count = group.Contents.Count;
    group.ActiveIndex = ((group.ActiveIndex + (forward ? 1 : -1)) % count + count) % count;
    this.SetActive(group.Active);
    this.CommitLayout();
  }

  // --- Overlay paint (delegated here so all drag visuals live in one place) ----------------------

  internal void PaintOverlay(IGraphics g, ITheme theme) {
    if (_mode != Mode.Dragging)
      return;

    // A gentle scrim, then the translucent landing preview, then the guide diamond on top.
    g.FillRectangle(Color.FromArgb(44, 0, 0, 0), new Rectangle(0, 0, this.Width, this.Height));

    if (!_previewRect.IsEmpty) {
      g.FillRectangle(Color.FromArgb(90, theme.Accent), _previewRect);
      g.DrawRectangle(theme.Accent, new Rectangle(_previewRect.X, _previewRect.Y, _previewRect.Width - 1, _previewRect.Height - 1), 2);
    }

    this.PaintGuideDiamond(g, theme);
    this.PaintPanelGuides(g, theme);
  }

  private void PaintGuideDiamond(IGraphics g, ITheme theme) {
    this.PaintGuideButton(g, theme, this.GuideButtonCenter(DockGuide.Center), DockGuide.Center, GlyphDirection.Down);
    this.PaintGuideButton(g, theme, this.GuideButtonCenter(DockGuide.Left), DockGuide.Left, GlyphDirection.Left);
    this.PaintGuideButton(g, theme, this.GuideButtonCenter(DockGuide.Right), DockGuide.Right, GlyphDirection.Right);
    this.PaintGuideButton(g, theme, this.GuideButtonCenter(DockGuide.Top), DockGuide.Top, GlyphDirection.Up);
    this.PaintGuideButton(g, theme, this.GuideButtonCenter(DockGuide.Bottom), DockGuide.Bottom, GlyphDirection.Down);
  }

  private void PaintPanelGuides(IGraphics g, ITheme theme) {
    this.PaintGuideButton(g, theme, this.GuideButtonCenter(DockGuide.PanelLeft), DockGuide.PanelLeft, GlyphDirection.Left);
    this.PaintGuideButton(g, theme, this.GuideButtonCenter(DockGuide.PanelRight), DockGuide.PanelRight, GlyphDirection.Right);
    this.PaintGuideButton(g, theme, this.GuideButtonCenter(DockGuide.PanelTop), DockGuide.PanelTop, GlyphDirection.Up);
    this.PaintGuideButton(g, theme, this.GuideButtonCenter(DockGuide.PanelBottom), DockGuide.PanelBottom, GlyphDirection.Down);
  }

  private void PaintGuideButton(IGraphics g, ITheme theme, Point center, DockGuide guide, GlyphDirection arrow) {
    var rect = new Rectangle(center.X - _GuideSize / 2, center.Y - _GuideSize / 2, _GuideSize, _GuideSize);
    var active = _dropGuide == guide;
    g.FillRoundedRectangle(active ? theme.Accent : theme.ControlBackground, rect, 4);
    g.DrawRoundedRectangle(theme.Border, rect, 4);
    var glyphColor = active ? theme.SelectionText : theme.ControlText;
    var inset = _GuideSize / 3;
    var glyph = new Rectangle(rect.X + inset, rect.Y + inset, rect.Width - 2 * inset, rect.Height - 2 * inset);
    if (guide is DockGuide.Center)
      g.DrawRectangle(glyphColor, glyph);
    else
      Glyphs.PaintTriangle(g, glyphColor, glyph, arrow);
  }
}
