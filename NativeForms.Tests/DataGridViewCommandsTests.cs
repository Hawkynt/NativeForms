using System.Collections;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: WinForms' edit, selection count, sizing and sort calls — <c>BeginEdit(bool)</c>, <c>EndEdit</c>,
/// <c>CommitEdit(context)</c>, <c>RefreshEdit</c>, <c>AreAllCellsSelected</c>, <c>GetCellCount</c>, the
/// <c>AutoResize…</c> overloads, <c>Sort(IComparer)</c> and <c>AutoGenerateColumnsChanged</c>.
/// </summary>
[TestFixture]
internal sealed class DataGridViewCommandsTests {
  private sealed class Row {
    public string Name { get; set; } = string.Empty;
    public int Age { get; set; }
  }

  private static DataGridView Grid() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 200), MultiSelect = true }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) { TextSetter = static (o, v) => ((Row)o!).Name = v });
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Row)o!).Age) { Width = 60, ReadOnly = true });
    grid.Items.AddRange([new Row { Name = "Alice", Age = 30 }, new Row { Name = "Bob", Age = 25 }, new Row { Name = "Carol", Age = 41 }]);
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, new HeadlessBackend());
    return grid;
  }

  private static TextBox Editor(DataGridView grid) => (TextBox)grid.EditingControl!;

  [Test]
  public void BeginEdit_bool_edits_the_current_cell_selecting_all_or_putting_the_caret_at_the_end() {
    var grid = Grid();
    grid.SelectedRowIndex = 1;
    grid.CurrentColumnIndex = 0;

    var all = grid.BeginEdit(selectAll: true);
    var selected = (Editor(grid).SelectionStart, Editor(grid).SelectionLength);
    grid.CancelEdit();
    grid.BeginEdit(selectAll: false);

    Assert.Multiple(() => {
      Assert.That(all, Is.True);
      Assert.That(selected, Is.EqualTo((0, 3)), "Bob");
      Assert.That((Editor(grid).SelectionStart, Editor(grid).SelectionLength), Is.EqualTo((3, 0)));
    });
  }

  [Test]
  public void CommitEdit_with_a_context_stores_the_value_and_keeps_editing() {
    var grid = Grid();
    var changed = 0;
    grid.CellValueChanged += (_, _) => ++changed;
    grid.BeginEdit(0, 0);
    Editor(grid).Text = "Alicia";

    var committed = grid.CommitEdit(DataGridViewDataErrorContexts.Commit);

    Assert.Multiple(() => {
      Assert.That(committed, Is.True);
      Assert.That(((Row)grid.Items[0]!).Name, Is.EqualTo("Alicia"));
      Assert.That(changed, Is.EqualTo(1));
      Assert.That(grid.IsCurrentCellInEditMode, Is.True);
      Assert.That(grid.IsCurrentCellDirty, Is.False);
    });
  }

  [Test]
  public void EndEdit_stores_the_value_and_leaves_edit_mode() {
    var grid = Grid();
    grid.BeginEdit(0, 0);
    Editor(grid).Text = "Al";

    var ended = grid.EndEdit(DataGridViewDataErrorContexts.Commit);

    Assert.Multiple(() => {
      Assert.That(ended, Is.True);
      Assert.That(((Row)grid.Items[0]!).Name, Is.EqualTo("Al"));
      Assert.That(grid.IsCurrentCellInEditMode, Is.False);
      Assert.That(grid.EndEdit(), Is.True, "nothing edits");
    });
  }

  [Test]
  public void RefreshEdit_puts_the_stored_value_back_into_the_editor() {
    var grid = Grid();
    grid.BeginEdit(0, 0);
    Editor(grid).Text = "typed";

    grid.RefreshEdit();

    Assert.Multiple(() => {
      Assert.That(Editor(grid).Text, Is.EqualTo("Alice"));
      Assert.That(grid.IsCurrentCellDirty, Is.False);
      Assert.That(grid.IsCurrentCellInEditMode, Is.True);
    });
  }

  [Test]
  public void AreAllCellsSelected_and_GetCellCount_count_the_cells_by_state() {
    var grid = Grid();
    grid.ClearSelection();
    var none = grid.AreAllCellsSelected(includeInvisibleCells: false);
    grid.SelectedRowIndex = 1;
    var selected = grid.GetCellCount(DataGridViewElementStates.Selected);
    grid.SelectAll();

    Assert.Multiple(() => {
      Assert.That(none, Is.False);
      Assert.That(selected, Is.EqualTo(2), "a row's two cells");
      Assert.That(grid.AreAllCellsSelected(includeInvisibleCells: false), Is.True);
      Assert.That(grid.GetCellCount(DataGridViewElementStates.None), Is.EqualTo(6));
      Assert.That(grid.GetCellCount(DataGridViewElementStates.ReadOnly), Is.EqualTo(3), "the Age column");
      Assert.That(grid.GetCellCount(DataGridViewElementStates.Displayed | DataGridViewElementStates.Visible), Is.EqualTo(6));
      Assert.That(() => grid.GetCellCount(DataGridViewElementStates.ResizableSet), Throws.ArgumentException);
    });
  }

  [Test]
  public void AutoResizeColumns_and_AutoResizeRows_size_everything_once() {
    var grid = Grid();
    grid.Columns[0].Width = 300;
    grid.Rows[0].Height = 60;

    grid.AutoResizeColumns();
    grid.AutoResizeRows();

    Assert.Multiple(() => {
      Assert.That(grid.Columns[0].Width, Is.LessThan(300));
      Assert.That(grid.Rows[0].Height, Is.EqualTo(grid.RowHeight));
      Assert.That(() => grid.AutoResizeColumns(DataGridViewAutoSizeColumnMode.Fill), Throws.ArgumentException);
      Assert.That(() => grid.AutoResizeRows(DataGridViewAutoSizeRowsMode.None), Throws.ArgumentException);
    });
  }

  [Test]
  public void AutoResizeColumnHeadersHeight_sizes_the_header_row_and_one_column_only_grows_it() {
    var grid = Grid();
    grid.ColumnHeaderHeight = 80;
    grid.AutoResizeColumnHeadersHeight(0);
    var kept = grid.ColumnHeaderHeight;

    grid.AutoResizeColumnHeadersHeight();
    var sized = grid.ColumnHeaderHeight;
    grid.ColumnHeaderHeight = 2;
    grid.AutoResizeColumnHeadersHeight(0);

    Assert.Multiple(() => {
      Assert.That(kept, Is.EqualTo(80));
      Assert.That(sized, Is.LessThan(80).And.GreaterThan(2));
      Assert.That(grid.ColumnHeaderHeight, Is.EqualTo(sized));
    });
  }

  private sealed class ByAgeDescending : IComparer {
    public int Compare(object? x, object? y) => ((Row)((DataGridViewRow)y!).DataBoundItem!).Age.CompareTo(((Row)((DataGridViewRow)x!).DataBoundItem!).Age);
  }

  [Test]
  public void Sort_with_a_comparer_orders_the_rows_until_a_column_sorts() {
    var grid = Grid();
    var sorted = 0;
    grid.Sorted += (_, _) => ++sorted;

    grid.Sort(new ByAgeDescending());
    var first = grid.HitTest(10, 30).RowIndex;
    grid.Sort(grid.Columns[0], SortOrder.Ascending);
    var byName = grid.HitTest(10, 30).RowIndex;

    Assert.Multiple(() => {
      Assert.That(first, Is.EqualTo(2), "Carol, 41");
      Assert.That(byName, Is.EqualTo(0), "Alice");
      Assert.That(sorted, Is.EqualTo(2));
      Assert.That(grid.Items[0], Is.InstanceOf<Row>().And.Property(nameof(Row.Name)).EqualTo("Alice"), "Items keep their order");
    });
  }

  [Test]
  public void AutoGenerateColumnsChanged_is_raised_when_it_changes() {
    var grid = new DataGridView();
    var raised = 0;
    grid.AutoGenerateColumnsChanged += (_, _) => ++raised;

    grid.AutoGenerateColumns = false;
    grid.AutoGenerateColumns = false;

    Assert.That(raised, Is.EqualTo(1));
  }
}
