namespace Hawkynt.NativeForms;

/// <summary>
/// A cell of a <see cref="DataGridView"/>: a view over one column of one row item, as the row's
/// <see cref="DataGridViewRow.Cells"/> and <see cref="DataGridView.SelectedCells"/> hand it out. The grid keeps no
/// cell objects, so two views of the same cell are equal rather than the same object.
/// </summary>
public sealed class DataGridViewCell : IEquatable<DataGridViewCell> {
  internal DataGridViewCell(DataGridView grid, int columnIndex, int rowIndex) {
    this.DataGridView = grid;
    this.ColumnIndex = columnIndex;
    this.RowIndex = rowIndex;
  }

  /// <summary>The grid the cell belongs to.</summary>
  public DataGridView DataGridView { get; }

  /// <summary>The cell's column index into <see cref="DataGridView.Columns"/>.</summary>
  public int ColumnIndex { get; }

  /// <summary>The cell's row index into <see cref="DataGridView.Items"/>.</summary>
  public int RowIndex { get; }

  /// <summary>The column the cell is in.</summary>
  public DataGridViewColumn OwningColumn => this.DataGridView.Columns[this.ColumnIndex];

  /// <summary>The row the cell is in.</summary>
  public DataGridViewRow OwningRow => new(this.DataGridView, this.RowIndex);

  /// <summary>
  /// The cell's value: the column's <see cref="DataGridViewColumn.ValueSelector"/> over the row item. Setting it
  /// stores through the column's <see cref="DataGridViewColumn.ValueSetter"/>, else its
  /// <see cref="DataGridViewColumn.TextSetter"/> with the value's text, else into an unbound <c>object?[]</c> row at
  /// the column's index, and raises <see cref="DataGridView.CellValueChanged"/>; a column with none of them
  /// throws <see cref="NotSupportedException"/>.
  /// </summary>
  public object? Value {
    get => this.DataGridView.GetCellValue(this.ColumnIndex, this.RowIndex);
    set => this.DataGridView.SetCellValue(this.ColumnIndex, this.RowIndex, value);
  }

  /// <summary>The text the cell shows (a <see cref="string"/>), through the column's display selectors and
  /// <see cref="DataGridView.CellFormatting"/>.</summary>
  public object? FormattedValue => this.DataGridView.GetCellFormattedValue(this.ColumnIndex, this.RowIndex);

  /// <summary>Whether the cell is selected, through its row, its column or itself.</summary>
  public bool Selected => this.DataGridView.IsCellSelected(this.ColumnIndex, this.RowIndex);

  /// <inheritdoc/>
  public bool Equals(DataGridViewCell? other)
      => other is not null && ReferenceEquals(other.DataGridView, this.DataGridView) && other.ColumnIndex == this.ColumnIndex && other.RowIndex == this.RowIndex;

  /// <inheritdoc/>
  public override bool Equals(object? obj) => obj is DataGridViewCell other && this.Equals(other);

  /// <inheritdoc/>
  public override int GetHashCode() => HashCode.Combine(this.DataGridView, this.ColumnIndex, this.RowIndex);

  /// <inheritdoc/>
  public override string ToString() => "DataGridViewCell { ColumnIndex=" + this.ColumnIndex + ", RowIndex=" + this.RowIndex + " }";
}
