using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms;

// WinForms' one-shot AutoResizeRowHeadersWidth (#715): the row header column sized to the row header values the
// rows show (DataGridViewRow.HeaderCell), at least wide enough for the current-row marker.
public partial class DataGridView {
  /// <summary>Sizes the row header column once to fit the row header values, as WinForms' method of that name. Does
  /// nothing before the grid is realized.</summary>
  /// <param name="rowHeadersWidthSizeMode">Which headers to fit: <see cref="DataGridViewRowHeadersWidthSizeMode.AutoSizeToAllHeaders"/>,
  /// <see cref="DataGridViewRowHeadersWidthSizeMode.AutoSizeToDisplayedHeaders"/> or
  /// <see cref="DataGridViewRowHeadersWidthSizeMode.AutoSizeToFirstHeader"/>.</param>
  /// <exception cref="ArgumentException">The mode is one of the two that size nothing.</exception>
  public void AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode rowHeadersWidthSizeMode)
      => this.AutoResizeRowHeadersWidth(-1, rowHeadersWidthSizeMode);

  /// <inheritdoc cref="AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode)"/>
  /// <param name="rowHeadersWidthSizeMode">Which headers to fit.</param>
  /// <param name="fixedColumnHeadersHeight">Ignored: the column header row keeps its height either way.</param>
  /// <param name="fixedRowsHeight">Ignored: rows keep their heights either way.</param>
  public void AutoResizeRowHeadersWidth(DataGridViewRowHeadersWidthSizeMode rowHeadersWidthSizeMode, bool fixedColumnHeadersHeight, bool fixedRowsHeight)
      => this.AutoResizeRowHeadersWidth(-1, rowHeadersWidthSizeMode);

  /// <summary>Widens the row header column once so the header of row <paramref name="rowIndex"/> fits, as WinForms'
  /// method of that name; a negative index fits the headers <paramref name="rowHeadersWidthSizeMode"/> names.</summary>
  /// <param name="rowIndex">The row whose header changed, or -1.</param>
  /// <param name="rowHeadersWidthSizeMode">Which headers to fit.</param>
  public void AutoResizeRowHeadersWidth(int rowIndex, DataGridViewRowHeadersWidthSizeMode rowHeadersWidthSizeMode) {
    if (rowHeadersWidthSizeMode is DataGridViewRowHeadersWidthSizeMode.EnableResizing or DataGridViewRowHeadersWidthSizeMode.DisableResizing)
      throw new ArgumentException("Choose a mode that sizes the row headers.", nameof(rowHeadersWidthSizeMode));
    if (rowIndex >= this.RowViewCount)
      throw new ArgumentOutOfRangeException(nameof(rowIndex), RowIndexOutOfRangeMessage);
    if (this.Backend is not { } backend)
      return;

    var widest = 0;
    if (rowIndex >= 0)
      widest = Math.Max(this.RowHeaderWidth, this.PreferredRowHeaderWidth(backend, rowIndex));
    else if (rowHeadersWidthSizeMode == DataGridViewRowHeadersWidthSizeMode.AutoSizeToFirstHeader)
      widest = this.RowViewCount > 0 ? this.PreferredRowHeaderWidth(backend, 0) : this.AutoRowHeaderWidth;
    else if (rowHeadersWidthSizeMode == DataGridViewRowHeadersWidthSizeMode.AutoSizeToDisplayedHeaders)
      widest = this.WidestDisplayedRowHeader(backend);
    else
      for (var row = 0; row < this.RowSourceCount; ++row)
        widest = Math.Max(widest, this.PreferredRowHeaderWidth(backend, row));

    this.RowHeaderWidth = Math.Max(widest, this.AutoRowHeaderWidth);
  }

  /// <inheritdoc cref="AutoResizeRowHeadersWidth(int, DataGridViewRowHeadersWidthSizeMode)"/>
  /// <param name="rowIndex">The row whose header changed, or -1.</param>
  /// <param name="rowHeadersWidthSizeMode">Which headers to fit.</param>
  /// <param name="fixedColumnHeadersHeight">Ignored: the column header row keeps its height either way.</param>
  /// <param name="fixedRowHeight">Ignored: the row keeps its height either way.</param>
  public void AutoResizeRowHeadersWidth(int rowIndex, DataGridViewRowHeadersWidthSizeMode rowHeadersWidthSizeMode, bool fixedColumnHeadersHeight, bool fixedRowHeight)
      => this.AutoResizeRowHeadersWidth(rowIndex, rowHeadersWidthSizeMode);

  /// <summary>The width a row header needs for its value: the marker zone, the text and the cell padding.</summary>
  private int PreferredRowHeaderWidth(IPlatformBackend backend, int rowIndex) {
    if (this.RowHeaderText(this.RowItemOrNull(rowIndex)) is not { Length: > 0 } text)
      return this.AutoRowHeaderWidth;

    var font = this.RowHeaderStyleOf(this.RowItemOrNull(rowIndex)).Font ?? this.Font;
    return _MarkerLeft + 4 + _CellPadding + backend.MeasureText(text, font).Width + _CellPadding;
  }

  /// <summary>The widest header of the rows the grid shows now.</summary>
  private int WidestDisplayedRowHeader(IPlatformBackend backend) {
    this.EnsureSortMap();
    var widest = 0;
    var count = this.RowSourceCount;
    var y = this.HeaderHeight;
    for (var display = this.FirstWalkRow; y < this.Height && display < count; display = this.NextWalkRow(display)) {
      var modelIndex = this.ToModelIndex(display);
      var item = this.GetRowItem(modelIndex);
      if (this.IsRowHidden(item))
        continue;

      widest = Math.Max(widest, this.PreferredRowHeaderWidth(backend, modelIndex));
      y += this.GetRowHeightFor(item, modelIndex);
    }

    return widest;
  }
}
