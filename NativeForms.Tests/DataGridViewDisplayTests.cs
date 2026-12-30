using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #715: WinForms' display geometry of a grid — <c>HitTest</c>, the displayed rectangles of cells, rows and columns,
/// how many show, the first scrolling row and column, and the invalidation and update calls.
/// </summary>
[TestFixture]
internal sealed class DataGridViewDisplayTests {
  private sealed class Row {
    public string Name { get; set; } = string.Empty;
    public int Age { get; set; }
  }

  // Classic: no row headers, 22px header and rows. Name 0..100, Age 100..160, Size 160..220 (when added).
  private static (DataGridView Grid, HeadlessCanvasPeer Canvas) Grid(int rows, int width = 200, int height = 132, bool third = false) {
    var grid = new DataGridView { Bounds = new(0, 0, width, height) }.Classic();
    grid.RowHeight = 22;
    grid.ColumnHeaderHeight = 22;
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Row)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("Age", static o => ((Row)o!).Age) { Width = 60 });
    if (third)
      grid.Columns.Add(new DataGridViewColumn("Size", static o => ((Row)o!).Age * 2) { Width = 60 });
    for (var i = 0; i < rows; ++i)
      grid.Items.Add(new Row { Name = "Row " + i, Age = i });

    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    return (grid, backend.Created.OfType<HeadlessCanvasPeer>().First(static peer => peer is not HeadlessPopupPeer));
  }

  [Test]
  public void HitTest_names_the_cell_header_or_nothing_under_the_point() {
    var (grid, _) = Grid(rows: 2);

    var cell = grid.HitTest(110, 50);
    var header = grid.HitTest(50, 5);
    var past = grid.HitTest(180, 30);

    Assert.Multiple(() => {
      Assert.That(cell.Type, Is.EqualTo(DataGridViewHitTestType.Cell));
      Assert.That((cell.RowIndex, cell.ColumnIndex, cell.RowY, cell.ColumnX), Is.EqualTo((1, 1, 44, 100)));
      Assert.That(header.Type, Is.EqualTo(DataGridViewHitTestType.ColumnHeader));
      Assert.That((header.RowIndex, header.ColumnIndex, header.ColumnX), Is.EqualTo((-1, 0, 0)));
      Assert.That(past, Is.EqualTo(DataGridView.HitTestInfo.Nowhere));
      Assert.That(grid.HitTest(50, 100).Type, Is.EqualTo(DataGridViewHitTestType.None), "below the last row");
    });
  }

  [Test]
  public void HitTest_finds_the_row_headers_the_top_left_header_and_the_scroll_bar() {
    var (grid, _) = Grid(rows: 20);
    grid.ShowRowHeaders = true;
    grid.RowHeaderWidth = 24;

    var rowHeader = grid.HitTest(5, 30);

    Assert.Multiple(() => {
      Assert.That(rowHeader.Type, Is.EqualTo(DataGridViewHitTestType.RowHeader));
      Assert.That((rowHeader.RowIndex, rowHeader.ColumnIndex, rowHeader.RowY), Is.EqualTo((0, -1, 22)));
      Assert.That(grid.HitTest(5, 5).Type, Is.EqualTo(DataGridViewHitTestType.TopLeftHeader));
      Assert.That(grid.HitTest(199, 60).Type, Is.EqualTo(DataGridViewHitTestType.VerticalScrollBar));
    });
  }

  [Test]
  public void The_display_rectangles_follow_the_cells_rows_and_columns() {
    var (grid, _) = Grid(rows: 2);

    Assert.Multiple(() => {
      Assert.That(grid.GetCellDisplayRectangle(1, 1, cutOverflow: false), Is.EqualTo(new Rectangle(100, 44, 60, 22)));
      Assert.That(grid.GetCellDisplayRectangle(0, -1, cutOverflow: false), Is.EqualTo(new Rectangle(0, 0, 100, 22)), "the column header");
      Assert.That(grid.GetRowDisplayRectangle(1, cutOverflow: false), Is.EqualTo(new Rectangle(0, 44, 160, 22)));
      Assert.That(grid.GetColumnDisplayRectangle(1, cutOverflow: false), Is.EqualTo(new Rectangle(100, 0, 60, 132)));
      Assert.That(() => grid.GetCellDisplayRectangle(0, 2, cutOverflow: false), Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void A_row_scrolled_out_has_no_display_rectangle_and_cutOverflow_clips_the_bottom_one() {
    var (grid, _) = Grid(rows: 10, height: 100);
    grid.TopRow = 1;

    Assert.Multiple(() => {
      Assert.That(grid.GetCellDisplayRectangle(0, 0, cutOverflow: false), Is.EqualTo(Rectangle.Empty));
      Assert.That(grid.GetCellDisplayRectangle(0, 4, cutOverflow: false), Is.EqualTo(new Rectangle(0, 88, 100, 22)));
      Assert.That(grid.GetCellDisplayRectangle(0, 4, cutOverflow: true), Is.EqualTo(new Rectangle(0, 88, 100, 12)));
    });
  }

  [Test]
  public void DisplayedRowCount_and_DisplayedColumnCount_count_what_shows() {
    var (rows, _) = Grid(rows: 10, height: 100);
    var (columns, _) = Grid(rows: 1, width: 130);

    Assert.Multiple(() => {
      Assert.That(rows.DisplayedRowCount(includePartialRow: false), Is.EqualTo(3));
      Assert.That(rows.DisplayedRowCount(includePartialRow: true), Is.EqualTo(4));
      Assert.That(columns.DisplayedColumnCount(includePartialColumns: false), Is.EqualTo(1));
      Assert.That(columns.DisplayedColumnCount(includePartialColumns: true), Is.EqualTo(2));
    });
  }

  [Test]
  public void FirstDisplayedScrollingRowIndex_scrolls_and_VerticalScrollingOffset_measures_the_rows_above() {
    var (grid, _) = Grid(rows: 10, height: 100);

    grid.FirstDisplayedScrollingRowIndex = 3;

    Assert.Multiple(() => {
      Assert.That(grid.TopRow, Is.EqualTo(3));
      Assert.That(grid.FirstDisplayedScrollingRowIndex, Is.EqualTo(3));
      Assert.That(grid.VerticalScrollingOffset, Is.EqualTo(3 * 22));
      Assert.That(grid.FirstDisplayedCell, Is.EqualTo(grid[0, 3]));
      Assert.That(() => grid.FirstDisplayedScrollingRowIndex = 10, Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void FirstDisplayedScrollingColumnIndex_scrolls_the_columns_and_reports_the_hidden_width() {
    var (grid, _) = Grid(rows: 1, width: 120, third: true);

    grid.FirstDisplayedScrollingColumnIndex = 1;
    var scrolled = (grid.HorizontalScrollingOffset, grid.FirstDisplayedScrollingColumnIndex, grid.FirstDisplayedScrollingColumnHiddenWidth);
    grid.HorizontalScrollingOffset = 30;

    Assert.Multiple(() => {
      Assert.That(scrolled, Is.EqualTo((100, 1, 0)));
      Assert.That(grid.HorizontalOffset, Is.EqualTo(30));
      Assert.That(grid.FirstDisplayedScrollingColumnIndex, Is.EqualTo(0));
      Assert.That(grid.FirstDisplayedScrollingColumnHiddenWidth, Is.EqualTo(30));
    });
  }

  [Test]
  public void InvalidateCell_row_and_column_repaint_their_rectangles() {
    var (grid, canvas) = Grid(rows: 2);
    canvas.InvalidatedRegions.Clear();

    grid.InvalidateCell(1, 1);
    grid.InvalidateCell(grid[0, 0]);
    grid.InvalidateRow(1);
    grid.InvalidateColumn(1);

    Assert.That(canvas.InvalidatedRegions, Is.EqualTo(new[] {
      new Rectangle(100, 44, 60, 22), new Rectangle(0, 22, 100, 22), new Rectangle(0, 44, 160, 22), new Rectangle(100, 0, 60, 132),
    }));
  }

  [Test]
  public void UpdateCellValue_shows_a_value_changed_outside_the_grid() {
    var (grid, canvas) = Grid(rows: 2);
    canvas.RaisePaint();
    ((Row)grid.Items[0]!).Name = "Renamed";
    var stale = canvas.RaisePaint().TextDraws.Any(static t => t.Text == "Renamed");

    grid.UpdateCellValue(0, 0);
    var fresh = canvas.RaisePaint().TextDraws.Any(static t => t.Text == "Renamed");

    Assert.Multiple(() => {
      Assert.That(stale, Is.False, "the grid shows the text it formatted");
      Assert.That(fresh, Is.True);
    });
  }
}
