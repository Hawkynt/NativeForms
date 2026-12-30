using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

[DesignerCategory("Data and visualization")]
public partial class DataGridView {
  /// <inheritdoc/>
  protected override AccessibleObject CreateAccessibilityInstance() => new DataGridViewAccessibleObject(this);

  /// <summary>
  /// Tells accessibility clients the current cell moved to <paramref name="cellAddress"/> (x the column, y the row
  /// index into <see cref="Items"/>), as WinForms does after it changed: the cell's element takes the focus.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException">The address names no column or no row.</exception>
  protected virtual void AccessibilityNotifyCurrentCellChanged(Point cellAddress) {
    ArgumentOutOfRangeException.ThrowIfNegative(cellAddress.X, nameof(cellAddress));
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(cellAddress.X, _columns.Count, nameof(cellAddress));
    ArgumentOutOfRangeException.ThrowIfNegative(cellAddress.Y, nameof(cellAddress));
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(cellAddress.Y, this.RowSourceCount, nameof(cellAddress));

    var row = this.AccessibleRowOf(cellAddress.Y);
    this.NotifyAccessible(AccessibleEvent.Selection, row);
    if (row is DataGridViewRow.DataGridViewRowAccessibleObject element && element.CellFor(cellAddress.X) is { } cell)
      this.NotifyAccessible(AccessibleEvent.Focus, cell);
  }

  /// <summary>Forgets the accessible rows, after the items, the sort or a filter changed.</summary>
  private void ResetAccessibleRows() {
    if (!this.HasAccessibilityObject)
      return;

    (this.AccessibilityObject as DataGridViewAccessibleObject)?.Reset();
    this.NotifyAccessible(AccessibleEvent.Reorder);
  }

  /// <summary>Tells the platform the current cell moved, so the screen reader follows it.</summary>
  private void NotifyAccessibleCurrentCell() {
    if (!this.HasAccessibilityObject || _selectedRowIndex < 0 || this.IsNewRow(_selectedRowIndex)
        || this.AccessibilityObject is not DataGridViewAccessibleObject grid)
      return;

    var row = grid.RowFor(_selectedRowIndex);
    this.NotifyAccessible(AccessibleEvent.Selection, row);
    if (row.CellFor(_currentColumnIndex) is { } cell)
      this.NotifyAccessible(AccessibleEvent.Focus, cell);
  }

  /// <summary>The element of a row: the one the grid's tree holds, or a new one when the grid's element is an
  /// application's own.</summary>
  internal AccessibleObject AccessibleRowOf(int modelIndex)
      => this.AccessibilityObject is DataGridViewAccessibleObject grid
          ? grid.RowFor(modelIndex)
          : this.CreateAccessibleRow(modelIndex);

  /// <summary>Makes the element of a row; a grid whose rows show more than their cells makes its own.</summary>
  private protected virtual DataGridViewRow.DataGridViewRowAccessibleObject CreateAccessibleRow(int modelIndex)
      => new DataGridViewRow(this, modelIndex).CreateAccessibleObject();

  /// <summary>The height of what lies over the top of the column header row and is no header.</summary>
  private protected virtual int HeaderBandHeight => 0;

  /// <summary>The element of a cell, the same way as <see cref="AccessibleRowOf"/>.</summary>
  internal AccessibleObject AccessibleCellOf(int columnIndex, int modelIndex)
      => this.AccessibleRowOf(modelIndex) is DataGridViewRow.DataGridViewRowAccessibleObject row && row.CellFor(columnIndex) is { } cell
          ? cell
          : DataGridViewCell.For(this, columnIndex, modelIndex).CreateAccessibleObject();

  // --- what the elements of rows and cells read, kept here beside the state they read ---

  internal int AccessibleColumnCount => _columns.Count;

  /// <summary>The model column indices in display order.</summary>
  internal int[] AccessibleColumnOrder() {
    this.EnsureDisplayMap();
    return _displayMap!;
  }

  /// <summary>Where a model row sits among the shown rows, or -1.</summary>
  internal int AccessibleShownIndexOf(int modelIndex)
      => this.AccessibilityObject is DataGridViewAccessibleObject grid ? grid.ShownIndexOf(modelIndex) : this.DisplayIndexOf(modelIndex);

  internal int DisplayIndexOf(int modelIndex) {
    this.EnsureSortMap();
    var count = this.RowSourceCount;
    for (var display = 0; display < count; ++display)
      if (this.ToModelIndex(display) == modelIndex)
        return display;

    return -1;
  }

  internal AccessibleStates AccessibleRowState(int modelIndex, Rectangle bounds) {
    var state = AccessibleStates.Selectable | AccessibleStates.Focusable;
    if (this.IsRowSelected(modelIndex))
      state |= AccessibleStates.Selected;

    if (bounds.IsEmpty)
      state |= AccessibleStates.Offscreen;

    return state;
  }

  internal Rectangle AccessibleRowBounds(int modelIndex) {
    var first = Rectangle.Empty;
    for (var column = 0; column < _columns.Count && first.IsEmpty; ++column)
      first = this.GetCellBounds(modelIndex, column);
    // A row of a grid without columns shows what lies below its cells.
    if (_columns.Count == 0 && this.TryGetRowTop(modelIndex, out var top, out var height))
      first = new(0, top, 1, height);

    return first.IsEmpty ? Rectangle.Empty : this.AccessibleScreenBounds(new(0, first.Y, this.Width, first.Height + this.RowStripHeightAt(modelIndex)));
  }

  internal Rectangle AccessibleRowHeaderBounds(int modelIndex) {
    if (!this.ShowRowHeaders)
      return Rectangle.Empty;

    var row = this.AccessibleRowBounds(modelIndex);
    return row.IsEmpty ? row : row with { Width = this.RowHeaderWidth };
  }

  /// <summary>The words an image cell's column gives its image, or <see langword="null"/> for any other cell.</summary>
  internal string? AccessibleImageDescription(int column)
      => (uint)column < (uint)_columns.Count && _columns[column] is { Kind: DataGridViewColumnKind.Image } images ? images.Description : null;

  internal string? AccessibleCellText(int column, int modelIndex)
      => this.TryGetRowItem(modelIndex, out var item) && (uint)column < (uint)_columns.Count
          ? this.GetDisplayText(_columns[column], item, modelIndex)
          : null;

  internal string? AccessibleHeaderText(int column) => (uint)column < (uint)_columns.Count ? _columns[column].HeaderText : null;

  internal AccessibleStates AccessibleCellState(int column, int modelIndex, Rectangle bounds) {
    var state = AccessibleStates.Selectable | AccessibleStates.Focusable;
    // As painted: through its selected row, its selected column or itself.
    if (this.IsCellSelected(column, modelIndex))
      state |= AccessibleStates.Selected;

    if (_selectedRowIndex == modelIndex && _currentColumnIndex == column && this.Focused)
      state |= AccessibleStates.Focused;

    if ((uint)column < (uint)_columns.Count && this.TryGetRowItem(modelIndex, out var item)) {
      var owning = _columns[column];
      if (this.IsCellReadOnly(item, owning))
        state |= AccessibleStates.ReadOnly;

      if (owning.Kind == DataGridViewColumnKind.Check)
        state |= this.CheckStateOf(owning, item) switch {
          CheckState.Checked => AccessibleStates.Checked,
          CheckState.Indeterminate => AccessibleStates.Mixed,
          _ => AccessibleStates.None,
        };
    }

    if (bounds.IsEmpty)
      state |= AccessibleStates.Offscreen;

    return state;
  }

  internal Rectangle AccessibleCellBounds(int column, int modelIndex) => this.AccessibleScreenBounds(this.GetCellBounds(modelIndex, column));

  internal void AccessibleCellFocus(int column, int modelIndex) {
    this.SelectedRowIndex = modelIndex;
    this.CurrentColumnIndex = column;
    this.Focus();
  }

  /// <summary>A cell's default action, as a click on its content does it: a check cell toggles, a button or a link
  /// raises <see cref="CellContentClick"/>, any other cell starts editing.</summary>
  internal void AccessibleCellAction(int column, int modelIndex) {
    if ((uint)column >= (uint)_columns.Count || !this.TryGetRowItem(modelIndex, out var item))
      return;

    var owning = _columns[column];
    switch (owning.Kind) {
      case DataGridViewColumnKind.Check:
        this.ContentClicked(modelIndex, column, isDouble: false);
        this.ToggleCheckCell(modelIndex, column, owning, item);
        break;
      case DataGridViewColumnKind.Button:
        if (owning.EnabledSelector?.Invoke(item) ?? true)
          this.ContentClicked(modelIndex, column, isDouble: false);
        break;
      case DataGridViewColumnKind.Link or DataGridViewColumnKind.Image:
        this.ContentClicked(modelIndex, column, isDouble: false);
        break;
      default:
        if (!this.IsCellReadOnly(item, owning))
          this.BeginEdit(modelIndex, column);
        break;
    }
  }

  internal Rectangle AccessibleColumnHeaderBounds(int column) {
    if (this.RowSourceCount == 0 || !this.ShowColumnHeaders)
      return Rectangle.Empty;

    var cell = this.GetCellBounds(this.ToModelIndex(Math.Max(0, _topRow)), column);
    return cell.IsEmpty ? Rectangle.Empty : this.AccessibleScreenBounds(new(cell.X, this.HeaderBandHeight, cell.Width, this.HeaderHeight - this.HeaderBandHeight));
  }

  internal Rectangle AccessibleTopRowBounds()
      => this.ShowColumnHeaders ? this.AccessibleScreenBounds(new(0, this.HeaderBandHeight, this.Width, this.HeaderHeight - this.HeaderBandHeight)) : Rectangle.Empty;

  /// <summary>
  /// The grid as a table: the column headers, then one row per shown data row (sorted and filtered as painted), each
  /// holding one cell per column named by the text it shows. Rows and cells are made when first asked for and kept by
  /// model index until the items change. The column headers sit in the table itself rather than under a
  /// <see cref="DataGridViewTopRowAccessibleObject"/>, as UI Automation and ATK read a table's header row.
  /// </summary>
  public class DataGridViewAccessibleObject(DataGridView owner) : ControlAccessibleObject(owner) {
    private Dictionary<int, DataGridViewRow.DataGridViewRowAccessibleObject>? _rows;
    private Dictionary<int, AccessibleObject>? _headers;
    private int[]? _shown;

    internal void Reset() {
      _rows = null;
      _headers = null;
      _shown = null;
    }

    /// <summary>How many column headers lead the children: one per column while headers are shown.</summary>
    private int HeaderCount => owner.ShowColumnHeaders ? owner._columns.Count : 0;

    /// <inheritdoc/>
    public override int GetChildCount() => this.HeaderCount + this.ShownRows();

    /// <inheritdoc/>
    public override AccessibleObject? GetChild(int index) {
      var columns = this.HeaderCount;
      if (index < 0)
        return null;

      if (index < columns)
        return this.HeaderAt(index);

      index -= columns;
      return index < this.ShownRows() ? this.RowFor(this.ModelRowAt(index)) : null;
    }

    /// <inheritdoc/>
    public override AccessibleObject? GetFocused()
        => owner._selectedRowIndex >= 0 && !owner.IsNewRow(owner._selectedRowIndex) ? this.RowFor(owner._selectedRowIndex).CellFor(owner._currentColumnIndex) : null;

    /// <inheritdoc/>
    public override AccessibleObject? GetSelected() => this.GetFocused();

    /// <inheritdoc/>
    /// <remarks>The cell under the point, else the column header, else the grid itself.</remarks>
    public override AccessibleObject? HitTest(int x, int y) {
      if (!this.Bounds.Contains(x, y))
        return null;

      var client = owner.PointToClient(new(x, y));
      if (owner.HitTest(client.X, client.Y) is { } hit) {
        if (hit.RowIndex >= 0 && hit.ColumnIndex >= 0)
          return this.RowFor(hit.RowIndex).CellFor(hit.ColumnIndex) ?? this;
        if (hit.RowIndex < 0 && hit.ColumnIndex >= 0 && owner.ShowColumnHeaders)
          return this.HeaderFor(hit.ColumnIndex);
        if (hit.RowIndex >= 0)
          return this.RowFor(hit.RowIndex);
      }

      return this;
    }

    internal DataGridViewRow.DataGridViewRowAccessibleObject RowFor(int modelIndex) {
      _rows ??= [];
      if (!_rows.TryGetValue(modelIndex, out var row))
        _rows[modelIndex] = row = owner.CreateAccessibleRow(modelIndex);

      return row;
    }

    /// <summary>The header of the column shown at <paramref name="index"/>.</summary>
    internal AccessibleObject HeaderAt(int index) => this.HeaderFor(owner.AccessibleColumnOrder()[index]);

    private AccessibleObject HeaderFor(int column) {
      _headers ??= [];
      if (!_headers.TryGetValue(column, out var header))
        _headers[column] = header = new DataGridViewColumnHeaderCell.DataGridViewColumnHeaderCellAccessibleObject(owner._columns[column].HeaderCell);

      return header;
    }

    /// <summary>How many data rows are shown; builds the display-to-model list when rows can be hidden.</summary>
    private int ShownRows() {
      owner.EnsureSortMap();
      var count = owner.RowSourceCount;
      if (!this.CanHideRows()) {
        _shown = null;
        return count;
      }

      var shown = new List<int>(count);
      for (var display = 0; display < count; ++display) {
        var model = owner.ToModelIndex(display);
        if (owner.TryGetRowItem(model, out var item) && !owner.IsRowHidden(item))
          shown.Add(model);
      }

      _shown = [.. shown];
      return _shown.Length;
    }

    private int ModelRowAt(int index) => _shown is { } shown ? shown[index] : owner.ToModelIndex(index);

    internal int ShownIndexOf(int modelIndex) => _shown is { } shown ? Array.IndexOf(shown, modelIndex) : owner.DisplayIndexOf(modelIndex);

    private bool CanHideRows() {
      if (owner.RowHiddenSelector is not null)
        return true;

      foreach (var column in owner._columns)
        if (column.Filter is not null)
          return true;

      return false;
    }
  }

  /// <summary>
  /// The row of column headers, as WinForms names it: a row whose children are the column headers. The grid's own
  /// tree keeps the headers in the table (see <see cref="DataGridViewAccessibleObject"/>); this element serves code
  /// that asks for the header row itself.
  /// </summary>
  public class DataGridViewTopRowAccessibleObject : AccessibleObject {
    private DataGridView? _owner;

    /// <summary>A top row of no grid yet; <see cref="Owner"/> sets it once.</summary>
    public DataGridViewTopRowAccessibleObject() { }

    /// <summary>The top row of <paramref name="owner"/>.</summary>
    public DataGridViewTopRowAccessibleObject(DataGridView? owner) => _owner = owner;

    /// <summary>The grid; set once.</summary>
    /// <exception cref="InvalidOperationException">The element already has a grid.</exception>
    public new DataGridView? Owner {
      get => _owner;
      set {
        if (_owner is not null)
          throw new InvalidOperationException("The top row already belongs to a grid.");

        _owner = value;
      }
    }

    /// <inheritdoc/>
    public override AccessibleObject? Parent => _owner?.AccessibilityObject;

    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.Row;

    /// <inheritdoc/>
    public override string? Name => "Top Row";

    /// <inheritdoc/>
    public override string? Value => this.Name;

    /// <inheritdoc/>
    public override AccessibleStates State => this.Bounds.IsEmpty ? AccessibleStates.Offscreen : AccessibleStates.None;

    /// <inheritdoc/>
    public override Rectangle Bounds => _owner?.AccessibleTopRowBounds() ?? Rectangle.Empty;

    /// <inheritdoc/>
    public override int GetChildCount() => _owner is { ShowColumnHeaders: true } grid ? grid._columns.Count : 0;

    /// <inheritdoc/>
    public override AccessibleObject? GetChild(int index)
        => _owner is { ShowColumnHeaders: true } grid && index >= 0 && index < grid._columns.Count && grid.AccessibilityObject is DataGridViewAccessibleObject table
            ? table.HeaderAt(index)
            : null;
  }
}
