namespace Hawkynt.NativeForms;

/// <summary>
/// What a <see cref="DataGridView"/> highlights for its selected rows. Selection itself stays row based
/// (<see cref="DataGridView.SelectedRowIndex"/>, <see cref="DataGridView.SelectedItems"/>); the mode decides
/// whether a selected row shows as one highlighted cell or as a highlighted row.
/// </summary>
public enum DataGridViewSelectionMode {
  /// <summary>The current cell of each selected row is highlighted.</summary>
  CellSelect = 0,

  /// <summary>Every selected row is highlighted across its columns.</summary>
  FullRowSelect = 1,

  /// <summary>Like <see cref="CellSelect"/>, except that a press on a row header highlights that whole row.
  /// The default, as in WinForms.</summary>
  RowHeaderSelect = 3,
}
