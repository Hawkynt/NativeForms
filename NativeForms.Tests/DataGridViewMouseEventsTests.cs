using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The cell mouse events of WinForms' grid (#450): <see cref="DataGridView.CellMouseDown"/>, <c>Up</c>, <c>Click</c>,
/// <c>DoubleClick</c>, <c>Move</c>, <c>Enter</c> and <c>Leave</c> over every cell, the headers included, the row and column
/// header clicks, <see cref="DataGridView.CellContentDoubleClick"/>, and the divider double clicks.
/// </summary>
[TestFixture]
internal sealed class DataGridViewMouseEventsTests {
  private sealed class Person(string name, int age) {
    public string Name { get; set; } = name;
    public int Age { get; set; } = age;
  }

  private static (HeadlessBackend Backend, HeadlessCanvasPeer Canvas) Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return (backend, backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer));
  }

  // 22px header + rows at 22px; columns Name 0..100, Age 100..160 (with row headers: shifted right by 40).
  private static DataGridView MakeGrid(bool rowHeaders = false) {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    if (rowHeaders) {
      grid.ShowRowHeaders = true;
      grid.RowHeaderWidth = 40;
    }

    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Person)o!).Age) { Width = 60 });
    grid.Items.AddRange([new Person("Alice", 30), new Person("Bob", 25)]);
    return grid;
  }

  private static string Describe(string name, DataGridViewCellMouseEventArgs e) => $"{name} {e.ColumnIndex},{e.RowIndex} @{e.X},{e.Y} x{e.Clicks}";

  [Test]
  public void A_click_on_a_cell_raises_down_up_and_click_with_the_point_inside_it() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var log = new List<string>();
    grid.CellMouseDown += (_, e) => log.Add(Describe("down", e));
    grid.CellMouseUp += (_, e) => log.Add(Describe("up", e));
    grid.CellMouseClick += (_, e) => log.Add(Describe("click", e));
    grid.CellMouseDoubleClick += (_, e) => log.Add(Describe("double", e));

    canvas.RaiseMouseDown(110, 50);
    canvas.RaiseMouseUp(110, 50);

    Assert.That(log, Is.EqualTo(new[] { "down 1,1 @10,6 x1", "up 1,1 @10,6 x1", "click 1,1 @10,6 x1" }));
  }

  [Test]
  public void CellClick_comes_with_the_release_over_the_pressed_cell() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var log = new List<string>();
    grid.CellMouseUp += (_, e) => log.Add(Describe("up", e));
    grid.CellClick += (_, e) => log.Add($"cell click {e.ColumnIndex},{e.RowIndex}");
    grid.CellMouseClick += (_, e) => log.Add(Describe("click", e));

    canvas.RaiseMouseDown(110, 50);
    Assert.That(log, Is.Empty, "WinForms raises CellClick on the release");
    canvas.RaiseMouseUp(110, 50);

    Assert.That(log, Is.EqualTo(new[] { "up 1,1 @10,6 x1", "cell click 1,1", "click 1,1 @10,6 x1" }));
  }

  [Test]
  public void A_press_released_over_another_cell_raises_no_CellClick_but_still_selects() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var clicks = 0;
    grid.CellClick += (_, _) => ++clicks;

    canvas.RaiseMouseDown(110, 50);
    canvas.RaiseMouseUp(10, 30);

    Assert.Multiple(() => {
      Assert.That(clicks, Is.Zero);
      Assert.That(grid.SelectedRowIndex, Is.EqualTo(1), "the press selected");
    });
  }

  [Test]
  public void A_check_cell_toggles_on_the_release() {
    var grid = MakeGrid();
    var flags = new Dictionary<object, bool>();
    grid.Columns.Add(new DataGridViewColumn("On", static _ => null) {
      Kind = DataGridViewColumnKind.Check, Width = 40,
      CheckedSelector = o => flags.GetValueOrDefault(o!), CheckedSetter = (o, v) => flags[o!] = v,
    });
    var (_, canvas) = Realize(grid);
    var content = 0;
    grid.CellContentClick += (_, _) => ++content;

    canvas.RaiseMouseDown(180, 30);
    var pressed = (flags.GetValueOrDefault(grid.Items[0]!), content);
    canvas.RaiseMouseUp(180, 30);

    Assert.Multiple(() => {
      Assert.That(pressed, Is.EqualTo((false, 0)), "nothing on the press");
      Assert.That(flags[grid.Items[0]!], Is.True);
      Assert.That(content, Is.EqualTo(1));
    });
  }

  [Test]
  public void A_second_click_on_the_same_cell_is_a_double_click() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var doubles = new List<string>();
    grid.CellMouseDoubleClick += (_, e) => doubles.Add(Describe("double", e));

    canvas.RaiseMouseDown(10, 30);
    canvas.RaiseMouseUp(10, 30);
    canvas.RaiseMouseDown(10, 30);
    canvas.RaiseMouseUp(10, 30);

    Assert.That(doubles, Is.EqualTo(new[] { "double 0,0 @10,8 x2" }));
  }

  [Test]
  public void A_release_over_another_cell_is_no_click() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var clicks = 0;
    grid.CellMouseClick += (_, _) => ++clicks;

    canvas.RaiseMouseDown(10, 30);
    canvas.RaiseMouseUp(10, 50);

    Assert.That(clicks, Is.Zero);
  }

  [Test]
  public void Any_button_raises_the_cell_mouse_events() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var buttons = new List<MouseButtons>();
    grid.CellMouseClick += (_, e) => buttons.Add(e.Button);

    canvas.RaiseMouseDown(10, 30, MouseButtons.Right);
    canvas.RaiseMouseUp(10, 30, MouseButtons.Right);

    Assert.That(buttons, Is.EqualTo(new[] { MouseButtons.Right }));
  }

  [Test]
  public void A_column_header_cell_has_row_minus_one_and_a_double_click_on_it_is_a_column_header_double_click() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var log = new List<string>();
    grid.CellMouseDown += (_, e) => log.Add(Describe("down", e));
    grid.ColumnHeaderMouseDoubleClick += (_, e) => log.Add(Describe("header double", e));

    canvas.RaiseMouseDown(50, 10);
    canvas.RaiseMouseUp(50, 10);
    canvas.RaiseMouseDown(50, 10);
    canvas.RaiseMouseUp(50, 10);

    Assert.That(log, Is.EqualTo(new[] { "down 0,-1 @50,10 x1", "down 0,-1 @50,10 x2", "header double 0,-1 @50,10 x2" }));
  }

  [Test]
  public void A_row_header_cell_has_column_minus_one_and_raises_the_row_header_click_and_double_click() {
    var grid = MakeGrid(rowHeaders: true);
    var (_, canvas) = Realize(grid);
    var log = new List<string>();
    grid.RowHeaderMouseClick += (_, e) => log.Add(Describe("click", e));
    grid.RowHeaderMouseDoubleClick += (_, e) => log.Add(Describe("double", e));

    canvas.RaiseMouseDown(20, 33);
    canvas.RaiseMouseUp(20, 33);
    canvas.RaiseMouseDown(20, 33);
    canvas.RaiseMouseUp(20, 33);

    Assert.That(log, Is.EqualTo(new[] { "click -1,0 @20,11 x1", "click -1,0 @20,11 x2", "double -1,0 @20,11 x2" }));
  }

  [Test]
  public void Moving_over_the_cells_enters_moves_and_leaves_them() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var log = new List<string>();
    grid.CellMouseEnter += (_, e) => log.Add($"enter {e.ColumnIndex},{e.RowIndex}");
    grid.CellMouseLeave += (_, e) => log.Add($"leave {e.ColumnIndex},{e.RowIndex}");
    grid.CellMouseMove += (_, e) => log.Add(Describe("move", e));

    canvas.RaiseMouseMove(10, 30);
    canvas.RaiseMouseMove(12, 31);
    canvas.RaiseMouseMove(110, 31);
    canvas.RaiseMouseLeave();

    Assert.That(log, Is.EqualTo(new[] {
      "enter 0,0", "move 0,0 @10,8 x0", "move 0,0 @12,9 x0", "leave 0,0", "enter 1,0", "move 1,0 @10,9 x0", "leave 1,0",
    }));
  }

  [Test]
  public void A_double_click_on_a_button_is_a_content_double_click() {
    var grid = MakeGrid();
    grid.Columns[1].Kind = DataGridViewColumnKind.Button;
    var (_, canvas) = Realize(grid);
    var (clicks, doubles) = (0, 0);
    grid.CellContentClick += (_, _) => ++clicks;
    grid.CellContentDoubleClick += (_, e) => doubles += e.ColumnIndex == 1 && e.RowIndex == 0 ? 1 : 100;

    canvas.RaiseMouseDown(120, 30);
    canvas.RaiseMouseUp(120, 30);
    canvas.RaiseMouseDown(120, 30);
    canvas.RaiseMouseUp(120, 30);

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(2));
      Assert.That(doubles, Is.EqualTo(1));
    });
  }

  [Test]
  public void A_double_click_on_a_column_divider_sizes_the_column_to_its_contents_unless_handled() {
    var grid = MakeGrid();
    var (_, canvas) = Realize(grid);
    var seen = new List<int>();
    var handle = true;
    grid.ColumnDividerDoubleClick += (_, e) => { seen.Add(e.ColumnIndex); e.Handled = handle; };

    canvas.RaiseMouseDown(100, 10);
    canvas.RaiseMouseUp(100, 10);
    canvas.RaiseMouseDown(100, 10);
    canvas.RaiseMouseUp(100, 10);
    var handled = grid.Columns[0].Width;
    handle = false;
    canvas.RaiseMouseDown(100, 10);
    canvas.RaiseMouseUp(100, 10);
    canvas.RaiseMouseDown(100, 10);
    canvas.RaiseMouseUp(100, 10);

    Assert.Multiple(() => {
      Assert.That(seen, Is.EqualTo(new[] { 0, 0 }));
      Assert.That(handled, Is.EqualTo(100), "a handled double click keeps the width");
      Assert.That(grid.Columns[0].Width, Is.Not.EqualTo(100).And.LessThan(100), "sized to Alice and Bob");
    });
  }

  [Test]
  public void A_double_click_on_a_row_divider_sizes_the_row_to_its_contents() {
    var grid = MakeGrid(rowHeaders: true);
    grid.AllowUserToResizeRows = true;
    var (_, canvas) = Realize(grid);
    grid.Rows[0].Height = 40;
    var rows = new List<int>();
    grid.RowDividerDoubleClick += (_, e) => rows.Add(e.RowIndex);

    canvas.RaiseMouseDown(20, 61); // row 0 spans 22..62
    canvas.RaiseMouseUp(20, 61);
    canvas.RaiseMouseDown(20, 61);
    canvas.RaiseMouseUp(20, 61);

    Assert.Multiple(() => {
      Assert.That(rows, Is.EqualTo(new[] { 0 }));
      Assert.That(grid.Rows[0].Height, Is.EqualTo(22), "back to what its one line needs");
    });
  }
}
