using System.Data;
using System.Drawing;
using System.Runtime.CompilerServices;

namespace Hawkynt.NativeForms.WinForms;

/// <summary>
/// A cell of the .NET Framework <c>DataGrid</c> by its row and column number, as <c>System.Windows.Forms.DataGridCell</c>
/// (#762). The import turns a <c>DataGrid</c> into a <see cref="DataGridView"/>; code that passes cells around keeps
/// this value, and <see cref="DataGridCompat"/> takes it where the grid did.
/// </summary>
public struct DataGridCell : IEquatable<DataGridCell> {
  /// <summary>A cell at <paramref name="r"/>, <paramref name="c"/>.</summary>
  public DataGridCell(int r, int c) {
    this.RowNumber = r;
    this.ColumnNumber = c;
  }

  /// <summary>The row, from 0.</summary>
  public int RowNumber { get; set; }

  /// <summary>The column, from 0.</summary>
  public int ColumnNumber { get; set; }

  /// <inheritdoc/>
  public readonly bool Equals(DataGridCell other) => this.RowNumber == other.RowNumber && this.ColumnNumber == other.ColumnNumber;

  /// <inheritdoc/>
  public override readonly bool Equals(object? obj) => obj is DataGridCell other && this.Equals(other);

  /// <summary>The hash WinForms gives a cell, from its row and column.</summary>
  public override readonly int GetHashCode() => ((~this.RowNumber * (this.ColumnNumber + 1)) & 0x00ffff00) >> 8;

  /// <summary>The cell as WinForms writes it: <c>DataGridCell {RowNumber = 1, ColumnNumber = 0}</c>.</summary>
  public override readonly string ToString() => $"DataGridCell {{RowNumber = {this.RowNumber}, ColumnNumber = {this.ColumnNumber}}}";
}

/// <summary>Whether a .NET Framework <c>DataGrid</c> draws lines between its cells (#762).</summary>
public enum DataGridLineStyle {
  /// <summary>No lines: <see cref="DataGridView.ShowGridLines"/> off.</summary>
  None,

  /// <summary>Solid lines: <see cref="DataGridView.ShowGridLines"/> on.</summary>
  Solid,
}

/// <summary>
/// What a .NET Framework <c>DataGrid</c> wrote in its parent rows (#762). The import drops the parent rows, which only
/// show after navigating to related rows; the value stays for code that keeps it.
/// </summary>
public enum DataGridParentRowsLabelStyle {
  /// <summary>No label.</summary>
  None,

  /// <summary>The parent table's name.</summary>
  TableName,

  /// <summary>The parent column's name.</summary>
  ColumnName,

  /// <summary>Both names.</summary>
  Both,
}

/// <summary>
/// The members of the .NET Framework <c>DataGrid</c> and <c>DataGridTableStyle</c> that their successor,
/// <see cref="DataGridView"/>, carries under other names or with other parameters (#762). The import folds the table
/// style that applies into the grid, so both types' members land here.
/// </summary>
public static class DataGridCompat {
  extension(DataGridView grid) {
    /// <summary>
    /// Whether lines are drawn between the cells, as WinForms' <c>DataGrid.GridLineStyle</c>:
    /// <see cref="DataGridView.ShowGridLines"/>.
    /// </summary>
    public DataGridLineStyle GridLineStyle {
      get => grid.ShowGridLines ? DataGridLineStyle.Solid : DataGridLineStyle.None;
      set => grid.ShowGridLines = value != DataGridLineStyle.None;
    }

    /// <summary>The bounds of a cell, as WinForms' <c>DataGrid.GetCellBounds(DataGridCell)</c>.</summary>
    public Rectangle GetCellBounds(DataGridCell dgc) => grid.GetCellBounds(dgc.RowNumber, dgc.ColumnNumber);

    /// <summary>The bounds of the current cell, as WinForms' <c>DataGrid.GetCurrentCellBounds</c>.</summary>
    public Rectangle GetCurrentCellBounds() => grid.GetCellBounds(grid.SelectedRowIndex, grid.CurrentColumnIndex);

    /// <summary>What is at a point of the grid, as WinForms' <c>DataGrid.HitTest(Point)</c>.</summary>
    public DataGridView.HitTestInfo HitTest(Point position) => grid.HitTest(position.X, position.Y);

    /// <summary>
    /// Starts editing a cell, as WinForms' <c>DataGrid.BeginEdit(DataGridColumnStyle, int)</c>: the cell of
    /// <paramref name="gridColumn"/> in row <paramref name="rowNumber"/>; <see langword="false"/> when the grid refuses.
    /// </summary>
    public bool BeginEdit(DataGridViewColumn gridColumn, int rowNumber)
      => grid.Columns.IndexOf(gridColumn) is var column and >= 0 && grid.BeginEdit(rowNumber, column);

    /// <summary>
    /// Ends editing, as WinForms' <c>DataGrid.EndEdit(DataGridColumnStyle, int, bool)</c>: with
    /// <paramref name="shouldAbort"/> the edit is cancelled, else committed; <see langword="false"/> when the commit is
    /// refused. The column and row are those being edited, as in WinForms, which ignores them too.
    /// </summary>
    public bool EndEdit(DataGridViewColumn gridColumn, int rowNumber, bool shouldAbort) {
      if (!shouldAbort)
        return grid.EndEdit();

      grid.CancelEdit();
      return true;
    }

    /// <summary>
    /// Whether a row is selected, as WinForms' <c>DataGrid.IsSelected</c>: the selected row (where <c>Select</c> and
    /// <c>CurrentRowIndex</c> put it) or a row selected as a whole.
    /// </summary>
    public bool IsSelected(int row) => row >= 0 && row < grid.Rows.Count && (grid.SelectedRowIndex == row || grid.Rows[row].Selected);

    /// <summary>
    /// Takes a row out of the selection, as WinForms' <c>DataGrid.UnSelect</c>: a row selected as a whole is deselected,
    /// and the selected row leaves no row selected.
    /// </summary>
    public void UnSelect(int row) {
      if (row < 0 || row >= grid.Rows.Count)
        return;
      if (grid.Rows[row].Selected)
        grid.Rows[row].Selected = false;
      if (grid.SelectedRowIndex == row)
        grid.SelectedRowIndex = -1;
    }

    /// <summary>
    /// Whether a row shows the links to its related rows, as WinForms' <c>DataGrid.IsExpanded</c>: never, since a
    /// <see cref="DataGridView"/> shows one table without relations. The package's <see cref="DataGrid"/> has rows that expand.
    /// </summary>
    [Obsolete(OneTable)]
    public bool IsExpanded(int rowNumber) => false;

    /// <summary>Does nothing, where WinForms' <c>DataGrid.Expand</c> showed a row's links: the package's <see cref="DataGrid"/> does (#1136).</summary>
    [Obsolete(OneTable)]
    public void Expand(int row) { }

    /// <summary>Does nothing, where WinForms' <c>DataGrid.Collapse</c> hid a row's links: the package's <see cref="DataGrid"/> does (#1136).</summary>
    [Obsolete(OneTable)]
    public void Collapse(int row) { }

    /// <summary>Does nothing, where WinForms' <c>DataGrid.NavigateTo</c> showed the related rows: the package's <see cref="DataGrid"/> does (#1136).</summary>
    [Obsolete(OneTable)]
    public void NavigateTo(int rowNumber, string relationName) { }

    /// <summary>Does nothing, where WinForms' <c>DataGrid.NavigateBack</c> left the related rows: the package's <see cref="DataGrid"/> does (#1136).</summary>
    [Obsolete(OneTable)]
    public void NavigateBack() { }
  }

  /// <summary>What the compiler says of a navigation member on a grid that cannot navigate (#1153).</summary>
  private const string OneTable = "A DataGridView shows one table and does not navigate to related rows, so this has no effect. Hawkynt.NativeForms.WinForms.DataGrid does.";

  /// <summary>The field each column of a <c>MappingName</c> reads.</summary>
  private static readonly ConditionalWeakTable<DataGridViewColumn, string> _mappings = new();

  extension(DataGridViewColumn column) {
    /// <summary>
    /// The field of each row the column shows and edits, as WinForms' <c>DataGridColumnStyle.MappingName</c> (#1124): of a
    /// <see cref="DataRow"/> or <see cref="DataRowView"/> by its name, of any other item its <c>[Bindable]</c> member
    /// (<see cref="DataGridViewColumn.DataPropertyName"/>). A field without a value shows <c>(null)</c>, or what the
    /// column's <see cref="DataGridViewCellStyle.NullValue"/> says.
    /// </summary>
    public string MappingName {
      get => _mappings.TryGetValue(column, out var name) ? name : string.Empty;
      set {
        ArgumentNullException.ThrowIfNull(column);
        value ??= string.Empty;
        _mappings.AddOrUpdate(column, value);
        column.DataPropertyName = value;
        if (value.Length == 0)
          return;

        var (read, write) = (column.ValueSelector, column.TextSetter);
        column.ValueSelector = item => RowOf(item, value) is { } row ? row[value] : read(item);
        column.TextSetter = (item, text) => {
          if (RowOf(item, value) is { } row)
            row[value] = text.Length == 0 || text == column.DefaultCellStyle.NullValue as string ? DBNull.Value : text;
          else
            write?.Invoke(item, text);
        };
        if (column.Kind == DataGridViewColumnKind.Check) {
          column.CheckedSelector = item => column.ValueSelector(item) is true;
          column.CheckedSetter = (item, value) => column.TextSetter?.Invoke(item, value ? bool.TrueString : bool.FalseString);
        } else if (column.DefaultCellStyle.IsNullValueDefault)
          column.DefaultCellStyle = column.DefaultCellStyle with { NullValue = "(null)" };
      }
    }
  }

  /// <summary>The data row an item is or shows, when its table has the field.</summary>
  private static DataRow? RowOf(object? item, string field)
    => (item is DataRowView view ? view.Row : item as DataRow) is { } row && row.Table.Columns.Contains(field) ? row : null;
}
