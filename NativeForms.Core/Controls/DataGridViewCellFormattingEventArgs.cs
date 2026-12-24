namespace Hawkynt.NativeForms;

/// <summary>
/// A cell about to be shown (<see cref="DataGridView.CellFormatting"/>): the value its column selects and the
/// style it inherited. A handler may replace <see cref="Value"/> — the style still formats a replaced value
/// unless <see cref="FormattingApplied"/> says the handler already made it the text to show — and may change
/// any member of <see cref="CellStyle"/>, which the cell is then painted with. Row indices refer to
/// <see cref="DataGridView.Items"/> (the model order).
/// </summary>
public sealed class DataGridViewCellFormattingEventArgs : EventArgs {
  private DataGridViewCellStyle _cellStyle;

  /// <summary>Creates the arguments for one cell.</summary>
  /// <param name="columnIndex">The column's index into <see cref="DataGridView.Columns"/>.</param>
  /// <param name="rowIndex">The row's index into <see cref="DataGridView.Items"/>.</param>
  /// <param name="value">The value the column selects.</param>
  /// <param name="cellStyle">The style the cell inherited.</param>
  public DataGridViewCellFormattingEventArgs(int columnIndex, int rowIndex, object? value, DataGridViewCellStyle cellStyle) {
    this.Reset(columnIndex, rowIndex, value, cellStyle);
  }

  /// <summary>The column's index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; private set; }

  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; private set; }

  /// <summary>The value to show; replace it to show something else.</summary>
  public object? Value { get; set; }

  /// <summary>
  /// The style the cell is painted with. Returned by reference, so <c>e.CellStyle.BackColor = c</c> changes
  /// it in place, the way the reference-typed WinForms style does.
  /// </summary>
  public ref DataGridViewCellStyle CellStyle => ref _cellStyle;

  /// <summary>Whether <see cref="Value"/> is already the text to show, so the style does not format it again.</summary>
  public bool FormattingApplied { get; set; }

  /// <summary>Readies the instance for another cell; the paint path reuses one rather than allocate per cell.</summary>
  internal void Reset(int columnIndex, int rowIndex, object? value, in DataGridViewCellStyle cellStyle) {
    this.ColumnIndex = columnIndex;
    this.RowIndex = rowIndex;
    this.Value = value;
    _cellStyle = cellStyle;
    this.FormattingApplied = false;
  }
}
