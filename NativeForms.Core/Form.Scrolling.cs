using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// The form's half of Windows Forms' ScrollableControl (#439). The engine is the one Panel uses
// (ScrollState); the bars are a VScrollBar and an HScrollBar the form owns outside its Controls, so
// they are platform widgets wherever the backend offers one and owner-drawn in the theme elsewhere,
// and they exist only once the form scrolls.
public partial class Form : IScrollHost {
  private ScrollState? _scroller;
  private HScrollBar? _horizontalBar;
  private VScrollBar? _verticalBar;

  /// <inheritdoc/>
  internal override ScrollState? Scroller => _scroller;

  private ScrollState EnsureScroller() => _scroller ??= new(this, this);

  /// <summary>Whether scrolling is on: auto-scroll, or a bar the application showed through <see cref="HorizontalScroll"/>/<see cref="VerticalScroll"/>.</summary>
  private bool IsScrolling => _scroller is { } scroller && (scroller.AutoScroll || scroller.Horizontal is { StoredVisible: true } || scroller.Vertical is { StoredVisible: true });

  /// <summary>
  /// Whether the form scrolls children that overflow its client area: scroll bars appear at the right
  /// and bottom edges while they do, and moving focus onto a child out of view scrolls it in.
  /// Turning it off snaps the scroll offset back to zero.
  /// </summary>
  public bool AutoScroll {
    get => _scroller?.AutoScroll ?? false;
    set {
      if (value == this.AutoScroll)
        return;

      this.EnsureScroller().AutoScroll = value;
      this.PerformLayout(this, nameof(this.AutoScroll));
    }
  }

  /// <summary>The room kept between the children and the far edges of the scrolled content. Only counts while <see cref="AutoScroll"/> is on.</summary>
  /// <exception cref="ArgumentOutOfRangeException">A component is negative.</exception>
  public Size AutoScrollMargin {
    get => _scroller?.Margin ?? Size.Empty;
    set {
      if (value.Width < 0 || value.Height < 0)
        throw new ArgumentOutOfRangeException(nameof(value), value, "AutoScrollMargin cannot be negative.");

      this.SetAutoScrollMargin(value.Width, value.Height);
    }
  }

  /// <summary>The least size the scrolled content has, however small the children are. Setting a new value turns <see cref="AutoScroll"/> on.</summary>
  public Size AutoScrollMinSize {
    get => _scroller?.MinSize ?? Size.Empty;
    set {
      if (value == this.AutoScrollMinSize)
        return;

      this.EnsureScroller().MinSize = value;
      this.AutoScroll = true;
      _scroller!.Refresh(force: true);
      this.PerformLayout(this, nameof(this.AutoScrollMinSize));
    }
  }

  /// <summary>The scroll offset, negated as in Windows Forms: a form scrolled 10px down reports (0, -10). Assigning accepts either sign.</summary>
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

  /// <summary>The form's <see cref="Control.Padding"/> edge by edge — the older Windows Forms spelling. Each read returns a fresh view.</summary>
  [DesignerBrowsable(false)]
  public DockPaddingEdges DockPadding => new(this);

  /// <summary>
  /// Raised when the user scrolls the form's bars and when focus or <see cref="ScrollControlIntoView"/>
  /// scrolls a child into view; once per axis that moved. Assigning <see cref="AutoScrollPosition"/> does not raise it.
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
  }

  /// <summary>Scrolls so <paramref name="activeControl"/>, a descendant, is in view — nothing when <see cref="AutoScroll"/> is off or no bar shows.</summary>
  public void ScrollControlIntoView(Control? activeControl) => _scroller?.ScrollControlIntoView(activeControl);

  /// <summary>
  /// Where the content has to sit for <paramref name="activeControl"/> to be in view: the
  /// <see cref="AutoScrollPosition"/> to scroll to. Override to change what bringing a control into
  /// view does — returning <see cref="AutoScrollPosition"/> keeps the form where it is.
  /// </summary>
  protected virtual Point ScrollToControl(Control activeControl) {
    ArgumentNullException.ThrowIfNull(activeControl);
    return _scroller?.ScrollToControl(activeControl) ?? Point.Empty;
  }

  /// <summary>Scrolls so the content's top-left corner sits at (<paramref name="x"/>, <paramref name="y"/>): zero or negative, as <see cref="AutoScrollPosition"/> reads.</summary>
  protected void SetDisplayRectLocation(int x, int y) => this.EnsureScroller().ScrollTo(-Math.Min(0, x), -Math.Min(0, y));

  /// <summary>
  /// The client rectangle available to content, with the band of each visible scroll bar taken out,
  /// so docked and anchored children are never laid out underneath one. Its corner follows
  /// <see cref="AutoScrollPosition"/>, as the children do. An MDI child starts from the area inside its
  /// caption and frame.
  /// </summary>
  public override Rectangle DisplayRectangle {
    get {
      var display = this.MdiDisplayRectangle ?? base.DisplayRectangle;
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

  /// <summary>A child's peer is trimmed to the viewport; the form's own bars sit where they are.
  /// Inside an MDI container both move past the child's caption and frame.</summary>
  private protected override Rectangle GetChildPeerBounds(Control child)
      => this.OffsetIntoMdiFrame(!this.IsScrolling || ReferenceEquals(child, _horizontalBar) || ReferenceEquals(child, _verticalBar)
          ? child.Bounds
          : _scroller!.MapChild(child.Bounds));

  /// <summary>The theme the bars take their thickness from.</summary>
  private ITheme ScrollTheme => this.Backend is { } backend ? this.ThemeFor(backend) : this.InheritedThemeOverride ?? DefaultTheme.Instance;

  int IScrollHost.ScrollBarSize => this.ScrollTheme.ScrollBarSize;

  bool IScrollHost.UsesDefaultLayout => true;

  void IScrollHost.OnScrollChanged() {
    this.SyncScrollBars();
    if (this.BackgroundImage is not null)
      this.PushBackgroundImageArea();
  }

  void IScrollHost.RaiseScroll(ScrollEventType type, int oldValue, int newValue, ScrollOrientation orientation) {
    if (this.GetHandler(ScrollState.ScrollEvent) is not null || this.GetType() != typeof(Form))
      this.OnScroll(new(type, oldValue, newValue, orientation));
  }

  Point IScrollHost.ScrollToControl(Control activeControl) => this.ScrollToControl(activeControl);

  /// <summary>Scrolls every auto-scrolling container around <paramref name="focused"/>, innermost first, so it is in view (Windows Forms' <c>ScrollActiveControlIntoView</c>).</summary>
  private void ScrollIntoViewOnFocus(Control focused) {
    for (var container = focused.Parent; container is not null; container = container.Parent) {
      if (container.Scroller is { AutoScroll: true } scroller)
        scroller.ScrollControlIntoView(focused);

      if (ReferenceEquals(container, this))
        break;
    }
  }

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

  /// <inheritdoc/>
  private protected override void OnLayout() {
    var room = this.IsScrolling ? this.DisplayRectangle.Size : default;
    base.OnLayout();

    // The children that just got their size may have brought a bar or taken one away: they are placed again beside it.
    if (this.IsScrolling && this.DisplayRectangle.Size != room)
      base.OnLayout();

    this.AdjustFormScrollbars(this.AutoScroll);
  }

  /// <inheritdoc/>
  private protected override void OnChildAdded(Control child) {
    base.OnChildAdded(child);
    if (this.IsRealized)
      this.AdjustFormScrollbars(this.AutoScroll);
  }

  /// <inheritdoc/>
  private protected override void OnChildLayoutChanged(Control child) {
    if (ReferenceEquals(child, _horizontalBar) || ReferenceEquals(child, _verticalBar))
      return; // placing a bar moves no child

    base.OnChildLayoutChanged(child);
    if (!this.IsLayingOut)
      this.AdjustFormScrollbars(this.AutoScroll); // a pass refreshes once at its end
  }

  /// <inheritdoc/>
  private protected override void OnChildVisibilityChanged(Control child) {
    base.OnChildVisibilityChanged(child);
    if (this.IsScrolling && !ReferenceEquals(child, _horizontalBar) && !ReferenceEquals(child, _verticalBar)) {
      this.PerformLayout();
      _scroller!.Refresh();
    }
  }

  /// <summary>The form realized its children: the bars go on top of them, when the form scrolls.</summary>
  private protected override void OnChildrenRealized(IContainerPeer container, IPlatformBackend backend) {
    if (this.IsScrolling)
      this.SyncScrollBars();
  }

  /// <summary>The bars' peers go with the window's.</summary>
  private protected override void OnChildrenUnrealized() {
    _horizontalBar?.DisposePeerTree();
    _verticalBar?.DisposePeerTree();
  }

  /// <summary>Places, sizes and fills the bars from the engine; makes and realizes one the first time it is needed.</summary>
  private void SyncScrollBars() {
    if (_scroller is not { } scroller)
      return;

    var scrolling = this.IsScrolling;
    scroller.Measure(out var extent, out var horizontal, out var vertical, out var viewport);
    horizontal &= scrolling;
    vertical &= scrolling;
    var size = scroller.BarSize;
    if (vertical || _verticalBar is not null) {
      var bar = _verticalBar ??= this.CreateScrollBar(new VScrollBar());
      this.SyncScrollBar(bar, vertical, new(this.Width - size, 0, size, viewport.Height), extent.Height, viewport.Height, scroller.Offset.Y, this.VerticalScroll);
    }

    if (horizontal || _horizontalBar is not null) {
      var bar = _horizontalBar ??= this.CreateScrollBar(new HScrollBar());
      this.SyncScrollBar(bar, horizontal, new(0, this.Height - size, viewport.Width, size), extent.Width, viewport.Width, scroller.Offset.X, this.HorizontalScroll);
    }
  }

  private void SyncScrollBar(ScrollBar bar, bool visible, Rectangle bounds, int extent, int viewport, int offset, ScrollProperties properties) {
    if (visible) {
      bar.Bounds = bounds;
      bar.Minimum = 0;
      bar.LargeChange = Math.Max(1, viewport);
      bar.Maximum = Math.Max(0, extent - 1);
      bar.SmallChange = Math.Max(1, properties.SmallChange);
      bar.Value = offset;
      bar.Enabled = properties.Enabled;
    }

    bar.Visible = visible;
    if (visible && bar.Peer is null && this.IsRealized)
      this.RealizeAddedChild(bar);
  }

  /// <summary>A bar of the form's own: parented to it for theme and focus, but not one of its <see cref="Control.Controls"/>.</summary>
  private T CreateScrollBar<T>(T bar) where T : ScrollBar {
    bar.TabStop = false;
    bar.Visible = false;
    bar.SetParentCore(this);
    bar.Scroll += this.OnScrollBarScroll;
    if (bar is HScrollBar)
      bar.MouseWheel += this.OnHorizontalBarWheel;
    return bar;
  }

  /// <summary>The user moved a bar: the content follows, and the form raises its own Scroll.</summary>
  private void OnScrollBarScroll(object? sender, ScrollEventArgs e) {
    if (_scroller is not { } scroller)
      return;

    var offset = scroller.Offset;
    if (e.Type == ScrollEventType.EndScroll) {
      var value = ReferenceEquals(sender, _verticalBar) ? offset.Y : offset.X;
      ((IScrollHost)this).RaiseScroll(e.Type, value, value, e.ScrollOrientation);
      return;
    }

    if (ReferenceEquals(sender, _verticalBar))
      scroller.ScrollBy(offset.X, e.NewValue, e.Type);
    else
      scroller.ScrollBy(e.NewValue, offset.Y, e.Type);
  }

  /// <summary>
  /// The wheel over the horizontal bar scrolls along it. Over the vertical one it scrolls the form, which the turn
  /// reaches from the bar as it does from any child.
  /// </summary>
  private void OnHorizontalBarWheel(object? sender, MouseEventArgs e) {
    if (_scroller is not { } scroller || e is not HandledMouseEventArgs args)
      return;

    var step = Math.Sign(e.Delta) * 3 * this.ScrollTheme.RowHeight;
    var type = e.Delta > 0 ? ScrollEventType.SmallDecrement : ScrollEventType.SmallIncrement;
    scroller.ScrollBy(scroller.Offset.X - step, scroller.Offset.Y, type);
    args.Handled = true;
  }

  /// <summary>The window, or a control with no use for it, reported a turn of the wheel.</summary>
  private void OnPeerMouseWheel(object? sender, MouseEventArgs e) => this.ReceiveWheel(e);

  /// <inheritdoc/>
  /// <remarks>The form scrolls while a bar shows, then its <see cref="Control.MouseWheel"/> handlers see the turn.</remarks>
  internal override void ReceiveWheel(MouseEventArgs e) {
    if (this.Enabled) {
      var args = new HandledMouseEventArgs(e, e.X);
      args.Handled = this.IsScrolling && _scroller!.Wheel(e.Delta, 3 * this.ScrollTheme.RowHeight);
      this.RaiseMouseWheel(args);
      if (args.Handled)
        return;
    }

    this.PassWheelOn(e);
  }
}
