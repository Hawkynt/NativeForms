using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: selecting or deselecting a row, a column or a cell reports <see cref="DataGridViewElementStates.Selected"/>
/// through <see cref="DataGridView.RowStateChanged"/>, <see cref="DataGridView.ColumnStateChanged"/> and
/// <see cref="DataGridView.CellStateChanged"/>, as in WinForms: what left the selection first, then what joined it.
/// </summary>
[TestFixture]
internal sealed class DataGridViewSelectedStateTests {
  private sealed class Row {
    public string Name { get; set; } = string.Empty;
  }

  private static HeadlessCanvasPeer? _canvas;

  // A 22px header over 22px rows without row headers: column A 0..100, B 100..200.
  private static DataGridView Grid(DataGridViewSelectionMode mode) {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 200), MakesFirstCellCurrent = false }.Classic();
    (grid.SelectionMode, grid.MultiSelect, grid.ShowRowHeaders, grid.RowHeight, grid.ColumnHeaderHeight) = (mode, true, false, 22, 22);
    grid.Columns.Add(new DataGridViewColumn("A", static o => ((Row)o!).Name) { Width = 100 });
    grid.Columns.Add(new DataGridViewColumn("B", static o => ((Row)o!).Name) { Width = 100 });
    grid.Items.Add(new Row { Name = "Alice" });
    grid.Items.Add(new Row { Name = "Bob" });
    grid.Items.Add(new Row { Name = "Carol" });
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    _canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
    return grid;
  }

  [Test]
  public void Selecting_rows_reports_each_row_that_left_or_joined_the_selection() {
    var grid = Grid(DataGridViewSelectionMode.FullRowSelect);
    var raised = new List<string>();
    grid.RowStateChanged += (_, e) => raised.Add($"{e.Row.Index} {e.StateChanged} {e.Row.Selected}");
    var order = new List<string>();
    grid.SelectionChanged += (_, _) => order.Add($"after {raised.Count}");

    grid.SelectedRowIndex = 1;
    grid.SelectedRowIndex = 2;

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(new[] { "1 Selected True", "1 Selected False", "2 Selected True" }));
      Assert.That(order, Is.EqualTo(new[] { "after 1", "after 3" }), "before SelectionChanged");
    });
  }

  [Test]
  public void Selecting_columns_reports_their_state() {
    var grid = Grid(DataGridViewSelectionMode.FullColumnSelect);
    var raised = new List<string>();
    grid.ColumnStateChanged += (_, e) => raised.Add($"{e.Column.HeaderText} {e.StateChanged} {grid.SelectedColumns.Count}");

    _canvas!.RaiseMouseDown(150, 10); // B's header
    _canvas.RaiseMouseUp(150, 10);
    grid.ClearSelection();

    Assert.That(raised, Is.EqualTo(new[] { "B Selected 1", "B Selected 0" }));
  }

  [Test]
  public void Selecting_cells_reports_the_cells_selected_on_their_own() {
    var grid = Grid(DataGridViewSelectionMode.CellSelect);
    var raised = new List<string>();
    grid.CellStateChanged += (_, e) => raised.Add($"{e.Cell.ColumnIndex},{e.Cell.RowIndex} {e.StateChanged} {e.Cell.Selected}");

    _canvas!.RaiseMouseDown(150, 71); // B of Carol
    _canvas.RaiseMouseUp(150, 71);
    grid.ClearSelection();

    Assert.That(raised, Is.EqualTo(new[] { "1,2 Selected True", "1,2 Selected False" }));
  }

  [Test]
  public void A_grid_nobody_asks_about_states_keeps_no_snapshot() {
    var grid = Grid(DataGridViewSelectionMode.FullRowSelect);
    var changed = 0;
    grid.SelectionChanged += (_, _) => ++changed;

    grid.SelectedRowIndex = 1;

    Assert.That(changed, Is.EqualTo(1));
  }
}
