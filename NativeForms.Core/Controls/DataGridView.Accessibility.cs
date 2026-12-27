using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

[DesignerCategory("Data and visualization")]
public partial class DataGridView {
  /// <inheritdoc/>
  protected override AccessibleObject CreateAccessibilityInstance() => new GridAccessibleObject(this);

  /// <summary>Forgets the accessible rows, after the items, the sort or a filter changed.</summary>
  private void ResetAccessibleRows() {
    if (!this.HasAccessibilityObject)
      return;

    ((GridAccessibleObject)this.AccessibilityObject).Reset();
    this.NotifyAccessible(AccessibleEvent.Reorder);
  }

  /// <summary>Tells the platform the current cell moved, so the screen reader follows it.</summary>
  private void NotifyAccessibleCurrentCell() {
    if (!this.HasAccessibilityObject || _selectedRowIndex < 0 || this.IsNewRow(_selectedRowIndex))
      return;

    var grid = (GridAccessibleObject)this.AccessibilityObject;
    var row = grid.RowFor(_selectedRowIndex);
    this.NotifyAccessible(AccessibleEvent.Selection, row);
    if (row.CellFor(_currentColumnIndex) is { } cell)
      this.NotifyAccessible(AccessibleEvent.Focus, cell);
  }

  /// <summary>
  /// The grid as a table: the column headers, then one row per shown data row (sorted and filtered as
  /// painted), each holding one cell per column named by the text it shows. Rows and cells are made when
  /// first asked for and kept by model index until the items change.
  /// </summary>
  private sealed class GridAccessibleObject(DataGridView grid) : ControlAccessibleObject(grid) {
    private Dictionary<int, RowAccessibleObject>? _rows;
    private Dictionary<int, AccessibleObject>? _headers;
    private int[]? _shown;

    public DataGridView Grid => grid;

    public void Reset() {
      _rows = null;
      _headers = null;
      _shown = null;
    }

    /// <summary>How many column headers lead the children: one per column while headers are shown.</summary>
    private int HeaderCount => grid.ShowColumnHeaders ? grid._columns.Count : 0;

    public override int GetChildCount() => this.HeaderCount + this.ShownRows();

    public override AccessibleObject? GetChild(int index) {
      var columns = this.HeaderCount;
      if (index < 0)
        return null;

      if (index < columns) {
        var map = this.ColumnOrder();
        return this.HeaderFor(map[index]);
      }

      index -= columns;
      return index < this.ShownRows() ? this.RowFor(this.ModelRowAt(index)) : null;
    }

    public override AccessibleObject? GetFocused()
        => grid._selectedRowIndex >= 0 && !grid.IsNewRow(grid._selectedRowIndex) ? this.RowFor(grid._selectedRowIndex).CellFor(grid._currentColumnIndex) : null;

    public RowAccessibleObject RowFor(int modelIndex) {
      _rows ??= [];
      if (!_rows.TryGetValue(modelIndex, out var row))
        _rows[modelIndex] = row = new(this, modelIndex);

      return row;
    }

    private AccessibleObject HeaderFor(int column) {
      _headers ??= [];
      if (!_headers.TryGetValue(column, out var header))
        _headers[column] = header = new HeaderAccessibleObject(this, column);

      return header;
    }

    /// <summary>The model column indices in display order.</summary>
    public int[] ColumnOrder() {
      grid.EnsureDisplayMap();
      return grid._displayMap!;
    }

    /// <summary>How many data rows are shown; builds the display-to-model list when rows can be hidden.</summary>
    private int ShownRows() {
      grid.EnsureSortMap();
      var count = grid.RowSourceCount;
      if (!this.CanHideRows()) {
        _shown = null;
        return count;
      }

      var shown = new List<int>(count);
      for (var display = 0; display < count; ++display) {
        var model = grid.ToModelIndex(display);
        if (grid.TryGetRowItem(model, out var item) && !grid.IsRowHidden(item))
          shown.Add(model);
      }

      _shown = [.. shown];
      return _shown.Length;
    }

    private int ModelRowAt(int index) => _shown is { } shown ? shown[index] : grid.ToModelIndex(index);

    /// <summary>Where a model row sits among the shown rows, or -1.</summary>
    public int ShownIndexOf(int modelIndex) {
      if (_shown is { } shown)
        return Array.IndexOf(shown, modelIndex);

      var count = grid.RowSourceCount;
      for (var display = 0; display < count; ++display)
        if (grid.ToModelIndex(display) == modelIndex)
          return display;

      return -1;
    }

    private bool CanHideRows() {
      if (grid.RowHiddenSelector is not null)
        return true;

      foreach (var column in grid._columns)
        if (column.Filter is not null)
          return true;

      return false;
    }
  }

  /// <summary>One data row: its cells in display order.</summary>
  private sealed class RowAccessibleObject(GridAccessibleObject table, int modelIndex) : AccessibleObject {
    private AccessibleObject?[]? _cells;

    public int ModelIndex => modelIndex;

    public DataGridView Grid => table.Grid;

    public override AccessibleObject Parent => table;

    public override AccessibleRole Role => AccessibleRole.Row;

    public override string Name => "Row " + (table.ShownIndexOf(modelIndex) + 1);

    public override AccessibleStates State {
      get {
        var state = AccessibleStates.Selectable | AccessibleStates.Focusable;
        if (this.Grid.IsRowSelected(modelIndex))
          state |= AccessibleStates.Selected;

        if (this.Bounds.IsEmpty)
          state |= AccessibleStates.Offscreen;

        return state;
      }
    }

    public override Rectangle Bounds {
      get {
        var grid = this.Grid;
        var first = Rectangle.Empty;
        for (var column = 0; column < grid._columns.Count && first.IsEmpty; ++column)
          first = grid.GetCellBounds(modelIndex, column);

        return first.IsEmpty ? Rectangle.Empty : grid.AccessibleScreenBounds(new(0, first.Y, grid.Width, first.Height));
      }
    }

    public override int GetChildCount() => this.Grid._columns.Count;

    public override AccessibleObject? GetChild(int index) {
      var order = table.ColumnOrder();
      return (uint)index < (uint)order.Length ? this.CellFor(order[index]) : null;
    }

    /// <summary>The cell of a model column, or null when there is no such column.</summary>
    public AccessibleObject? CellFor(int column) {
      var columns = this.Grid._columns.Count;
      if ((uint)column >= (uint)columns)
        return null;

      if (_cells is null || _cells.Length != columns)
        _cells = new AccessibleObject?[columns];

      return _cells[column] ??= new CellAccessibleObject(this, column);
    }

    public override void Focus() => this.Grid.SelectedRowIndex = modelIndex;
  }

  /// <summary>One cell, named by the text it shows.</summary>
  private sealed class CellAccessibleObject(RowAccessibleObject row, int column) : AccessibleObject {
    public override AccessibleObject Parent => row;

    public override AccessibleRole Role => AccessibleRole.Cell;

    public override string? Name
        => this.ImageDescription is { Length: > 0 } description ? description : this.Value;

    /// <summary>The words an image cell's column gives its image, or <see langword="null"/> for any other cell.</summary>
    private string? ImageDescription
        => (uint)column < (uint)row.Grid._columns.Count && row.Grid._columns[column] is { Kind: DataGridViewColumnKind.Image } images
            ? images.Description
            : null;

    public override string? Value {
      get {
        var grid = row.Grid;
        return grid.TryGetRowItem(row.ModelIndex, out var item) && (uint)column < (uint)grid._columns.Count
            ? grid.GetDisplayText(grid._columns[column], item, row.ModelIndex)
            : null;
      }
    }

    public override string? Description
        => this.ImageDescription is { Length: > 0 } description ? description
            : (uint)column < (uint)row.Grid._columns.Count ? row.Grid._columns[column].HeaderText : null;

    public override AccessibleStates State {
      get {
        var grid = row.Grid;
        var state = AccessibleStates.Selectable | AccessibleStates.Focusable;
        // As painted: through its selected row, its selected column or itself.
        if (grid.IsCellSelected(column, row.ModelIndex))
          state |= AccessibleStates.Selected;

        if (grid._selectedRowIndex == row.ModelIndex && grid._currentColumnIndex == column && grid.Focused)
          state |= AccessibleStates.Focused;

        if ((uint)column < (uint)grid._columns.Count && grid.TryGetRowItem(row.ModelIndex, out var item)
            && grid.IsCellReadOnly(item, grid._columns[column]))
          state |= AccessibleStates.ReadOnly;

        if (this.Bounds.IsEmpty)
          state |= AccessibleStates.Offscreen;

        return state;
      }
    }

    public override Rectangle Bounds => row.Grid.AccessibleScreenBounds(row.Grid.GetCellBounds(row.ModelIndex, column));

    public override void Focus() {
      var grid = row.Grid;
      grid.SelectedRowIndex = row.ModelIndex;
      grid.CurrentColumnIndex = column;
      grid.Focus();
    }
  }

  /// <summary>One column header.</summary>
  private sealed class HeaderAccessibleObject(GridAccessibleObject table, int column) : AccessibleObject {
    public override AccessibleObject Parent => table;

    public override AccessibleRole Role => AccessibleRole.ColumnHeader;

    public override string? Name
        => (uint)column < (uint)table.Grid._columns.Count ? table.Grid._columns[column].HeaderText : null;

    public override Rectangle Bounds {
      get {
        var grid = table.Grid;
        if (grid.RowSourceCount == 0)
          return Rectangle.Empty;

        var cell = grid.GetCellBounds(grid.ToModelIndex(Math.Max(0, grid._topRow)), column);
        return cell.IsEmpty ? Rectangle.Empty : grid.AccessibleScreenBounds(new(cell.X, 0, cell.Width, grid.HeaderHeight));
      }
    }
  }
}
