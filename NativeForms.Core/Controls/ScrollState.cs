using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>What a scrolling container (<see cref="Panel"/>, <see cref="Form"/>) supplies to its <see cref="ScrollState"/>.</summary>
internal interface IScrollHost {
  /// <summary>The thickness of a scroll bar, from the theme the container paints with.</summary>
  int ScrollBarSize { get; }

  /// <summary>Whether the children are placed by Dock/Anchor (<see langword="true"/>) rather than by a
  /// layout of the container's own (a flow or a table), which decides how a child counts towards the extent.</summary>
  bool UsesDefaultLayout { get; }

  /// <summary>The offset, the bars or the viewport changed: repaint or re-place the bars.</summary>
  void OnScrollChanged();

  /// <summary>Raises the container's Scroll event; allocates the arguments only when somebody listens.</summary>
  void RaiseScroll(ScrollEventType type, int oldValue, int newValue, ScrollOrientation orientation);

  /// <summary>The container's <c>ScrollToControl</c>, which an application may override.</summary>
  Point ScrollToControl(Control activeControl);
}

/// <summary>
/// The auto-scroll engine shared by <see cref="Panel"/> (and so every panel-based container) and
/// <see cref="Form"/>, created on the first scroll member a container is given, so a container that
/// never scrolls pays one null reference for all of it.
/// </summary>
/// <remarks>
/// <para>
/// Which bars show, and how far the content reaches, follow Windows Forms' <c>ScrollableControl</c>
/// (<c>ApplyScrollbarChanges</c>, <c>ScrollToControl</c>; dotnet/winforms, MIT, converted): the extent
/// is the union of the visible children's far edges plus <see cref="Margin"/> (and the trailing
/// <see cref="Control.Padding"/>), widened to <see cref="MinSize"/>; a child docked to the bottom or
/// right adds its size to the margin, and a child that stretches or follows an edge (docked, or anchored
/// right or bottom) does not drive that axis, because it would only grow with the bar it asks for. Each
/// bar takes room from the other axis, so showing one can call for the other.
/// </para>
/// <para>
/// Scrolling moves the children, as in Windows Forms: their <see cref="Control.Bounds"/> are where they sit in
/// the client area, and the container's <see cref="Control.DisplayRectangle"/> starts at the negated offset. Each
/// child's peer is only trimmed to the viewport (the container's <c>GetChildPeerBounds</c>), and no layout runs.
/// </para>
/// </remarks>
internal sealed class ScrollState(Control host, IScrollHost callbacks) {
  /// <summary>The key of the container's Scroll event in the control's sparse event list.</summary>
  internal static readonly object ScrollEvent = new();

  /// <summary>Windows Forms' step for an arrow click on an auto-scroll bar.</summary>
  internal const int DefaultSmallChange = 5;

  private readonly Control _host = host;
  private readonly IScrollHost _callbacks = callbacks;
  private bool _autoScroll;
  private bool _appliedHorizontal;
  private bool _appliedVertical;
  private Size _appliedViewport;

  /// <summary>The space kept between the content and the far edges (<c>AutoScrollMargin</c>).</summary>
  public Size Margin;

  /// <summary>The content size scrolled to even when the children are smaller (<c>AutoScrollMinSize</c>).</summary>
  public Size MinSize;

  /// <summary>The scroll offset, positive: how far the content has moved left and up.</summary>
  public Point Offset { get; private set; }

  /// <summary>
  /// Takes a new offset and moves the children by the step, without placing their peers; whether anything moved. The
  /// caller places the peers and then calls <see cref="Control.RaiseChildrenMoved"/> on the container.
  /// </summary>
  internal bool SetOffset(Point offset) {
    var before = this.Offset;
    if (offset == before)
      return false;

    this.Offset = offset;
    _host.MoveChildrenWithContent(before.X - offset.X, before.Y - offset.Y);
    return true;
  }

  /// <summary>The horizontal bar's properties, made on the first request.</summary>
  public HScrollProperties? Horizontal;

  /// <summary>The vertical bar's properties, made on the first request.</summary>
  public VScrollProperties? Vertical;

  /// <summary>The viewport held for the duration of a re-placing pass, so placing each child does not
  /// re-derive the extent (an O(n) walk) once per child — which made scrolling quadratic.</summary>
  public Size? PassViewport;

  /// <summary>Which of a painted bar's thumbs is being dragged: 0 none, 1 vertical, 2 horizontal.</summary>
  public int ThumbDrag;

  /// <summary>The pointer coordinate the drag started at.</summary>
  public int ThumbDragPixel;

  /// <summary>The offset the drag started from.</summary>
  public int ThumbDragOrigin;

  /// <summary>The container's <c>AutoScroll</c>.</summary>
  public bool AutoScroll {
    get => _autoScroll;
    set {
      if (_autoScroll == value)
        return;

      _autoScroll = value;
      this.MoveTo(value ? this.Offset : this.ManualOffset());
    }
  }

  /// <summary>Whether a horizontal bar shows right now.</summary>
  public bool HorizontalVisible {
    get {
      this.Measure(out _, out var horizontal, out _, out _);
      return horizontal;
    }
  }

  /// <summary>Whether a vertical bar shows right now.</summary>
  public bool VerticalVisible {
    get {
      this.Measure(out _, out _, out var vertical, out _);
      return vertical;
    }
  }

  /// <summary>The bar thickness in use.</summary>
  public int BarSize => _callbacks.ScrollBarSize;

  /// <summary>
  /// The scroll layout: the content <paramref name="extent"/>, which bars show and the
  /// <paramref name="viewport"/> they leave. Allocation-free; walks the children once.
  /// </summary>
  public void Measure(out Size extent, out bool horizontal, out bool vertical, out Size viewport) {
    var width = _host.Width;
    var height = _host.Height;
    var bar = _callbacks.ScrollBarSize;
    if (!_autoScroll) {
      // No auto-scroll: a bar shows only when the application made it visible through
      // HorizontalScroll/VerticalScroll, and its Maximum is the content size (Windows Forms'
      // GetDisplayRectInternal).
      horizontal = this.Horizontal is { StoredVisible: true };
      vertical = this.Vertical is { StoredVisible: true };
      viewport = new(Math.Max(0, width - (vertical ? bar : 0)), Math.Max(0, height - (horizontal ? bar : 0)));
      extent = new(
          horizontal ? Math.Max(viewport.Width, this.Horizontal!.StoredMaximum) : viewport.Width,
          vertical ? Math.Max(viewport.Height, this.Vertical!.StoredMaximum) : viewport.Height);
      return;
    }

    var padding = _host.Padding;
    var marginWidth = this.Margin.Width + padding.Right;
    var marginHeight = this.Margin.Height + padding.Bottom;
    var children = _host.ChildrenOrNull;
    var count = children?.Count ?? 0;
    for (var i = 0; i < count; ++i) {
      var child = children![i];
      if (!child.IsVisibleLocal)
        continue;

      switch (child.Dock) {
        case DockStyle.Bottom:
          marginHeight += child.Height;
          break;
        case DockStyle.Right:
          marginWidth += child.Width;
          break;
      }
    }

    var maxX = 0;
    var maxY = 0;
    var needHorizontal = false;
    var needVertical = false;
    if (!this.MinSize.IsEmpty) {
      maxX = this.MinSize.Width + marginWidth;
      maxY = this.MinSize.Height + marginHeight;
      needHorizontal = needVertical = true;
    }

    var defaultLayout = _callbacks.UsesDefaultLayout;
    for (var i = 0; i < count; ++i) {
      var child = children![i];
      if (!child.IsVisibleLocal)
        continue;

      var watchHorizontal = true;
      var watchVertical = true;
      if (defaultLayout)
        switch (child.Dock) {
          case DockStyle.Top:
            watchHorizontal = false;
            break;
          case DockStyle.Left:
            watchVertical = false;
            break;
          case DockStyle.Bottom:
          case DockStyle.Fill:
          case DockStyle.Right:
            watchHorizontal = watchVertical = false;
            break;
          default:
            var anchor = child.Anchor;
            if ((anchor & AnchorStyles.Right) != 0 || (anchor & AnchorStyles.Left) == 0)
              watchHorizontal = false;
            if ((anchor & AnchorStyles.Bottom) != 0 || (anchor & AnchorStyles.Top) == 0)
              watchVertical = false;
            break;
        }

      if (!watchHorizontal && !watchVertical)
        continue;

      var bounds = child.Bounds;
      var right = bounds.Right + this.Offset.X + marginWidth;
      var bottom = bounds.Bottom + this.Offset.Y + marginHeight;
      if (!defaultLayout) {
        var childMargin = child.Margin;
        right += childMargin.Right;
        bottom += childMargin.Bottom;
      }

      if (watchHorizontal && right > maxX) {
        needHorizontal = true;
        maxX = right;
      }

      if (watchVertical && bottom > maxY) {
        needVertical = true;
        maxY = bottom;
      }
    }

    // Against the client without bars first, then against the room the needed bars leave: showing
    // one bar can make the content overflow the other axis.
    if (maxX <= width)
      needHorizontal = false;
    if (maxY <= height)
      needVertical = false;

    var clientWidth = width - (needVertical ? bar : 0);
    var clientHeight = height - (needHorizontal ? bar : 0);
    if (needHorizontal && maxY > clientHeight)
      needVertical = true;
    if (needVertical && maxX > clientWidth)
      needHorizontal = true;

    clientWidth = Math.Max(0, width - (needVertical ? bar : 0));
    clientHeight = Math.Max(0, height - (needHorizontal ? bar : 0));
    horizontal = needHorizontal;
    vertical = needVertical;
    viewport = new(clientWidth, clientHeight);
    extent = new(needHorizontal ? maxX : clientWidth, needVertical ? maxY : clientHeight);
  }

  /// <summary>The viewport, from the running pass when there is one.</summary>
  public Size Viewport {
    get {
      if (this.PassViewport is { } held)
        return held;

      this.Measure(out _, out _, out _, out var viewport);
      return viewport;
    }
  }

  /// <summary>The rectangle a child's peer takes: its trailing edges pulled back to the viewport, so a
  /// native child never paints over the bars or past the container.</summary>
  public Rectangle MapChild(Rectangle bounds) {
    var viewport = this.Viewport;
    return new(
        bounds.X,
        bounds.Y,
        Math.Max(0, Math.Min(bounds.Width, viewport.Width - bounds.X)),
        Math.Max(0, Math.Min(bounds.Height, viewport.Height - bounds.Y)));
  }

  /// <summary>
  /// What the container's background image is laid out over while a bar shows: the whole scrolled content, so the
  /// image moves with it. Empty while no bar shows and the client area is the content.
  /// </summary>
  public Rectangle BackgroundArea {
    get {
      this.Measure(out var extent, out var horizontal, out var vertical, out _);
      return horizontal || vertical ? new(-this.Offset.X, -this.Offset.Y, extent.Width, extent.Height) : Rectangle.Empty;
    }
  }

  /// <summary>The highest offset on each axis.</summary>
  public Point MaximumOffset {
    get {
      this.Measure(out var extent, out _, out _, out var viewport);
      return new(Math.Max(0, extent.Width - viewport.Width), Math.Max(0, extent.Height - viewport.Height));
    }
  }

  /// <summary>Scrolls to the given positive offset, clamped to the content; <see langword="false"/> when nothing moved.</summary>
  public bool ScrollTo(int x, int y) {
    this.Measure(out var extent, out _, out _, out var viewport);
    var clamped = new Point(
        Math.Clamp(x, 0, Math.Max(0, extent.Width - viewport.Width)),
        Math.Clamp(y, 0, Math.Max(0, extent.Height - viewport.Height)));
    if (!this.SetOffset(clamped))
      return false;

    this.PlaceChildren(viewport);
    _callbacks.OnScrollChanged();
    _host.RaiseChildrenMoved();
    return true;
  }

  /// <summary>
  /// Whether the user scrolled the container (a bar or the wheel) since it was created, as Windows Forms'
  /// <c>ScrollStateUserHasScrolled</c>; the container's <c>SetScrollState</c> may clear it.
  /// </summary>
  public bool UserHasScrolled;

  /// <summary>
  /// Windows Forms' <c>ScrollStateFullDrag</c>: whether the content follows the thumb while it is dragged. The
  /// content always does here; the bit is kept for code that reads or sets it.
  /// </summary>
  public bool FullDrag = true;

  /// <summary>
  /// Windows Forms' <c>GetScrollState</c> for a container whose engine is <paramref name="state"/> (<see langword="null"/>
  /// before it scrolled): the auto-scroll and bar bits read the live state, the user and drag bits the stored ones.
  /// </summary>
  internal static bool Get(ScrollState? state, int bit) => bit switch {
    ScrollStateBits.AutoScrolling => state is { AutoScroll: true },
    ScrollStateBits.HScrollVisible => state is { HorizontalVisible: true },
    ScrollStateBits.VScrollVisible => state is { VerticalVisible: true },
    ScrollStateBits.UserHasScrolled => state is { UserHasScrolled: true },
    ScrollStateBits.FullDrag => state?.FullDrag ?? true,
    _ => false,
  };

  /// <summary>Scrolls as a user gesture does, raising Scroll once per axis that moved; <paramref name="byUser"/> marks <see cref="UserHasScrolled"/>.</summary>
  public void ScrollBy(int x, int y, ScrollEventType type, bool byUser = true) {
    var before = this.Offset;
    if (!this.ScrollTo(x, y))
      return;

    if (byUser)
      this.UserHasScrolled = true;

    var after = this.Offset;
    if (after.X != before.X)
      _callbacks.RaiseScroll(type, before.X, after.X, ScrollOrientation.HorizontalScroll);
    if (after.Y != before.Y)
      _callbacks.RaiseScroll(type, before.Y, after.Y, ScrollOrientation.VerticalScroll);
  }

  /// <summary>
  /// Scrolls for a turn of the wheel: the vertical bar first, the most common use, the horizontal one when only that
  /// shows; <see langword="false"/> when no bar does and the turn is somebody else's. A turn at the end of the content
  /// is taken too, as in Windows Forms, so a container around this one does not start moving there.
  /// </summary>
  public bool Wheel(int delta, int step) {
    this.Measure(out _, out var horizontal, out var vertical, out _);
    if (!horizontal && !vertical)
      return false;

    var distance = Math.Sign(delta) * step;
    var type = delta > 0 ? ScrollEventType.SmallDecrement : ScrollEventType.SmallIncrement;
    if (vertical)
      this.ScrollBy(this.Offset.X, this.Offset.Y - distance, type);
    else
      this.ScrollBy(this.Offset.X - distance, this.Offset.Y, type);

    return true;
  }

  /// <summary>
  /// The children, the margin or the size changed: keeps the offset inside the content and, when the
  /// viewport changed, places the child peers again (they were trimmed to the old one).
  /// </summary>
  public void Refresh(bool force = false) {
    this.Measure(out var extent, out var horizontal, out var vertical, out var viewport);
    var clamped = new Point(
        Math.Clamp(this.Offset.X, 0, Math.Max(0, extent.Width - viewport.Width)),
        Math.Clamp(this.Offset.Y, 0, Math.Max(0, extent.Height - viewport.Height)));
    var changed = force
        || clamped != this.Offset
        || horizontal != _appliedHorizontal
        || vertical != _appliedVertical
        || viewport != _appliedViewport;
    if (!changed)
      return;

    var moved = this.SetOffset(clamped);
    _appliedHorizontal = horizontal;
    _appliedVertical = vertical;
    _appliedViewport = viewport;
    this.PlaceChildren(viewport);
    _callbacks.OnScrollChanged();
    if (moved)
      _host.RaiseChildrenMoved();
  }

  /// <summary>Takes an offset a manual bar was given and refreshes whatever moved with it.</summary>
  public void MoveTo(Point offset) {
    var moved = this.SetOffset(offset);
    this.Refresh(force: true);
    if (moved)
      _host.RaiseChildrenMoved();
  }

  /// <summary>Re-pushes every child peer against one held viewport.</summary>
  private void PlaceChildren(Size viewport) {
    if (_host.ChildrenOrNull is not { Count: > 0 } children)
      return;

    this.PassViewport = viewport;
    try {
      for (var i = 0; i < children.Count; ++i)
        children[i].PushPeerBounds();
    } finally {
      this.PassViewport = null;
    }
  }

  /// <summary>The offset the application's manual bars ask for once auto-scroll is off.</summary>
  private Point ManualOffset() => new(
      this.Horizontal is { StoredVisible: true } h ? h.StoredValue : 0,
      this.Vertical is { StoredVisible: true } v ? v.StoredValue : 0);

  /// <summary>
  /// Scrolls a descendant into view (Windows Forms' <c>ScrollControlIntoView</c>): only with
  /// auto-scroll on, a bar showing and a non-empty client, and through the container's own
  /// <c>ScrollToControl</c>. Raises Scroll as a <see cref="ScrollEventType.ThumbPosition"/> jump.
  /// </summary>
  public void ScrollControlIntoView(Control? activeControl) {
    if (activeControl is null || !_autoScroll || !_host.IsAncestorOf(activeControl) || ReferenceEquals(activeControl, _host))
      return;

    this.Measure(out _, out var horizontal, out var vertical, out var viewport);
    if (!(horizontal || vertical) || viewport.Width <= 0 || viewport.Height <= 0)
      return;

    var location = _callbacks.ScrollToControl(activeControl);
    this.ScrollBy(-location.X, -location.Y, ScrollEventType.ThumbPosition, byUser: false);
  }

  /// <summary>
  /// Where the content has to sit for <paramref name="activeControl"/> to be in view, as the display
  /// location Windows Forms' <c>ScrollToControl</c> returns: the negated offset. The control's own
  /// <see cref="Control.AutoScrollOffset"/> is added last.
  /// </summary>
  public Point ScrollToControl(Control activeControl) {
    var viewport = this.Viewport;
    var displayX = -this.Offset.X;
    var displayY = -this.Offset.Y;
    var xMargin = this.Margin.Width;
    var yMargin = this.Margin.Height;
    var bounds = this.VisibleBoundsOf(activeControl);

    var xCalc = displayX;
    if (bounds.X < xMargin)
      xCalc = displayX + xMargin - bounds.X;
    else if (bounds.Right + xMargin > viewport.Width) {
      xCalc = viewport.Width - (bounds.Right + xMargin - displayX);
      if (bounds.X + xCalc - displayX < xMargin)
        xCalc = displayX + xMargin - bounds.X;
    }

    var yCalc = displayY;
    if (bounds.Y < yMargin)
      yCalc = displayY + yMargin - bounds.Y;
    else if (bounds.Bottom + yMargin > viewport.Height) {
      yCalc = viewport.Height - (bounds.Bottom + yMargin - displayY);
      if (bounds.Y + yCalc - displayY < yMargin)
        yCalc = displayY + yMargin - bounds.Y;
    }

    var extra = activeControl.AutoScrollOffset;
    return new(xCalc + extra.X, yCalc + extra.Y);
  }

  /// <summary>A descendant's rectangle in the container's client area: its bounds moved through every container in between.</summary>
  private Rectangle VisibleBoundsOf(Control descendant) {
    var bounds = descendant.Bounds;
    for (var parent = descendant.Parent; parent is not null && !ReferenceEquals(parent, _host); parent = parent.Parent)
      bounds.Offset(parent.Left, parent.Top);

    return bounds;
  }
}
