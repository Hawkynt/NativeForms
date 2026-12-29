using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>The border a control paints around itself.</summary>
public enum BorderStyle {
  /// <summary>No border.</summary>
  None,

  /// <summary>A single flat line.</summary>
  FixedSingle,

  /// <summary>A sunken 3-D edge.</summary>
  Fixed3D,
}

/// <summary>The order the children of a container stack and dock in, see <see cref="Panel.ChildOrder"/>.</summary>
public enum ContainerChildOrder {
  /// <summary>The last child is on top (on Windows the first one, #1174), <see cref="Control.BringToFront"/> makes a child the
  /// last one, and a child docked with <see cref="DockStyle.Fill"/> takes what all the others leave.</summary>
  LastOnTop,

  /// <summary>The first child is on top, <see cref="Control.BringToFront"/> makes a child the first one, and a child docked
  /// with <see cref="DockStyle.Fill"/> docks at its turn, from the last child to the first: those before it lie over it.</summary>
  WindowsForms,
}

/// <summary>The room a container keeps around its children where nothing is assigned, see <see cref="Panel.ChildSpacing"/>.</summary>
public enum ContainerSpacing {
  /// <summary>None: children sit side by side.</summary>
  None,

  /// <summary>The one Windows Forms starts each kind of control with: 3 on every side, labels 3 left and right,
  /// a month calendar 9, strips and scroll bars none.</summary>
  WindowsForms,
}

/// <summary>
/// A simple owner-drawn container that fills itself with the theme's control background and optionally
/// draws a border. A grouping surface for other controls. With <see cref="AutoScroll"/> enabled it
/// paints themed scrollbars whenever children overflow the client area and scrolls by moving the
/// children, whose <see cref="Control.Bounds"/> follow <see cref="AutoScrollPosition"/> as in Windows Forms.
/// </summary>
/// <remarks>
/// The scroll members are those of Windows Forms' <c>ScrollableControl</c> (#439): <see cref="AutoScroll"/>,
/// <see cref="AutoScrollMargin"/>, <see cref="AutoScrollMinSize"/>, <see cref="AutoScrollPosition"/>,
/// <see cref="HorizontalScroll"/>/<see cref="VerticalScroll"/>, <see cref="Scroll"/>,
/// <see cref="ScrollControlIntoView"/> and <see cref="DockPadding"/>; every panel-based container
/// (<see cref="UserControl"/>, <see cref="FlowLayoutPanel"/>, <see cref="TableLayoutPanel"/>,
/// <see cref="TabPage"/>, a <see cref="SplitContainer"/>'s panels) has them. Their state lives in one
/// lazily made part, so a panel that never scrolls carries a single null reference for all of it.
/// </remarks>
[DesignerCategory("Containers and layout")]
public class Panel : OwnerDrawnControl, IScrollHost {
  /// <summary>Creates a panel.</summary>
  public Panel() => this.ChildSpacingCore = this.DefaultChildSpacing;

  /// <summary>
  /// The <see cref="Control.Margin"/> of children none was assigned: zero (<see cref="ContainerSpacing.None"/>, the
  /// default) or the one Windows Forms starts them with (<see cref="ContainerSpacing.WindowsForms"/>), which converted
  /// panels use. It counts where the panel arranges its children by their margins or sizes itself to them.
  /// </summary>
  public ContainerSpacing ChildSpacing {
    get => this.ChildSpacingCore;
    set => this.ChildSpacingCore = value;
  }

  /// <summary>The <see cref="ChildSpacing"/> a new panel of this class starts with. Read by the constructor.</summary>
  protected virtual ContainerSpacing DefaultChildSpacing => ContainerSpacing.None;

  /// <summary>
  /// The order children stack and dock in: the last one is on top, on Windows the first one (#1174), and a filling child
  /// takes what the others leave (<see cref="ContainerChildOrder.LastOnTop"/>, the default), or both as in Windows Forms
  /// (<see cref="ContainerChildOrder.WindowsForms"/>), which converted containers use where it shows.
  /// </summary>
  public ContainerChildOrder ChildOrder {
    get => this.ChildOrderCore;
    set => this.ChildOrderCore = value;
  }

  /// <summary>The Windows Forms default of 200×100.</summary>
  protected override Size DefaultSize => new(200, 100);

  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.Pane;

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>The panel fits its children: their far edges plus their margins, the docked ones' heights and widths, plus the padding.</remarks>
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
  /// How the auto-sized panel follows its content: <see cref="AutoSizeMode.GrowOnly"/> (the default,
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

  private const int _NoThumbDrag = 0;
  private const int _VerticalThumbDrag = 1;
  private const int _HorizontalThumbDrag = 2;

  private ScrollState? _scroller;

  /// <summary>The border drawn around the panel.</summary>
  public BorderStyle BorderStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  } = BorderStyle.None;

  /// <inheritdoc/>
  internal override ScrollState? Scroller => _scroller;

  private ScrollState EnsureScroller() => _scroller ??= new(this, this);

  /// <summary>Whether scrolling is on: auto-scroll, or a bar the application showed through <see cref="HorizontalScroll"/>/<see cref="VerticalScroll"/>.</summary>
  private bool IsScrolling => _scroller is { } scroller && (scroller.AutoScroll || scroller.Horizontal is { StoredVisible: true } || scroller.Vertical is { StoredVisible: true });

  /// <summary>
  /// Whether the panel scrolls children that overflow its client area. Turning it off snaps the
  /// scroll offset back to zero.
  /// </summary>
  public bool AutoScroll {
    get => _scroller?.AutoScroll ?? false;
    set {
      if (value == this.AutoScroll)
        return;

      this.EnsureScroller().AutoScroll = value;
      this.PerformLayout(this, nameof(this.AutoScroll));
      this.Invalidate();
    }
  }

  /// <summary>
  /// The room kept between the children and the far edges of the scrolled content, so the last child
  /// does not end flush against the bar. Only counts while <see cref="AutoScroll"/> is on.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">A component is negative.</exception>
  public Size AutoScrollMargin {
    get => _scroller?.Margin ?? Size.Empty;
    set {
      if (value.Width < 0 || value.Height < 0)
        throw new ArgumentOutOfRangeException(nameof(value), value, "AutoScrollMargin cannot be negative.");

      this.SetAutoScrollMargin(value.Width, value.Height);
    }
  }

  /// <summary>
  /// The least size the scrolled content has, however small the children are: a bar shows whenever the
  /// client area is smaller. Setting a new value turns <see cref="AutoScroll"/> on, as in Windows Forms.
  /// </summary>
  public Size AutoScrollMinSize {
    get => _scroller?.MinSize ?? Size.Empty;
    set {
      if (value == this.AutoScrollMinSize)
        return;

      this.EnsureScroller().MinSize = value;
      this.AutoScroll = true;
      _scroller!.Refresh(force: true);
      this.PerformLayout(this, nameof(this.AutoScrollMinSize));
      this.Invalidate();
    }
  }

  /// <summary>
  /// The scroll offset, negated exactly like its Windows Forms namesake: a panel scrolled 10px down
  /// reports (0, -10). Assigning accepts either sign and scrolls to the absolute offset.
  /// </summary>
  [DesignerBrowsable(false)]
  public Point AutoScrollPosition {
    get => _scroller is { } scroller ? new(-scroller.Offset.X, -scroller.Offset.Y) : Point.Empty;
    set => _scroller?.ScrollTo(Math.Abs(value.X), Math.Abs(value.Y));
  }

  /// <summary>The horizontal bar: whether it shows, its range, page and position (Windows Forms' <c>HScrollProperties</c>).</summary>
  [DesignerBrowsable(false)]
  public HScrollProperties HorizontalScroll {
    get {
      var scroller = this.EnsureScroller();
      return scroller.Horizontal ??= new(this);
    }
  }

  /// <summary>The vertical bar: whether it shows, its range, page and position (Windows Forms' <c>VScrollProperties</c>).</summary>
  [DesignerBrowsable(false)]
  public VScrollProperties VerticalScroll {
    get {
      var scroller = this.EnsureScroller();
      return scroller.Vertical ??= new(this);
    }
  }

  /// <summary>Whether the horizontal bar shows right now. Assigning shows or hides a bar while <see cref="AutoScroll"/> is off.</summary>
  protected bool HScroll {
    get => this.IsScrolling && _scroller!.HorizontalVisible;
    set => this.HorizontalScroll.Visible = value;
  }

  /// <summary>Whether the vertical bar shows right now. Assigning shows or hides a bar while <see cref="AutoScroll"/> is off.</summary>
  protected bool VScroll {
    get => this.IsScrolling && _scroller!.VerticalVisible;
    set => this.VerticalScroll.Visible = value;
  }

  /// <summary>
  /// The panel's <see cref="Control.Padding"/> edge by edge — the older Windows Forms spelling,
  /// <c>panel.DockPadding.All = 4</c>. Each read returns a fresh view over the padding.
  /// </summary>
  [DesignerBrowsable(false)]
  public DockPaddingEdges DockPadding => new(this);

  /// <summary>
  /// Raised when the user scrolls — a bar's thumb, track or the wheel — and when focus or
  /// <see cref="ScrollControlIntoView"/> scrolls a child into view; once per axis that moved.
  /// Assigning <see cref="AutoScrollPosition"/> does not raise it.
  /// </summary>
  public event EventHandler<ScrollEventArgs>? Scroll {
    add => this.AddHandler(ScrollState.ScrollEvent, value);
    remove => this.RemoveHandler(ScrollState.ScrollEvent, value);
  }

  /// <summary>Raises <see cref="Scroll"/>.</summary>
  protected virtual void OnScroll(ScrollEventArgs se) => (this.GetHandler(ScrollState.ScrollEvent) as EventHandler<ScrollEventArgs>)?.Invoke(this, se);

  /// <summary>Sets <see cref="AutoScrollMargin"/>; negative components count as 0.</summary>
  public void SetAutoScrollMargin(int x, int y) {
    var margin = new Size(Math.Max(0, x), Math.Max(0, y));
    if (margin == this.AutoScrollMargin)
      return;

    var scroller = this.EnsureScroller();
    scroller.Margin = margin;
    if (!scroller.AutoScroll)
      return;

    scroller.Refresh(force: true);
    this.PerformLayout(this, nameof(this.AutoScrollMargin));
    this.Invalidate();
  }

  /// <summary>
  /// Scrolls so <paramref name="activeControl"/>, a descendant, is in view — nothing when
  /// <see cref="AutoScroll"/> is off or no bar shows. Moving focus onto a control does this for every
  /// scrolling container around it.
  /// </summary>
  public void ScrollControlIntoView(Control? activeControl) => _scroller?.ScrollControlIntoView(activeControl);

  /// <summary>
  /// Where the content has to sit for <paramref name="activeControl"/> to be in view: the
  /// <see cref="AutoScrollPosition"/> to scroll to. Override to change what bringing a control into
  /// view does — returning <see cref="AutoScrollPosition"/> keeps the panel where it is.
  /// </summary>
  protected virtual Point ScrollToControl(Control activeControl) {
    ArgumentNullException.ThrowIfNull(activeControl);
    return _scroller?.ScrollToControl(activeControl) ?? Point.Empty;
  }

  /// <summary>Scrolls so the content's top-left corner sits at (<paramref name="x"/>, <paramref name="y"/>):
  /// zero or negative, as <see cref="AutoScrollPosition"/> reads.</summary>
  protected void SetDisplayRectLocation(int x, int y) => this.EnsureScroller().ScrollTo(-Math.Min(0, x), -Math.Min(0, y));

  /// <summary>
  /// The client rectangle available to content, with the band a visible scrollbar occupies taken
  /// out — exactly like Windows Forms, where showing a scrollbar shrinks the client area so docked
  /// and anchored children are never laid out underneath one. Its corner follows
  /// <see cref="AutoScrollPosition"/>, as the children do.
  /// </summary>
  public override Rectangle DisplayRectangle {
    get {
      var display = base.DisplayRectangle;
      if (!this.IsScrolling)
        return display;

      _scroller!.Measure(out _, out var horizontalBar, out var verticalBar, out _);
      var barSize = _scroller.BarSize;
      return new(
          display.X - _scroller.Offset.X,
          display.Y - _scroller.Offset.Y,
          Math.Max(0, display.Width - (verticalBar ? barSize : 0)),
          Math.Max(0, display.Height - (horizontalBar ? barSize : 0)));
    }
  }

  /// <summary>
  /// A child's bounds, with any trailing edge that would reach past the viewport pulled back to it.
  ///
  /// Only the trailing edges are touched: the leading ones must stay free to go negative — that is
  /// what scrolling a child up and out of view means — and cutting a child's top or left off would
  /// move it rather than clip it. Trimming the trailing edges is not the same as relying on the
  /// parent to clip, because a native child peer sits <em>above</em> the container's own surface:
  /// nothing the panel paints can cover it, so a child scrolled half out of the viewport draws
  /// across the panel's own border and over whatever lies beyond it. That includes a visible
  /// scrollbar's band, which a child placed at absolute coordinates — one the Anchor/Dock engine
  /// never passed through <see cref="DisplayRectangle"/> — would otherwise overhang, swallowing
  /// every press aimed at the thumb.
  /// </summary>
  private protected override Rectangle GetChildPeerBounds(Control child)
      => this.IsScrolling ? _scroller!.MapChild(child.Bounds) : child.Bounds;

  /// <summary>Whether the children are placed by Dock/Anchor; panels that arrange them (flow, table) say no.</summary>
  private protected virtual bool UsesDefaultLayout => true;

  int IScrollHost.ScrollBarSize => this.Theme.ScrollBarSize;

  bool IScrollHost.UsesDefaultLayout => this.UsesDefaultLayout;

  void IScrollHost.OnScrollChanged() => this.Invalidate();

  void IScrollHost.RaiseScroll(ScrollEventType type, int oldValue, int newValue, ScrollOrientation orientation) {
    if (this.GetHandler(ScrollState.ScrollEvent) is not null || this.OverridesOnScroll)
      this.OnScroll(new(type, oldValue, newValue, orientation));
  }

  /// <summary>Subclasses may override <see cref="OnScroll"/> to watch scrolling without a handler.</summary>
  private bool OverridesOnScroll => this.GetType() != typeof(Panel);

  Point IScrollHost.ScrollToControl(Control activeControl) => this.ScrollToControl(activeControl);

  /// <summary>The <see cref="GetScrollState"/> bit of <see cref="AutoScroll"/>, as in Windows Forms.</summary>
  protected const int ScrollStateAutoScrolling = ScrollStateBits.AutoScrolling;

  /// <summary>The <see cref="GetScrollState"/> bit of a showing horizontal bar.</summary>
  protected const int ScrollStateHScrollVisible = ScrollStateBits.HScrollVisible;

  /// <summary>The <see cref="GetScrollState"/> bit of a showing vertical bar.</summary>
  protected const int ScrollStateVScrollVisible = ScrollStateBits.VScrollVisible;

  /// <summary>The <see cref="GetScrollState"/> bit set once the user scrolled (a bar or the wheel).</summary>
  protected const int ScrollStateUserHasScrolled = ScrollStateBits.UserHasScrolled;

  /// <summary>The <see cref="GetScrollState"/> bit of scrolling while the thumb is dragged; always on in effect.</summary>
  protected const int ScrollStateFullDrag = ScrollStateBits.FullDrag;

  /// <summary>
  /// Whether a scroll state bit is set, as Windows Forms' <c>ScrollableControl.GetScrollState</c>:
  /// <see cref="ScrollStateAutoScrolling"/> is <see cref="AutoScroll"/>, <see cref="ScrollStateHScrollVisible"/> and
  /// <see cref="ScrollStateVScrollVisible"/> whether a bar shows, <see cref="ScrollStateUserHasScrolled"/> whether the
  /// user scrolled, and <see cref="ScrollStateFullDrag"/> whether the content follows a dragged thumb (it does).
  /// </summary>
  protected bool GetScrollState(int bit) => ScrollState.Get(_scroller, bit);

  /// <summary>
  /// Sets a scroll state bit, as Windows Forms' <c>ScrollableControl.SetScrollState</c>: the auto-scroll bit turns
  /// <see cref="AutoScroll"/> on or off, a bar bit shows or hides that bar (while <see cref="AutoScroll"/> is off), and
  /// the user and drag bits are kept for <see cref="GetScrollState"/>. Other bits are ignored.
  /// </summary>
  protected void SetScrollState(int bit, bool value) {
    switch (bit) {
      case ScrollStateBits.AutoScrolling:
        this.AutoScroll = value;
        break;
      case ScrollStateBits.HScrollVisible:
        this.HScroll = value;
        break;
      case ScrollStateBits.VScrollVisible:
        this.VScroll = value;
        break;
      case ScrollStateBits.UserHasScrolled:
        this.EnsureScroller().UserHasScrolled = value;
        break;
      case ScrollStateBits.FullDrag:
        this.EnsureScroller().FullDrag = value;
        break;
    }
  }

  /// <summary>
  /// Brings the scroll bars in line with the children after a layout pass, as Windows Forms'
  /// <c>ScrollableControl.AdjustFormScrollbars</c>; each layout calls it with <see cref="AutoScroll"/>. The base keeps the
  /// scroll offset inside the content and places the children for the bars and the viewport whenever a bar can show
  /// (auto-scroll, or one the application showed); an override that does not call it leaves them where they were.
  /// </summary>
  protected virtual void AdjustFormScrollbars(bool displayScrollbars) {
    if (this.IsScrolling)
      _scroller!.Refresh();
  }

  /// <summary>The layout changed what the children cover: the bars and the viewport follow.</summary>
  internal void RefreshAutoScroll() => this.AdjustFormScrollbars(this.AutoScroll);

  /// <inheritdoc/>
  private protected override void OnLayout() {
    var room = this.IsScrolling ? this.DisplayRectangle.Size : default;
    base.OnLayout();

    // The children that just got their size may have brought a bar or taken one away: they are placed again beside it.
    if (this.IsScrolling && this.DisplayRectangle.Size != room)
      base.OnLayout();

    this.RefreshAutoScroll();
  }

  /// <inheritdoc/>
  private protected override void OnChildAdded(Control child) {
    base.OnChildAdded(child);
    if (this.IsRealized)
      this.RefreshAutoScroll();
  }

  /// <inheritdoc/>
  private protected override void OnChildLayoutChanged(Control child) {
    base.OnChildLayoutChanged(child);
    if (!this.IsLayingOut)
      this.RefreshAutoScroll(); // a pass refreshes once at its end
  }

  private Rectangle GetVerticalTrack(bool horizontalBar) {
    var barSize = this.Theme.ScrollBarSize;
    return new(this.Width - barSize, 0, barSize, this.Height - (horizontalBar ? barSize : 0));
  }

  private Rectangle GetHorizontalTrack(bool verticalBar) {
    var barSize = this.Theme.ScrollBarSize;
    return new(0, this.Height - barSize, this.Width - (verticalBar ? barSize : 0), barSize);
  }

  /// <summary>
  /// The viewport changed size: the child peers were trimmed to the old one (a panel realized while
  /// still 0×0 trims them to nothing), so they are placed again, and the scroll offset is kept within
  /// the content.
  /// </summary>
  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    this.RefreshAutoScroll();
  }

  private protected override void OnChildVisibilityChanged(Control child) {
    if (!this.IsScrolling) {
      base.OnChildVisibilityChanged(child);
      return;
    }

    // Even an undocked child can change both scrollbars and hence the dockable area.
    this.PerformLayout();
    _scroller!.Refresh();
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseWheel(MouseEventArgs e) {
    if (!this.IsScrolling || !_scroller!.Wheel(e.Delta, 3 * this.Theme.RowHeight))
      base.OnMouseWheel(e);
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    if (!this.IsScrolling || e.Button != MouseButtons.Left)
      return;

    var scroller = _scroller!;
    var scroll = scroller.Offset;
    scroller.Measure(out var extent, out var horizontalBar, out var verticalBar, out var viewport);
    if (verticalBar) {
      var verticalTrack = this.GetVerticalTrack(horizontalBar);
      if (verticalTrack.Contains(e.Location)) {
        var thumb = ScrollBarRenderer.GetThumb(verticalTrack, vertical: true, extent.Height, viewport.Height, scroll.Y);
        if (thumb.Contains(e.Location)) {
          scroller.ThumbDrag = _VerticalThumbDrag;
          scroller.ThumbDragPixel = e.Y;
          scroller.ThumbDragOrigin = scroll.Y;
        } else {
          var page = this.VerticalScroll.LargeChange;
          scroller.ScrollBy(scroll.X, scroll.Y + (e.Y < thumb.Y ? -page : page), e.Y < thumb.Y ? ScrollEventType.LargeDecrement : ScrollEventType.LargeIncrement);
        }

        return;
      }
    }

    if (!horizontalBar)
      return;

    var horizontalTrack = this.GetHorizontalTrack(verticalBar);
    if (!horizontalTrack.Contains(e.Location))
      return;

    var horizontalThumb = ScrollBarRenderer.GetThumb(horizontalTrack, vertical: false, extent.Width, viewport.Width, scroll.X);
    if (horizontalThumb.Contains(e.Location)) {
      scroller.ThumbDrag = _HorizontalThumbDrag;
      scroller.ThumbDragPixel = e.X;
      scroller.ThumbDragOrigin = scroll.X;
    } else {
      var page = this.HorizontalScroll.LargeChange;
      scroller.ScrollBy(scroll.X + (e.X < horizontalThumb.X ? -page : page), scroll.Y, e.X < horizontalThumb.X ? ScrollEventType.LargeDecrement : ScrollEventType.LargeIncrement);
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    if (_scroller is not { ThumbDrag: not _NoThumbDrag } scroller)
      return;

    var scroll = scroller.Offset;
    scroller.Measure(out var extent, out var horizontalBar, out var verticalBar, out var viewport);
    if (scroller.ThumbDrag == _VerticalThumbDrag) {
      var position = ScrollBarRenderer.PositionFromThumbDelta(
          this.GetVerticalTrack(horizontalBar), vertical: true, extent.Height, viewport.Height, scroller.ThumbDragOrigin, e.Y - scroller.ThumbDragPixel);
      scroller.ScrollBy(scroll.X, position, ScrollEventType.ThumbTrack);
    } else {
      var position = ScrollBarRenderer.PositionFromThumbDelta(
          this.GetHorizontalTrack(verticalBar), vertical: false, extent.Width, viewport.Width, scroller.ThumbDragOrigin, e.X - scroller.ThumbDragPixel);
      scroller.ScrollBy(position, scroll.Y, ScrollEventType.ThumbTrack);
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    if (_scroller is not { ThumbDrag: not _NoThumbDrag } scroller)
      return;

    var orientation = scroller.ThumbDrag == _VerticalThumbDrag ? ScrollOrientation.VerticalScroll : ScrollOrientation.HorizontalScroll;
    scroller.ThumbDrag = _NoThumbDrag;
    var value = orientation == ScrollOrientation.VerticalScroll ? scroller.Offset.Y : scroller.Offset.X;
    ((IScrollHost)this).RaiseScroll(ScrollEventType.EndScroll, value, value, orientation);
  }

  /// <inheritdoc/>
  private protected override void PaintFrame(PaintEventArgs e) {
    var g = e.Graphics;
    this.OnPaintBackground(e);

    switch (this.BorderStyle) {
      case BorderStyle.FixedSingle:
        // On the outermost pixels: a child docked inside a padding of 1 must not cover the frame.
        g.DrawRectangle(this.Theme.Border, new Rectangle(0, 0, this.Width, this.Height));
        break;
      case BorderStyle.Fixed3D:
        g.DrawLine(this.Theme.Border, 0, 0, this.Width - 1, 0);
        g.DrawLine(this.Theme.Border, 0, 0, 0, this.Height - 1);
        break;
      case BorderStyle.None:
      default:
        break;
    }
  }

  /// <inheritdoc/>
  private protected override void PaintScrollBars(PaintEventArgs e) {
    if (!this.IsScrolling)
      return;

    var g = e.Graphics;
    var scroller = _scroller!;
    scroller.Measure(out var extent, out var horizontalBar, out var verticalBar, out var viewport);
    if (verticalBar)
      ScrollBarRenderer.Paint(g, this.Theme, this.GetVerticalTrack(horizontalBar), vertical: true, extent.Height, viewport.Height, scroller.Offset.Y);

    if (horizontalBar)
      ScrollBarRenderer.Paint(g, this.Theme, this.GetHorizontalTrack(verticalBar), vertical: false, extent.Width, viewport.Width, scroller.Offset.X);

    if (verticalBar && horizontalBar)
      g.FillRectangle(this.Theme.ControlBackground, new Rectangle(viewport.Width, viewport.Height, this.Width - viewport.Width, this.Height - viewport.Height));
  }
}
