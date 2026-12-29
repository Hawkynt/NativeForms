using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

/// <summary>
/// An owner-drawn toolbar: a row (or column) of <see cref="ToolStripButton"/>s (icon + optional caption,
/// hover/pressed/toggled states, command wiring), labels, separators, hosted controls and drop-down/split
/// buttons whose menus open through the shared <see cref="MenuDropDown"/> engine. When the bar is too short
/// the items that may overflow collapse behind an overflow button that opens them as a drop-down.
/// </summary>
/// <remarks>
/// <para>The layout follows Windows Forms: <see cref="ToolStripBase.LayoutStyle"/> stacks the items in a row
/// or a column with overflow, flows them into wrapping rows, or puts them in a one-column table; items with
/// <see cref="ToolStripItem.Alignment"/> <see cref="ToolStripItemAlignment.Right"/> stack from the trailing
/// edge; <see cref="ToolStripItem.Overflow"/> decides which items may leave for the overflow drop-down, which
/// takes them from the end first. The pass is converted from dotnet/winforms' <c>ToolStripSplitStackLayout</c>
/// (MIT).</para>
/// <para>Every part is painted by <see cref="ToolStripBase.Renderer"/> in the theme's colours; the item
/// geometry is computed once per layout pass and reused by painting and hit-testing.</para>
/// </remarks>
[DesignerCategory("Menus and navigation")]
public partial class ToolStrip : ToolStripBase {
  /// <inheritdoc/>
  private protected override AccessibleRole DefaultAccessibleRole => AccessibleRole.ToolBar;

  /// <summary>The horizontal padding inside a button, and the gap between its icon and caption.</summary>
  internal const int ButtonPadding = 4;

  /// <summary>The edge length of a button icon at the default <see cref="ToolStripBase.ImageScalingSize"/>.</summary>
  internal const int IconSize = 16;

  /// <summary>The pixel width of a separator item.</summary>
  internal const int SeparatorWidth = 7;

  /// <summary>The width of the arrow zone of drop-down and split buttons.</summary>
  internal const int ArrowZoneWidth = 12;

  /// <summary>The width of the overflow chevron zone at the trailing edge.</summary>
  internal const int ChevronWidth = 16;

  /// <summary>The thickness of the grip's dots column.</summary>
  internal const int GripThickness = 4;

  /// <summary>The room the grip takes beside its margin: its dots, or the 3 pixels of Windows Forms' grip with its spacing.</summary>
  private int GripExtent => this.IsWindowsForms ? 3 : GripThickness;

  private MenuDropDown? _dropDown;
  private int _hoverIndex = -1;
  private int _pressedIndex = -1;

  /// <summary>Whether the pointer is over the overflow button.</summary>
  private bool _overflowHot;

  /// <summary>The item a press armed for reordering, and where the press landed.</summary>
  private int _dragIndex = -1;
  private Point _dragOrigin;
  private bool _dragging;
  private List<ToolStripItem>? _overflow;

  /// <summary>The measured size of each item, index-aligned with <see cref="ToolStripBase.Items"/>; empty marks an
  /// unmeasured slot. Voided by the item hook, by (un)realization, by a font or image-size change, so
  /// hit-testing never re-measures text natively on every mouse move.</summary>
  private Size[]? _sizes;

  /// <summary>The theme font and image size the sizes were measured with; a different one voids them.</summary>
  private Font _measuredFont;
  private Size _measuredScaling;

  /// <summary>The geometry of the last layout pass: each item's slot and placement, the overflow button and
  /// the grip, for the size and orientation it was computed for.</summary>
  private Rectangle[]? _slots;
  private ToolStripItemPlacement[]? _placements;

  /// <summary>The slots of the pass before, read while a pass places the items, then reused by the next pass.</summary>
  private Rectangle[]? _previousSlots;

  /// <summary>The index of the item a layout pass is placing through <see cref="ToolStripItem.SetBounds"/>; -1 outside a pass.</summary>
  private int _placingIndex = -1;
  private Rectangle _overflowButton;
  private ToolStripOverflowButton? _overflowItem;
  private Rectangle _grip;
  private Size _laidOutSize;
  private bool _layoutDirty = true;
  private bool _vertical;

  /// <summary>The floating tip for the hovered item: its surface, delay timer and current state.
  /// An item owns no peer, so the bar shows the tip on its behalf — the per-item sibling of the
  /// <see cref="ToolTip"/> component, sharing its delays and popup painting.</summary>
  private HoverTip? _tip;

  /// <summary>The clock of item <see cref="ToolStripItem.MouseHover"/> events, made when a hovered item listens.</summary>
  private Timer? _hoverTimer;

  /// <summary>The render arguments every part of a paint pass reuses, made on the first paint.</summary>
  private RenderArguments? _render;

  /// <summary>Creates a toolbar holding <paramref name="items"/>, in order.</summary>
  /// <param name="items">The items; <see langword="null"/> or empty for none.</param>
  public ToolStrip(params ToolStripItem[]? items) : this() {
    if (items is { Length: > 0 })
      this.Items.AddRange(items);
  }

  /// <summary>Creates an empty toolbar, auto-sized as in Windows Forms.</summary>
  public ToolStrip() {
    this.AutoSize = true;
    this.Items.Changed += (_, _) => {
      _sizes = null;
      _layoutDirty = true;
      this.SyncHostedControls();
      this.UpdateMarquee();
      this.PerformLayout();
      this.Invalidate();
    };
  }

  /// <summary>Whether the bar currently shows the overflow button.</summary>
  public bool HasOverflow {
    get {
      this.EnsureLayout();
      return !_overflowButton.IsEmpty;
    }
  }

  /// <summary>The button the strip shows at its end while items overflow, made on first use. It is the strip's own, not
  /// one of its <see cref="ToolStripBase.Items"/>; its bounds and placement follow <see cref="HasOverflow"/>.</summary>
  public ToolStripOverflowButton OverflowButton => _overflowItem ??= new(this);

  /// <summary>The bounds of the overflow button after the last layout pass; empty when it is not shown.</summary>
  public Rectangle OverflowButtonBounds {
    get {
      this.EnsureLayout();
      return _overflowButton;
    }
  }

  /// <summary>
  /// The icons items without their own <see cref="ToolStripItem.ImageList"/> take their
  /// <see cref="ToolStripItem.ImageIndex"/>/<see cref="ToolStripItem.ImageKey"/> from, as in Windows Forms,
  /// or <see langword="null"/>. Kept on <see cref="ToolStripBase.Items"/>, so the strip carries no extra field.
  /// </summary>
  public ImageList? ImageList {
    get => this.Items.ImageList;
    set {
      this.BindImageListAnimation(this.Items.ImageList, value);
      this.Items.ImageList = value;
    }
  }


  /// <summary>The bounds of the grip after the last layout pass; empty while <see cref="ToolStripBase.GripStyle"/> hides it.</summary>
  public Rectangle GripRectangle {
    get {
      this.EnsureLayout();
      return _grip;
    }
  }

  /// <summary>Which way the grip runs: across a horizontal strip (vertical dots), along a vertical one.</summary>
  public ToolStripGripDisplayStyle GripDisplayStyle => this.IsVertical ? ToolStripGripDisplayStyle.Horizontal : ToolStripGripDisplayStyle.Vertical;

  /// <summary>Whether the user is dragging an item to reorder it right now.</summary>
  public bool IsCurrentlyDragging => _dragging;

  /// <summary>The items the last layout put on the strip itself, in order; the overflowed and hidden ones are not among them.</summary>
  public IReadOnlyList<ToolStripItem> DisplayedItems {
    get {
      this.EnsureLayout();
      var shown = new List<ToolStripItem>();
      var placements = _placements!;
      for (var i = 0; i < placements.Length; ++i)
        if (placements[i] == ToolStripItemPlacement.Main)
          shown.Add(this.Items[i]);

      return shown;
    }
  }

  /// <summary>Whether the items run down a column rather than along a row, by <see cref="ToolStripBase.LayoutStyle"/>
  /// (and, for <see cref="ToolStripLayoutStyle.StackWithOverflow"/>, by docking left or right).</summary>
  /// <remarks>A stacking strip in a vertical <see cref="ToolStripPanel"/> runs down a column.</remarks>
  public bool IsVertical => this.LayoutStyle switch {
    ToolStripLayoutStyle.VerticalStackWithOverflow or ToolStripLayoutStyle.Table => true,
    ToolStripLayoutStyle.StackWithOverflow => this.Parent is ToolStripPanel panel ? panel.Orientation == Orientation.Vertical : this.Dock is DockStyle.Left or DockStyle.Right,
    _ => false,
  };

  /// <summary>In a <see cref="ToolStripPanel"/> the grip moves the strip, so it shows there by default.</summary>
  private protected override ToolStripGripStyle DefaultGripStyle => this.Parent is ToolStripPanel ? ToolStripGripStyle.Visible : ToolStripGripStyle.Hidden;

  /// <summary>Joining or leaving a panel turns the strip and shows or hides its default grip.</summary>
  protected override void OnParentChanged(EventArgs e) {
    if (_raft?.Strip == this && this.Parent is not ToolStripPanel)
      _raft = null; // taken out of its panel mid-drag: nothing left to move
    if (_gripCursor == this)
      _gripCursor = null;

    this.OnPanelOrientationChanged();
    base.OnParentChanged(e);
  }

  /// <summary>The strip's panel turned, or the strip joined or left one: it measures and lays its items out anew.</summary>
  internal void OnPanelOrientationChanged() {
    _sizes = null;
    _layoutDirty = true;
    this.PerformLayout();
    this.Invalidate();
  }

  /// <summary>
  /// The size the strip takes in a <see cref="ToolStripPanel"/> row, as (length along the row, thickness across it):
  /// its grip and every item that is not always in the overflow end to end (and the overflow button when one is), as
  /// thick as one row of items (a column as wide as the widest item) while auto-sized, else as thick as it is.
  /// </summary>
  internal Size PanelSize() {
    this.EnsureLayout();
    var vertical = _vertical;
    var length = 0;
    var across = 0;
    var always = false;
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      if (!item.Available)
        continue;

      if (item.Overflow == ToolStripItemOverflow.Always) {
        always = true;
        continue;
      }

      var size = this.ItemPreferredSize(i, item);
      var margin = item.Margin;
      length += vertical ? size.Height + margin.Vertical : size.Width + margin.Horizontal;
      across = Math.Max(across, vertical ? size.Width + margin.Horizontal : size.Height + margin.Vertical);
    }

    if (always && this.CanOverflow)
      length += ChevronWidth;
    if (this.GripStyle == ToolStripGripStyle.Visible)
      length += this.GripExtent + (vertical ? this.GripMargin.Vertical : this.GripMargin.Horizontal);

    var border = 2 * this.BorderWidth;
    var padding = this.Padding;
    length = Math.Max(length, ChevronWidth) + border + (vertical ? padding.Vertical : padding.Horizontal);
    var beside = border + (vertical ? padding.Horizontal : padding.Vertical);
    var row = Math.Max(this.ImageScalingSize.Height, this.Backend?.MeasureText("Ag", this.Theme.DefaultFont).Height ?? 0) + (2 * ButtonPadding) + 1;
    var thickness = !this.AutoSize ? (vertical ? this.Width : this.Height)
        : vertical ? Math.Max(across, this.ImageScalingSize.Width + (2 * ButtonPadding) + 1) + beside
        : Math.Max(row, across) + beside;
    return new(length, thickness);
  }

  /// <summary>
  /// The border around the bar: none (the default), a line, or a two-pixel sunken edge. The items, the grip and the
  /// overflow button keep inside it, and an auto-sized bar grows by it.
  /// </summary>
  public BorderStyle BorderStyle {
    get => this.StripBorder;
    set {
      if (value is < BorderStyle.None or > BorderStyle.Fixed3D)
        throw new ArgumentOutOfRangeException(nameof(value), value, "Not a BorderStyle value.");

      if (value == this.BorderStyle)
        return;

      this.StripBorder = value;
      this.OnStripLayoutChanged();
      this.GrowToContentHeight();
    }
  }

  /// <summary>The pixels <see cref="BorderStyle"/> takes from each side.</summary>
  private int BorderWidth => this.StripBorder switch {
    BorderStyle.FixedSingle => 1,
    BorderStyle.Fixed3D => 2,
    _ => 0,
  };

  /// <summary>The Windows Forms default of 100×25.</summary>
  protected override Size DefaultSize => new(100, 25);

  /// <inheritdoc cref="Control.AutoSize"/>
  /// <remarks>On by default, as in Windows Forms: the bar grows to one row of items (the taller of an icon and a text line, plus the button padding); off, it keeps the height it is given.</remarks>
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

  /// <summary>The strip grows to its row of items itself, on realization and on theme and font
  /// changes; the container's auto-size pass leaves it alone.</summary>
  internal override bool SizesItself => true;

  /// <inheritdoc/>
  private protected override void OnAutoSizeSwitched() => this.GrowToContentHeight();

  /// <inheritdoc/>
  private protected override bool DefaultCanOverflow => true;

  /// <inheritdoc/>
  protected override bool DefaultShowItemToolTips => true;

  /// <inheritdoc/>
  private protected override bool DefaultStretch => false;

  /// <inheritdoc/>
  private protected override ToolStripLayoutStyle DefaultLayoutStyle => ToolStripLayoutStyle.StackWithOverflow;

  /// <summary>One row of items: an icon or a text line, whichever is taller, plus the button
  /// padding above and below, the bottom border and the strip's padding.</summary>
  private protected override int MinimumContentHeight {
    get {
      if (!this.AutoSize)
        return 0;

      var line = this.Backend?.MeasureText("Ag", this.Theme.DefaultFont).Height ?? 0;
      var around = this.RowPadding + (this.IsWindowsForms ? this.RowMargin(3) : 1);
      return Math.Max(this.ImageScalingSize.Height, line) + around + (2 * this.BorderWidth) + this.Padding.Vertical;
    }
  }

  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    _sizes = null; // measurements now come from the live backend
    _layoutDirty = true;
    this.SyncHostedControls();
    this.UpdateMarquee();

    // Item sizes are measured through the backend, which exists only now: the hosts move into their
    // real slots before the form is shown rather than on its first paint.
    this.PerformLayout();
  }

  /// <summary>A new font measures the items anew, which moves the hosts behind them.</summary>
  private protected override void OnAppearanceChanged() {
    base.OnAppearanceChanged();
    _sizes = null; // a separator of a vertical strip is as wide as the padding leaves it
    _layoutDirty = true;
    this.PerformLayout();
  }

  /// <summary>So does a new theme, whose default font the items are measured in.</summary>
  private protected override void OnThemeChanged() {
    base.OnThemeChanged();
    _layoutDirty = true;
    this.PerformLayout();
  }

  /// <inheritdoc/>
  private protected override void OnStripLayoutChanged() {
    _sizes = null;
    _layoutDirty = true;
    base.OnStripLayoutChanged();
  }

  /// <summary>
  /// Computes the item geometry and then puts each hosted control into its item slot. This is the only
  /// place a hosted control is moved. The pass runs under <see cref="Control.PerformLayout()"/>'s re-entry
  /// guard, so a hosted control that answers its new bounds by resizing itself cannot start another pass
  /// from inside this one: it keeps the size it chose, and the bar does not fight it on every paint (#459).
  /// </summary>
  private protected override void LayoutItems() {
    _layoutDirty = true;
    this.EnsureLayout();
    if (this.Items.Count > 0)
      this.PlaceHostedControls();
  }

  /// <summary>Parents any hosted control that is not yet a child of this bar into it.</summary>
  private void SyncHostedControls() {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i] is ToolStripControlHost host && !ReferenceEquals(host.Control.Parent, this))
        this.Controls.Add(host.Control);
  }

  /// <summary>The host item a child control belongs to, or <see langword="null"/> when the control
  /// was parented some other way.</summary>
  private ToolStripControlHost? FindHost(Control child) {
    for (var i = 0; i < this.Items.Count; ++i)
      if (this.Items[i] is ToolStripControlHost host && ReferenceEquals(host.Control, child))
        return host;

    return null;
  }

  /// <summary>A hosted control is on screen only where the layout placed it — not while its item is
  /// in the overflow — combined with its own visibility flag.</summary>
  private protected override bool GetChildPeerVisible(Control child)
      => this.FindHost(child) is { } host ? host.Placed && child.IsVisibleLocal : child.IsVisibleLocal;

  /// <summary>Positions each hosted control in its item slot and vetoes the peer of any host not on the
  /// strip, pushing the veto only when a host's placement actually flips.</summary>
  private void PlaceHostedControls() {
    var slots = _slots!;
    var placements = _placements!;
    for (var i = 0; i < this.Items.Count; ++i) {
      if (this.Items[i] is not ToolStripControlHost host)
        continue;

      var placed = placements[i] == ToolStripItemPlacement.Main;
      if (placed) {
        var slot = slots[i];
        host.PlaceControl(new Rectangle(
            slot.X + ButtonPadding,
            slot.Y + 2,
            Math.Max(0, slot.Width - (2 * ButtonPadding)),
            Math.Max(0, slot.Height - 4)));
      }

      if (host.Placed != placed) {
        host.Placed = placed;
        host.Control.PushPeerVisibleTree();
      }
    }
  }

  private protected override void OnUnrealized() {
    base.OnUnrealized();
    _dropDown?.CloseAll();
    _dropDown = null;
    _sizes = null;
    _layoutDirty = true;
    _tip?.Dispose();
    _tip = null;
    _hoverTimer?.Dispose();
    _hoverTimer = null;
    _marquee?.Dispose();
    _marquee = null;
  }

  /// <summary>The clock of the marquee gauges, created only once one sweeps on a realized bar.</summary>
  private StripMarquee? _marquee;

  /// <summary>Starts, retunes or stops the marquee clock to match the items.</summary>
  private void UpdateMarquee() {
    if (_marquee is null) {
      if (this.Backend is null || !StripMarquee.Needed(this.Items))
        return;

      _marquee = new(this, this.Items);
    }

    _marquee.Update();
  }

  /// <summary>The lazily created drop-down engine shared by drop-down buttons and the overflow button, with
  /// its owning window refreshed on every access so each cascade is anchored to the current form.</summary>
  private MenuDropDown Engine {
    get {
      var engine = _dropDown ??= new(this.Backend!, this.Theme);
      engine.Owner = this.OwnerWindowPeer;
      return engine;
    }
  }

  // --- The strip's side of the item state ------------------------------------------------------

  /// <inheritdoc/>
  internal override ToolStripItem? SelectedItem => _hoverIndex >= 0 && _hoverIndex < this.Items.Count ? this.Items[_hoverIndex] : null;

  /// <inheritdoc/>
  internal override ToolStripItem? PressedItem => _pressedIndex >= 0 && _pressedIndex < this.Items.Count ? this.Items[_pressedIndex] : null;

  /// <inheritdoc/>
  internal override Rectangle ItemBounds(ToolStripItem item) {
    if (ReferenceEquals(item, _overflowItem)) {
      this.EnsureLayout();
      return _overflowButton;
    }

    var index = this.Items.IndexOf(item);
    if (index < 0)
      return Rectangle.Empty;

    this.EnsureLayout();
    return _placements![index] == ToolStripItemPlacement.Main ? _slots![index] : Rectangle.Empty;
  }

  /// <inheritdoc/>
  internal override void SelectItem(ToolStripItem item) {
    var index = this.Items.IndexOf(item);
    if (index < 0 || index == _hoverIndex || !item.Available)
      return;

    var old = this.SelectedItem;
    _hoverIndex = index;
    old?.RaiseSelectedChanged();
    item.RaiseSelectedChanged();
    this.Invalidate();
  }

  /// <inheritdoc/>
  internal override Size PreferredSizeOf(ToolStripItem item) {
    var index = this.Items.IndexOf(item);
    return index < 0 ? item.Size : this.ItemPreferredSize(index, item);
  }

  /// <inheritdoc/>
  internal override ToolStripItemPlacement ItemPlacement(ToolStripItem item) {
    if (ReferenceEquals(item, _overflowItem))
      return this.HasOverflow ? ToolStripItemPlacement.Main : ToolStripItemPlacement.None;

    var index = this.Items.IndexOf(item);
    if (index < 0)
      return ToolStripItemPlacement.None;

    this.EnsureLayout();
    return _placements![index];
  }

  // --- Layout ----------------------------------------------------------------------------------

  /// <summary>Recomputes the geometry when an item, a setting or the size changed since the last pass.</summary>
  private void EnsureLayout() {
    var count = this.Items.Count;
    var size = this.Size;
    var vertical = this.IsVertical;
    if (!_layoutDirty && _slots is { } current && current.Length == count && _laidOutSize == size && _vertical == vertical)
      return;

    if (_vertical != vertical)
      _sizes = null; // separators measure across the strip's run

    // Two slot arrays take turns: the last pass's slots stay readable while the new ones are placed, so a moved
    // slot is told to its item without copying.
    var previous = _slots is { } p && p.Length == count ? p : null;
    var slots = _previousSlots is { } spare && spare.Length == count && !ReferenceEquals(spare, previous) ? spare : new Rectangle[count];
    var placements = _placements is { } q && q.Length == count ? q : new ToolStripItemPlacement[count];

    _slots = slots;
    _placements = placements;
    _laidOutSize = size;
    _vertical = vertical;
    _layoutDirty = false;
    this.ComputeLayout(slots, placements);

    // Each item on the strip is placed through its SetBounds, which an override may adjust.
    _previousSlots = previous;
    try {
      for (var i = 0; i < count && ReferenceEquals(_slots, slots); ++i) {
        if (placements[i] != ToolStripItemPlacement.Main)
          continue;

        _placingIndex = i;
        this.Items[i].SetBounds(slots[i]);
      }
    } finally {
      _placingIndex = -1;
      _previousSlots = previous ?? _previousSlots;
    }

    if (ReferenceEquals(_slots, slots))
      this.SetDisplayedItems();
  }

  /// <summary>
  /// Called after each layout pass, once the pass decided which items show on the strip and which overflow:
  /// <see cref="DisplayedItems"/> and <see cref="ToolStripItem.Placement"/> read that outcome. Override to follow it;
  /// the base does nothing.
  /// </summary>
  protected virtual void SetDisplayedItems() { }

  /// <summary>The area the items share: the strip's client area less the border, the padding, the grip and its margin.</summary>
  protected internal override Size MaxItemSize => this.DisplayArea(this.IsVertical, out _).Size;

  /// <inheritdoc/>
  internal override bool PlaceItem(ToolStripItem item, Rectangle bounds, out Rectangle previous) {
    previous = Rectangle.Empty;
    var placing = _placingIndex >= 0;
    var index = placing && _placingIndex < this.Items.Count && ReferenceEquals(this.Items[_placingIndex], item) ? _placingIndex : this.Items.IndexOf(item);
    if (index < 0)
      return false;

    if (!placing)
      this.EnsureLayout();
    if (_placements![index] != ToolStripItemPlacement.Main)
      return false;

    // In a pass the slot it had is the last pass's (none for the first pass, which tells nobody); from code, the current one.
    previous = placing ? _previousSlots is { } before ? before[index] : bounds : _slots![index];
    _slots![index] = bounds;
    if (!placing)
      this.Invalidate();

    return true;
  }

  /// <summary>The area the items share: the client area less the border, the padding, the grip and its margin.</summary>
  private Rectangle DisplayArea(bool vertical, out Rectangle grip) {
    var border = this.BorderWidth;
    var padding = this.Padding;
    var area = new Rectangle(
        border + padding.Left,
        border + padding.Top,
        Math.Max(0, this.Width - (2 * border) - padding.Horizontal),
        Math.Max(0, this.Height - (2 * border) - padding.Vertical));
    grip = Rectangle.Empty;
    if (this.GripStyle != ToolStripGripStyle.Visible)
      return area;

    var margin = this.GripMargin;
    if (vertical) {
      grip = new(area.X + margin.Left, area.Y + margin.Top, Math.Max(0, area.Width - margin.Horizontal), this.GripExtent);
      var used = margin.Vertical + this.GripExtent;
      return new(area.X, area.Y + used, area.Width, Math.Max(0, area.Height - used));
    }

    grip = new(area.X + margin.Left, area.Y + margin.Top, this.GripExtent, Math.Max(0, area.Height - margin.Vertical));
    var width = margin.Horizontal + this.GripExtent;
    return new(area.X + width, area.Y, Math.Max(0, area.Width - width), area.Height);
  }

  /// <summary>Lays the items out by <see cref="ToolStripBase.LayoutStyle"/> into <paramref name="slots"/> and <paramref name="placements"/>.</summary>
  private void ComputeLayout(Rectangle[] slots, ToolStripItemPlacement[] placements) {
    var vertical = _vertical;
    var display = this.DisplayArea(vertical, out _grip);
    _overflowButton = Rectangle.Empty;
    for (var i = 0; i < slots.Length; ++i) {
      slots[i] = Rectangle.Empty;
      placements[i] = ToolStripItemPlacement.None;
    }

    switch (this.LayoutStyle) {
      case ToolStripLayoutStyle.Flow:
        this.LayoutFlow(display, slots, placements);
        return;

      case ToolStripLayoutStyle.Table:
        this.LayoutTable(display, slots, placements);
        return;

      default:
        this.LayoutStack(display, vertical, slots, placements);
        return;
    }
  }

  /// <summary>
  /// The stack with overflow (dotnet/winforms <c>ToolStripSplitStackLayout</c>, MIT). A forward walk adds up
  /// the items; whenever they no longer fit, a backward walk sends the last items that may overflow to the
  /// overflow drop-down — making room for the overflow button on the first — until they fit. Then the
  /// overflow button goes to the trailing edge, leading items stack from the leading edge and trailing
  /// (<see cref="ToolStripItemAlignment.Right"/>) items from the trailing edge, first one outermost; an item
  /// that starts outside the strip or runs into the other group is not shown.
  /// </summary>
  private void LayoutStack(Rectangle display, bool vertical, Rectangle[] slots, ToolStripItemPlacement[] placements) {
    var count = this.Items.Count;
    var length = vertical ? display.Height : display.Width;
    var canOverflow = this.CanOverflow;
    var overflowRequired = false;

    for (var i = 0; i < count; ++i) {
      var item = this.Items[i];
      if (!item.Available)
        continue;

      if (item.Overflow == ToolStripItemOverflow.Always) {
        placements[i] = canOverflow ? ToolStripItemPlacement.Overflow : ToolStripItemPlacement.None;
        overflowRequired |= canOverflow;
      } else
        placements[i] = ToolStripItemPlacement.Main;
    }

    if (canOverflow) {
      var current = 0;
      var back = count;
      for (var forward = 0; forward < count; ++forward) {
        var item = this.Items[forward];
        if (placements[forward] != ToolStripItemPlacement.Main)
          continue;

        current += this.Extent(forward, item, vertical);
        var reserve = overflowRequired ? ChevronWidth : 0;
        if (current <= length - reserve)
          continue;

        // Send items to the overflow from the end until the walked part fits again.
        var needed = current + reserve - length;
        var freed = 0;
        while (--back >= 0) {
          var candidate = this.Items[back];
          if (!candidate.Available || candidate.Overflow != ToolStripItemOverflow.AsNeeded || placements[back] != ToolStripItemPlacement.Main)
            continue;

          if (back <= forward)
            freed += this.Extent(back, candidate, vertical);

          placements[back] = ToolStripItemPlacement.Overflow;
          if (!overflowRequired) {
            needed += ChevronWidth;
            overflowRequired = true;
          }

          if (freed > needed)
            break;
        }

        current -= freed;
      }
    }

    var needOverflow = canOverflow && overflowRequired;
    var lead = vertical ? display.Top : display.Left;
    var trail = vertical ? display.Bottom : display.Right;
    if (needOverflow) {
      _overflowButton = vertical
          ? new(display.X, display.Bottom - ChevronWidth, display.Width, ChevronWidth)
          : new(display.Right - ChevronWidth, display.Y, ChevronWidth, display.Height);
      trail -= ChevronWidth;
    }

    // An item is shown when it starts inside the strip and does not run into the items of the other end.
    var end = vertical ? display.Bottom : display.Right;
    var leadEnd = lead;
    var trailStart = trail;
    var hasLead = false;
    var hasTrail = false;
    for (var i = 0; i < count; ++i) {
      if (placements[i] != ToolStripItemPlacement.Main)
        continue;

      var item = this.Items[i];
      var margin = item.Margin;
      var size = this.ItemPreferredSize(i, item);
      var trailing = item.Alignment == ToolStripItemAlignment.Right;
      var (before, along, after) = vertical ? (margin.Top, size.Height, margin.Bottom) : (margin.Left, size.Width, margin.Right);
      var start = trailing ? trailStart - after - along : leadEnd + before;
      var collides = trailing ? hasLead && start < leadEnd : hasTrail && start + along > trailStart;
      if (start < lead || start >= end || collides) {
        placements[i] = ToolStripItemPlacement.None;
        continue;
      }

      if (trailing) {
        trailStart = start - before;
        hasTrail = true;
      } else {
        leadEnd = start + along + after;
        hasLead = true;
      }

      slots[i] = vertical
          ? new(display.X + margin.Left, start, Math.Max(0, display.Width - margin.Horizontal - (this.IsWindowsForms ? 1 : 0)), size.Height) // a pixel less there
          : new(start, display.Y + margin.Top, size.Width, Math.Max(0, display.Height - margin.Vertical));
    }

    if (!needOverflow)
      for (var i = 0; i < count; ++i)
        if (placements[i] == ToolStripItemPlacement.Overflow)
          placements[i] = ToolStripItemPlacement.None;
  }

  /// <summary>
  /// The flow: items in order along the settings' <see cref="FlowDirection"/> (left to right by default), each at
  /// its own size and offset by its margin, a new row (column, flowing top down or bottom up) when the next one
  /// would cross the edge while <see cref="FlowLayoutSettings.WrapContents"/> is on, and after an item with a flow break.
  /// </summary>
  private void LayoutFlow(Rectangle display, Rectangle[] slots, ToolStripItemPlacement[] placements) {
    var state = this.LayoutState;
    var direction = state?.FlowDirection ?? FlowDirection.LeftToRight;
    var wrap = state?.WrapContents ?? true;
    var vertical = direction is FlowDirection.TopDown or FlowDirection.BottomUp;
    var reversed = direction is FlowDirection.RightToLeft or FlowDirection.BottomUp;
    var length = vertical ? display.Height : display.Width;
    var along = 0;
    var across = 0;
    var line = 0;
    var broken = false;
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      if (!item.Available)
        continue;

      var margin = item.Margin;
      var size = this.ItemPreferredSize(i, item);
      var outer = new Size(size.Width + margin.Horizontal, size.Height + margin.Vertical);
      var extent = vertical ? outer.Height : outer.Width;
      if (along > 0 && (broken || (wrap && along + extent > length))) {
        across += line;
        along = 0;
        line = 0;
      }

      // The outer box along the flow, measured from the leading edge; mirrored for the reversed directions.
      var lead = reversed ? length - along - extent : along;
      var x = vertical ? display.Left + across : display.Left + lead;
      var y = vertical ? display.Top + lead : display.Top + across;
      slots[i] = new(x + margin.Left, y + margin.Top, size.Width, size.Height);
      placements[i] = ToolStripItemPlacement.Main;
      along += extent;
      line = Math.Max(line, vertical ? outer.Width : outer.Height);
      broken = item.StripCell?.FlowBreak ?? false;
    }
  }

  /// <summary>
  /// The table: the settings' grid, the items pinned to a cell first, then the others in order into the free cells,
  /// row by row (column by column when only <see cref="TableLayoutSettings.RowCount"/> is set and the grid grows by
  /// columns), spans included. Without counts it is one column, an item a row, as in Windows Forms. A column (row) is
  /// as wide (tall) as its absolute style, or as its widest single-span item for an auto-size or missing style; the
  /// percent styles share what is left. Each item sits in its cell's top left corner at its own size, offset by its
  /// margin.
  /// </summary>
  private void LayoutTable(Rectangle display, Rectangle[] slots, ToolStripItemPlacement[] placements) {
    var state = this.LayoutState;
    var count = this.Items.Count;
    var columnCount = state?.ColumnCount ?? 0;
    var rowCount = state?.RowCount ?? 0;
    var byColumns = columnCount == 0 && rowCount > 0 && state!.GrowStyle == TableLayoutPanelGrowStyle.AddColumns;
    var columns = Math.Max(1, columnCount);
    var rows = Math.Max(1, rowCount);

    // Place: pinned items first, then the rest into the first free cells.
    var cells = new (int Column, int Row, int ColumnSpan, int RowSpan)[count];
    var taken = new HashSet<(int, int)>();
    for (var pass = 0; pass < 2; ++pass)
      for (var i = 0; i < count; ++i) {
        var item = this.Items[i];
        if (!item.Available)
          continue;

        var cell = item.StripCell;
        var pinned = cell is { Column: >= 0, Row: >= 0 };
        if (pinned != (pass == 0))
          continue;

        var columnSpan = cell?.ColumnSpan ?? 1;
        var rowSpan = cell?.RowSpan ?? 1;
        int column, row;
        if (pinned) {
          (column, row) = (cell!.Column, cell.Row);
        } else
          (column, row) = FreeCell(taken, columns, rows, columnSpan, rowSpan, byColumns, cell?.Column ?? -1, cell?.Row ?? -1, columnCount > 0);

        for (var c = column; c < column + columnSpan; ++c)
          for (var r = row; r < row + rowSpan; ++r)
            taken.Add((c, r));

        cells[i] = (column, row, columnSpan, rowSpan);
        columns = Math.Max(columns, column + columnSpan);
        rows = Math.Max(rows, row + rowSpan);
        placements[i] = ToolStripItemPlacement.Main;
      }

    // Size the tracks.
    var widths = new int[columns];
    var heights = new int[rows];
    for (var i = 0; i < count; ++i) {
      if (placements[i] != ToolStripItemPlacement.Main)
        continue;

      var item = this.Items[i];
      var size = this.ItemPreferredSize(i, item);
      var margin = item.Margin;
      var (column, row, columnSpan, rowSpan) = cells[i];
      if (columnSpan == 1 && column < columns)
        widths[column] = Math.Max(widths[column], size.Width + margin.Horizontal);
      if (rowSpan == 1)
        heights[row] = Math.Max(heights[row], size.Height + margin.Vertical);
    }

    SizeTracks(widths, state?.ColumnStyles, display.Width);
    SizeTracks(heights, state?.RowStyles, display.Height);

    for (var i = 0; i < count; ++i) {
      if (placements[i] != ToolStripItemPlacement.Main)
        continue;

      var item = this.Items[i];
      var size = this.ItemPreferredSize(i, item);
      var margin = item.Margin;
      var (column, row, _, _) = cells[i];
      var x = display.Left;
      for (var c = 0; c < column && c < widths.Length; ++c)
        x += widths[c];
      var y = display.Top;
      for (var r = 0; r < row; ++r)
        y += heights[r];
      slots[i] = new(x + margin.Left, y + margin.Top, size.Width, size.Height);
    }
  }

  /// <summary>The first free cell an item of the given spans fits, row by row (or column by column), keeping to the
  /// column or row it was pinned to on one axis.</summary>
  private static (int Column, int Row) FreeCell(HashSet<(int, int)> taken, int columns, int rows, int columnSpan, int rowSpan, bool byColumns, int column, int row, bool fixedColumns) {
    bool Fits(int c, int r) {
      if (fixedColumns && column < 0 && c + columnSpan > columns && c > 0)
        return false;

      for (var dc = 0; dc < columnSpan; ++dc)
        for (var dr = 0; dr < rowSpan; ++dr)
          if (taken.Contains((c + dc, r + dr)))
            return false;

      return true;
    }

    if (byColumns) {
      for (var c = 0; ; ++c)
        for (var r = 0; r < Math.Max(rows, row + 1); ++r)
          if ((column < 0 || c == column) && (row < 0 || r == row) && Fits(c, r))
            return (c, r);
    }

    for (var r = 0; ; ++r)
      for (var c = 0; c < Math.Max(columns, column + 1); ++c)
        if ((column < 0 || c == column) && (row < 0 || r == row) && Fits(c, r))
          return (c, r);
  }

  /// <summary>Sizes the tracks by their styles: absolute ones as given, auto-size (and unstyled) ones as measured, and
  /// the percent ones sharing what is left of <paramref name="available"/>.</summary>
  private static void SizeTracks<TStyle>(int[] tracks, TableLayoutStyleCollection<TStyle>? styles, int available) where TStyle : TableLayoutStyle {
    if (styles is null || styles.Count == 0)
      return;

    var used = 0;
    var percent = 0f;
    for (var t = 0; t < tracks.Length; ++t) {
      if (t < styles.Count && styles[t].SizeType == SizeType.Absolute)
        tracks[t] = (int)Math.Round(Track(styles[t]));
      if (t < styles.Count && styles[t].SizeType == SizeType.Percent)
        percent += Track(styles[t]);
      else
        used += tracks[t];
    }

    if (percent <= 0)
      return;

    var left = Math.Max(0, available - used);
    for (var t = 0; t < tracks.Length && t < styles.Count; ++t)
      if (styles[t].SizeType == SizeType.Percent)
        tracks[t] = (int)(left * Track(styles[t]) / percent);
  }

  private static float Track(TableLayoutStyle style) => style switch {
    ColumnStyle column => column.Width,
    RowStyle row => row.Height,
    _ => 0,
  };

  /// <summary>How much room the item takes along the stack, its margins included.</summary>
  private int Extent(int index, ToolStripItem item, bool vertical) {
    var size = this.ItemPreferredSize(index, item);
    var margin = item.Margin;
    return vertical ? size.Height + margin.Vertical : size.Width + margin.Horizontal;
  }

  /// <summary>The pixel width of the item at <paramref name="index"/>, so a test can aim at one
  /// without restating the measuring rules.</summary>
  internal int MeasureItemWidth(int index) => this.ItemPreferredSize(index, this.Items[index]).Width;

  /// <summary>The preferred size of the item at <paramref name="index"/>, from the cache when it is
  /// warm, measured (and cached) otherwise.</summary>
  private Size ItemPreferredSize(int index, ToolStripItem item) {
    var font = this.Theme.DefaultFont;
    var scaling = this.ImageScalingSize;
    var cache = _sizes;
    if (cache is null || cache.Length != this.Items.Count || _measuredFont != font || _measuredScaling != scaling) {
      _sizes = cache = new Size[this.Items.Count];
      _measuredFont = font;
      _measuredScaling = scaling;
    }

    var size = cache[index];
    if (size.IsEmpty)
      cache[index] = size = this.MeasureItem(item);

    return size;
  }

  /// <summary>How much taller than its content a button is; with the spacing of Windows Forms as much as there.</summary>
  private int RowPadding => this.IsWindowsForms ? 6 : 2 * ButtonPadding;

  /// <summary>The height of one row of items: an image or a text line, whichever is taller, and the button padding.</summary>
  private int RowHeight(Font font) {
    var line = this.Backend?.MeasureText("Ag", font).Height ?? 0;
    return Math.Max(this.ImageScalingSize.Height, line) + this.RowPadding;
  }

  /// <summary>Measures one item: padding, image, caption and arrow zone as applicable.</summary>
  private Size MeasureItem(ToolStripItem item) {
    var vertical = _vertical;
    var font = item.Font ?? this.Theme.DefaultFont;
    if (item is ToolStripControlHost host)
      return new(host.HostWidth, this.RowHeight(font));

    if (item is ToolStripProgressBarItem gauge)
      return new(gauge.Width, this.RowHeight(font));

    if (item is ToolStripSeparator)
      return vertical ? new(Math.Max(0, this.Width - (2 * this.BorderWidth) - this.Padding.Horizontal), SeparatorWidth) : new(SeparatorWidth, this.RowHeight(font));

    var content = this.ContentSize(item, font);
    var padding = item.Padding;
    var width = !item.AutoSize && item.Size.Width > 0
        ? item.Size.Width
        : (2 * ButtonPadding) + padding.Horizontal + content.Width + ArrowWidth(item);
    var height = Math.Max(this.RowPadding + padding.Vertical + content.Height, this.RowHeight(font));
    return new(Math.Max(1, width), height);
  }

  /// <summary>The size of the image and caption block, placed by the item's <see cref="ToolStripItem.TextImageRelation"/>.</summary>
  private Size ContentSize(ToolStripItem item, Font font) {
    var image = item.ShowsImage ? item.ImageSlotSize(this.ImageScalingSize) : Size.Empty;
    var text = item.ShowsText ? this.TextSize(item, font) : Size.Empty;
    if (image.IsEmpty)
      return text;
    if (text.IsEmpty)
      return image;

    return item.TextImageRelation switch {
      TextImageRelation.ImageAboveText or TextImageRelation.TextAboveImage
          => new(Math.Max(image.Width, text.Width), image.Height + ButtonPadding + text.Height),
      TextImageRelation.Overlay => new(Math.Max(image.Width, text.Width), Math.Max(image.Height, text.Height)),
      _ => new(image.Width + ButtonPadding + text.Width, Math.Max(image.Height, text.Height)),
    };
  }

  /// <summary>The size of the item's caption, turned when it runs vertically.</summary>
  private Size TextSize(ToolStripItem item, Font font) {
    var size = this.Backend?.MeasureText(item.DisplayText, font) ?? Size.Empty;
    return item.EffectiveTextDirection is ToolStripTextDirection.Vertical90 or ToolStripTextDirection.Vertical270
        ? new(size.Height, size.Width)
        : size;
  }

  /// <summary>The width of an item's trailing arrow zone: a split button's
  /// <see cref="ToolStripSplitButton.DropDownButtonWidth"/>, none for a drop-down button whose arrow is
  /// hidden, the standard zone for every other drop-down item, and none for anything else.</summary>
  private static int ArrowWidth(ToolStripItem item) => item switch {
    ToolStripSplitButton split => split.DropDownButtonWidth,
    ToolStripDropDownButton { ShowDropDownArrow: false } => 0,
    ToolStripDropDownItem => ArrowZoneWidth,
    _ => 0,
  };

  /// <summary>
  /// Where the image and the caption of <paramref name="item"/> go in <paramref name="slot"/>: the block is
  /// placed by <see cref="ToolStripItem.TextAlign"/> (each part by its own alignment when they overlay), and
  /// a right-to-left item swaps image and text.
  /// </summary>
  private void ArrangeContent(ToolStripItem item, Rectangle slot, Font font, out Rectangle imageRect, out Rectangle textRect) {
    var padding = item.Padding;
    var area = new Rectangle(
        slot.X + ButtonPadding + padding.Left,
        slot.Y + padding.Top,
        Math.Max(0, slot.Width - (2 * ButtonPadding) - padding.Horizontal - ArrowWidth(item)),
        Math.Max(0, slot.Height - padding.Vertical));
    var image = item.ShowsImage ? item.ImageSlotSize(this.ImageScalingSize) : Size.Empty;
    var text = item.ShowsText ? this.TextSize(item, font) : Size.Empty;
    var relation = item.TextImageRelation;
    if (item.RightToLeft == RightToLeft.Yes || (item.RightToLeft == RightToLeft.Inherit && this.IsRightToLeft))
      relation = RtlLayout.Mirror(relation);

    if (relation == TextImageRelation.Overlay || image.IsEmpty || text.IsEmpty) {
      imageRect = image.IsEmpty ? Rectangle.Empty : ContentLayout.Anchor(area, image, item.ImageAlign);
      textRect = text.IsEmpty ? Rectangle.Empty : ContentLayout.Anchor(area, text, item.TextAlign);
      return;
    }

    ContentLayout.Arrange(area, image, text, relation, item.TextAlign, out imageRect, out textRect);
  }

  // --- Painting --------------------------------------------------------------------------------

  /// <summary>The render arguments one paint pass hands from part to part, made on the first paint and
  /// refilled for every part after, so painting allocates nothing.</summary>
  internal sealed class RenderArguments {
    /// <summary>The set the menu and status bars share on the painting thread; a pass reads it only while it paints.</summary>
    [ThreadStatic]
    private static RenderArguments? t_shared;

    public static RenderArguments Shared => t_shared ??= new();

    public readonly ToolStripRenderEventArgs Strip = new();
    public readonly ToolStripGripRenderEventArgs Grip = new();
    public readonly ToolStripItemRenderEventArgs Item = new();
    public readonly ToolStripItemTextRenderEventArgs Text = new();
    public readonly ToolStripItemImageRenderEventArgs Image = new();
    public readonly ToolStripSeparatorRenderEventArgs Separator = new();
    public readonly ToolStripArrowRenderEventArgs Arrow = new();

    /// <summary>The arguments of owner-drawn items, made for the first one painted.</summary>
    public DrawItemEventArgs Draw => field ??= new();
  }

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics;
    var theme = this.Theme;
    var renderer = this.Renderer;
    var args = _render ??= new();
    this.EnsureLayout();

    var strip = args.Strip;
    strip.Graphics = g;
    strip.Theme = theme;
    strip.ToolStrip = this;
    strip.AffectedBounds = new(0, 0, this.Width, this.Height);
    strip.BackColor = theme.ControlBackground;
    renderer.DrawToolStripBackground(strip);
    this.PaintBackgroundImage(g, strip.AffectedBounds, e.ClipRectangle);

    if (!_grip.IsEmpty) {
      var grip = args.Grip;
      grip.Graphics = g;
      grip.Theme = theme;
      grip.ToolStrip = this;
      grip.AffectedBounds = strip.AffectedBounds;
      grip.BackColor = strip.BackColor;
      grip.GripBounds = _grip;
      grip.GripStyle = this.GripStyle;
      grip.GripDisplayStyle = _vertical ? ToolStripGripDisplayStyle.Horizontal : ToolStripGripDisplayStyle.Vertical;
      renderer.DrawGrip(grip);
      if (this.WantsPaintGrip)
        this.OnPaintGrip(new(g, _grip));
    }

    // Hosted controls paint themselves through their own peers, in the slots the layout pass gave
    // them. Painting never moves one: on Win32 moving a child window invalidates this one, so a host
    // that resizes itself when placed would queue the next paint, which would place it again (#459).
    var slots = _slots!;
    var placements = _placements!;
    for (var i = 0; i < this.Items.Count; ++i) {
      if (placements[i] != ToolStripItemPlacement.Main)
        continue;

      var item = this.Items[i];
      this.PaintItem(g, renderer, args, item, i, slots[i]);
      if (item.WantsPaint)
        item.RaisePaint(new(g, slots[i]));
    }

    if (!_overflowButton.IsEmpty) {
      var button = this.FillItemArgs(args.Item, g, this.OverflowButton, _overflowButton);
      button.Selected = _overflowHot;
      button.Enabled = true;
      renderer.DrawOverflowButtonBackground(button);
    }

    renderer.DrawToolStripBorder(strip);
    if (this.BorderStyle is not BorderStyle.None and var border)
      ToolStripRenderer.PaintBorder(g, theme, strip.AffectedBounds, ToolStripStatusLabelBorderSides.All, border == BorderStyle.Fixed3D ? Border3DStyle.Sunken : Border3DStyle.Flat);
  }

  private ToolStripItemRenderEventArgs FillItemArgs(ToolStripItemRenderEventArgs target, IGraphics g, ToolStripItem? item, Rectangle slot) {
    target.Graphics = g;
    target.Theme = this.Theme;
    target.ToolStrip = this;
    target.Item = item;
    target.ItemBounds = slot;
    target.Selected = false;
    target.Pressed = false;
    target.Checked = false;
    target.Enabled = item?.Enabled ?? true;
    return target;
  }

  /// <summary>Paints one item in its current hover/pressed/checked state.</summary>
  private void PaintItem(IGraphics g, ToolStripRenderer renderer, RenderArguments args, ToolStripItem item, int index, Rectangle slot) {
    var theme = this.Theme;
    var background = this.FillItemArgs(args.Item, g, item, slot);
    var pressed = index == _pressedIndex;
    background.Pressed = pressed;
    background.Selected = index == _hoverIndex && item.Enabled;
    background.Checked = item is ToolStripButton { Checked: true };
    renderer.DrawItemBackground(background);
    if (item is not (ToolStripControlHost or ToolStripProgressBarItem or ToolStripSeparator))
      item.PaintBackgroundImage(g, slot, this.Backend);

    switch (item) {
      case ToolStripControlHost:
        return; // the hosted control paints itself through its own peer

      case ToolStripProgressBarItem gauge:
        gauge.PaintGauge(g, theme, new(slot.X + 2, slot.Y + 4, Math.Max(0, slot.Width - 4), Math.Max(0, slot.Height - 8)));
        return;

      case ToolStripSeparator: {
        var separator = (ToolStripSeparatorRenderEventArgs)this.FillItemArgs(args.Separator, g, item, slot);
        separator.Vertical = !_vertical;
        renderer.DrawSeparator(separator);
        return;
      }

      case ToolStripLabel label:
        renderer.DrawLabelBackground(background);
        this.PaintLabel(g, renderer, args, label, slot, background.Selected, pressed);
        return;

      case ToolStripSplitButton:
        renderer.DrawSplitButton(background);
        break;

      case ToolStripDropDownButton:
        renderer.DrawDropDownButtonBackground(background);
        break;

      default:
        renderer.DrawButtonBackground(background);
        break;
    }

    var font = item.Font ?? theme.DefaultFont;
    this.ArrangeContent(item, slot, font, out var imageRect, out var textRect);
    var textColor = renderer.TextColorFor(theme, item, pressed);
    this.PaintImage(g, renderer, args, item, imageRect, pressed ? ImageDrawState.Selected : ImageDrawState.Normal);
    this.PaintText(g, renderer, args, item, font, textColor, slot, textRect);

    var arrowWidth = ArrowWidth(item);
    if (arrowWidth > 0) {
      var arrow = (ToolStripArrowRenderEventArgs)this.FillItemArgs(args.Arrow, g, item, slot);
      arrow.ArrowRectangle = new(slot.Right - arrowWidth, slot.Y, arrowWidth, slot.Height);
      arrow.ArrowColor = textColor;
      arrow.Direction = _vertical ? ArrowDirection.Right : ArrowDirection.Down;
      renderer.DrawArrow(arrow);
    }
  }

  /// <summary>Paints an item's image in its box, resolved at the box's device size and keyed for its transparent colour.</summary>
  private void PaintImage(IGraphics g, ToolStripRenderer renderer, RenderArguments args, ToolStripItem item, Rectangle box, ImageDrawState state) {
    if (box.IsEmpty)
      return;

    var icon = item.ResolveImage(this.Backend, IconPlacement.DeviceSize(g, box.Size), this.Theme, state);
    if (icon is null)
      return;

    var image = (ToolStripItemImageRenderEventArgs)this.FillItemArgs(args.Image, g, item, box);
    image.Image = icon;
    image.ImageRectangle = box;
    renderer.DrawItemImage(image);
  }

  /// <summary>Paints an item's caption. Level text centred on the row gets the full row height, so its
  /// mnemonic underline sits where the row's other captions put theirs.</summary>
  private void PaintText(IGraphics g, ToolStripRenderer renderer, RenderArguments args, ToolStripItem item, Font font, Color color, Rectangle slot, Rectangle box) {
    if (box.IsEmpty)
      return;

    var text = (ToolStripItemTextRenderEventArgs)this.FillItemArgs(args.Text, g, item, slot);
    text.Text = item.DisplayText;
    text.TextColor = color;
    text.TextFont = font;
    text.TextDirection = item.EffectiveTextDirection;
    text.TextFormat = ToolStripItemTextRenderEventArgs.ToTextFormat(item.TextAlign, item);
    // A caption beside (or without) the icon is centred over the whole slot height, so it lines up with
    // its neighbours; one stacked above or below the icon keeps the box the arrangement gave it.
    var stacked = item.ShowsImage && item.TextImageRelation is TextImageRelation.ImageAboveText or TextImageRelation.TextAboveImage;
    text.TextRectangle = text.TextDirection == ToolStripTextDirection.Horizontal && IsMiddle(item.TextAlign) && !stacked
        ? new(box.X, slot.Y, Math.Max(box.Width, slot.Right - box.X), slot.Height)
        : box;
    renderer.DrawItemText(text);
  }

  private static bool IsMiddle(ContentAlignment alignment) => alignment is ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight;

  /// <summary>Paints a label: icon and caption with no hover or pressed fill — a link shows its state
  /// through its colour and underline instead.</summary>
  private void PaintLabel(IGraphics g, ToolStripRenderer renderer, RenderArguments args, ToolStripLabel label, Rectangle slot, bool hovered, bool pressed) {
    var font = label.Font ?? this.Theme.DefaultFont;
    this.ArrangeContent(label, slot, font, out var imageRect, out var textRect);
    this.PaintImage(g, renderer, args, label, imageRect, ImageDrawState.Normal);
    if (textRect.IsEmpty)
      return;

    if (label.EffectiveTextDirection != ToolStripTextDirection.Horizontal) {
      this.PaintText(g, renderer, args, label, font, renderer.TextColorFor(this.Theme, label, false), slot, textRect);
      return;
    }

    label.PaintCaption(g, this.Theme, new(textRect.X, slot.Y, Math.Max(textRect.Width, slot.Right - textRect.X), slot.Height), hovered, pressed && label.ActsAsLink);
  }

  // --- Input -----------------------------------------------------------------------------------

  /// <summary>
  /// Whether dragging an item along the strip reorders it (PRD §14), without the Alt key
  /// <see cref="ToolStripBase.AllowItemReorder"/> asks for. Off by default, because a toolbar whose buttons
  /// move when you brush past them is worse than one that cannot be rearranged.
  /// </summary>
  /// <remarks>
  /// The gesture users know, rather than the context menu a port had to fall back to. The item moves
  /// in <see cref="ToolStripBase.Items"/>, so the new order is the one an application saves and restores —
  /// there is no display-order indirection here as there is for grid columns, because a tool strip's
  /// order <em>is</em> its model.
  /// </remarks>
  public bool AllowUserToOrderItems { get; set; }

  /// <summary>Raised after a drag moved an item, with the index it landed on.</summary>
  public event EventHandler<int>? ItemOrderChanged;

  /// <summary>Raises <see cref="ItemOrderChanged"/>.</summary>
  protected virtual void OnItemOrderChanged(int index) => this.ItemOrderChanged?.Invoke(this, index);

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);

    // A press means the user knows what the button is; the tip has served its purpose and would
    // otherwise hang over whatever the click opens.
    this.HideToolTip();
    if (this.BeginRaft(e))
      return;

    var index = this.ItemAt(e.X, e.Y);
    if (index >= 0)
      this.RaiseItemMouse(index, e, static (item, args) => item.RaiseMouseDown(args));

    if (e.Button != MouseButtons.Left)
      return;

    if (!_overflowButton.IsEmpty && _overflowButton.Contains(e.X, e.Y)) {
      this.OpenOverflow();
      return;
    }

    if (index < 0)
      return;

    var item = this.Items[index];
    if (item is ToolStripSeparator || !item.Enabled)
      return;

    var slot = _slots![index];
    switch (item) {
      case ToolStripSplitButton split when e.X >= slot.Right - split.DropDownButtonWidth:
      case ToolStripDropDownButton:
        this.OpenItemDropDown((ToolStripDropDownItem)item, slot);
        return;

      default:
        _pressedIndex = index;
        if (this.AllowUserToOrderItems || (this.AllowItemReorder && (e.Modifiers & KeyModifiers.Alt) != 0)) {
          _dragIndex = index;
          _dragOrigin = e.Location;
        }

        this.Invalidate();
        return;
    }
  }

  /// <inheritdoc/>
  protected override void OnMouseUp(MouseEventArgs e) {
    base.OnMouseUp(e);
    if (this.EndRaft(e))
      return;

    var under = this.ItemAt(e.X, e.Y);
    var pressed = _pressedIndex;
    if (pressed >= 0)
      this.RaiseItemMouse(pressed, e, static (item, args) => item.RaiseMouseUp(args));
    else if (under >= 0)
      this.RaiseItemMouse(under, e, static (item, args) => item.RaiseMouseUp(args));

    if (pressed < 0)
      return;

    _pressedIndex = -1;
    var dragged = _dragging;
    _dragIndex = -1;
    _dragging = false;
    this.Invalidate();
    if (dragged)
      this.OnEndDrag(EventArgs.Empty);

    // A drag that moved an item is not also a click on it: the button ends up under the pointer
    // by having been dragged there, and firing its action as well would be a second gesture the
    // user never made.
    if (dragged || e.Button != MouseButtons.Left || under != pressed)
      return;

    var item = this.Items[pressed];
    if (item is ToolStripSplitButton split) {
      ClickSplitButton(split);
      return;
    }

    if (item.DoubleClickEnabled) {
      var now = Environment.TickCount64;
      var last = item.LastClickTicks;
      if (last != 0 && now - last <= DoubleClickTime) {
        item.LastClickTicks = 0; // consumed; a third click begins a fresh pair
        item.RaiseDoubleClick();
        return;
      }

      item.LastClickTicks = now;
    }

    if (item.Enabled)
      this.RaiseItemClicked(item);

    item.PerformClick();
  }

  /// <summary>
  /// A release on a split button's main zone: its button click, or — when a
  /// <see cref="ToolStripSplitButton.ButtonDoubleClick"/> handler listens and the previous click on it
  /// was a moment ago — its double click instead.
  /// </summary>
  private void ClickSplitButton(ToolStripSplitButton split) {
    var now = Environment.TickCount64;
    if (split.WantsButtonDoubleClick && split.LastButtonClickTicks != 0 && now - split.LastButtonClickTicks <= DoubleClickTime) {
      split.LastButtonClickTicks = 0; // consumed; a third click begins a fresh pair
      split.PerformButtonDoubleClick();
      return;
    }

    split.LastButtonClickTicks = now;
    this.RaiseItemClicked(split);
    split.PerformButtonClick();
  }

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    if (this.MoveRaft(e))
      return;


    if (_dragIndex >= 0 && this.DragItem(e.Location))
      return;

    (_tip ??= new(this, this.HoveredTipText)).Location = e.Location;
    var index = this.ItemAt(e.X, e.Y);
    var overflowHot = !_overflowButton.IsEmpty && _overflowButton.Contains(e.X, e.Y);
    if (overflowHot != _overflowHot) {
      _overflowHot = overflowHot;
      this.Invalidate();
    }

    if (index != _hoverIndex) {
      this.MoveHover(index);
      this.ArmToolTip();
      this.UpdateLinkCursor();
      this.Invalidate();
    }

    if (index >= 0)
      this.RaiseItemMouse(index, e, static (item, args) => item.RaiseMouseMove(args));
  }

  /// <summary>The hovered item changed: the old one hears it left, the new one that the pointer entered,
  /// both that their <see cref="ToolStripItem.Selected"/> flipped, and the hover clock restarts.</summary>
  private void MoveHover(int index) {
    var old = this.SelectedItem;
    _hoverIndex = index;
    _hoverTimer?.Stop();
    if (old is not null) {
      old.RaiseMouseLeave();
      old.RaiseSelectedChanged();
    }

    if (this.SelectedItem is not { } item)
      return;

    item.RaiseMouseEnter();
    item.RaiseSelectedChanged();
    if (!item.WantsMouseHover || this.Backend is not { } backend)
      return;

    if (_hoverTimer is null) {
      _hoverTimer = new(backend) { Interval = MouseHoverTime };
      _hoverTimer.Tick += this.OnItemHoverTick;
    }

    _hoverTimer.Start();
  }

  /// <summary>The pointer rested on the item for the hover time: report it, once per entry.</summary>
  private void OnItemHoverTick(object? sender, EventArgs e) {
    _hoverTimer?.Stop();
    this.SelectedItem?.RaiseMouseHover();
  }

  /// <summary>Raises a pointer event on the item at <paramref name="index"/> with coordinates relative to
  /// its slot; the arguments are made only when the item listens.</summary>
  private void RaiseItemMouse(int index, MouseEventArgs e, Action<ToolStripItem, MouseEventArgs> raise) {
    var item = this.Items[index];
    if (!item.WantsMouseEvents)
      return;

    var slot = _slots![index];
    raise(item, new(e.Button, e.X - slot.X, e.Y - slot.Y, e.Delta, e.Modifiers, e.Clicks));
  }

  /// <summary>
  /// Slides the armed item to whatever position the pointer is over, reporting whether the drag owns
  /// the move. One position per crossing: the item swaps with the neighbour under the pointer, so a
  /// slow drag walks it along rather than teleporting it to the end.
  /// </summary>
  private bool DragItem(Point location) {
    var distance = _vertical ? Math.Abs(location.Y - _dragOrigin.Y) : Math.Abs(location.X - _dragOrigin.X);
    if (!_dragging && distance < MarqueeDrag.Threshold)
      return false; // still a click

    if (!_dragging) {
      _dragging = true;
      this.OnBeginDrag(EventArgs.Empty);
    }

    var target = this.ItemAt(location.X, location.Y);
    if (target < 0 || target == _dragIndex)
      return true;

    var item = this.Items[_dragIndex];
    this.Items.RemoveAt(_dragIndex);
    this.Items.Insert(target, item);
    _dragIndex = target;
    _pressedIndex = target;
    this.Invalidate();
    this.OnItemOrderChanged(target);
    return true;
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    this.HideToolTip();
    if (_raft?.Strip != this)
      this.ShowGripCursor(false);

    if (_overflowHot) {
      _overflowHot = false;
      this.Invalidate();
    }

    if (_hoverIndex < 0 && _pressedIndex < 0)
      return;

    this.MoveHover(-1);
    _pressedIndex = -1;
    this.UpdateLinkCursor();
    this.Invalidate();
  }

  // --- Item tooltips ---------------------------------------------------------------------------

  /// <summary>The hovered item's tip text, or <see langword="null"/> when there is nothing to show or the
  /// strip shows no item tips (<see cref="ToolStripBase.ShowItemToolTips"/>).</summary>
  private string? HoveredTipText()
      => this.ShowItemToolTips
          && this.SelectedItem is { } item
          && item is not ToolStripSeparator
          && item.ToolTipText is { Length: > 0 } text
              ? text
              : null;

  /// <summary>The hovered item changed: takes down any tip that was up and arms the show delay for
  /// the new one, if it has a tip at all.</summary>
  private void ArmToolTip() => _tip?.Arm();

  /// <summary>Hides the tip and disarms any pending delay.</summary>
  private void HideToolTip() => _tip?.Hide();

  /// <summary>Shows the hand cursor while the pointer rests on a link label, and puts back the bar's
  /// own cursor once it leaves one. Only a cursor this bar set is ever taken back.</summary>
  private void UpdateLinkCursor() {
    var overLink = this.SelectedItem is ToolStripLabel { ActsAsLink: true };
    if (overLink == _linkCursor)
      return;

    _linkCursor = overLink;
    if (overLink)
      this.Cursor = Cursors.Hand;
    else
      this.ResetCursor();
  }

  /// <summary>Whether this bar put up the hand cursor for a link label.</summary>
  private bool _linkCursor;

  private static readonly object _itemDropDownOpeningEvent = new();

  /// <summary>
  /// Raised when a drop-down or split button on the strip, or in its overflow, is about to open its drop-down, before
  /// the item's own <see cref="ToolStripDropDownItem.DropDownOpening"/>: what is added to the drop-down here shows in
  /// the same opening. On the strip itself a button without a drop-down raises it as well.
  /// </summary>
  public event EventHandler<ToolStripItemClickedEventArgs>? ItemDropDownOpening {
    add => this.AddHandler(_itemDropDownOpeningEvent, value);
    remove => this.RemoveHandler(_itemDropDownOpeningEvent, value);
  }

  /// <summary>Raises <see cref="ItemDropDownOpening"/>.</summary>
  protected virtual void OnItemDropDownOpening(ToolStripItemClickedEventArgs e)
    => (this.GetHandler(_itemDropDownOpeningEvent) as EventHandler<ToolStripItemClickedEventArgs>)?.Invoke(this, e);

  /// <summary>Runs <see cref="OnItemDropDownOpening"/>, which a derived strip may override even when nobody listens.</summary>
  internal void RaiseItemDropDownOpening(ToolStripDropDownItem item) => this.OnItemDropDownOpening(new(item));

  /// <summary>Opens a drop-down/split button's menu below the item (beside it in a vertical strip). A button with
  /// nothing to show runs the opening events all the same, which may add something.</summary>
  private void OpenItemDropDown(ToolStripDropDownItem item, Rectangle slot) {
    if (this.Backend is null)
      return;

    var direction = item.DropDownDirection;
    this.Engine.Open(item.DropDown, this.PointToScreen(DropDownAnchor(slot, direction)), direction: direction);
  }

  /// <inheritdoc/>
  internal override void ShowItemDropDown(ToolStripDropDownItem item) {
    if (ReferenceEquals(item, _overflowItem)) {
      if (this.HasOverflow)
        this.OpenOverflow();
      return;
    }

    if (this.MainSlot(item) is { } slot && item.Enabled)
      this.OpenItemDropDown(item, slot);
  }

  /// <inheritdoc/>
  internal override Point DropDownLocationOf(ToolStripDropDownItem item) {
    if (this.MainSlot(item) is not { } slot || this.Backend is null)
      return Point.Empty;

    var direction = item.DropDownDirection;
    return this.PointToScreen(DropDownOrigin(slot, direction, this.Engine.ComputeSize(item.DropDownItems)));
  }

  /// <summary>The item's slot when the last layout put it on the strip, else <see langword="null"/>.</summary>
  private Rectangle? MainSlot(ToolStripItem item) {
    var index = this.Items.IndexOf(item);
    if (index < 0)
      return null;

    this.EnsureLayout();
    return _placements![index] == ToolStripItemPlacement.Main ? _slots![index] : null;
  }

  /// <summary>Opens the overflow drop-down: every item in the overflow, in order, right-aligned under the
  /// overflow button (beside it in a vertical strip).</summary>
  private void OpenOverflow() {
    if (this.Backend is null)
      return;

    var overflow = _overflow ??= [];
    overflow.Clear();
    var placements = _placements!;
    for (var i = 0; i < this.Items.Count; ++i)
      if (placements[i] == ToolStripItemPlacement.Overflow)
        overflow.Add(this.Items[i]);

    if (overflow.Count == 0)
      return;

    var engine = this.Engine;
    var size = engine.ComputeSize(overflow);
    var at = _vertical
        ? new Point(_overflowButton.Right, _overflowButton.Bottom - size.Height)
        : new Point(_overflowButton.Right - size.Width, _overflowButton.Bottom);
    engine.Open(overflow, this.PointToScreen(at));
  }

  /// <summary>The index of the item on the strip under (<paramref name="x"/>, <paramref name="y"/>), or -1 for
  /// none, the overflow button or an item not on the strip.</summary>
  private int ItemAt(int x, int y) {
    this.EnsureLayout();
    var slots = _slots!;
    var placements = _placements!;
    for (var i = 0; i < slots.Length; ++i)
      if (placements[i] == ToolStripItemPlacement.Main && slots[i].Contains(x, y))
        return i;

    return -1;
  }
}
