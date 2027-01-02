namespace Hawkynt.NativeForms;

/// <summary>What a press selects in a <see cref="DataGridView"/>, with the Windows Forms names and values.</summary>
public enum DataGridViewSelectionMode {
  /// <summary>A press selects the cell under it; Ctrl and Shift (with <see cref="DataGridView.MultiSelect"/>)
  /// toggle cells and select the rectangle from the anchor.</summary>
  CellSelect = 0,

  /// <summary>A press selects the whole row of the cell under it.</summary>
  FullRowSelect = 1,

  /// <summary>A press selects the whole column of the cell, or of the header, under it; the column headers
  /// select instead of sorting.</summary>
  FullColumnSelect = 2,

  /// <summary>A press on a cell selects that cell, a press on a row header the whole row. The default, as in
  /// WinForms.</summary>
  RowHeaderSelect = 3,

  /// <summary>A press on a cell selects that cell, a press on a column header the whole column; the column
  /// headers select instead of sorting.</summary>
  ColumnHeaderSelect = 4,
}
