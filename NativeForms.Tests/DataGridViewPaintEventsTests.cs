using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The paint events of WinForms' grid (#450): <see cref="DataGridView.CellPainting"/> for every painted cell, header
/// cells included, which a handler may paint itself; <see cref="DataGridView.RowPrePaint"/> ahead of each row, which
/// may take over the row or leave parts of it out; and <see cref="DataGridView.RowPostPaint"/> once the row is painted.
/// </summary>
[TestFixture]
internal sealed class DataGridViewPaintEventsTests {
  private sealed class Person(string name, int age) {
    public string Name { get; } = name;
    public int Age { get; } = age;
  }

  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  // A 22px header over 22px rows; Name 0..100 and Age 100..160, right of a 40px row header when asked for.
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

  private static bool Draws(RecordingGraphics g, string text) => g.Operations.Exists(o => o.StartsWith($"text \"{text}\""));

  [Test]
  public void Every_painted_cell_raises_CellPainting_with_its_indices_bounds_and_values() {
    var grid = MakeGrid(rowHeaders: true);
    var canvas = Realize(grid);
    var cells = new List<string>();
    grid.CellPainting += (_, e) => cells.Add($"{e.ColumnIndex},{e.RowIndex} {e.CellBounds.X},{e.CellBounds.Y},{e.CellBounds.Width} {e.Value} {e.FormattedValue}");

    canvas.RaisePaint();

    Assert.That(cells, Is.EquivalentTo(new[] {
      "0,-1 40,0,100 Name Name", "1,-1 140,0,60 Age Age",
      "0,0 40,22,100 Alice Alice", "1,0 140,22,60 30 30",
      "0,1 40,44,100 Bob Bob", "1,1 140,44,60 25 25",
      "-1,0 0,22,40  ", "-1,1 0,44,40  ",
    }).Using<string>(static (a, b) => string.CompareOrdinal(a, b)));
  }

  [Test]
  public void A_handled_cell_is_left_to_the_handler() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    grid.CellPainting += (_, e) => {
      if (e.ColumnIndex != 0 || e.RowIndex != 0)
        return;

      e.Graphics.FillRectangle(Color.Red, e.CellBounds);
      e.Handled = true;
    };

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(Draws(g, "Alice"), Is.False, "the default text is not painted");
      Assert.That(Draws(g, "Bob"), Is.True, "the other cells paint as ever");
      Assert.That(g.Operations, Does.Contain("fill #FFFF0000 0,22,100,22"));
    });
  }

  [Test]
  public void A_handler_paints_the_background_and_the_content_around_its_own_drawing() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    grid.CellPainting += (_, e) => {
      if (e.ColumnIndex != 0 || e.RowIndex != 0)
        return;

      e.PaintBackground(e.ClipBounds, true);
      e.Graphics.FillRectangle(Color.Red, e.CellBounds with { Width = 4 });
      e.PaintContent(e.ClipBounds);
      e.Handled = true;
    };

    var g = canvas.RaisePaint();
    var bar = g.Operations.IndexOf("fill #FFFF0000 0,22,4,22");
    var text = g.Operations.FindIndex(o => o.StartsWith("text \"Alice\""));

    Assert.Multiple(() => {
      Assert.That(bar, Is.GreaterThanOrEqualTo(0));
      Assert.That(text, Is.GreaterThan(bar), "the content paints over the handler's bar");
    });
  }

  [Test]
  public void A_style_the_handler_changes_is_the_one_the_cell_paints_with() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    grid.CellPainting += (_, e) => {
      if (e.RowIndex == 0 && e.ColumnIndex == 0)
        e.CellStyle.ForeColor = Color.Blue;
    };

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.StartsWith("text \"Alice\" #FF0000FF")), Is.True);
  }

  [Test]
  public void One_argument_instance_serves_every_cell() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    var seen = new HashSet<DataGridViewCellPaintingEventArgs>(ReferenceEqualityComparer.Instance);
    grid.CellPainting += (_, e) => seen.Add(e);

    canvas.RaisePaint();
    canvas.RaisePaint();

    Assert.That(seen, Has.Count.EqualTo(1));
  }

  [Test]
  public void RowPrePaint_comes_ahead_of_each_row_and_RowPostPaint_after_it() {
    var grid = MakeGrid(rowHeaders: true);
    var canvas = Realize(grid);
    var log = new List<string>();
    grid.RowPrePaint += (_, e) => log.Add($"pre {e.RowIndex} {e.RowBounds.Y},{e.RowBounds.Height} {e.IsFirstDisplayedRow} {e.IsLastVisibleRow}");
    grid.RowPostPaint += (_, e) => log.Add($"post {e.RowIndex} {e.RowBounds.Y}");
    grid.CellPainting += (_, e) => {
      if (e.ColumnIndex == 0 && e.RowIndex >= 0)
        log.Add($"cell {e.RowIndex}");
    };

    canvas.RaisePaint();

    Assert.That(log, Is.EqualTo(new[] { "pre 0 22,22 True False", "cell 0", "pre 1 44,22 False True", "cell 1", "post 0 22", "post 1 44" }));
  }

  [Test]
  public void RowPostPaint_draws_over_the_painted_row_header() {
    var grid = MakeGrid(rowHeaders: true);
    var canvas = Realize(grid);
    grid.RowPostPaint += (_, e) => e.Graphics.DrawText((e.RowIndex + 1).ToString(), grid.Font, Color.Black, e.RowBounds with { Width = 40 }, ContentAlignment.MiddleCenter);

    var g = canvas.RaisePaint();
    var number = g.Operations.FindIndex(o => o.StartsWith("text \"2\""));
    var lastHeaderEdge = g.Operations.FindLastIndex(o => o.StartsWith("line ") && o.Contains(" 0,65-"));

    Assert.Multiple(() => {
      Assert.That(number, Is.GreaterThanOrEqualTo(0));
      Assert.That(number, Is.GreaterThan(lastHeaderEdge), "the number lands on the finished header");
    });
  }

  [Test]
  public void A_handled_RowPrePaint_leaves_the_whole_row_to_the_handler() {
    var grid = MakeGrid(rowHeaders: true);
    var canvas = Realize(grid);
    var cells = new List<int>();
    grid.RowPrePaint += (_, e) => e.Handled = e.RowIndex == 0;
    grid.CellPainting += (_, e) => cells.Add(e.RowIndex);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(Draws(g, "Alice"), Is.False);
      Assert.That(Draws(g, "Bob"), Is.True);
      Assert.That(cells, Has.No.Member(0), "neither its cells nor its header paint");
    });
  }

  [Test]
  public void A_handled_row_stays_unpainted_in_the_frozen_and_the_scrolling_columns() {
    var grid = MakeGrid();
    grid.Columns[0].Frozen = true;
    var canvas = Realize(grid);
    grid.RowPrePaint += (_, e) => e.Handled = e.RowIndex == 0;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(Draws(g, "Alice"), Is.False, "the frozen cell");
      Assert.That(Draws(g, "30"), Is.False, "the scrolling cell");
      Assert.That(Draws(g, "Bob"), Is.True);
      Assert.That(Draws(g, "25"), Is.True);
    });
  }

  [Test]
  public void Leaving_the_content_out_of_the_parts_keeps_the_row_but_not_its_text() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    grid.Rows[0].DefaultCellStyle = grid.Rows[0].DefaultCellStyle with { BackColor = Color.Yellow };
    grid.RowPrePaint += (_, e) => {
      if (e.RowIndex == 0)
        e.PaintParts &= ~DataGridViewPaintParts.ContentForeground;
    };

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(Draws(g, "Alice"), Is.False);
      Assert.That(Draws(g, "Bob"), Is.True);
      Assert.That(g.Operations, Does.Contain("fill #FFFFFF00 0,22,160,22"), "the row background still paints");
    });
  }

  [Test]
  public void A_RowPrePaint_handler_can_paint_the_cells_itself() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    grid.RowPrePaint += (_, e) => {
      if (e.RowIndex != 0)
        return;

      e.PaintCells(e.ClipBounds, DataGridViewPaintParts.All);
      e.Handled = true;
    };

    var g = canvas.RaisePaint();

    Assert.That(Draws(g, "Alice"), Is.True);
  }

  [Test]
  public void The_new_row_raises_RowPrePaint_and_RowPostPaint_last() {
    var grid = MakeGrid(rowHeaders: true);
    grid.AllowUserToAddRows = true;
    var canvas = Realize(grid);
    var log = new List<string>();
    grid.RowPrePaint += (_, e) => log.Add($"pre {e.RowIndex} {e.RowBounds.Y} {e.IsLastVisibleRow}");
    grid.RowPostPaint += (_, e) => log.Add($"post {e.RowIndex} {e.RowBounds.Y} {e.IsLastVisibleRow}");

    canvas.RaisePaint();

    Assert.That(log, Is.EqualTo(new[] {
      "pre 0 22 False", "pre 1 44 False", "pre 2 66 True",
      "post 0 22 False", "post 1 44 False", "post 2 66 True",
    }));
  }

  [Test]
  public void A_handled_new_row_leaves_its_cells_and_its_header_to_the_handler() {
    var grid = MakeGrid(rowHeaders: true);
    grid.AllowUserToAddRows = true;
    grid.DefaultCellStyle = grid.DefaultCellStyle with { BackColor = Color.Yellow };
    var canvas = Realize(grid);
    grid.CurrentCell = grid[0, 0];
    var posted = new List<int>();
    grid.RowPrePaint += (_, e) => e.Handled = e.RowIndex == grid.NewRowIndex;
    grid.RowPostPaint += (_, e) => posted.Add(e.RowIndex);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.None.StartsWith("fill #FFFFFF00 40,66,"), "no new row cell fills");
      Assert.That(posted, Is.EqualTo(new[] { 0, 1 }), "a handled row is not posted");
    });
  }

  [Test]
  public void A_RowPostPaint_handler_paints_the_new_row_again() {
    var grid = MakeGrid();
    grid.AllowUserToAddRows = true;
    grid.DefaultCellStyle = grid.DefaultCellStyle with { BackColor = Color.Yellow };
    var canvas = Realize(grid);
    grid.CurrentCell = grid[0, 0];
    var g = canvas.RaisePaint();
    var once = g.Operations.Count(static o => o.StartsWith("fill #FFFFFF00 0,66,100,22"));
    grid.RowPostPaint += (_, e) => {
      if (e.RowIndex == grid.NewRowIndex)
        e.PaintCellsBackground(e.ClipBounds, false);
    };

    g = canvas.RaisePaint();

    Assert.That(g.Operations.Count(static o => o.StartsWith("fill #FFFFFF00 0,66,100,22")), Is.EqualTo(once + 1));
  }

  [Test]
  public void The_paint_events_ClipBounds_is_the_area_the_paint_redraws() {
    var grid = MakeGrid(rowHeaders: true);
    var canvas = Realize(grid);
    var clips = new HashSet<Rectangle>();
    grid.CellPainting += (_, e) => clips.Add(e.ClipBounds);
    grid.RowPrePaint += (_, e) => clips.Add(e.ClipBounds);
    grid.RowPostPaint += (_, e) => clips.Add(e.ClipBounds);
    var invalidated = new Rectangle(10, 20, 150, 40);

    canvas.RaisePaint(invalidated);

    Assert.That(clips, Is.EquivalentTo(new[] { invalidated }), "every raise reports the invalidated rectangle, as in WinForms");
  }

  [Test]
  public void A_column_header_paints_its_background_and_its_content_apart() {
    var grid = MakeGrid();
    grid.EnableHeadersVisualStyles = false;
    grid.ColumnHeaderDefaultCellStyle = grid.ColumnHeaderDefaultCellStyle with { BackColor = Color.Yellow };
    var canvas = Realize(grid);
    var parts = DataGridViewPaintParts.None;
    grid.CellPainting += (_, e) => {
      if (e.RowIndex != -1 || e.ColumnIndex != 0)
        return;

      e.Paint(e.ClipBounds, parts);
      e.Handled = true;
    };

    parts = DataGridViewPaintParts.Background;
    var background = canvas.RaisePaint();
    parts = DataGridViewPaintParts.ContentForeground;
    var content = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(background.Operations, Does.Contain("fill #FFFFFF00 0,0,100,22"));
      Assert.That(Draws(background, "Name"), Is.False, "the background alone has no caption");
      Assert.That(content.Operations, Does.Not.Contain("fill #FFFFFF00 0,0,100,22"), "the content alone has no face");
      Assert.That(Draws(content, "Name"), Is.True);
      Assert.That(Draws(content, "Age"), Is.True, "the other header paints whole");
    });
  }

  [Test]
  public void A_row_header_paints_its_background_and_its_content_apart() {
    var grid = MakeGrid(rowHeaders: true);
    grid.EnableHeadersVisualStyles = false;
    grid.RowHeaderDefaultCellStyle = grid.RowHeaderDefaultCellStyle with { BackColor = Color.Yellow };
    grid.Rows[0].HeaderCell.Value = "1";
    var canvas = Realize(grid);
    var parts = DataGridViewPaintParts.None;
    grid.CellPainting += (_, e) => {
      if (e.RowIndex != 0 || e.ColumnIndex != -1)
        return;

      e.Graphics.FillRectangle(Color.Red, e.CellBounds); // what the grid paints must show over this
      e.Paint(e.ClipBounds, parts);
      e.Handled = true;
    };

    parts = DataGridViewPaintParts.Background;
    var background = canvas.RaisePaint();
    parts = DataGridViewPaintParts.ContentForeground;
    var content = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(background.Operations, Does.Contain("fill #FFFFFF00 0,22,40,22"), "the background covers the handler's fill");
      Assert.That(Draws(background, "1"), Is.False);
      Assert.That(content.Operations, Does.Not.Contain("fill #FFFFFF00 0,22,40,22"));
      Assert.That(Draws(content, "1"), Is.True);
    });
  }
}
