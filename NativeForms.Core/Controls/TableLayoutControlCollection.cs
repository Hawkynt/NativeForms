namespace Hawkynt.NativeForms;

/// <summary>
/// The child collection of a <see cref="TableLayoutPanel"/>: a <see cref="ControlCollection"/> that
/// can also place the control it adds into a cell, as in Windows Forms.
/// </summary>
/// <example>
/// <code>
/// var table = new TableLayoutPanel { ColumnCount = 2, RowCount = 2 };
/// table.Controls.Add(new Label { Text = "Name" }, 0, 0);
/// table.Controls.Add(new TextBox(), 1, 0);
/// </code>
/// </example>
public sealed class TableLayoutControlCollection : ControlCollection {
  private readonly TableLayoutPanel _table;

  internal TableLayoutControlCollection(TableLayoutPanel table) : base(table) => _table = table;

  /// <summary>The table this collection belongs to.</summary>
  public TableLayoutPanel Container => _table;

  /// <summary>
  /// Adds <paramref name="control"/> and pins it to the given cell; <c>-1</c> for a coordinate lets
  /// that coordinate auto-place.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="control"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="column"/> or <paramref name="row"/> is below -1.</exception>
  public void Add(Control control, int column, int row) {
    ArgumentNullException.ThrowIfNull(control);
    ArgumentOutOfRangeException.ThrowIfLessThan(column, -1);
    ArgumentOutOfRangeException.ThrowIfLessThan(row, -1);

    // Pinned before it joins, so the add lays the table out once with the child already in place.
    _table.SetCellPosition(control, column, row);
    this.Add(control);
  }
}
