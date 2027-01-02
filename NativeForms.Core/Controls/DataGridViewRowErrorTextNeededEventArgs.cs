namespace Hawkynt.NativeForms;

/// <summary>
/// A row asks for its error text (<see cref="DataGridView.RowErrorTextNeeded"/>). <see cref="ErrorText"/>
/// starts as the grid's <see cref="DataGridView.RowErrorTextSelector"/> result; a non-empty text shows the
/// error glyph in the row header. Row indices refer to <see cref="DataGridView.Items"/>.
/// </summary>
public sealed class DataGridViewRowErrorTextNeededEventArgs : EventArgs {
  /// <summary>Creates the arguments for one row.</summary>
  /// <param name="rowIndex">The row's index into <see cref="DataGridView.Items"/>.</param>
  /// <param name="errorText">The error text so far.</param>
  public DataGridViewRowErrorTextNeededEventArgs(int rowIndex, string? errorText) => this.Reset(rowIndex, errorText);

  /// <summary>The row's index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; private set; }

  /// <summary>The row's error text; empty for none.</summary>
  public string ErrorText {
    get => field ?? string.Empty;
    set => field = value;
  }

  /// <summary>Readies the instance for another row; the paint path reuses one rather than allocate per row.</summary>
  internal void Reset(int rowIndex, string? errorText) {
    this.RowIndex = rowIndex;
    this.ErrorText = errorText ?? string.Empty;
  }
}
