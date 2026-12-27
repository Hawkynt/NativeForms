using System.Drawing;

namespace Hawkynt.NativeForms;

public sealed partial class DataGridViewRow {
  /// <summary>The row's element in the grid's accessible table (<see cref="DataGridView.DataGridViewAccessibleObject"/>).</summary>
  public AccessibleObject AccessibilityObject => this.DataGridView.AccessibleRowOf(this.Index);

  internal DataGridViewRowAccessibleObject CreateAccessibleObject() => new(this);

  /// <summary>
  /// A row of the grid's accessible table: named "Row n" by where it shows, selectable and focusable, its children
  /// one cell per column in display order.
  /// </summary>
  public class DataGridViewRowAccessibleObject : AccessibleObject {
    private DataGridViewRow? _owner;
    private AccessibleObject?[]? _cells;

    /// <summary>The element of no row yet; <see cref="Owner"/> sets it once.</summary>
    public DataGridViewRowAccessibleObject() { }

    /// <summary>The element of <paramref name="owner"/>.</summary>
    public DataGridViewRowAccessibleObject(DataGridViewRow? owner) => _owner = owner;

    /// <summary>The row; set once.</summary>
    /// <exception cref="InvalidOperationException">The element already has a row.</exception>
    public new DataGridViewRow? Owner {
      get => _owner;
      set {
        if (_owner is not null)
          throw new InvalidOperationException("The accessible object already belongs to a row.");

        _owner = value;
      }
    }

    /// <inheritdoc/>
    public override AccessibleObject? Parent => _owner?.DataGridView.AccessibilityObject;

    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.Row;

    /// <inheritdoc/>
    public override string? Name => _owner is { } row ? "Row " + (row.DataGridView.AccessibleShownIndexOf(row.Index) + 1) : null;

    /// <inheritdoc/>
    public override string? Value => this.Name;

    /// <inheritdoc/>
    public override AccessibleStates State => _owner is { } row ? row.DataGridView.AccessibleRowState(row.Index, this.Bounds) : AccessibleStates.None;

    /// <inheritdoc/>
    public override Rectangle Bounds => _owner is { } row ? row.DataGridView.AccessibleRowBounds(row.Index) : Rectangle.Empty;

    /// <inheritdoc/>
    public override int GetChildCount() => _owner?.DataGridView.AccessibleColumnCount ?? 0;

    /// <inheritdoc/>
    public override AccessibleObject? GetChild(int index) {
      if (_owner is not { } row)
        return null;

      var order = row.DataGridView.AccessibleColumnOrder();
      return (uint)index < (uint)order.Length ? this.CellFor(order[index]) : null;
    }

    /// <inheritdoc/>
    public override AccessibleObject? GetFocused()
        => _owner is { } row && row.DataGridView.SelectedRowIndex == row.Index ? this.CellFor(row.DataGridView.CurrentColumnIndex) : null;

    /// <inheritdoc/>
    public override AccessibleObject? GetSelected() => (this.State & AccessibleStates.Selected) != 0 ? this : null;

    /// <summary>The cell of a model column, or null when there is no such column.</summary>
    internal AccessibleObject? CellFor(int column) {
      if (_owner is not { } row)
        return null;

      var columns = row.DataGridView.AccessibleColumnCount;
      if ((uint)column >= (uint)columns)
        return null;

      if (_cells is null || _cells.Length != columns)
        _cells = new AccessibleObject?[columns];

      return _cells[column] ??= DataGridViewCell.For(row.DataGridView, column, row.Index).CreateAccessibleObject();
    }

    /// <inheritdoc/>
    public override void Focus() {
      if (_owner is { } row)
        row.DataGridView.SelectedRowIndex = row.Index;
    }

    /// <inheritdoc/>
    /// <remarks>Taking the focus makes the row current; taking, adding or removing the selection selects the row
    /// as <see cref="DataGridViewRow.Selected"/> does.</remarks>
    public override void Select(AccessibleSelection flags) {
      if (_owner is not { } row)
        return;

      if ((flags & AccessibleSelection.TakeFocus) != 0)
        this.Focus();

      if ((flags & AccessibleSelection.TakeSelection) != 0) {
        row.DataGridView.ClearSelection();
        row.Selected = true;
      } else if ((flags & AccessibleSelection.AddSelection) != 0)
        row.Selected = true;
      else if ((flags & AccessibleSelection.RemoveSelection) != 0)
        row.Selected = false;
    }
  }
}
