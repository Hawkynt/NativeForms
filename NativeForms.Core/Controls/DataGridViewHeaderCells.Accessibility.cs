using System.Drawing;

namespace Hawkynt.NativeForms;

public sealed partial class DataGridViewColumnHeaderCell {
  /// <summary>A column header of the grid's accessible table, named by its caption.</summary>
  public class DataGridViewColumnHeaderCellAccessibleObject(DataGridViewColumnHeaderCell? owner) : AccessibleObject {
    /// <summary>The header cell.</summary>
    public new DataGridViewColumnHeaderCell? Owner => owner;

    /// <inheritdoc/>
    public override AccessibleObject? Parent => owner?.OwningColumn?.DataGridView?.AccessibilityObject;

    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.ColumnHeader;

    /// <inheritdoc/>
    public override string? Name => owner?.Value?.ToString();

    /// <inheritdoc/>
    public override string? Value => this.Name;

    /// <inheritdoc/>
    public override AccessibleStates State => this.Bounds.IsEmpty ? AccessibleStates.Offscreen : AccessibleStates.None;

    /// <inheritdoc/>
    public override Rectangle Bounds
        => owner?.OwningColumn is { DataGridView: { } grid } column ? grid.AccessibleColumnHeaderBounds(column.Index) : Rectangle.Empty;
  }
}

public sealed partial class DataGridViewRowHeaderCell {
  /// <summary>
  /// A row header, named by what it shows. The grid's own tree gives a row its cells only, as UI Automation and ATK
  /// read a table row; this element serves code that asks for the header itself.
  /// </summary>
  public class DataGridViewRowHeaderCellAccessibleObject(DataGridViewRowHeaderCell? owner) : AccessibleObject {
    /// <summary>The header cell.</summary>
    public new DataGridViewRowHeaderCell? Owner => owner;

    /// <inheritdoc/>
    public override AccessibleObject? Parent
        => owner is { DataGridView: { } grid, RowIndex: >= 0 } header ? grid.AccessibleRowOf(header.RowIndex) : null;

    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.RowHeader;

    /// <inheritdoc/>
    public override string? Name => owner?.Value?.ToString();

    /// <inheritdoc/>
    public override string? Value => this.Name;

    /// <inheritdoc/>
    public override AccessibleStates State {
      get {
        var state = AccessibleStates.Selectable;
        if (owner?.OwningRow is { Selected: true })
          state |= AccessibleStates.Selected;

        return this.Bounds.IsEmpty ? state | AccessibleStates.Offscreen : state;
      }
    }

    /// <inheritdoc/>
    public override Rectangle Bounds
        => owner is { DataGridView: { } grid, RowIndex: >= 0 } header ? grid.AccessibleRowHeaderBounds(header.RowIndex) : Rectangle.Empty;

    /// <inheritdoc/>
    /// <remarks>Selects the row, as a click on its header does.</remarks>
    public override void DoDefaultAction() => this.Select(AccessibleSelection.TakeFocus | AccessibleSelection.TakeSelection);

    /// <inheritdoc/>
    public override string? DefaultAction => "Select";

    /// <inheritdoc/>
    public override void Select(AccessibleSelection flags) => this.Parent?.Select(flags);
  }
}
