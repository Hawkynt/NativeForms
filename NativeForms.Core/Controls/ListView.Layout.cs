using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// How the icon views lay their cells out: tile size, wrapped labels, the flow direction and whether a
// resize re-flows the cells.
public partial class ListView {
  /// <summary>How many wrapped labels a list remembers before it starts over.</summary>
  private const int _MaxWrappedLabels = 4096;

  /// <summary>
  /// The cell size of <see cref="ListViewView.Tile"/>, or <see cref="Size.Empty"/> (the default) for one
  /// derived from the icon and two lines of text.
  /// </summary>
  public Size TileSize {
    get => _options?.TileSize ?? Size.Empty;
    set {
      if (this.TileSize == value)
        return;

      ArgumentOutOfRangeException.ThrowIfNegative(value.Width);
      ArgumentOutOfRangeException.ThrowIfNegative(value.Height);
      this.Opt.TileSize = value;
      this.ResetArrangement();
    }
  }

  /// <summary>
  /// Whether a <see cref="ListViewView.LargeIcon"/> label wraps onto a second line, as WinForms'
  /// <c>LabelWrap</c>: the cells are two text lines tall, the label breaks at a space (or, for one long
  /// word, anywhere) and a second line that still does not fit ends in "…". With <see langword="false"/> a
  /// label is one shortened line. Defaults to <see langword="true"/>.
  /// </summary>
  public bool LabelWrap {
    get => _options?.LabelWrap ?? true;
    set {
      if (this.LabelWrap == value)
        return;

      this.Opt.LabelWrap = value;
      this.ResetArrangement();
    }
  }

  /// <summary>
  /// How the icon views (<see cref="ListViewView.LargeIcon"/>, <see cref="ListViewView.SmallIcon"/>,
  /// <see cref="ListViewView.Tile"/>) flow their cells: <see cref="ListViewAlignment.Left"/> fills each
  /// column top to bottom before the next, as many rows tall as the list shows (more when the items need
  /// them, so the list still scrolls vertically); every other value fills rows left to right. Grouped and
  /// virtual lists always fill rows. Defaults to <see cref="ListViewAlignment.Top"/>.
  /// </summary>
  public ListViewAlignment Alignment {
    get => _options?.Alignment ?? ListViewAlignment.Top;
    set {
      if (this.Alignment == value)
        return;

      if (!Enum.IsDefined(value))
        throw new ArgumentOutOfRangeException(nameof(value));

      this.Opt.Alignment = value;
      this.ResetArrangement();
    }
  }

  /// <summary>
  /// Whether the icon views re-flow their cells when the list is resized, as WinForms' <c>AutoArrange</c>.
  /// With <see langword="false"/> the number of cells per row is fixed the first time the realized list
  /// lays out (cells past the right edge are clipped) until <see cref="ArrangeIcons()"/>, a view change or
  /// turning it on again. Defaults to <see langword="true"/>.
  /// </summary>
  public bool AutoArrange {
    get => _options?.AutoArrange ?? true;
    set {
      if (this.AutoArrange == value)
        return;

      this.Opt.AutoArrange = value;
      this.ResetArrangement();
    }
  }

  /// <summary>Lays the icon views out again for the current width; with <see cref="AutoArrange"/> off this
  /// is what makes a resize count.</summary>
  public void ArrangeIcons() => this.ResetArrangement();

  /// <summary>
  /// Moves the item at <paramref name="index"/> to the cell nearest <paramref name="point"/>, or to the end past the last
  /// cell: WinForms' <c>ListViewItem.Position</c> in an icon view, where this list keeps its icons on a grid. The
  /// Details and List views, and a virtual list, place nothing, as in WinForms.
  /// </summary>
  internal void MoveItemToward(int index, Point point) {
    if (!this.IsGridView || this.VirtualMode || index < 0 || index >= this.Items.Count)
      return;

    var target = -1;
    var best = long.MaxValue;
    var last = Rectangle.Empty;
    for (var i = 0; i < this.Items.Count; ++i) {
      var cell = this.GetItemBounds(i);
      if (cell.IsEmpty)
        continue;

      last = cell;
      long dx = cell.X + (cell.Width / 2) - point.X;
      long dy = cell.Y + (cell.Height / 2) - point.Y;
      var distance = (dx * dx) + (dy * dy);
      if (distance < best) {
        best = distance;
        target = i;
      }
    }

    if (!last.IsEmpty && (point.Y >= last.Bottom || point.Y >= last.Y && point.X >= last.Right))
      target = this.Items.Count - 1;
    if (target >= 0 && target != index)
      this.Items.Move(index, target);
  }

  /// <summary>Forgets a fixed arrangement and re-flows.</summary>
  private void ResetArrangement() {
    if (_options is { } options)
      options.FrozenPerRow = 0;

    _flatDirty = true;
    this.ClampScroll();
    this.Invalidate();
  }

  /// <summary>Whether the cells flow column by column (<see cref="ListViewAlignment.Left"/>).</summary>
  private bool ColumnMajor
      => this.IsGridView && !this.VirtualMode && !this.GroupingActive && _options?.Alignment == ListViewAlignment.Left;

  /// <summary>The cells per row: the ones that fit the width, or the count <see cref="AutoArrange"/> off fixed.</summary>
  private int ArrangedPerRow(int fit) {
    if (_options is not { AutoArrange: false } options)
      return fit;

    if (options.FrozenPerRow == 0 && this.Backend is not null && this.Width > 0)
      options.FrozenPerRow = fit;

    return options.FrozenPerRow > 0 ? options.FrozenPerRow : fit;
  }

  /// <summary>The display position one row up or down from <paramref name="position"/> in the same
  /// column, where the column-major layout's rows differ in length; the position itself at either end.</summary>
  private int StepRows(int position, int delta) {
    var row = this.RowOfDisplayPos(position);
    var target = row + delta;
    if (row < 0 || target < 0 || target >= this.FlatRowCount)
      return position;

    var from = this.GetFlatRow(row);
    var to = this.GetFlatRow(target);
    return to.Count <= 0 ? position : to.Start + Math.Min(position - from.Start, to.Count - 1);
  }

  /// <summary>The height of one line of a wrapped <see cref="ListViewView.LargeIcon"/> label.</summary>
  private int WrappedLineHeight => Math.Max(1, this.ItemHeight * 3 / 4);

  /// <summary>The height of the label block under a <see cref="ListViewView.LargeIcon"/> icon.</summary>
  private int LargeIconLabelHeight => this.LabelWrap ? 2 * this.WrappedLineHeight : this.ItemHeight;

  /// <summary>
  /// Lays the items out column by column: as many rows as the list shows (or as the items need), the last
  /// column possibly short, written as row-major flat rows over a display order so the paint, hit-test and
  /// keyboard walks stay as they are.
  /// </summary>
  private void BuildColumnMajor(List<int> display, List<FlatRow> rows) {
    var count = this.Items.Count;
    var perRow = this.ItemsPerRow;
    var rowCount = Math.Max(this.VisibleRowCount, (count + perRow - 1) / perRow);
    if (count == 0 || rowCount == 0)
      return;

    var columns = (count + rowCount - 1) / rowCount;
    for (var r = 0; r < rowCount; ++r) {
      var start = display.Count;
      for (var c = 0; c < columns; ++c) {
        var index = (c * rowCount) + r;
        if (index < count)
          display.Add(index);
      }

      if (display.Count > start)
        rows.Add(new FlatRow(-1, start, display.Count - start));
    }
  }

  /// <summary>
  /// The two lines a wrapped <see cref="ListViewView.LargeIcon"/> label takes in the given width: the
  /// longest run of whole words that fits (or, for one long word, of characters), then the rest shortened
  /// with "…". Remembered per label, so a repaint allocates nothing.
  /// </summary>
  private (string First, string Second) WrapLabel(IGraphics g, string text, Font font, int width) {
    var cache = this.Opt.WrappedLabels ??= new(StringComparer.Ordinal);
    if (cache.TryGetValue(text, out var known) && known.Width == width && known.Font.Equals(font))
      return (known.First, known.Second);

    if (cache.Count >= _MaxWrappedLabels)
      cache.Clear();

    var (first, second) = SplitLabel(g, text, font, width);
    cache[text] = new WrappedLabel(width, font, first, second);
    return (first, second);
  }

  private static (string First, string Second) SplitLabel(IGraphics g, string text, Font font, int width) {
    if (width <= 0 || g.MeasureText(text, font).Width <= width)
      return (text, string.Empty);

    var cut = -1;
    for (var i = text.IndexOf(' '); i > 0; i = text.IndexOf(' ', i + 1)) {
      if (g.MeasureText(text[..i], font).Width > width)
        break;

      cut = i;
    }

    if (cut < 0) {
      cut = 1;
      while (cut < text.Length - 1 && g.MeasureText(text[..(cut + 1)], font).Width <= width)
        ++cut;
    }

    var rest = text[cut..].TrimStart();
    return (text[..cut], TextTrim.ToWidth(g, rest, font, width));
  }

  /// <summary>One remembered wrap: the width and font it was made for, and its two lines.</summary>
  private readonly record struct WrappedLabel(int Width, Font Font, string First, string Second);
}
