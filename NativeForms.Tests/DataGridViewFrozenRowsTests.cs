using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Frozen rows (#450): <see cref="DataGridViewRow.Frozen"/> pins the leading rows under the column headers while the
/// rest scroll beneath them, as WinForms' frozen rows do — freezing a row freezes every row above it.
/// </summary>
[TestFixture]
internal sealed class DataGridViewFrozenRowsTests {
  private static HeadlessCanvasPeer Realize(DataGridView grid) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer);
  }

  // A 22px header over 22px rows "R0".."R9": four rows fit in the 110px grid.
  private static DataGridView MakeGrid() {
    var grid = new DataGridView { Bounds = new(0, 0, 300, 110) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => (string)o!));
    for (var i = 0; i < 10; ++i)
      grid.Items.Add("R" + i);
    return grid;
  }

  private static int TextTop(RecordingGraphics g, string text) {
    var op = g.Operations.Find(o => o.StartsWith($"text \"{text}\""));
    if (op is null)
      return -1;

    var at = op[(op.IndexOf('@') + 1)..];
    return int.Parse(at.Split(',')[1].Split(' ', ')')[0]);
  }

  [Test]
  public void Rows_are_not_frozen_by_default() {
    var grid = MakeGrid();

    Assert.That(grid.Rows[0].Frozen, Is.False);
  }

  [Test]
  public void Freezing_a_row_freezes_every_row_above_it_and_thawing_one_thaws_those_below() {
    var grid = MakeGrid();

    grid.Rows[2].Frozen = true;
    var frozen = Enumerable.Range(0, 4).Select(i => grid.Rows[i].Frozen).ToArray();
    grid.Rows[1].Frozen = false;

    Assert.Multiple(() => {
      Assert.That(frozen, Is.EqualTo(new[] { true, true, true, false }));
      Assert.That(grid.Rows[0].Frozen, Is.True);
      Assert.That(grid.Rows[1].Frozen, Is.False);
      Assert.That(grid.Rows[2].Frozen, Is.False);
    });
  }

  [Test]
  public void Frozen_rows_stay_pinned_while_the_rest_scroll_beneath_them() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    grid.Rows[1].Frozen = true;

    grid.TopRow = 5;
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(TextTop(g, "R0"), Is.EqualTo(22), "the first frozen row under the header");
      Assert.That(TextTop(g, "R1"), Is.EqualTo(44), "the second frozen row");
      Assert.That(TextTop(g, "R5"), Is.EqualTo(66), "the first scrolling row right below them");
      Assert.That(TextTop(g, "R2"), Is.EqualTo(-1), "a row scrolled away under the frozen ones");
      Assert.That(g.Operations, Does.Contain("line #FFC8C8C8 0,65-99,65"), "the frozen seam under the last frozen row");
    });
  }

  [Test]
  public void The_scroll_position_never_goes_above_the_first_scrolling_row() {
    var grid = MakeGrid();
    Realize(grid);
    grid.Rows[1].Frozen = true;

    grid.TopRow = 0;

    Assert.That(grid.TopRow, Is.EqualTo(2));
  }

  [Test]
  public void A_press_on_a_scrolling_row_below_the_frozen_ones_hits_that_row() {
    var grid = MakeGrid();
    var canvas = Realize(grid);
    grid.Rows[1].Frozen = true;
    grid.TopRow = 5;
    var rows = new List<int>();
    grid.CellMouseDown += (_, e) => rows.Add(e.RowIndex);

    canvas.RaiseMouseDown(10, 30);
    canvas.RaiseMouseUp(10, 30);
    canvas.RaiseMouseDown(10, 70);
    canvas.RaiseMouseUp(10, 70);

    Assert.Multiple(() => {
      Assert.That(rows, Is.EqualTo(new[] { 0, 5 }));
      Assert.That(grid.GetCellBounds(5, 0).Y, Is.EqualTo(66));
      Assert.That(grid.GetCellBounds(2, 0), Is.EqualTo(System.Drawing.Rectangle.Empty), "scrolled away under the frozen rows");
    });
  }

  [Test]
  public void Making_a_frozen_row_visible_does_not_scroll_and_a_scrolling_one_scrolls_below_the_frozen_ones() {
    var grid = MakeGrid();
    Realize(grid);
    grid.Rows[1].Frozen = true;
    grid.TopRow = 5;

    grid.EnsureVisible(0);
    var afterFrozen = grid.TopRow;
    grid.EnsureVisible(9);

    Assert.Multiple(() => {
      Assert.That(afterFrozen, Is.EqualTo(5));
      Assert.That(grid.TopRow, Is.EqualTo(8), "two scrolling rows fit below the two frozen ones");
    });
  }
}
