using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="DataGridView.SelectedRows"/>, <see cref="DataGridView.SelectedCells"/> and
/// <see cref="DataGridView.SelectedColumns"/> (#449): what each holds per <see cref="DataGridView.SelectionMode"/>,
/// in the Windows Forms order (the most recently selected first), and the row and cell views they hand out.
/// </summary>
[TestFixture]
internal sealed class DataGridViewSelectedCollectionsTests {
  private sealed class Person(string name, int age) {
    public string Name = name;
    public int Age = age;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  // 22px header + rows at 22px: Alice 22..44, Bob 44..66, Carol 66..88; columns Name 0..100, Age 100..160.
  private static DataGridView MakeGrid(DataGridViewSelectionMode mode, bool multi = true) {
    var grid = new DataGridView { Bounds = new(0, 0, 200, 110) }.Classic();
    grid.SelectionMode = mode;
    grid.MultiSelect = multi;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name) {
      Name = "colName",
      ValueSetter = static (o, value) => ((Person)o!).Name = (string)value!,
    });
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Person)o!).Age) { Name = "colAge", Width = 60 });
    grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25), new Person("Carol", 40)]);
    return grid;
  }

  private static int[] Indexes(DataGridViewSelectedRowCollection rows) => [.. rows.Select(static r => r.Index)];

  private static Point[] Addresses(DataGridViewSelectedCellCollection cells) => [.. cells.Select(static c => new Point(c.ColumnIndex, c.RowIndex))];

  // --- SelectedRows ------------------------------------------------------------------------------

  [Test]
  public void Given_a_shift_range_When_SelectedRows_is_read_Then_the_rows_come_last_selected_first() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect);
    var canvas = Realize(grid);

    canvas.RaiseMouseDown(10, 30);                                  // Alice
    canvas.RaiseMouseDown(10, 74, modifiers: KeyModifiers.Shift);   // through Carol

    Assert.That(Indexes(grid.SelectedRows), Is.EqualTo(new[] { 2, 1, 0 }), "WinForms prepends each row a range adds, top to bottom");
  }

  [Test]
  public void Given_ctrl_clicks_When_SelectedRows_is_read_Then_the_latest_click_comes_first() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect);
    var canvas = Realize(grid);

    canvas.RaiseMouseDown(10, 74);                                   // Carol
    canvas.RaiseMouseDown(10, 30, modifiers: KeyModifiers.Control);  // + Alice
    canvas.RaiseMouseDown(10, 52, modifiers: KeyModifiers.Control);  // + Bob

    Assert.That(Indexes(grid.SelectedRows), Is.EqualTo(new[] { 1, 0, 2 }));

    canvas.RaiseMouseDown(10, 30, modifiers: KeyModifiers.Control);  // - Alice
    Assert.That(Indexes(grid.SelectedRows), Is.EqualTo(new[] { 1, 2 }));
  }

  [Test]
  public void Given_a_sorted_grid_When_a_range_is_selected_Then_SelectedRows_follows_the_display_order() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect);
    var canvas = Realize(grid);
    grid.Sort(grid.Columns[1], SortOrder.Descending); // Carol 40, Alice 30, Bob 25

    canvas.RaiseMouseDown(10, 30);                                  // Carol
    canvas.RaiseMouseDown(10, 74, modifiers: KeyModifiers.Shift);   // through Bob

    Assert.That(Indexes(grid.SelectedRows), Is.EqualTo(new[] { 1, 0, 2 }), "Bob, Alice, Carol: the shown order reversed");
  }

  [Test]
  public void Without_MultiSelect_SelectedRows_is_the_current_row() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect, multi: false);
    Realize(grid);

    Assert.That(grid.SelectedRows, Is.Empty);
    grid.SelectedRowIndex = 1;

    Assert.Multiple(() => {
      Assert.That(Indexes(grid.SelectedRows), Is.EqualTo(new[] { 1 }));
      Assert.That(grid.SelectedRows[0].DataBoundItem, Is.SameAs(grid.Items[1]));
      Assert.That(grid.SelectedRows[0].Cells["colName"].Value, Is.EqualTo("Bob"));
      Assert.That(grid.SelectedRows[0].Cells[1].Value, Is.EqualTo(25));
      Assert.That(grid.SelectedRows[0].Selected, Is.True);
      Assert.That(grid.SelectedRows[0].IsNewRow, Is.False);
    });
  }

  [Test]
  public void RowHeaderSelect_lists_only_rows_selected_through_their_headers() {
    var grid = MakeGrid(DataGridViewSelectionMode.RowHeaderSelect);
    grid.ShowRowHeaders = true;
    var canvas = Realize(grid);
    var cellX = grid.RowHeaderWidth + 10;

    canvas.RaiseMouseDown(cellX, 52); // Bob's name, a cell
    Assert.Multiple(() => {
      Assert.That(grid.SelectedRows, Is.Empty, "a cell press selects no row");
      Assert.That(Addresses(grid.SelectedCells), Is.EqualTo(new[] { new Point(0, 1) }));
    });

    canvas.RaiseMouseDown(grid.RowHeaderWidth / 2, 74); // Carol's header
    Assert.Multiple(() => {
      Assert.That(Indexes(grid.SelectedRows), Is.EqualTo(new[] { 2 }));
      Assert.That(Addresses(grid.SelectedCells), Is.EqualTo(new[] { new Point(0, 2), new Point(1, 2) }), "a row's cells in column order");
    });
  }

  [Test]
  public void The_column_and_cell_modes_select_no_rows() {
    foreach (var mode in new[] { DataGridViewSelectionMode.CellSelect, DataGridViewSelectionMode.FullColumnSelect, DataGridViewSelectionMode.ColumnHeaderSelect }) {
      var grid = MakeGrid(mode);
      var canvas = Realize(grid);
      canvas.RaiseMouseDown(10, 30);
      Assert.That(grid.SelectedRows, Is.Empty, mode.ToString());
    }
  }

  // --- SelectedCells and SelectedColumns ---------------------------------------------------------

  [Test]
  public void CellSelect_lists_the_cells_last_selected_first() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect);
    var canvas = Realize(grid);

    canvas.RaiseMouseDown(10, 30);                                    // Alice's name
    canvas.RaiseMouseDown(110, 52, modifiers: KeyModifiers.Control);  // + Bob's age

    Assert.That(Addresses(grid.SelectedCells), Is.EqualTo(new[] { new Point(1, 1), new Point(0, 0) }));
  }

  [Test]
  public void A_cell_rectangle_comes_last_cell_first() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect);
    var canvas = Realize(grid);

    canvas.RaiseMouseDown(10, 30);                                  // Alice's name
    canvas.RaiseMouseDown(110, 52, modifiers: KeyModifiers.Shift);  // to Bob's age

    // WinForms walks a range column by column, down each, and prepends every cell it selects.
    Assert.That(Addresses(grid.SelectedCells), Is.EqualTo(new[] { new Point(1, 1), new Point(1, 0), new Point(0, 1), new Point(0, 0) }));
  }

  [Test]
  public void FullColumnSelect_lists_the_columns_and_their_cells() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullColumnSelect);
    var canvas = Realize(grid);

    canvas.RaiseMouseDown(110, 30);                                  // Age
    canvas.RaiseMouseDown(10, 30, modifiers: KeyModifiers.Control);  // + Name

    Assert.Multiple(() => {
      Assert.That(grid.SelectedColumns.Select(static c => c.HeaderText), Is.EqualTo(new[] { "Name", "Age" }));
      Assert.That(grid.SelectedColumns.Contains(grid.Columns[1]), Is.True);
      Assert.That(Addresses(grid.SelectedCells), Is.EqualTo(new[] {
        new Point(0, 0), new Point(0, 1), new Point(0, 2), new Point(1, 0), new Point(1, 1), new Point(1, 2) }), "each column's cells down the rows");
      Assert.That(grid.SelectedRows, Is.Empty);
    });
  }

  [Test]
  public void The_row_modes_select_no_columns() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect);
    var canvas = Realize(grid);
    canvas.RaiseMouseDown(10, 30);

    Assert.That(grid.SelectedColumns, Is.Empty);
  }

  // --- The row and cell views --------------------------------------------------------------------

  [Test]
  public void Two_reads_hand_out_equal_rows_and_cells() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect, multi: false);
    Realize(grid);
    grid.SelectedRowIndex = 2;

    var first = grid.SelectedRows[0];
    Assert.Multiple(() => {
      Assert.That(grid.SelectedRows[0], Is.EqualTo(first));
      Assert.That(grid.SelectedRows.Contains(first), Is.True);
      Assert.That(grid.SelectedCells[0], Is.EqualTo(first.Cells[0]));
      Assert.That(first.Cells[0].OwningRow, Is.EqualTo(first));
      Assert.That(first.Cells[0].OwningColumn, Is.SameAs(grid.Columns[0]));
      Assert.That(first.Cells["COLNAME"], Is.EqualTo(first.Cells[0]), "names match regardless of case, as in WinForms");
    });
  }

  [Test]
  public void A_cell_formats_and_reports_its_selection() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect);
    var canvas = Realize(grid);
    canvas.RaiseMouseDown(110, 52); // Bob's age

    var cell = grid.SelectedCells[0];
    Assert.Multiple(() => {
      Assert.That(cell.Value, Is.EqualTo(25));
      Assert.That(cell.FormattedValue, Is.EqualTo("25"));
      Assert.That(cell.Selected, Is.True);
      Assert.That(cell.OwningRow.Cells[0].Selected, Is.False);
      Assert.That(cell.DataGridView, Is.SameAs(grid));
    });
  }

  [Test]
  public void Setting_a_cell_value_writes_through_the_column_and_reports_it() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect, multi: false);
    Realize(grid);
    grid.SelectedRowIndex = 0;
    var changed = new List<(int, int)>();
    grid.CellValueChanged += (_, e) => changed.Add((e.ColumnIndex, e.RowIndex));

    grid.SelectedRows[0].Cells["colName"].Value = "Alicia";

    Assert.Multiple(() => {
      Assert.That(((Person)grid.Items[0]!).Name, Is.EqualTo("Alicia"));
      Assert.That(grid.SelectedRows[0].Cells[0].FormattedValue, Is.EqualTo("Alicia"), "the shown text follows");
      Assert.That(changed, Is.EqualTo(new[] { (0, 0) }));
      Assert.That(() => grid.SelectedRows[0].Cells["colAge"].Value = 31, Throws.InstanceOf<NotSupportedException>(), "no setter to store through");
    });
  }

  [Test]
  public void An_unbound_cell_array_row_stores_a_value_without_a_setter() {
    var grid = new DataGridView().Classic();
    grid.Columns.Add(new DataGridViewColumn("A", static o => ((object?[])o!)[0]) { Name = "a" });
    grid.RowCount = 1;
    grid.SelectedRowIndex = 0;

    grid.SelectedRows[0].Cells["a"].Value = 7;

    Assert.That(((object?[])grid.Items[0]!)[0], Is.EqualTo(7));
  }

  [Test]
  public void An_unknown_column_name_throws() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect, multi: false);
    grid.SelectedRowIndex = 0;

    Assert.That(() => grid.SelectedRows[0].Cells["missing"], Throws.ArgumentException);
  }

  [Test]
  public void Setting_a_rows_Selected_changes_the_selection() {
    var grid = MakeGrid(DataGridViewSelectionMode.FullRowSelect);
    var canvas = Realize(grid);
    canvas.RaiseMouseDown(10, 30); // Alice
    var alice = grid.SelectedRows[0];
    var changes = 0;
    grid.SelectionChanged += (_, _) => ++changes;

    alice.Selected = true; // already selected: nothing changes
    Assert.That(changes, Is.Zero);

    canvas.RaiseMouseDown(10, 74, modifiers: KeyModifiers.Control); // + Carol
    var carol = grid.SelectedRows[0];
    carol.Selected = false;

    Assert.Multiple(() => {
      Assert.That(Indexes(grid.SelectedRows), Is.EqualTo(new[] { 0 }));
      Assert.That(carol.Selected, Is.False);
      Assert.That(alice.Selected, Is.True);
      Assert.That(changes, Is.EqualTo(2), "the Ctrl press and the write");
    });

    carol.Selected = true;
    Assert.That(Indexes(grid.SelectedRows), Is.EqualTo(new[] { 2, 0 }), "a row selected by code joins in front");
  }

  [Test]
  public void Selecting_a_row_in_CellSelect_throws() {
    var grid = MakeGrid(DataGridViewSelectionMode.CellSelect, multi: false);
    grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
    grid.SelectedRowIndex = 1;
    var row = grid.SelectedRows[0];
    grid.SelectionMode = DataGridViewSelectionMode.CellSelect;

    Assert.That(() => row.Selected = true, Throws.InvalidOperationException);
  }
}
