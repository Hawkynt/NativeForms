using System.ComponentModel;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="DataGridView.Rows"/>, <see cref="DataGridView.CurrentRow"/>, <see cref="DataGridView.CurrentCell"/> and
/// the cell indexer (#449): index views over <see cref="DataGridView.Items"/> with the Windows Forms rules for
/// unbound and bound grids, and unbound columns that read their cell of an <c>object?[]</c> row.
/// </summary>
[TestFixture]
internal sealed class DataGridViewRowCollectionTests {
  private sealed class Person(string name) {
    public string Name = name;
  }

  // An unbound grid as the WinForms designer builds one: columns without a selector, the new row shown.
  private static DataGridView Unbound() {
    var grid = new DataGridView { Bounds = new(0, 0, 200, 120) }.Classic();
    grid.AllowUserToAddRows = true;
    grid.Columns.Add(new DataGridViewColumn("Name") { Name = "colName" });
    grid.Columns.Add(new DataGridViewColumn("Age") { Name = "colAge" });
    return grid;
  }

  private static DataGridView Bound(object source) {
    var grid = new DataGridView { Bounds = new(0, 0, 200, 120) }.Classic();
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name) { Name = "colName" });
    grid.DataSource = source;
    return grid;
  }

  // --- unbound rows -------------------------------------------------------------------------------

  [Test]
  public void Given_an_unbound_grid_When_rows_are_added_with_values_Then_the_cells_read_them_back() {
    var grid = Unbound();

    var first = grid.Rows.Add("Alice", 30);
    var second = grid.Rows.Add("Bob", 25);

    Assert.Multiple(() => {
      Assert.That((first, second), Is.EqualTo((0, 1)));
      Assert.That(grid.Rows[1].Cells["colName"].Value, Is.EqualTo("Bob"));
      Assert.That(grid.Rows[0].Cells[1].Value, Is.EqualTo(30));
      Assert.That(grid[0, 1].FormattedValue, Is.EqualTo("Bob"), "the column shows its cell of the object?[] row");
      Assert.That(grid["colAge", 0].Value, Is.EqualTo(30));
    });
  }

  [Test]
  public void Given_the_new_row_When_Count_is_read_Then_it_counts_as_in_WinForms() {
    var grid = Unbound();
    grid.Rows.Add("Alice", 30);
    grid.Rows.Add("Bob", 25);

    var rows = new List<DataGridViewRow>();
    foreach (DataGridViewRow row in grid.Rows)
      rows.Add(row);

    Assert.Multiple(() => {
      Assert.That(grid.Rows.Count, Is.EqualTo(3), "two rows and the new row");
      Assert.That(grid.Rows[2].IsNewRow, Is.True);
      Assert.That(grid.Rows[2].Cells[0].Value, Is.Null);
      Assert.That(rows.Select(static r => r.Index), Is.EqualTo(new[] { 0, 1, 2 }));
      Assert.That(grid.RowCount, Is.EqualTo(2), "RowCount keeps counting the data rows only");
    });
  }

  [Test]
  public void Given_an_unbound_grid_When_rows_are_added_empty_or_in_bulk_Then_each_takes_one_cell_per_column() {
    var grid = Unbound();

    var only = grid.Rows.Add();
    var last = grid.Rows.Add(3);
    grid.Rows[2].Cells[0].Value = "set";

    Assert.Multiple(() => {
      Assert.That((only, last), Is.EqualTo((0, 3)), "Add(count) returns the index of the last row it added");
      Assert.That(grid.Items, Has.Count.EqualTo(4));
      Assert.That(grid.Items[2], Is.EqualTo(new object?[] { "set", null }));
    });
  }

  [Test]
  public void Given_more_values_than_columns_When_a_row_is_added_Then_the_extra_values_are_left_out() {
    var grid = Unbound();

    grid.Rows.Add("Alice", 30, "extra");

    Assert.That(grid.Items[0], Is.EqualTo(new object?[] { "Alice", 30 }));
  }

  [Test]
  public void Given_rows_When_one_is_inserted_Then_it_takes_that_index() {
    var grid = Unbound();
    grid.Rows.Add("Bob", 25);

    grid.Rows.Insert(0, "Alice", 30);

    Assert.That(grid.Rows[0].Cells[0].Value, Is.EqualTo("Alice"));
  }

  [Test]
  public void Given_the_new_row_When_a_row_is_inserted_after_it_Then_it_throws_as_in_WinForms() {
    var grid = Unbound();
    grid.Rows.Add("Bob", 25);

    var e = Assert.Throws<InvalidOperationException>(() => grid.Rows.Insert(2, "Carol", 40));

    Assert.That(e!.Message, Is.EqualTo("No row can be inserted after the uncommitted new row."));
  }

  [Test]
  public void Given_rows_When_they_are_removed_Then_the_items_go_and_the_new_row_stays() {
    var grid = Unbound();
    grid.Rows.Add("Alice", 30);
    grid.Rows.Add("Bob", 25);
    grid.Rows.Add("Carol", 40);

    grid.Rows.RemoveAt(0);
    grid.Rows.Remove(grid.Rows[1]);

    Assert.Multiple(() => {
      Assert.That(grid.Rows.Count, Is.EqualTo(2));
      Assert.That(grid.Rows[0].Cells[0].Value, Is.EqualTo("Bob"));
      Assert.That(grid.Rows[1].IsNewRow, Is.True);
    });

    grid.Rows.Clear();

    Assert.That((grid.Items.Count, grid.Rows.Count), Is.EqualTo((0, 1)));
  }

  [Test]
  public void Given_the_new_row_When_it_is_removed_Then_it_throws_as_in_WinForms() {
    var grid = Unbound();

    var e = Assert.Throws<InvalidOperationException>(() => grid.Rows.RemoveAt(0));

    Assert.That(e!.Message, Is.EqualTo("Uncommitted new row cannot be deleted."));
  }

  [Test]
  public void Given_no_columns_When_a_row_is_added_Then_it_throws_as_in_WinForms() {
    var grid = new DataGridView();

    var e = Assert.Throws<InvalidOperationException>(() => grid.Rows.Add("Alice"));

    Assert.That(e!.Message, Is.EqualTo("No row can be added to a DataGridView control that does not have columns. Columns must be added first."));
  }

  [Test]
  public void Given_a_row_index_out_of_range_When_it_is_read_Then_it_throws() {
    var grid = Unbound();

    Assert.Throws<ArgumentOutOfRangeException>(() => _ = grid.Rows[1]);
  }

  [Test]
  public void Given_a_NewItemFactory_When_a_row_is_added_with_values_Then_the_values_go_through_the_setters() {
    var grid = new DataGridView().Classic();
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name) {
      ValueSetter = static (o, value) => ((Person)o!).Name = (string)value!,
    });
    grid.NewItemFactory = static () => new Person("");

    grid.Rows.Add("Alice");

    Assert.That(((Person)grid.Items[0]!).Name, Is.EqualTo("Alice"));
  }

  // --- bound rows ---------------------------------------------------------------------------------

  [Test]
  public void Given_a_bound_grid_When_a_row_is_added_Then_it_throws_as_in_WinForms() {
    var grid = Bound(new List<Person> { new("Alice") });

    var e = Assert.Throws<InvalidOperationException>(() => grid.Rows.Add());

    Assert.That(e!.Message, Is.EqualTo("Rows cannot be programmatically added to the DataGridView's rows collection when the control is data-bound."));
  }

  [Test]
  public void Given_a_list_that_cannot_remove_When_a_bound_row_is_removed_Then_it_throws_as_in_WinForms() {
    var grid = Bound(new List<Person> { new("Alice") });

    var remove = Assert.Throws<InvalidOperationException>(() => grid.Rows.RemoveAt(0));
    var clear = Assert.Throws<InvalidOperationException>(() => grid.Rows.Clear());

    Assert.Multiple(() => {
      Assert.That(remove!.Message, Is.EqualTo("Rows cannot be programmatically removed unless the DataGridView is data-bound to an IBindingList that supports change notification and allows deletion."));
      Assert.That(clear!.Message, Is.EqualTo("Rows collection cannot be programmatically cleared when the DataGridView control is data-bound to anything else than an IBindingList that supports change notification and allows deletion."));
    });
  }

  [Test]
  public void Given_a_binding_list_When_a_bound_row_is_removed_Then_the_list_and_the_rows_lose_it() {
    var alice = new Person("Alice");
    var bob = new Person("Bob");
    var list = new BindingList<Person> { alice, bob };
    var grid = Bound(list);

    grid.Rows.RemoveAt(0);

    Assert.Multiple(() => {
      Assert.That(list, Is.EqualTo(new[] { bob }));
      Assert.That(grid.Rows[0].DataBoundItem, Is.SameAs(bob));
      Assert.That(grid.Rows.Count, Is.EqualTo(1), "a bound grid shows no new row without a NewItemFactory or AllowNew");
    });

    grid.Rows.Clear();

    Assert.That((list.Count, grid.Items.Count), Is.EqualTo((0, 0)));
  }

  // --- the current row and cell -------------------------------------------------------------------

  [Test]
  public void Given_no_current_cell_When_CurrentRow_is_read_Then_it_is_null() {
    var grid = Unbound();
    grid.Rows.Add("Alice", 30);

    Assert.That((grid.CurrentRow, grid.CurrentCell), Is.EqualTo(((DataGridViewRow?)null, (DataGridViewCell?)null)));
  }

  [Test]
  public void Given_a_current_cell_When_CurrentRow_and_CurrentCell_are_read_Then_they_name_it() {
    var grid = Unbound();
    grid.Rows.Add("Alice", 30);
    grid.Rows.Add("Bob", 25);

    grid.CurrentCell = grid[1, 1];

    Assert.Multiple(() => {
      Assert.That(grid.CurrentRow!.Index, Is.EqualTo(1));
      Assert.That((grid.CurrentCell!.ColumnIndex, grid.CurrentCell.RowIndex), Is.EqualTo((1, 1)));
      Assert.That(grid.CurrentCell.Value, Is.EqualTo(25));
      Assert.That(grid.CurrentCellAddress, Is.EqualTo(new System.Drawing.Point(1, 1)));
    });
  }

  [Test]
  public void Given_a_current_cell_When_CurrentCell_is_set_to_null_Then_there_is_none() {
    var grid = Unbound();
    grid.Rows.Add("Alice", 30);
    grid.CurrentCell = grid[0, 0];

    grid.CurrentCell = null;

    Assert.That(grid.CurrentRow, Is.Null);
  }

  [Test]
  public void Given_a_cell_of_another_grid_When_it_is_made_current_Then_it_throws_as_in_WinForms() {
    var grid = Unbound();
    var other = Unbound();
    other.Rows.Add("Alice", 30);

    var e = Assert.Throws<ArgumentException>(() => grid.CurrentCell = other[0, 0]);

    Assert.That(e!.Message, Does.StartWith("Provided cell does not belong to this DataGridView control."));
  }

  // --- painting --------------------------------------------------------------------------------------

  [Test]
  public void Given_an_unbound_column_When_the_grid_paints_Then_it_shows_the_row_values() {
    var grid = Unbound();
    grid.Rows.Add("Alice", 30);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();

    var texts = canvas.RaisePaint().TextRects.Select(static t => t.Text).ToList();

    Assert.That(texts, Does.Contain("Alice").And.Contain("30"));
  }
}
