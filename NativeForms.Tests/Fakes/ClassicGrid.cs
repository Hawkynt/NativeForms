namespace Hawkynt.NativeForms.Tests.Fakes;

/// <summary>
/// The grid look the toolkit had before it adopted WinForms' defaults (#607): no row headers, no new row,
/// full-row highlight, the theme row height for rows and the header row, the 24 px row-header width, no current cell
/// until one is chosen. Fixtures that test behaviour unrelated to those defaults start from it, so their
/// coordinates keep meaning what they were written for.
/// </summary>
internal static class ClassicGrid {
  public static DataGridView Classic(this DataGridView grid) {
    grid.ShowRowHeaders = false;
    grid.RowHeaderWidth = 24;
    grid.AllowUserToAddRows = false;
    grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    grid.RowHeight = grid.Theme.RowHeight;
    grid.ColumnHeaderHeight = grid.RowHeight;
    grid.MakesFirstCellCurrent = false;
    return grid;
  }
}
