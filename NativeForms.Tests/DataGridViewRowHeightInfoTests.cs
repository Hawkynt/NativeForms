using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: a row's own <see cref="DataGridViewRow.MinimumHeight"/> with <see cref="DataGridView.RowMinimumHeightChanged"/>,
/// the virtual and bound grids' <see cref="DataGridView.RowHeightInfoNeeded"/> and <see cref="DataGridView.RowHeightInfoPushed"/>,
/// and <see cref="DataGridView.IsCurrentRowDirty"/> with <see cref="DataGridView.RowDirtyStateNeeded"/>.
/// </summary>
[TestFixture]
internal sealed class DataGridViewRowHeightInfoTests {
  private sealed class Row {
    public string Name { get; set; } = string.Empty;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  private static DataGridView Grid() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 200), MakesFirstCellCurrent = false }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) { TextSetter = static (o, v) => ((Row)o!).Name = v });
    grid.Items.Add(new Row { Name = "Alice" });
    grid.Items.Add(new Row { Name = "Bob" });
    grid.Items.Add(new Row { Name = "Carol" });
    return grid;
  }

  private static DataGridView VirtualGrid(int rows = 1000, bool constantValues = false) {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 200), VirtualMode = true, MakesFirstCellCurrent = false }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add("A", "A");
    grid.RowCount = rows;
    if (constantValues)
      grid.CellValueNeeded += static (_, e) => e.Value = "cell";
    else
      grid.CellValueNeeded += static (_, e) => e.Value = $"a{e.RowIndex}";
    return grid;
  }

  [Test]
  public void A_rows_MinimumHeight_floors_its_height_and_raises_its_event() {
    var grid = Grid();
    var raised = new List<string>();
    grid.RowMinimumHeightChanged += (_, e) => raised.Add($"minimum {e.RowIndex}");
    grid.RowHeightChanged += (_, e) => raised.Add($"height {e.RowIndex}");

    grid.Rows[1].MinimumHeight = 30;
    grid.Rows[1].Height = 10;

    Assert.Multiple(() => {
      Assert.That(grid.Rows[1].MinimumHeight, Is.EqualTo(30));
      Assert.That(grid.Rows[1].Height, Is.EqualTo(30), "a row is never lower than its minimum");
      Assert.That(grid.GetCellBounds(1, 0).Height, Is.EqualTo(30));
      Assert.That(grid.Rows[0].MinimumHeight, Is.EqualTo(4), "the others keep the grid's smallest height");
      Assert.That(raised, Is.EqualTo(new[] { "minimum 1", "height 1" }), "raising the minimum raises the height; the lower Height is no change");
      Assert.That(() => grid.Rows[0].MinimumHeight = 1, Throws.InstanceOf<ArgumentOutOfRangeException>(), "WinForms' least is 2");
    });
  }

  [Test]
  public void A_row_dragged_lower_than_its_minimum_stops_at_it() {
    var grid = Grid();
    grid.AllowUserToResizeRows = true;
    grid.ShowRowHeaders = true;
    var canvas = Realize(grid);
    grid.Rows[0].MinimumHeight = 20;
    var bottom = grid.GetCellBounds(0, 0).Bottom;

    canvas.RaiseMouseDown(5, bottom - 1);
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 5, bottom - 15, 0));
    canvas.RaiseMouseUp(5, bottom - 15);

    Assert.That(grid.Rows[0].Height, Is.EqualTo(20));
  }

  [Test]
  public void A_virtual_grid_asks_RowHeightInfoNeeded_for_its_rows_heights() {
    var grid = VirtualGrid();
    var asked = new HashSet<int>();
    grid.RowHeightInfoNeeded += (_, e) => {
      asked.Add(e.RowIndex);
      Assert.That(e.Height, Is.EqualTo(22), "it starts from the height the grid would give");
      if (e.RowIndex == 1) {
        e.MinimumHeight = 30;
        e.Height = 10;
      }
    };

    Assert.Multiple(() => {
      Assert.That(grid.GetCellBounds(1, 0).Height, Is.EqualTo(30), "the height keeps to the minimum given with it");
      Assert.That(grid.GetCellBounds(2, 0).Y, Is.EqualTo(22 + 22 + 30));
      Assert.That(grid.Rows[1].Height, Is.EqualTo(30));
      Assert.That(asked, Does.Contain(1).And.Contain(2));
    });
  }

  [Test]
  public void A_grid_without_a_data_source_or_virtual_mode_does_not_ask() {
    var grid = Grid();
    var asked = 0;
    grid.RowHeightInfoNeeded += (_, _) => ++asked;

    _ = grid.GetCellBounds(1, 0);
    _ = grid.Rows[1].Height;

    Assert.That(asked, Is.Zero, "as in WinForms, only a virtual or bound grid asks");
  }

  [Test]
  public void A_virtual_rows_new_height_is_pushed_and_a_handled_push_stores_nothing() {
    var grid = VirtualGrid();
    var heights = new Dictionary<int, int>();
    var pushed = new List<string>();
    grid.RowHeightInfoNeeded += (_, e) => {
      if (heights.TryGetValue(e.RowIndex, out var height))
        e.Height = height;
    };
    grid.RowHeightInfoPushed += (_, e) => {
      pushed.Add($"{e.RowIndex}: {e.Height}/{e.MinimumHeight}");
      heights[e.RowIndex] = e.Height;
      e.Handled = true;
    };
    var changed = new List<int>();
    grid.RowHeightChanged += (_, e) => changed.Add(e.RowIndex);

    grid.Rows[3].Height = 40;

    Assert.Multiple(() => {
      Assert.That(pushed, Is.EqualTo(new[] { "3: 40/4" }));
      Assert.That(grid.Rows[3].Height, Is.EqualTo(40), "the handler keeps it and gives it back");
      Assert.That(changed, Is.EqualTo(new[] { 3 }));
    });

    heights.Clear();
    Assert.That(grid.Rows[3].Height, Is.EqualTo(22), "a handled push left no height with the grid");
  }

  [Test]
  public void An_unhandled_push_keeps_the_height_with_the_grid() {
    var grid = Grid();
    grid.DataSource = new List<Row> { new() { Name = "Alice" }, new() { Name = "Bob" } };
    var pushed = 0;
    grid.RowHeightInfoPushed += (_, _) => ++pushed;

    grid.Rows[0].Height = 35;

    Assert.Multiple(() => {
      Assert.That(pushed, Is.EqualTo(1), "a bound grid pushes too");
      Assert.That(grid.Rows[0].Height, Is.EqualTo(35));
    });
  }

  [Test]
  public void The_current_row_is_dirty_from_its_first_stored_value_until_it_is_left() {
    var grid = Grid();
    Realize(grid);
    grid.SelectedRowIndex = 0;

    var before = grid.IsCurrentRowDirty;
    grid.BeginEdit(0, 0);
    grid.EditingControl!.Text = "Alicia";
    var whileEditing = grid.IsCurrentRowDirty;
    grid.CommitEdit();
    var afterStore = grid.IsCurrentRowDirty;
    grid.SelectedRowIndex = 1;
    var otherRow = grid.IsCurrentRowDirty;
    grid.SelectedRowIndex = 0;

    Assert.Multiple(() => {
      Assert.That(before, Is.False);
      Assert.That(whileEditing, Is.True, "a dirty cell makes its row dirty");
      Assert.That(afterStore, Is.True, "a stored value keeps the row dirty while it stays current");
      Assert.That(otherRow, Is.False);
      Assert.That(grid.IsCurrentRowDirty, Is.False, "leaving the row committed it");
    });
  }

  [Test]
  public void A_virtual_grid_asks_RowDirtyStateNeeded() {
    var grid = VirtualGrid();
    var asked = new List<bool>();
    grid.RowDirtyStateNeeded += (_, e) => {
      asked.Add(e.Response);
      e.Response = true;
    };

    Assert.Multiple(() => {
      Assert.That(grid.IsCurrentRowDirty, Is.True, "the handler's answer");
      Assert.That(asked, Is.EqualTo(new[] { false }), "it starts from what the grid knows");
    });
  }

  [Test]
  public void Painting_a_virtual_grid_that_asks_for_row_heights_allocates_nothing() {
    var grid = VirtualGrid(1_000_000, constantValues: true);
    grid.RowHeightInfoNeeded += static (_, e) => e.Height = e.RowIndex % 2 == 0 ? 22 : 30;
    var canvas = Realize(grid);
    grid.TopRow = 500_000;
    var graphics = new NullGraphics();
    canvas.RaisePaint(graphics);
    canvas.RaisePaint(graphics);

    var before = GC.GetAllocatedBytesForCurrentThread();
    canvas.RaisePaint(graphics);
    var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

    Assert.That(allocated, Is.Zero);
  }
}
