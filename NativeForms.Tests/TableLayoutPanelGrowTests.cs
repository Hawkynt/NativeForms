using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #454: <see cref="TableLayoutPanel.GrowStyle"/> — a full table adds rows or columns for more children, or
/// refuses them — and <see cref="TableLayoutPanel.CellPaint"/>, raised for every cell with the toolkit's graphics.
/// </summary>
[TestFixture]
internal sealed class TableLayoutPanelGrowTests {
  private static TableLayoutPanel Grid(int columns, int rows, TableLayoutPanelGrowStyle growStyle = TableLayoutPanelGrowStyle.AddRows)
      => new() { Bounds = new(0, 0, 200, 100), ColumnCount = columns, RowCount = rows, GrowStyle = growStyle };

  private static Button Child() => new() { Size = new(20, 10), Margin = new(0) };

  private static HeadlessCanvasPeer Realize(TableLayoutPanel table) {
    var form = new Form();
    form.Controls.Add(table);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, table.Peer));
  }

  [Test]
  public void GrowStyle_defaults_to_AddRows_as_in_WinForms()
    => Assert.That(new TableLayoutPanel().GrowStyle, Is.EqualTo(TableLayoutPanelGrowStyle.AddRows));

  [Test]
  public void AddRows_puts_a_child_past_the_last_cell_into_a_new_row() {
    var table = Grid(2, 1);
    table.Controls.AddRange(Child(), Child(), Child());

    Assert.Multiple(() => {
      Assert.That(table.Controls[0].Bounds, Is.EqualTo(new Rectangle(0, 0, 100, 50)));
      Assert.That(table.Controls[1].Bounds, Is.EqualTo(new Rectangle(100, 0, 100, 50)));
      Assert.That(table.Controls[2].Bounds, Is.EqualTo(new Rectangle(0, 50, 100, 50)), "a second, equal row");
      Assert.That(table.RowCount, Is.EqualTo(1), "RowCount stays what was set, as in WinForms");
    });
  }

  [Test]
  public void AddRows_adds_as_many_rows_as_the_children_need() {
    var table = Grid(2, 1);
    for (var i = 0; i < 6; ++i)
      table.Controls.Add(Child());

    Assert.That(table.Controls[5].Bounds, Is.EqualTo(new Rectangle(100, 66, 100, 34)), "three rows of 33/33/34 px");
  }

  [Test]
  public void AddColumns_spreads_the_children_over_enough_columns_for_the_rows() {
    var table = Grid(1, 2, TableLayoutPanelGrowStyle.AddColumns);
    table.Controls.AddRange(Child(), Child(), Child());

    // WinForms' layout: ceil(3 / 2) = 2 columns, filled row by row.
    Assert.Multiple(() => {
      Assert.That(table.Controls[0].Bounds, Is.EqualTo(new Rectangle(0, 0, 100, 50)));
      Assert.That(table.Controls[1].Bounds, Is.EqualTo(new Rectangle(100, 0, 100, 50)));
      Assert.That(table.Controls[2].Bounds, Is.EqualTo(new Rectangle(0, 50, 100, 50)));
      Assert.That(table.ColumnCount, Is.EqualTo(1));
    });
  }

  [Test]
  public void AddColumns_keeps_at_least_ColumnCount_columns() {
    var table = Grid(3, 2, TableLayoutPanelGrowStyle.AddColumns);
    table.Controls.Add(Child());

    Assert.That(table.Controls[0].Bounds.Width, Is.EqualTo(66), "three columns share the width");
  }

  [Test]
  public void FixedSize_throws_from_the_layout_a_control_too_many_causes() {
    var table = Grid(2, 1, TableLayoutPanelGrowStyle.FixedSize);
    table.Controls.AddRange(Child(), Child());
    var extra = Child();

    Assert.Multiple(() => {
      Assert.That(() => table.Controls.Add(extra), Throws.ArgumentException);
      Assert.That(extra.Parent, Is.SameAs(table), "the layout refuses, not the collection, as in WinForms");
      Assert.That(() => table.PerformLayout(), Throws.ArgumentException, "every pass refuses while the grid is too small");
    });

    table.RowCount = 2;
    Assert.That(extra.Bounds, Is.EqualTo(new Rectangle(0, 50, 100, 50)), "a bigger grid takes it");
  }

  [Test]
  public void FixedSize_lets_designer_code_add_the_controls_before_it_sets_the_counts() {
    var table = new TableLayoutPanel { Bounds = new(0, 0, 200, 100), GrowStyle = TableLayoutPanelGrowStyle.FixedSize };

    table.SuspendLayout();
    table.Controls.Add(Child(), 0, 0);
    table.Controls.Add(Child(), 1, 0);
    table.Controls.Add(Child(), 1, 1);
    table.ColumnCount = 2;
    table.RowCount = 2;
    table.ResumeLayout();

    Assert.That(table.Controls[2].Bounds, Is.EqualTo(new Rectangle(100, 50, 100, 50)));
  }

  [Test]
  public void FixedSize_throws_on_resume_when_the_counts_never_came() {
    var table = Grid(2, 1, TableLayoutPanelGrowStyle.FixedSize);
    table.SuspendLayout();
    table.Controls.AddRange(Child(), Child(), Child());

    Assert.That(() => table.ResumeLayout(), Throws.ArgumentException);
  }

  [Test]
  public void FixedSize_throws_for_a_cell_or_span_outside_the_grid() {
    var pinned = Grid(2, 2, TableLayoutPanelGrowStyle.FixedSize);
    var spanning = Grid(2, 2, TableLayoutPanelGrowStyle.FixedSize);
    var wide = Child();
    spanning.SetColumnSpan(wide, 2);

    Assert.Multiple(() => {
      Assert.That(() => pinned.Controls.Add(Child(), 2, 0), Throws.ArgumentException);
      Assert.That(() => spanning.Controls.Add(wide, 1, 0), Throws.ArgumentException);
    });
  }

  [Test]
  public void FixedSize_does_not_count_hidden_controls() {
    var table = Grid(2, 1, TableLayoutPanelGrowStyle.FixedSize);
    var hidden = Child();
    hidden.Visible = false;
    table.Controls.AddRange(Child(), Child());

    Assert.That(() => table.Controls.Add(hidden), Throws.Nothing);
  }

  [Test]
  public void FixedSize_counts_spans_and_pinned_cells() {
    var table = Grid(2, 2, TableLayoutPanelGrowStyle.FixedSize);
    var wide = Child();
    table.SetColumnSpan(wide, 2);
    table.Controls.Add(wide);
    table.Controls.Add(Child(), 0, 1);
    table.Controls.Add(Child());

    Assert.That(() => table.Controls.Add(Child(), 1, 1), Throws.ArgumentException);
  }

  [Test]
  public void FixedSize_takes_a_control_while_there_is_room() {
    var table = Grid(2, 1, TableLayoutPanelGrowStyle.FixedSize);

    Assert.That(() => table.Controls.AddRange(Child(), Child()), Throws.Nothing);
  }

  [Test]
  public void Switching_a_grown_table_to_FixedSize_throws() {
    var table = Grid(2, 1);
    table.Controls.AddRange(Child(), Child(), Child());

    Assert.That(() => table.GrowStyle = TableLayoutPanelGrowStyle.FixedSize, Throws.ArgumentException);
  }

  [Test]
  public void CellPaint_is_raised_for_every_cell_with_its_bounds() {
    var table = Grid(2, 1);
    table.Controls.AddRange(Child(), Child(), Child());
    var cells = new List<(int Column, int Row, Rectangle Bounds)>();
    table.CellPaint += (_, e) => cells.Add((e.Column, e.Row, e.CellBounds));
    var canvas = Realize(table);

    canvas.RaisePaint();

    Assert.That(cells, Is.EqualTo(new[] {
      (0, 0, new Rectangle(0, 0, 100, 50)),
      (1, 0, new Rectangle(100, 0, 100, 50)),
      (0, 1, new Rectangle(0, 50, 100, 50)),
      (1, 1, new Rectangle(100, 50, 100, 50)),
    }), "the grown row too");
  }

  [Test]
  public void CellPaint_draws_through_the_paint_graphics_before_the_grid_lines() {
    var table = Grid(1, 1);
    table.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
    table.CellPaint += (_, e) => e.Graphics.FillRectangle(Color.Red, e.CellBounds);
    var canvas = Realize(table);

    var g = canvas.RaisePaint();

    var fill = g.Operations.FindIndex(o => o == "fill #FFFF0000 1,1,198,98");
    var line = g.Operations.FindIndex(o => o.StartsWith("line ", StringComparison.Ordinal));
    Assert.Multiple(() => {
      Assert.That(fill, Is.GreaterThanOrEqualTo(0), string.Join("\n", g.Operations));
      Assert.That(line, Is.GreaterThan(fill));
    });
  }

  [Test]
  public void CellPaint_reuses_its_arguments_across_cells_and_frames() {
    var table = Grid(2, 2);
    var seen = new HashSet<TableLayoutCellPaintEventArgs>(ReferenceEqualityComparer.Instance);
    table.CellPaint += (_, e) => seen.Add(e);
    var canvas = Realize(table);

    canvas.RaisePaint();
    canvas.RaisePaint();

    Assert.That(seen, Has.Count.EqualTo(1));
  }
}
