using System.Drawing;

namespace Hawkynt.NativeForms;

public partial class DataGridViewCell {
  /// <summary>The cell's element in the grid's accessible table, under its row's.</summary>
  public AccessibleObject AccessibilityObject => this.DataGridView.AccessibleCellOf(this.ColumnIndex, this.RowIndex);

  /// <summary>The element of the cell, of the kind its cell class has.</summary>
  internal virtual DataGridViewCellAccessibleObject CreateAccessibleObject() => new(this);

  /// <summary>
  /// A cell of the grid's accessible table: named by the text it shows (an image cell by its column's
  /// <see cref="DataGridViewColumn.Description"/>), described by its column's header, its value the shown text.
  /// Its default action is the click on its content: a check cell toggles, a button or a link raises
  /// <see cref="DataGridView.CellContentClick"/>, any other cell starts editing.
  /// </summary>
  public class DataGridViewCellAccessibleObject : AccessibleObject {
    private DataGridViewCell? _owner;

    /// <summary>The element of no cell yet; <see cref="Owner"/> sets it once.</summary>
    public DataGridViewCellAccessibleObject() { }

    /// <summary>The element of <paramref name="owner"/>.</summary>
    public DataGridViewCellAccessibleObject(DataGridViewCell? owner) => _owner = owner;

    /// <summary>The cell; set once.</summary>
    /// <exception cref="InvalidOperationException">The element already has a cell.</exception>
    public new DataGridViewCell? Owner {
      get => _owner;
      set {
        if (_owner is not null)
          throw new InvalidOperationException("The accessible object already belongs to a cell.");

        _owner = value;
      }
    }

    /// <inheritdoc/>
    public override AccessibleObject? Parent => _owner is { } cell ? cell.DataGridView.AccessibleRowOf(cell.RowIndex) : null;

    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.Cell;

    /// <inheritdoc/>
    public override string? Name
        => _owner is { } cell && cell.DataGridView.AccessibleImageDescription(cell.ColumnIndex) is { Length: > 0 } description ? description : this.Value;

    /// <inheritdoc/>
    /// <remarks>Setting it stores the text as the cell's <see cref="DataGridViewCell.Value"/>.</remarks>
    public override string? Value {
      get => _owner is { } cell ? cell.DataGridView.AccessibleCellText(cell.ColumnIndex, cell.RowIndex) : null;
      set {
        if (_owner is { } cell && (this.State & AccessibleStates.ReadOnly) == 0)
          cell.Value = value;
      }
    }

    /// <inheritdoc/>
    public override string? Description
        => _owner is not { } cell ? null
            : cell.DataGridView.AccessibleImageDescription(cell.ColumnIndex) is { Length: > 0 } description ? description
            : cell.DataGridView.AccessibleHeaderText(cell.ColumnIndex);

    /// <inheritdoc/>
    public override AccessibleStates State
        => _owner is { } cell ? cell.DataGridView.AccessibleCellState(cell.ColumnIndex, cell.RowIndex, this.Bounds) : AccessibleStates.None;

    /// <inheritdoc/>
    public override Rectangle Bounds => _owner is { } cell ? cell.DataGridView.AccessibleCellBounds(cell.ColumnIndex, cell.RowIndex) : Rectangle.Empty;

    /// <inheritdoc/>
    public override string? DefaultAction => (this.State & AccessibleStates.ReadOnly) == 0 ? "Edit" : null;

    /// <inheritdoc/>
    public override void DoDefaultAction() {
      if (_owner is { } cell)
        cell.DataGridView.AccessibleCellAction(cell.ColumnIndex, cell.RowIndex);
    }

    /// <inheritdoc/>
    public override void Focus() {
      if (_owner is { } cell)
        cell.DataGridView.AccessibleCellFocus(cell.ColumnIndex, cell.RowIndex);
    }

    /// <inheritdoc/>
    /// <remarks>Taking the focus makes the cell current; taking the selection selects only it, adding or removing
    /// selects or deselects it as <see cref="DataGridViewCell.Selected"/> does.</remarks>
    public override void Select(AccessibleSelection flags) {
      if (_owner is not { } cell)
        return;

      if ((flags & AccessibleSelection.TakeFocus) != 0)
        this.Focus();

      if ((flags & AccessibleSelection.TakeSelection) != 0) {
        cell.DataGridView.ClearSelection();
        cell.Selected = true;
      } else if ((flags & AccessibleSelection.AddSelection) != 0)
        cell.Selected = true;
      else if ((flags & AccessibleSelection.RemoveSelection) != 0)
        cell.Selected = false;
    }
  }
}

public sealed partial class DataGridViewTextBoxCell {
  internal override DataGridViewCellAccessibleObject CreateAccessibleObject() => new DataGridViewTextBoxCellAccessibleObject(this);

  /// <summary>The element of a text cell: a cell whose value is its text.</summary>
  public class DataGridViewTextBoxCellAccessibleObject(DataGridViewCell? owner) : DataGridViewCellAccessibleObject(owner);
}

public sealed partial class DataGridViewCheckBoxCell {
  internal override DataGridViewCellAccessibleObject CreateAccessibleObject() => new DataGridViewCheckBoxCellAccessibleObject(this);

  /// <summary>The element of a check cell: a check button, checked or mixed as it paints, toggled by its action.</summary>
  public class DataGridViewCheckBoxCellAccessibleObject(DataGridViewCell? owner) : DataGridViewCellAccessibleObject(owner) {
    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.CheckButton;

    /// <inheritdoc/>
    public override string? DefaultAction
        => (this.State & AccessibleStates.ReadOnly) != 0 ? null : (this.State & AccessibleStates.Checked) != 0 ? "Uncheck" : "Check";
  }
}

public sealed partial class DataGridViewComboBoxCell {
  internal override DataGridViewCellAccessibleObject CreateAccessibleObject() => new DataGridViewComboBoxCellAccessibleObject(this);

  /// <summary>The element of a combo box cell.</summary>
  public class DataGridViewComboBoxCellAccessibleObject(DataGridViewCell? owner) : DataGridViewCellAccessibleObject(owner) {
    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.ComboBox;
  }
}

public sealed partial class DataGridViewButtonCell {
  internal override DataGridViewCellAccessibleObject CreateAccessibleObject() => new DataGridViewButtonCellAccessibleObject(this);

  /// <summary>The element of a button cell: a push button whose action raises <see cref="DataGridView.CellContentClick"/>.</summary>
  public class DataGridViewButtonCellAccessibleObject(DataGridViewCell? owner) : DataGridViewCellAccessibleObject(owner) {
    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.PushButton;

    /// <inheritdoc/>
    public override string? DefaultAction => "Press";
  }
}

public sealed partial class DataGridViewLinkCell {
  internal override DataGridViewCellAccessibleObject CreateAccessibleObject() => new DataGridViewLinkCellAccessibleObject(this);

  /// <summary>
  /// The element of a link cell: a link whose action raises <see cref="DataGridView.CellContentClick"/>, named by its
  /// text; an empty cell shows no link to follow and is a plain cell.
  /// </summary>
  public class DataGridViewLinkCellAccessibleObject(DataGridViewCell? owner) : DataGridViewCellAccessibleObject(owner) {
    /// <inheritdoc/>
    public override AccessibleRole Role => string.IsNullOrEmpty(this.Value) ? AccessibleRole.Cell : AccessibleRole.Link;

    /// <inheritdoc/>
    public override string? DefaultAction => "Click";
  }
}

public sealed partial class DataGridViewImageCell {
  internal override DataGridViewCellAccessibleObject CreateAccessibleObject() => new DataGridViewImageCellAccessibleObject(this);

  /// <summary>The element of an image cell: a graphic named by its column's <see cref="DataGridViewColumn.Description"/>.</summary>
  public class DataGridViewImageCellAccessibleObject(DataGridViewCell? owner) : DataGridViewCellAccessibleObject(owner) {
    /// <inheritdoc/>
    public override AccessibleRole Role => AccessibleRole.Graphic;

    /// <inheritdoc/>
    public override string? DefaultAction => null;
  }
}
