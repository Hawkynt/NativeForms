using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Owner drawing, columns, scrolling extents, sorting and the border: the settings most lists leave
// alone. They live in one lazily created part, so a plain list pays a single null reference for all of
// them, and the default of every one is what Windows Forms defaults it to.
public partial class ListBox {
  /// <summary>The column width a <see cref="MultiColumn"/> list uses while <see cref="ColumnWidth"/> is 0.</summary>
  private const int _DefaultColumnWidth = 120;

  /// <summary>The step, in pixels, a horizontal scroll of a wide single-column list moves by.</summary>
  private const int _HorizontalStep = 8;

  /// <summary>The state of the rarely changed settings; <see langword="null"/> until one is.</summary>
  private sealed class Extras {
    public DrawMode DrawMode;
    public int ColumnWidth;
    public bool MultiColumn;
    public int HorizontalExtent;
    public bool HorizontalScrollbar;
    public bool NoIntegralHeight;
    public bool ScrollAlwaysVisible;
    public bool Sorted;
    public bool NoTabStops;
    public bool UseCustomTabOffsets;
    public IntegerCollection? CustomTabOffsets;
    public BorderStyle BorderStyle = BorderStyle.Fixed3D;

    /// <summary>The pixel offset a wide single-column list is scrolled sideways by.</summary>
    public int HorizontalOffset;

    /// <summary>The bar along the bottom edge, made the first time a list needs one.</summary>
    public RowScrollBar? HorizontalBar;

    /// <summary>The measured heights of a variable-height list.</summary>
    public ItemHeightCache? Heights;

    /// <summary>The widest row's pixel width, the automatic <see cref="HorizontalExtent"/>; -1 when stale.</summary>
    public int WidestRow = -1;

    /// <summary>The font <see cref="WidestRow"/> was measured with.</summary>
    public Font? WidestFont;

    /// <summary>Set while the whole list is being sorted, so each move is not re-sent to a widget.</summary>
    public bool Sorting;

    /// <summary>Set while items are being measured, so a handler that asks for layout does not re-enter.</summary>
    public bool Measuring;

    public EventHandler<DrawItemEventArgs>? DrawItem;
    public EventHandler<MeasureItemEventArgs>? MeasureItem;
    public DrawItemEventArgs? DrawArgs;
    public MeasureItemEventArgs? MeasureArgs;
    public TabbedText? Tabs;
  }

  private Extras? _extras;

  private Extras Ensure() => _extras ??= new();

  /// <summary>
  /// Who paints the rows: the list itself (<see cref="DrawMode.Normal"/>), or <see cref="DrawItem"/>
  /// handlers, at one shared <see cref="ItemHeight"/> or at heights <see cref="MeasureItem"/>
  /// reports per item. A platform list paints its own rows, so an owner-drawn list keeps the painter.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is not a <see cref="NativeForms.DrawMode"/>.</exception>
  /// <exception cref="ArgumentException"><see cref="DrawMode.OwnerDrawVariable"/> on a <see cref="MultiColumn"/> list.</exception>
  public virtual DrawMode DrawMode {
    get => _extras?.DrawMode ?? DrawMode.Normal;
    set {
      if (!Enum.IsDefined(value))
        throw new ArgumentOutOfRangeException(nameof(value), value, null);
      if (value == DrawMode.OwnerDrawVariable && this.MultiColumn)
        throw new ArgumentException("A multi-column list cannot have rows of variable height.", nameof(value));
      if (this.DrawMode == value)
        return;

      var extras = this.Ensure();
      extras.DrawMode = value;
      extras.Heights = value == DrawMode.OwnerDrawVariable ? new ItemHeightCache(this.Items.Count) : null;
      this.ClampScroll();
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// Raised once per visible row while an owner-drawn list (<see cref="DrawMode"/> not
  /// <see cref="DrawMode.Normal"/>) paints; the handler draws the whole row, background included.
  /// </summary>
  public event EventHandler<DrawItemEventArgs>? DrawItem {
    add => this.Ensure().DrawItem += value;
    remove {
      if (_extras is { } extras)
        extras.DrawItem -= value;
    }
  }

  /// <summary>
  /// Raised once per item of a <see cref="DrawMode.OwnerDrawVariable"/> list to learn its height; the
  /// answer is kept until the item is replaced. Subscribing asks again for every item.
  /// </summary>
  public event EventHandler<MeasureItemEventArgs>? MeasureItem {
    add {
      var extras = this.Ensure();
      extras.MeasureItem += value;
      extras.Heights?.Reset(this.Items.Count);
      this.Invalidate();
    }
    remove {
      if (_extras is { } extras)
        extras.MeasureItem -= value;
    }
  }

  /// <summary>Whether items flow top to bottom into columns that scroll sideways, instead of one scrolling column.</summary>
  /// <exception cref="ArgumentException">Turned on while <see cref="DrawMode"/> is <see cref="DrawMode.OwnerDrawVariable"/>.</exception>
  public bool MultiColumn {
    get => _extras?.MultiColumn ?? false;
    set {
      if (value == this.MultiColumn)
        return;
      if (value && this.DrawMode == DrawMode.OwnerDrawVariable)
        throw new ArgumentException("A list with rows of variable height cannot have columns.", nameof(value));

      this.Ensure().MultiColumn = value;
      _topIndex = 0;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>The width of each column of a <see cref="MultiColumn"/> list; 0 (the default) uses 120 pixels.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
  public int ColumnWidth {
    get => _extras?.ColumnWidth ?? 0;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      if (value == this.ColumnWidth)
        return;

      this.Ensure().ColumnWidth = value;
      this.ClampScroll();
      this.Invalidate();
    }
  }

  /// <summary>
  /// How wide, in pixels, the rows of a single-column list scroll sideways when
  /// <see cref="HorizontalScrollbar"/> is on; 0 (the default) measures the widest row instead, which an
  /// owner-drawn list cannot, so it has no sideways scrolling until this is set.
  /// </summary>
  public int HorizontalExtent {
    get => _extras?.HorizontalExtent ?? 0;
    set {
      value = Math.Max(0, value);
      if (value == this.HorizontalExtent)
        return;

      this.Ensure().HorizontalExtent = value;
      this.ClampScroll();
      this.Invalidate();
    }
  }

  /// <summary>Whether a single-column list shows a bar along its bottom edge while its rows are wider than it.</summary>
  public bool HorizontalScrollbar {
    get => _extras?.HorizontalScrollbar ?? false;
    set {
      if (value == this.HorizontalScrollbar)
        return;

      this.Ensure().HorizontalScrollbar = value;
      this.ClampScroll();
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether only whole rows are shown (the default): the strip at the bottom too short for a row stays
  /// empty rather than showing part of the next one.
  /// </summary>
  public bool IntegralHeight {
    get => !(_extras?.NoIntegralHeight ?? false);
    set {
      if (value == this.IntegralHeight)
        return;

      this.Ensure().NoIntegralHeight = !value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether the scroll bar shows even while everything fits — the vertical one, or for a
  /// <see cref="MultiColumn"/> list the horizontal one — so the rows never change width.
  /// </summary>
  public bool ScrollAlwaysVisible {
    get => _extras?.ScrollAlwaysVisible ?? false;
    set {
      if (value == this.ScrollAlwaysVisible)
        return;

      this.Ensure().ScrollAlwaysVisible = value;
      this.ClampScroll();
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether the items are kept in culture order by their display text: turning it on sorts them, and
  /// while it is on every added or replaced item moves to its place. Selection follows the items.
  /// </summary>
  public bool Sorted {
    get => _extras?.Sorted ?? false;
    set {
      if (value == this.Sorted)
        return;

      this.Ensure().Sorted = value;
      if (value)
        this.Sort();
    }
  }

  /// <summary>Whether a tab in an item's text advances to the next tab stop (the default), every eight average characters.</summary>
  public bool UseTabStops {
    get => !(_extras?.NoTabStops ?? false);
    set {
      if (value == this.UseTabStops)
        return;

      this.Ensure().NoTabStops = !value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// Whether tabs advance to <see cref="CustomTabOffsets"/> instead of every eight average characters, as WinForms'
  /// <c>UseCustomTabOffsets</c>; tabs still need <see cref="UseTabStops"/>.
  /// </summary>
  public bool UseCustomTabOffsets {
    get => _extras?.UseCustomTabOffsets ?? false;
    set {
      if (value == this.UseCustomTabOffsets)
        return;

      this.Ensure().UseCustomTabOffsets = value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>
  /// The tab stops <see cref="UseCustomTabOffsets"/> uses, in dialog units (a quarter of the font's average character
  /// width), as WinForms' <c>CustomTabOffsets</c> and Win32's <c>LB_SETTABSTOPS</c>: one value sets a stop every that
  /// many units; several set the stops at those positions, kept ascending, and past the last one tabs fall back to
  /// every eight average characters.
  /// </summary>
  public IntegerCollection CustomTabOffsets => this.Ensure().CustomTabOffsets ??= new(this);

  /// <summary>
  /// The frame around the list: none, or the theme's field frame (<see cref="NativeForms.BorderStyle.FixedSingle"/>
  /// and <see cref="NativeForms.BorderStyle.Fixed3D"/>, the default, look alike in every theme, as they do
  /// on a visual-styles desktop).
  /// </summary>
  public BorderStyle BorderStyle {
    get => _extras?.BorderStyle ?? BorderStyle.Fixed3D;
    set {
      if (value == this.BorderStyle)
        return;

      this.Ensure().BorderStyle = value;
      this.ReconsiderPromotion();
      this.Invalidate();
    }
  }

  /// <summary>The height of the row at <paramref name="index"/>: its measured height in a
  /// <see cref="DrawMode.OwnerDrawVariable"/> list, otherwise <see cref="ItemHeight"/>.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The index is outside the items.</exception>
  public int GetItemHeight(int index) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Items.Count);
    this.EnsureMeasured(null);
    return this.RowHeightAt(index);
  }

  /// <summary>The rectangle the row at <paramref name="index"/> occupies at the current scroll position,
  /// in client coordinates; it lies outside the client area when the row is scrolled away.</summary>
  /// <exception cref="ArgumentOutOfRangeException">The index is outside the items.</exception>
  public Rectangle GetItemRectangle(int index) {
    ArgumentOutOfRangeException.ThrowIfNegative(index);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, this.Items.Count);
    this.EnsureMeasured(null);
    var layout = this.ComputeLayout();
    if (layout.MultiColumn) {
      var columnWidth = this.EffectiveColumnWidth;
      var column = (index / layout.RowsPerColumn) - (_topIndex / layout.RowsPerColumn);
      return new(column * columnWidth, (index % layout.RowsPerColumn) * this.ItemHeight, columnWidth, this.ItemHeight);
    }

    var y = 0;
    if (index >= _topIndex)
      for (var i = _topIndex; i < index; ++i)
        y += this.RowHeightAt(i);
    else
      for (var i = index; i < _topIndex; ++i)
        y -= this.RowHeightAt(i);

    return new(-this.HorizontalOffset, y, Math.Max(layout.ClientWidth, layout.Extent), this.RowHeightAt(index));
  }

  /// <summary>Raises <see cref="DrawItem"/>.</summary>
  protected virtual void OnDrawItem(DrawItemEventArgs e) => _extras?.DrawItem?.Invoke(this, e);

  /// <summary>Raises <see cref="MeasureItem"/>.</summary>
  protected virtual void OnMeasureItem(MeasureItemEventArgs e) => _extras?.MeasureItem?.Invoke(this, e);

  /// <summary>Whether this list honours <see cref="DrawMode"/>; <see cref="CheckedListBox"/> paints its own rows.</summary>
  private protected virtual bool SupportsOwnerDraw => true;

  /// <summary>Whether <see cref="DrawItem"/> paints the rows.</summary>
  private bool IsOwnerDrawn => this.SupportsOwnerDraw && this.DrawMode != DrawMode.Normal;

  private int EffectiveColumnWidth => this.ColumnWidth is var width and > 0 ? width : _DefaultColumnWidth;

  private int HorizontalOffset => _extras?.HorizontalOffset ?? 0;

  /// <summary>The settings a platform list can show as well; any other value keeps the painter.</summary>
  private bool AppearanceIsNativeEligible
      => _extras is not { } extras
      || (!this.IsOwnerDrawn
          && !extras.MultiColumn
          && !extras.HorizontalScrollbar
          && !extras.ScrollAlwaysVisible
          && !extras.NoIntegralHeight
          && !extras.NoTabStops
          && !extras.UseCustomTabOffsets
          && extras.BorderStyle != BorderStyle.None);

  // --- Geometry ----------------------------------------------------------------------------------

  /// <summary>Where everything goes at the current size and settings: the area the rows have, which
  /// bars show, and for columns how many there are.</summary>
  private readonly record struct ListLayout(
    int ClientWidth,
    int ClientHeight,
    bool VerticalBar,
    bool HorizontalBar,
    bool MultiColumn,
    int RowsPerColumn,
    int Columns,
    int VisibleColumns,
    int Extent);

  private ListLayout ComputeLayout() {
    var width = this.Width;
    var height = this.Height;
    if (_native is not null)
      return new(width, height, false, false, false, 1, 1, 1, 0);

    var bar = this.Theme.ScrollBarSize;
    var count = this.Items.Count;
    var always = this.ScrollAlwaysVisible;
    if (this.MultiColumn) {
      var columnWidth = this.EffectiveColumnWidth;
      var visibleColumns = Math.Max(1, width / columnWidth);
      var rows = Math.Max(1, height / this.ItemHeight);
      var columns = Math.Max(1, (count + rows - 1) / rows);
      var horizontal = always || columns > visibleColumns;
      if (horizontal) {
        rows = Math.Max(1, (height - bar) / this.ItemHeight);
        columns = Math.Max(1, (count + rows - 1) / rows);
      }

      return new(width, height - (horizontal ? bar : 0), false, horizontal, true, rows, columns, visibleColumns, 0);
    }

    var extent = this.HorizontalScrollbar ? this.EffectiveExtent() : 0;
    var vertical = always || this.MaxTopIndex(height) > 0;
    var wide = extent > width - (vertical ? bar : 0);
    if (wide && !vertical) {
      vertical = this.MaxTopIndex(height - bar) > 0;
      wide = extent > width - (vertical ? bar : 0);
    }

    return new(width - (vertical ? bar : 0), height - (wide ? bar : 0), vertical, wide, false, 1, 1, 1, extent);
  }

  /// <summary>The height of a row as layout sees it: measured, or <see cref="ItemHeight"/> until it is.</summary>
  private int RowHeightAt(int index)
      => _extras?.Heights is { } heights ? heights.Get(index, this.ItemHeight) : this.ItemHeight;

  /// <summary>The highest <see cref="TopIndex"/> that still fills a viewport of <paramref name="height"/>.</summary>
  private int MaxTopIndex(int height) {
    var count = this.Items.Count;
    if (_extras?.Heights is null)
      return Math.Max(0, count - Math.Max(1, height / this.ItemHeight));

    var used = 0;
    var top = count;
    while (top > 0 && used + this.RowHeightAt(top - 1) <= height) {
      used += this.RowHeightAt(top - 1);
      --top;
    }

    return Math.Min(top, Math.Max(0, count - 1));
  }

  /// <summary>How many whole rows fit below <paramref name="top"/> in a viewport of <paramref name="height"/>; at least one.</summary>
  private int RowsFitting(int top, int height) {
    if (_extras?.Heights is null)
      return Math.Max(1, height / this.ItemHeight);

    var used = 0;
    var rows = 0;
    for (var i = top; i < this.Items.Count && used + this.RowHeightAt(i) <= height; ++i) {
      used += this.RowHeightAt(i);
      ++rows;
    }

    return Math.Max(1, rows);
  }

  /// <summary>The sideways extent of a single-column list: <see cref="HorizontalExtent"/>, or the widest row.</summary>
  private int EffectiveExtent() {
    var extent = this.HorizontalExtent;
    if (extent > 0 || this.IsOwnerDrawn)
      return extent;

    var extras = this.Ensure();
    var font = this.Font;
    if (extras.WidestRow >= 0 && extras.WidestFont == font)
      return extras.WidestRow;

    if (this.Backend is not { } backend)
      return 0;

    var widest = 0;
    var rowHeight = this.ItemHeight;
    for (var i = 0; i < this.Items.Count; ++i) {
      var item = this.Items[i];
      var width = backend.MeasureText(this.DisplaySelector(item) ?? string.Empty, font).Width + 4;
      if (this.ImageSelector?.Invoke(item) is not null)
        width += RowIconSize(new Rectangle(0, 0, 0, rowHeight)) + _IconGap;

      widest = Math.Max(widest, width);
    }

    extras.WidestRow = widest;
    extras.WidestFont = font;
    return widest;
  }

  /// <summary>
  /// Asks <see cref="MeasureItem"/> for every item of a variable-height list that has no height yet,
  /// on the paint's surface, or outside a paint on a one-pixel off-screen surface of the backend's.
  /// Before realization there is nothing to measure with, and rows count as <see cref="ItemHeight"/>.
  /// </summary>
  private void EnsureMeasured(IGraphics? graphics) {
    if (_extras is not { Heights: { HasUnmeasured: true } heights, Measuring: false } extras)
      return;

    IBitmapSurface? surface = null;
    if (graphics is null) {
      if (this.Backend is not { } backend)
        return;

      try {
        surface = backend.CreateBitmapSurface(1, 1, this.BackColor);
      } catch (NotSupportedException) {
        return;
      }

      graphics = surface.Graphics;
    }

    extras.Measuring = true;
    var args = extras.MeasureArgs ??= new();
    try {
      for (var i = 0; i < this.Items.Count; ++i)
        if (!heights.IsMeasured(i)) {
          this.OnMeasureItem(args.Reset(graphics, i, this.ItemHeight, this.Width));
          heights.Set(i, args.ItemHeight);
        }
    } finally {
      args.Release();
      extras.Measuring = false;
      surface?.Dispose();
    }
  }

  /// <summary>Keeps the scroll position inside what the current layout can show.</summary>
  private void ClampScroll() {
    var layout = this.ComputeLayout();
    if (layout.MultiColumn) {
      var rows = layout.RowsPerColumn;
      var firstColumn = Math.Clamp(_topIndex / rows, 0, Math.Max(0, layout.Columns - layout.VisibleColumns));
      _topIndex = firstColumn * rows;
      return;
    }

    _topIndex = Math.Clamp(_topIndex, 0, this.MaxTopIndex(layout.ClientHeight));
    if (_extras is { } extras)
      extras.HorizontalOffset = layout.HorizontalBar ? Math.Clamp(extras.HorizontalOffset, 0, layout.Extent - layout.ClientWidth) : 0;
  }

  /// <summary>Scrolls so the given index is visible.</summary>
  public void EnsureVisible(int index) {
    if (index < 0)
      return;

    if (_native is { } peer) {
      peer.ScrollIntoView(index);
      return;
    }

    this.EnsureMeasured(null);
    var layout = this.ComputeLayout();
    if (layout.MultiColumn) {
      var rows = layout.RowsPerColumn;
      var column = index / rows;
      var first = _topIndex / rows;
      if (column < first)
        first = column;
      else if (column >= first + layout.VisibleColumns)
        first = column - layout.VisibleColumns + 1;

      _topIndex = first * rows;
    } else if (index < _topIndex)
      _topIndex = index;
    else if (index >= _topIndex + this.RowsFitting(_topIndex, layout.ClientHeight)) {
      // Back up from the row until no more rows above it fit with it.
      var used = this.RowHeightAt(index);
      var top = index;
      while (top > 0 && used + this.RowHeightAt(top - 1) <= layout.ClientHeight) {
        used += this.RowHeightAt(top - 1);
        --top;
      }

      _topIndex = top;
    }

    this.ClampScroll();
  }

  /// <summary>Sorts the items in place, then re-sends a promoted list's copy once.</summary>
  private void SortItems() {
    var extras = this.Ensure();
    extras.Sorting = true;
    try {
      ItemSorting.SortAll(this.Items, this.DisplaySelector);
    } finally {
      extras.Sorting = false;
    }

    if (_native is { } peer)
      this.PushNativeItems(peer);

    this.Invalidate();
  }

  /// <summary>Puts a newly added or replaced item where <see cref="Sorted"/> wants it.</summary>
  private void PlaceSorted(ListChangedEventArgs e) {
    if (_extras is not { Sorted: true, Sorting: false })
      return;

    if (e.ChangeType is ListChangeType.Added or ListChangeType.Replaced)
      ItemSorting.Place(this.Items, e.Index, this.DisplaySelector);
    else if (e.ChangeType == ListChangeType.Reset && this.Items.Count > 1)
      this.SortItems(); // a whole new set of items, as a rebound data source brings
  }

  /// <summary>Follows an item change in the parts: measured heights, the widest row.</summary>
  private void ApplyToExtras(ListChangedEventArgs e) {
    if (_extras is not { } extras)
      return;

    extras.Heights?.Apply(e, this.Items.Count);
    if (e.ChangeType != ListChangeType.Moved)
      extras.WidestRow = -1;
  }

  // --- Painting ----------------------------------------------------------------------------------

  /// <summary>Paints one row: through <see cref="DrawItem"/> when owner-drawn, otherwise the theme's highlight and <see cref="OnDrawRow"/>.</summary>
  private void PaintItem(IGraphics g, ITheme theme, int index, Rectangle bounds, Rectangle client, bool ownerDrawn) {
    var selected = this.GetSelected(index);
    if (!ownerDrawn) {
      if (selected)
        GlyphRenderer.FillSelection(g, theme, bounds);

      this.OnDrawRow(g, index, bounds, selected);
      return;
    }

    var state = selected ? DrawItemState.Selected : DrawItemState.None;
    if (this.Focused && index == _focusedIndex)
      state |= DrawItemState.Focus;
    if (!this.Enabled)
      state |= DrawItemState.Disabled;

    var fore = selected ? theme.SelectionText : this.Enabled ? this.ForeColor : theme.DisabledText;
    var back = selected ? theme.SelectionBackground : this.BackColor;
    var args = this.Ensure().DrawArgs ??= new();
    g.PushClip(Rectangle.Intersect(bounds, client));
    try {
      this.OnDrawItem(args.Reset(g, theme, index, bounds, state, this.Font, fore, back));
    } finally {
      g.PopClip();
      args.Release();
    }
  }

  private void PaintRows(IGraphics g, ITheme theme, in ListLayout layout, bool ownerDrawn) {
    var client = new Rectangle(0, 0, layout.ClientWidth, layout.ClientHeight);
    var rowWidth = Math.Max(layout.ClientWidth, layout.Extent);
    var x = -this.HorizontalOffset;
    var integral = this.IntegralHeight;
    var y = 0;
    for (var i = _topIndex; i < this.Items.Count && y < layout.ClientHeight; ++i) {
      var height = this.RowHeightAt(i);
      if (integral && i > _topIndex && y + height > layout.ClientHeight)
        break;

      this.PaintItem(g, theme, i, new Rectangle(x, y, rowWidth, height), client, ownerDrawn);
      y += height;
    }
  }

  private void PaintColumns(IGraphics g, ITheme theme, in ListLayout layout, bool ownerDrawn) {
    var client = new Rectangle(0, 0, layout.ClientWidth, layout.ClientHeight);
    var columnWidth = this.EffectiveColumnWidth;
    var rowHeight = this.ItemHeight;
    var rows = layout.RowsPerColumn;
    var count = this.Items.Count;
    for (int column = _topIndex / rows, x = 0; x < layout.ClientWidth && column * rows < count; ++column, x += columnWidth)
      for (var row = 0; row < rows; ++row) {
        var index = column * rows + row;
        if (index >= count)
          break;

        this.PaintItem(g, theme, index, new Rectangle(x, row * rowHeight, columnWidth, rowHeight), client, ownerDrawn);
      }
  }

  // --- Scroll bars -------------------------------------------------------------------------------

  private Rectangle VerticalStrip(in ListLayout layout)
      => RowScrollBar.StripOf(this.Theme, this.Width, 0, this.Height - (layout.HorizontalBar ? this.Theme.ScrollBarSize : 0));

  private Rectangle HorizontalStrip(in ListLayout layout)
      => RowScrollBar.BottomStripOf(this.Theme, this.Width, this.Height, layout.VerticalBar ? this.Theme.ScrollBarSize : 0);

  /// <summary>The quartet the horizontal bar works in: columns for a multi-column list, steps of
  /// <see cref="_HorizontalStep"/> pixels for a wide one.</summary>
  private (int Count, int Visible, int Position) HorizontalUnits(in ListLayout layout) {
    if (layout.MultiColumn) {
      var maxFirst = Math.Max(0, layout.Columns - layout.VisibleColumns);
      return (layout.Columns, layout.Columns - maxFirst, _topIndex / layout.RowsPerColumn);
    }

    var steps = (layout.Extent + _HorizontalStep - 1) / _HorizontalStep;
    var visible = Math.Max(1, layout.ClientWidth / _HorizontalStep);
    return (steps, visible, this.HorizontalOffset / _HorizontalStep);
  }

  /// <summary>Scrolls sideways to <paramref name="position"/> in the bar's units.</summary>
  private void ScrollHorizontally(in ListLayout layout, int position) {
    if (layout.MultiColumn)
      _topIndex = Math.Max(0, position) * layout.RowsPerColumn;
    else
      this.Ensure().HorizontalOffset = position * _HorizontalStep;

    this.ClampScroll();
    this.Invalidate();
  }

  private void PaintBars(IGraphics g, ITheme theme, in ListLayout layout) {
    var count = this.Items.Count;
    if (layout.VerticalBar)
      _scrollBar.Paint(g, theme, this.VerticalStrip(layout), count, count - this.MaxTopIndex(layout.ClientHeight), _topIndex);

    if (layout.HorizontalBar) {
      var (units, visible, position) = this.HorizontalUnits(layout);
      (this.Ensure().HorizontalBar ??= new(vertical: false)).Paint(g, theme, this.HorizontalStrip(layout), units, visible, position);
    }

    if (layout.VerticalBar && layout.HorizontalBar) {
      var size = theme.ScrollBarSize;
      g.FillRectangle(theme.ControlBackground, new Rectangle(this.Width - size, this.Height - size, size, size));
    }
  }

  /// <summary>Routes a press on a shown bar; <see langword="true"/> when it landed on one.</summary>
  private bool MouseDownOnBars(in ListLayout layout, Point location) {
    var count = this.Items.Count;
    if (layout.VerticalBar && this.VerticalStrip(layout).Contains(location)) {
      var scrolled = _scrollBar.MouseDown(this.Theme, this.VerticalStrip(layout), count, count - this.MaxTopIndex(layout.ClientHeight), _topIndex, location);
      if (scrolled >= 0) {
        _topIndex = scrolled;
        this.ClampScroll();
        this.Invalidate();
      }

      return true;
    }

    if (layout.HorizontalBar && this.HorizontalStrip(layout).Contains(location)) {
      var (units, visible, position) = this.HorizontalUnits(layout);
      var scrolled = (this.Ensure().HorizontalBar ??= new(vertical: false)).MouseDown(this.Theme, this.HorizontalStrip(layout), units, visible, position, location);
      if (scrolled >= 0)
        this.ScrollHorizontally(layout, scrolled);

      return true;
    }

    return false;
  }

  // --- Tab stops ---------------------------------------------------------------------------------

  /// <summary>
  /// The pieces of tabbed item texts, kept per text so painting a row with tabs allocates only the
  /// first time that text is seen; and the tab-stop width for the font they were measured with.
  /// </summary>
  internal sealed class TabbedText {
    private const int _Capacity = 256;
    private const string _AverageSample = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private readonly Dictionary<string, string[]> _pieces = new(StringComparer.Ordinal);
    private Font? _font;
    private int _stop;

    /// <summary>The distance between tab stops: eight average character widths, the Windows default.</summary>
    public int StopWidth(IGraphics g, Font font) {
      if (_font != font) {
        _font = font;
        _stop = Math.Max(1, g.MeasureText(_AverageSample, font).Width * 8 / _AverageSample.Length);
      }

      return _stop;
    }

    /// <summary>The custom stops in dialog units, or <see langword="null"/> for the default ones.</summary>
    public IntegerCollection? Custom { get; set; }

    /// <summary>
    /// Where a tab at <paramref name="offset"/> pixels into the text goes: one custom value is a stop every that many
    /// dialog units; several are stops at those positions, and past the last the default stops follow, as Win32's
    /// tabbed text output places them (dialog units are a quarter of the average character width, rounded).
    /// </summary>
    public int NextStop(IGraphics g, Font font, int offset) {
      var stop = this.StopWidth(g, font);
      if (this.Custom is { Count: > 0 } custom) {
        var average = Math.Max(1, g.MeasureText(_AverageSample, font).Width / _AverageSample.Length);
        if (custom.Count == 1) {
          var every = Units(custom[0], average);
          if (every > 0)
            return ((offset / every) + 1) * every;
        } else
          for (var i = 0; i < custom.Count; ++i)
            if (Units(custom[i], average) is var position && position > offset)
              return position;
      }

      return ((offset / stop) + 1) * stop;

      static int Units(int dialogUnits, int average) => (int)Math.Round(dialogUnits * average / 4.0, MidpointRounding.AwayFromZero);
    }

    /// <summary>The text split at its tabs.</summary>
    public string[] Pieces(string text) {
      if (_pieces.TryGetValue(text, out var pieces))
        return pieces;

      if (_pieces.Count >= _Capacity)
        _pieces.Clear();

      return _pieces[text] = text.Split('\t');
    }
  }

  /// <summary>Draws text whose tabs advance to the next tab stop: the custom ones, else the next multiple of the tab-stop width.</summary>
  internal static void DrawTabbedText(IGraphics g, TabbedText tabs, string text, Font font, Color color, Rectangle bounds) {
    var x = bounds.X;
    var pieces = tabs.Pieces(text);
    for (var i = 0; i < pieces.Length; ++i) {
      if (i > 0)
        x = bounds.X + tabs.NextStop(g, font, x - bounds.X);

      var piece = pieces[i];
      if (piece.Length == 0)
        continue;

      g.DrawText(piece, font, color, new Rectangle(x, bounds.Y, Math.Max(0, bounds.Right - x), bounds.Height), ContentAlignment.MiddleLeft);
      x += g.MeasureText(piece, font).Width;
    }
  }
}
