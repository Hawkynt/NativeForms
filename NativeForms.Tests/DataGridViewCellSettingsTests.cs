using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A cell's own settings through its <see cref="DataGridViewCell"/> view (#715): <see cref="DataGridViewCell.Style"/>,
/// <see cref="DataGridViewCell.Tag"/>, <see cref="DataGridViewCell.ContextMenuStrip"/>, <see cref="DataGridViewCell.ErrorText"/>,
/// <see cref="DataGridViewCell.ToolTipText"/> and <see cref="DataGridViewCell.ReadOnly"/>, kept with the row item and the
/// column so they follow the item through sorting, the row's <see cref="DataGridViewRow.ContextMenuStrip"/>, and the
/// <c>…Changed</c> events of them all.
/// </summary>
[TestFixture]
internal sealed class DataGridViewCellSettingsTests {
  private sealed class Row(string name, int age) {
    public string Name = name;
    public int Age { get; } = age;
  }

  private static readonly Color _Red = Color.FromArgb(255, 200, 0, 0);
  private const string _RedHex = "#FFC80000";

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  // A 22px header over 22px rows: Carol 22..44, Alice 44..66, Bob 66..88. Name 0..100, Age 100..160.
  private static DataGridView MakeGrid() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 132) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name) {
      SortMode = DataGridViewColumnSortMode.Automatic,
      TextSetter = static (o, value) => ((Row)o!).Name = value,
      TooltipSelector = static _ => "column tip",
      ErrorTextSelector = static _ => "column error",
    });
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Row)o!).Age) { Width = 60 });
    grid.Items.AddRange([new Row("Carol", 40), new Row("Alice", 30), new Row("Bob", 20)]);
    return grid;
  }

  [Test]
  public void A_cell_has_no_settings_of_its_own_until_given_one() {
    var cell = MakeGrid().Rows[0].Cells[0];

    Assert.Multiple(() => {
      Assert.That(cell.Style.IsEmpty, Is.True);
      Assert.That(cell.Tag, Is.Null);
      Assert.That(cell.ContextMenuStrip, Is.Null);
      Assert.That(cell.ErrorText, Is.Empty);
      Assert.That(cell.ToolTipText, Is.Empty);
      Assert.That(cell.ReadOnly, Is.False);
    });
  }

  [Test]
  public void A_cells_style_paints_that_cell_only_and_comes_over_the_columns_selector() {
    var grid = MakeGrid();
    grid.Columns[0].CellStyleSelector = static _ => new() { BackColor = Color.Blue, ForeColor = Color.Lime };
    grid.Rows[1].Cells[0].Style = new() { BackColor = _Red };
    var canvas = Realize(grid);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith($"fill {_RedHex} 0,44,"), "Alice's name cell");
      Assert.That(g.Operations, Has.None.StartsWith($"fill {_RedHex} 0,22,").And.None.StartsWith($"fill {_RedHex} 100,44,"));
      Assert.That(g.Operations.Exists(o => o.StartsWith("text \"Alice\"") && o.Contains("#FF00FF00")), Is.True,
          "what the cell does not set comes from the selector");
    });
  }

  [Test]
  public void A_cells_settings_follow_its_item_through_sorting() {
    var grid = MakeGrid();
    var cell = grid.Rows[0].Cells[0];
    cell.Tag = "carol's";
    cell.Style = new() { BackColor = _Red };

    grid.Sort(grid.Columns[0], SortOrder.Ascending);

    Assert.Multiple(() => {
      Assert.That(grid.Rows[0].Cells[0].Tag, Is.EqualTo("carol's"), "indexes follow Items, not the sorted order");
      Assert.That(grid.Rows[1].Cells[0].Tag, Is.Null);
      Assert.That(grid.Rows[0].Cells[1].Tag, Is.Null, "the other column's cell has its own");
    });
  }

  [Test]
  public void A_cells_error_text_and_tip_come_before_the_columns_selectors() {
    var grid = MakeGrid();
    grid.Rows[1].Cells[0].ErrorText = "own error";
    grid.Rows[2].Cells[0].ToolTipText = "own tip";
    grid.ShowCellErrors = false;

    Assert.Multiple(() => {
      Assert.That(grid.GetCellErrorText(1, 0), Is.EqualTo("own error"));
      Assert.That(grid.GetCellErrorText(0, 0), Is.EqualTo("column error"));
      Assert.That(grid.GetCellTooltip(2, 0), Is.EqualTo("own tip"));
      Assert.That(grid.GetCellTooltip(0, 0), Is.EqualTo("column tip"));
    });
  }

  [Test]
  public void A_read_only_cell_does_not_edit_and_its_neighbours_do() {
    var grid = MakeGrid();
    Realize(grid);
    grid.Rows[1].Cells[0].ReadOnly = true;

    Assert.Multiple(() => {
      Assert.That(grid.BeginEdit(1, 0), Is.False);
      Assert.That(grid.BeginEdit(0, 0), Is.True);
    });

    grid.CancelEdit();
    grid.ReadOnly = true;

    Assert.That(grid.Rows[0].Cells[0].ReadOnly, Is.True, "a read-only grid makes every cell read-only, as in WinForms");
  }

  [Test]
  public void A_right_click_opens_the_cells_menu_else_the_rows_and_the_needed_events_start_from_them() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    var opened = new List<string>();
    ContextMenuStrip Menu(string name) {
      var menu = new ContextMenuStrip();
      menu.Items.Add(new ToolStripMenuItem(name));
      menu.Opening += (_, _) => opened.Add(name);
      return menu;
    }

    grid.ContextMenuStrip = Menu("grid");
    grid.Rows[0].Cells[0].ContextMenuStrip = Menu("cell");
    grid.Rows[1].ContextMenuStrip = Menu("row");
    var seen = new List<string?>();
    grid.CellContextMenuStripNeeded += (_, e) => seen.Add("cell " + e.ContextMenuStrip?.Items[0].Text);
    grid.RowContextMenuStripNeeded += (_, e) => seen.Add("row " + e.ContextMenuStrip?.Items[0].Text);

    canvas.RaiseMouseDown(10, 30, MouseButtons.Right);   // Carol's name: its own menu
    canvas.RaiseMouseUp(10, 30, MouseButtons.Right);
    canvas.RaiseMouseDown(110, 50, MouseButtons.Right);  // Alice's age: no menu of its own, the row's
    canvas.RaiseMouseUp(110, 50, MouseButtons.Right);
    canvas.RaiseMouseDown(110, 70, MouseButtons.Right);  // Bob's age: neither, the grid's
    canvas.RaiseMouseUp(110, 70, MouseButtons.Right);

    Assert.Multiple(() => {
      Assert.That(opened, Is.EqualTo(new[] { "cell", "row", "grid" }));
      Assert.That(seen, Is.EqualTo(new[] { "cell cell", "cell ", "row row", "cell ", "row " }));
    });
  }

  [Test]
  public void Changing_a_cells_or_a_rows_setting_raises_its_Changed_event_once() {
    var grid = MakeGrid();
    var raised = new List<string>();
    grid.CellStyleChanged += (_, e) => raised.Add($"Style {e.ColumnIndex},{e.RowIndex}");
    grid.CellContextMenuStripChanged += (_, e) => raised.Add($"ContextMenuStrip {e.ColumnIndex},{e.RowIndex}");
    grid.CellErrorTextChanged += (_, e) => raised.Add($"ErrorText {e.ColumnIndex},{e.RowIndex}");
    grid.CellToolTipTextChanged += (_, e) => raised.Add($"ToolTipText {e.ColumnIndex},{e.RowIndex}");
    grid.CellStateChanged += (_, e) => raised.Add($"State {e.Cell.ColumnIndex},{e.Cell.RowIndex} {e.StateChanged}");
    grid.RowContextMenuStripChanged += (_, e) => raised.Add($"Row ContextMenuStrip {e.RowIndex}");
    var menu = new ContextMenuStrip();

    for (var i = 0; i < 2; ++i) {
      var cell = grid.Rows[2].Cells[1];
      cell.Style = new() { BackColor = _Red };
      cell.ContextMenuStrip = menu;
      cell.ErrorText = "wrong";
      cell.ToolTipText = "tip";
      cell.ReadOnly = true;
      cell.Tag = "no event";
      grid.Rows[1].ContextMenuStrip = menu;
    }

    Assert.That(raised, Is.EqualTo(new[] {
      "Style 1,2", "ContextMenuStrip 1,2", "ErrorText 1,2", "ToolTipText 1,2", "State 1,2 ReadOnly", "Row ContextMenuStrip 1",
    }));
  }

  [Test]
  public void Repainting_a_grid_with_cell_settings_allocates_nothing() {
    var grid = MakeGrid();
    grid.Rows[1].Cells[0].Style = new() { BackColor = _Red };
    grid.Rows[2].Cells[1].ReadOnly = true;
    grid.ShowCellErrors = false;
    grid.Columns[0].ErrorTextSelector = null;
    var canvas = Realize(grid);
    var graphics = new NullGraphics();
    canvas.RaisePaint(graphics); // warm-up: the first paints fill the display-text cache
    canvas.RaisePaint(graphics);

    var before = GC.GetAllocatedBytesForCurrentThread();
    canvas.RaisePaint(graphics);
    var bytes = GC.GetAllocatedBytesForCurrentThread() - before;

    Assert.That(bytes, Is.Zero);
  }
}
