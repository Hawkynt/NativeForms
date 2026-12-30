namespace Hawkynt.NativeForms;

/// <summary>
/// A cell asks for its error text (<see cref="DataGridView.CellErrorTextNeeded"/>). <see cref="ErrorText"/>
/// starts as the column's <see cref="DataGridViewColumn.ErrorTextSelector"/> result; a non-empty text shows
/// the error glyph in the cell and becomes its tooltip. Row indices refer to <see cref="DataGridView.Items"/>.
/// </summary>
public sealed class DataGridViewCellErrorTextNeededEventArgs : EventArgs {
  /// <summary>Creates the arguments for one cell.</summary>
  /// <param name="columnIndex">The column's index into <see cref="DataGridView.Columns"/>.</param>
  /// <param name="rowIndex">The row's index into <see cref="DataGridView.Items"/>.</param>
  /// <param name="errorText">The error text so far.</param>
  public DataGridViewCellErrorTextNeededEventArgs(int columnIndex, int rowIndex, string? errorText) => this.Reset(columnIndex, rowIndex, errorText);

  /// <summary>The column's index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; private set; }

  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; private set; }

  /// <summary>The cell's error text; empty for none.</summary>
  public string ErrorText {
    get => field ?? string.Empty;
    set => field = value;
  }

  /// <summary>Readies the instance for another cell; the paint path reuses one rather than allocate per cell.</summary>
  internal void Reset(int columnIndex, int rowIndex, string? errorText) {
    this.ColumnIndex = columnIndex;
    this.RowIndex = rowIndex;
    this.ErrorText = errorText ?? string.Empty;
  }
}
