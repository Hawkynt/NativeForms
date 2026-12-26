using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

// Columns sized to fit, as WinForms' AutoResizeColumn(s) and its widths -1 and -2.
public partial class ListView {
  /// <summary>
  /// Sizes the column at <paramref name="columnIndex"/> as <paramref name="headerAutoResize"/> says, as WinForms'
  /// <c>AutoResizeColumn</c>: to the longest text of its cells, or to its caption (the last column also reaching the
  /// right edge). Before the list is shown the column keeps WinForms' -1 or -2 and fits once it is.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="columnIndex"/> is not a column's.</exception>
  public void AutoResizeColumn(int columnIndex, ColumnHeaderAutoResizeStyle headerAutoResize) {
    ArgumentOutOfRangeException.ThrowIfNegative(columnIndex);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(columnIndex, this.Columns.Count);
    if (headerAutoResize == ColumnHeaderAutoResizeStyle.None)
      return;

    var column = this.Columns[columnIndex];
    column.Width = this.FittedWidth(column, headerAutoResize)
        ?? (headerAutoResize == ColumnHeaderAutoResizeStyle.ColumnContent ? ColumnHeader.AutoContentWidth : ColumnHeader.AutoHeaderWidth);
  }

  /// <summary>Sizes every column as <paramref name="headerAutoResize"/> says; see <see cref="AutoResizeColumn"/>.</summary>
  public void AutoResizeColumns(ColumnHeaderAutoResizeStyle headerAutoResize) {
    for (var i = 0; i < this.Columns.Count; ++i)
      this.AutoResizeColumn(i, headerAutoResize);
  }

  /// <summary>The width that fits <paramref name="column"/> as <paramref name="style"/> says, or <see langword="null"/>
  /// while the list cannot measure (not shown) or the column is not one of its.</summary>
  internal int? FittedWidth(ColumnHeader column, ColumnHeaderAutoResizeStyle style) {
    if (this.Backend is not { } backend || this.Columns.IndexOf(column) is not (>= 0 and var index))
      return null;

    return style == ColumnHeaderAutoResizeStyle.HeaderSize ? this.HeaderFit(backend, column, index) : this.ContentFit(backend, index);
  }

  /// <summary>Fits the columns that still carry WinForms' -1 or -2, once the list can measure.</summary>
  private void FitAutoWidths() {
    if (this.Backend is null)
      return;

    var columns = this.Columns;
    for (var i = 0; i < columns.Count; ++i)
      if (columns[i].Width is var width and (ColumnHeader.AutoContentWidth or ColumnHeader.AutoHeaderWidth))
        columns[i].Width = width; // the setter measures now that it can
  }

  /// <inheritdoc/>
  private protected override void OnRealized(IControlPeer peer) {
    base.OnRealized(peer);
    this.FitAutoWidths();
  }

  /// <summary>The caption's width with the header's padding and icon; for the last shown column at least the rest of the client width.</summary>
  private int HeaderFit(IPlatformBackend backend, ColumnHeader column, int index) {
    var width = backend.MeasureText(column.Text, this.Theme.DefaultFont).Width + (2 * _CellPad) + 2;
    if (this.SmallImageList is { } list && ImageList.ResolveIndex(list, column.ImageIndex, column.ImageKey) is >= 0 and var image && image < list.Count)
      width += list.ImageSize.Width + _IconGap;

    var columns = this.Columns;
    if (this.ColumnAtDisplay(columns.Count - 1) != index)
      return width;

    var left = 0;
    for (var d = 0; d < columns.Count - 1; ++d)
      left += Math.Max(0, columns[this.ColumnAtDisplay(d)].Width);

    return Math.Max(width, this.Width - left);
  }

  /// <summary>The longest cell text of the column with the cell padding, and in the first column room for the check box and icon.</summary>
  private int ContentFit(IPlatformBackend backend, int index) {
    var font = this.Font;
    var longest = 0;
    var count = this.VirtualMode ? Math.Min(this.RowSourceCount, _topIndex + this.VisibleRowCount) : this.Items.Count;
    for (var i = this.VirtualMode ? Math.Min(_topIndex, count) : 0; i < count; ++i) {
      if (!this.TryGetRowItem(i, out var item))
        continue;

      var width = backend.MeasureText(GetColumnText(item, index), font).Width;
      if (index == 0 && (item.Image is not null || this.IconEntry(item).List is not null))
        width += this.CellSize.Height - 4 + _IconGap;

      longest = Math.Max(longest, width);
    }

    return longest + (2 * _CellPad) + (index == 0 ? this.CheckIndent : 0);
  }
}
