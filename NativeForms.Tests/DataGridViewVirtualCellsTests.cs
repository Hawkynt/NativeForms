using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// WinForms' virtual mode (#450): with <see cref="DataGridView.VirtualMode"/> on and no
/// <see cref="DataGridView.RetrieveVirtualRow"/> handler, the cells of the <see cref="DataGridView.RowCount"/> rows ask
/// <see cref="DataGridView.CellValueNeeded"/> for their values, edits go out through
/// <see cref="DataGridView.CellValuePushed"/>, and the new row raises <see cref="DataGridView.NewRowNeeded"/>.
/// </summary>
[TestFixture]
internal sealed class DataGridViewVirtualCellsTests {
  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  // A 22px header over 22px rows, two unbound columns: A 0..100, B 100..200.
  private static DataGridView MakeGrid(Dictionary<(int Column, int Row), object?> store, int rows = 1000) {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110), VirtualMode = true, MakesFirstCellCurrent = false }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add("A", "A");
    grid.Columns.Add("B", "B");
    grid.RowCount = rows;
    grid.CellValueNeeded += (_, e) => e.Value = store.TryGetValue((e.ColumnIndex, e.RowIndex), out var value) ? value : $"{(char)('a' + e.ColumnIndex)}{e.RowIndex}";
    grid.CellValuePushed += (_, e) => store[(e.ColumnIndex, e.RowIndex)] = e.Value;
    return grid;
  }

  private static bool Draws(RecordingGraphics g, string text) => g.Operations.Exists(o => o.StartsWith($"text \"{text}\""));

  [Test]
  public void The_cells_show_what_CellValueNeeded_gives_them() {
    var grid = MakeGrid([]);
    var canvas = Realize(grid);
    grid.TopRow = 500;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(Draws(g, "a500"), Is.True);
      Assert.That(Draws(g, "b501"), Is.True);
      Assert.That(Draws(g, "a0"), Is.False, "rows scrolled away are not asked for");
      Assert.That(grid[1, 7].Value, Is.EqualTo("b7"), "a cell's value asks too");
    });
  }

  [Test]
  public void Given_a_million_rows_scrolled_to_the_end_Then_only_the_visible_rows_ask_and_a_repaint_allocates_nothing() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110), VirtualMode = true, MakesFirstCellCurrent = false }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add("A", "A");
    grid.Columns.Add("B", "B");
    grid.RowCount = 1_000_000;
    var asked = new HashSet<int>(16);
    var recording = true;
    grid.CellValueNeeded += (_, e) => {
      if (recording)
        asked.Add(e.RowIndex);
      e.Value = "cell";
    };
    var canvas = Realize(grid);
    grid.TopRow = grid.RowCount - 1;

    canvas.RaisePaint();
    recording = false;
    var graphics = new NullGraphics();
    canvas.RaisePaint(graphics); // warm-up
    var before = GC.GetAllocatedBytesForCurrentThread();
    canvas.RaisePaint(graphics);
    var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

    Assert.Multiple(() => {
      Assert.That(asked, Is.All.GreaterThanOrEqualTo(999_990), "only the rows at the end are asked for");
      Assert.That(asked, Has.Count.InRange(1, 6), "no more rows than fit, plus the one cut off");
      Assert.That(asked, Does.Contain(999_999), "the last row shows");
      Assert.That(bytes, Is.Zero, $"{bytes} bytes to repaint a million-row virtual grid");
    });
  }

  [Test]
  public void A_cell_asks_again_on_every_paint_so_changed_data_shows_after_a_repaint() {
    var store = new Dictionary<(int, int), object?>();
    var grid = MakeGrid(store);
    var canvas = Realize(grid);
    canvas.RaisePaint();

    store[(0, 1)] = "changed";
    var g = canvas.RaisePaint();

    Assert.That(Draws(g, "changed"), Is.True);
  }

  [Test]
  public void An_edit_goes_out_through_CellValuePushed() {
    var store = new Dictionary<(int, int), object?>();
    var grid = MakeGrid(store);
    Realize(grid);

    grid.BeginEdit(3, 1);
    grid.EditingControl!.Text = "typed";
    var committed = grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(committed, Is.True);
      Assert.That(store[(1, 3)], Is.EqualTo("typed"));
      Assert.That(grid[1, 3].Value, Is.EqualTo("typed"));
    });
  }

  [Test]
  public void A_combo_cell_edits_and_pushes_the_picked_choice() {
    var store = new Dictionary<(int, int), object?>();
    var grid = MakeGrid(store);
    grid.Columns[1].Kind = DataGridViewColumnKind.ComboBox;
    grid.Columns[1].Items.AddRange(["Red", "Green", "Blue"]);
    var canvas = Realize(grid);
    grid.CurrentCell = grid[1, 3];

    var began = grid.BeginEdit(3, 1);
    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(began, Is.True, "a virtual combo cell edits");
      Assert.That(store[(1, 3)], Is.EqualTo("Red"));
      Assert.That(grid.IsEditing, Is.False);
    });
  }

  [Test]
  public void A_domain_cell_edits_and_pushes_the_typed_choice() {
    var store = new Dictionary<(int, int), object?>();
    var grid = MakeGrid(store);
    grid.Columns[1].Kind = DataGridViewColumnKind.DomainUpDown;
    grid.Columns[1].Items.AddRange(["Red", "Green", "Blue"]);
    Realize(grid);

    var began = grid.BeginEdit(3, 1);
    grid.EditingControl!.Text = "Green";
    var committed = grid.CommitEdit();

    Assert.Multiple(() => {
      Assert.That(began, Is.True);
      Assert.That(committed, Is.True);
      Assert.That(store[(1, 3)], Is.EqualTo("Green"));
    });
  }

  [Test]
  public void Setting_a_cell_value_pushes_it() {
    var store = new Dictionary<(int, int), object?>();
    var grid = MakeGrid(store);

    grid[0, 2].Value = 42;

    Assert.That(store[(0, 2)], Is.EqualTo(42));
  }

  [Test]
  public void Without_a_NewRowNeeded_handler_no_new_row_shows() {
    var grid = MakeGrid([], rows: 2);
    grid.AllowUserToAddRows = true;

    Assert.That(grid.NewRowIndex, Is.EqualTo(-1));
  }

  [Test]
  public void Typing_into_the_new_row_raises_NewRowNeeded_and_adds_a_row_whose_values_are_pushed() {
    var store = new Dictionary<(int, int), object?>();
    var grid = MakeGrid(store, rows: 2);
    grid.AllowUserToAddRows = true;
    var needed = new List<int>();
    grid.NewRowNeeded += (_, e) => needed.Add(e.RowIndex);
    var canvas = Realize(grid);

    Assert.That(grid.NewRowIndex, Is.EqualTo(2), "the new row follows the two rows");
    canvas.RaiseMouseDown(10, 74); // the new row, A
    canvas.RaiseKeyPress('Z');
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(needed, Is.EqualTo(new[] { 2 }));
      Assert.That(grid.RowCount, Is.EqualTo(3));
      Assert.That(store[(0, 2)], Is.EqualTo("Z"));
      Assert.That(grid.NewRowIndex, Is.EqualTo(3), "a fresh new row follows");
    });
  }

  [Test]
  public void Cancelling_the_first_edit_of_the_new_row_takes_the_row_away_again() {
    var grid = MakeGrid([], rows: 2);
    grid.AllowUserToAddRows = true;
    grid.NewRowNeeded += (_, _) => { };
    var cancelled = 0;
    grid.CancelRowEdit += (_, _) => ++cancelled;
    var canvas = Realize(grid);

    canvas.RaiseMouseDown(10, 74);
    canvas.RaiseKeyPress('Z');
    canvas.RaiseKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(grid.RowCount, Is.EqualTo(2));
      Assert.That(cancelled, Is.EqualTo(1));
    });
  }
}
