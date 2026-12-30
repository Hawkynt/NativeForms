using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: WinForms' element states and the queries over them — the row and column collections' <c>Get…Row</c>,
/// <c>Get…Column</c>, counts and sizes, a band's and a cell's <c>State</c>, <c>Displayed</c> and the other state
/// members, the cell and column <c>Selected</c> setters, and the row copies.
/// </summary>
[TestFixture]
internal sealed class DataGridViewStateQueriesTests {
  private static DataGridView Grid(DataGridViewSelectionMode mode = DataGridViewSelectionMode.FullRowSelect) {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 200), MultiSelect = true }.Classic();
    grid.SelectionMode = mode;
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("A") { Width = 80 });
    grid.Columns.Add(new DataGridViewColumn("B") { Width = 60 });
    grid.Columns.Add(new DataGridViewColumn("C") { Width = 40, Visible = false });
    grid.Rows.Add("a0", "b0", "c0");
    grid.Rows.Add("a1", "b1", "c1");
    grid.Rows.Add("a2", "b2", "c2");
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, new HeadlessBackend());
    return grid;
  }

  [Test]
  public void The_row_collection_finds_counts_and_measures_rows_by_state() {
    var grid = Grid();
    grid.Rows[1].Visible = false;
    grid.Rows[2].Selected = true;

    Assert.Multiple(() => {
      Assert.That(grid.Rows.DataGridView, Is.SameAs(grid));
      Assert.That(grid.Rows.GetRowCount(DataGridViewElementStates.Visible), Is.EqualTo(2));
      Assert.That(grid.Rows.GetRowsHeight(DataGridViewElementStates.Visible), Is.EqualTo(44));
      Assert.That(grid.Rows.GetFirstRow(DataGridViewElementStates.Selected), Is.EqualTo(2));
      Assert.That(grid.Rows.GetNextRow(0, DataGridViewElementStates.Visible), Is.EqualTo(2));
      Assert.That(grid.Rows.GetPreviousRow(2, DataGridViewElementStates.Visible), Is.EqualTo(0));
      Assert.That(grid.Rows.GetLastRow(DataGridViewElementStates.Visible), Is.EqualTo(2));
      Assert.That(grid.Rows.GetFirstRow(DataGridViewElementStates.Visible, DataGridViewElementStates.Selected), Is.EqualTo(0));
      Assert.That(grid.Rows.GetRowState(2) & DataGridViewElementStates.Selected, Is.EqualTo(DataGridViewElementStates.Selected));
      Assert.That(grid.Rows[0].Displayed, Is.True);
      Assert.That(grid.Rows[1].Displayed, Is.False, "hidden");
    });
  }

  [Test]
  public void AddCopy_and_InsertCopy_add_empty_rows_with_the_sources_style_and_height() {
    var grid = Grid();
    grid.Rows[0].Height = 40;

    var copy = grid.Rows.AddCopy(0);
    var added = (grid.Rows[copy].Height, grid.Rows[copy].Cells[0].Value, copy);
    grid.Rows.InsertCopy(0, 1);

    Assert.Multiple(() => {
      Assert.That(added, Is.EqualTo((40, (object?)null, 3)));
      Assert.That(grid.Rows[1].Height, Is.EqualTo(40));
      Assert.That(grid.Rows[2].Cells[0].Value, Is.EqualTo("a1"), "the old second row moved down");
    });
  }

  [Test]
  public void The_column_collection_finds_counts_and_measures_columns_in_display_order() {
    var grid = Grid();
    grid.Columns[0].DisplayIndex = 1;
    grid.Columns[1].DisplayIndex = 0;

    var first = grid.Columns.GetFirstColumn(DataGridViewElementStates.Visible);
    var next = grid.Columns.GetNextColumn(first!, DataGridViewElementStates.Visible, DataGridViewElementStates.None);

    Assert.Multiple(() => {
      Assert.That(grid.Columns.DataGridView, Is.SameAs(grid));
      Assert.That(grid.Columns.GetColumnCount(DataGridViewElementStates.Visible), Is.EqualTo(2));
      Assert.That(grid.Columns.GetColumnsWidth(DataGridViewElementStates.Visible), Is.EqualTo(140));
      Assert.That(first?.HeaderText, Is.EqualTo("B"));
      Assert.That(next?.HeaderText, Is.EqualTo("A"));
      Assert.That(grid.Columns.GetPreviousColumn(next!, DataGridViewElementStates.Visible, DataGridViewElementStates.None)?.HeaderText, Is.EqualTo("B"));
      Assert.That(grid.Columns.GetLastColumn(DataGridViewElementStates.Visible, DataGridViewElementStates.None)?.HeaderText, Is.EqualTo("A"));
      Assert.That(grid.Columns[2].Displayed, Is.False);
      Assert.That(grid.Columns[0].CellType, Is.EqualTo(typeof(DataGridViewTextBoxCell)));
      Assert.That(grid.Columns[0].IsDataBound, Is.False);
    });
  }

  [Test]
  public void A_column_is_selected_in_the_column_modes_only() {
    var columns = Grid(DataGridViewSelectionMode.FullColumnSelect);
    columns.Columns[1].Selected = true;
    var rows = Grid();

    Assert.Multiple(() => {
      Assert.That(columns.Columns[1].Selected, Is.True);
      Assert.That(columns[1, 2].Selected, Is.True, "its cells are");
      Assert.That(() => rows.Columns[1].Selected = true, Throws.InvalidOperationException);
    });
  }

  [Test]
  public void A_cell_is_selected_on_its_own_and_reports_its_states() {
    var grid = Grid(DataGridViewSelectionMode.CellSelect);
    grid.ClearSelection();
    grid[1, 1].Selected = true;
    grid.Columns[0].Frozen = true;

    var cell = grid[1, 1];
    Assert.Multiple(() => {
      Assert.That(cell.Selected, Is.True);
      Assert.That(grid[0, 1].Selected, Is.False);
      Assert.That(cell.InheritedState & (DataGridViewElementStates.Selected | DataGridViewElementStates.Visible | DataGridViewElementStates.Displayed),
        Is.EqualTo(DataGridViewElementStates.Selected | DataGridViewElementStates.Visible | DataGridViewElementStates.Displayed));
      Assert.That(grid[0, 1].Frozen, Is.True);
      Assert.That(grid[2, 1].Visible, Is.False);
      Assert.That(cell.Size, Is.EqualTo(new System.Drawing.Size(60, 22)));
      Assert.That(cell.FormattedValueType, Is.EqualTo(typeof(string)));
      Assert.That(cell.HasStyle, Is.False);
      Assert.That(cell.DefaultNewRowValue, Is.Null);
    });

    grid[1, 1].Selected = false;
    Assert.That(grid.SelectedCells, Is.Empty);
  }

  [Test]
  public void EditedFormattedValue_is_the_editors_text_while_the_cell_edits() {
    var grid = Grid(DataGridViewSelectionMode.CellSelect);
    grid.BeginEdit(0, 0);
    ((TextBox)grid.EditingControl!).Text = "typed";

    Assert.Multiple(() => {
      Assert.That(grid[0, 0].EditedFormattedValue, Is.EqualTo("typed"));
      Assert.That(grid[0, 1].EditedFormattedValue, Is.EqualTo("a1"));
    });
  }

  [Test]
  public void A_row_sets_its_values_and_falls_back_to_the_grids_menu() {
    var grid = Grid();
    var menu = new ContextMenuStrip();
    grid.ContextMenuStrip = menu;

    var fits = grid.Rows[0].SetValues("x", "y");
    var tooMany = grid.Rows[1].SetValues("1", "2", "3", "4");

    Assert.Multiple(() => {
      Assert.That(fits, Is.True);
      Assert.That(grid[1, 0].Value, Is.EqualTo("y"));
      Assert.That(tooMany, Is.False);
      Assert.That(grid[2, 1].Value, Is.EqualTo("3"));
      Assert.That(grid.Rows[0].GetContextMenuStrip(0), Is.SameAs(menu));
      Assert.That(grid[0, 0].GetInheritedContextMenuStrip(0), Is.SameAs(menu));
      Assert.That(grid.Rows[0].HasDefaultCellStyle, Is.False);
    });
  }
}
