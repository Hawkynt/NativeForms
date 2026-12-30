using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The column header hands its gestures to application code: <see cref="DataGridView.ColumnHeaderMouseClick"/>
/// for a press on a header cell (ahead of the built-in sort), and a cancellable
/// <see cref="DataGridView.FilterButtonClick"/> for a press on the filter funnel (ahead of the built-in
/// menu), so an application can put its own sort or filter UI there.
/// </summary>
[TestFixture]
internal sealed class DataGridViewHeaderEventTests {
  private sealed record Person(string Name, string City);

  private static DataGridView MakeGrid(out HeadlessBackend backend, out HeadlessCanvasPeer canvas) {
    // Columns at x 0..100 (Name) and 100..200 (City); the funnel claims the last 16 px of each header.
    var grid = new DataGridView { Bounds = new(0, 0, 200, 200), AllowUserToFilterColumns = true }.Classic();
    grid.Columns.Add(new DataGridViewColumn("Name", static o => ((Person)o!).Name));
    grid.Columns.Add(new DataGridViewColumn("City", static o => ((Person)o!).City) { SortMode = DataGridViewColumnSortMode.Automatic });
    grid.Items.AddRange([new Person("Alice", "Berlin"), new Person("Bob", "Munich")]);

    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return grid;
  }

  private static void Click(HeadlessCanvasPeer canvas, int x, int y, MouseButtons button = MouseButtons.Left, KeyModifiers modifiers = KeyModifiers.None) {
    canvas.RaiseMouseDown(x, y, button, modifiers);
    canvas.RaiseMouseUp(x, y, button, modifiers);
  }

  // --- ColumnHeaderMouseClick ------------------------------------------------------------------

  [Test]
  public void Given_a_press_on_a_header_cell_then_ColumnHeaderMouseClick_reports_the_column_and_the_cell_relative_point() {
    var grid = MakeGrid(out _, out var canvas);
    DataGridViewCellMouseEventArgs? seen = null;
    grid.ColumnHeaderMouseClick += (_, e) => seen = e;

    Click(canvas, 130, 10, MouseButtons.Left, KeyModifiers.Shift);

    Assert.That(seen, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(seen!.ColumnIndex, Is.EqualTo(1));
      Assert.That(seen.RowIndex, Is.EqualTo(-1), "the header row");
      Assert.That(seen.X, Is.EqualTo(30));
      Assert.That(seen.Y, Is.EqualTo(10));
      Assert.That(seen.Button, Is.EqualTo(MouseButtons.Left));
      Assert.That(seen.Modifiers, Is.EqualTo(KeyModifiers.Shift));
    });
  }

  [Test]
  public void The_event_fires_before_the_built_in_sort() {
    var grid = MakeGrid(out _, out var canvas);
    DataGridViewColumn? sortedDuringEvent = grid.Columns[0];
    grid.ColumnHeaderMouseClick += (_, _) => sortedDuringEvent = grid.SortedColumn;

    Click(canvas, 130, 10);

    Assert.Multiple(() => {
      Assert.That(sortedDuringEvent, Is.Null);
      Assert.That(grid.SortedColumn, Is.SameAs(grid.Columns[1]), "the built-in sort still runs");
    });
  }

  [Test]
  public void Given_a_column_that_is_not_sortable_then_the_event_alone_handles_the_click() {
    var grid = MakeGrid(out _, out var canvas);
    grid.Columns[1].SortMode = DataGridViewColumnSortMode.NotSortable;
    var raised = 0;
    grid.ColumnHeaderMouseClick += (_, _) => ++raised;

    Click(canvas, 130, 10);

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(grid.SortedColumn, Is.Null);
    });
  }

  [Test]
  public void A_right_press_on_a_header_raises_the_event_without_sorting() {
    var grid = MakeGrid(out _, out var canvas);
    var button = MouseButtons.None;
    grid.ColumnHeaderMouseClick += (_, e) => button = e.Button;

    Click(canvas, 30, 10, MouseButtons.Right);

    Assert.Multiple(() => {
      Assert.That(button, Is.EqualTo(MouseButtons.Right));
      Assert.That(grid.SortedColumn, Is.Null);
    });
  }

  [Test]
  public void A_press_on_the_funnel_is_a_filter_click_not_a_header_click() {
    var grid = MakeGrid(out _, out var canvas);
    var raised = 0;
    grid.ColumnHeaderMouseClick += (_, _) => ++raised;

    Click(canvas, 195, 10);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void A_press_on_a_column_divider_starts_a_resize_and_is_no_header_click() {
    var grid = MakeGrid(out _, out var canvas);
    var raised = 0;
    grid.ColumnHeaderMouseClick += (_, _) => ++raised;

    Click(canvas, 100, 10);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void A_press_on_a_cell_is_no_header_click() {
    var grid = MakeGrid(out _, out var canvas);
    var raised = 0;
    grid.ColumnHeaderMouseClick += (_, _) => ++raised;

    Click(canvas, 30, grid.ColumnHeaderHeight + 5);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void Without_headers_the_top_pixels_are_a_row_and_raise_nothing() {
    var grid = MakeGrid(out _, out var canvas);
    grid.ShowColumnHeaders = false;
    var raised = 0;
    grid.ColumnHeaderMouseClick += (_, _) => ++raised;

    Click(canvas, 30, 5);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void A_press_alone_neither_raises_ColumnHeaderMouseClick_nor_sorts() {
    var grid = MakeGrid(out _, out var canvas);
    var raised = 0;
    grid.ColumnHeaderMouseClick += (_, _) => ++raised;

    canvas.RaiseMouseDown(130, 10);

    Assert.Multiple(() => {
      Assert.That(raised, Is.Zero, "WinForms raises it on the release");
      Assert.That(grid.SortedColumn, Is.Null);
    });
  }

  [Test]
  public void A_press_released_over_another_header_is_no_click() {
    var grid = MakeGrid(out _, out var canvas);
    var raised = 0;
    grid.ColumnHeaderMouseClick += (_, _) => ++raised;

    canvas.RaiseMouseDown(130, 10);
    canvas.RaiseMouseUp(30, 10);

    Assert.Multiple(() => {
      Assert.That(raised, Is.Zero);
      Assert.That(grid.SortedColumn, Is.Null);
    });
  }

  [Test]
  public void A_header_dragged_to_a_new_place_is_reordered_not_sorted() {
    var grid = MakeGrid(out _, out var canvas);
    grid.AllowUserToOrderColumns = true;
    var raised = 0;
    grid.ColumnHeaderMouseClick += (_, _) => ++raised;

    canvas.RaiseMouseDown(130, 10);
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 30, 10, 0));
    canvas.RaiseMouseUp(30, 10);

    Assert.Multiple(() => {
      Assert.That(grid.Columns[1].DisplayIndex, Is.Zero, "the drag reordered");
      Assert.That(raised, Is.Zero);
      Assert.That(grid.SortedColumn, Is.Null);
    });
  }

  [Test]
  public void A_press_on_the_funnel_released_there_is_no_header_click() {
    var grid = MakeGrid(out _, out var canvas);
    var raised = 0;
    grid.ColumnHeaderMouseClick += (_, _) => ++raised;
    grid.FilterButtonClick += (_, e) => e.Cancel = true;

    Click(canvas, 195, 10);

    Assert.That(raised, Is.Zero);
  }

  // --- FilterButtonClick -----------------------------------------------------------------------

  [Test]
  public void Given_a_press_on_the_funnel_then_FilterButtonClick_reports_the_column_and_its_header_bounds() {
    var grid = MakeGrid(out _, out var canvas);
    DataGridViewFilterButtonClickEventArgs? seen = null;
    grid.FilterButtonClick += (_, e) => seen = e;

    canvas.RaiseMouseDown(195, 10);

    Assert.That(seen, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(seen!.Column, Is.SameAs(grid.Columns[1]));
      Assert.That(seen.ColumnIndex, Is.EqualTo(1));
      Assert.That(seen.HeaderBounds, Is.EqualTo(new Rectangle(100, 0, 100, grid.ColumnHeaderHeight)));
      Assert.That(seen.Cancel, Is.False);
    });
  }

  [Test]
  public void Cancelling_FilterButtonClick_keeps_the_built_in_menu_closed() {
    var grid = MakeGrid(out var backend, out var canvas);
    grid.FilterButtonClick += (_, e) => e.Cancel = true;

    canvas.RaiseMouseDown(195, 10);

    Assert.Multiple(() => {
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Any(), Is.False);
      Assert.That(grid.SortedColumn, Is.Null, "a cancelled funnel press does not fall through to sorting");
    });
  }

  [Test]
  public void An_uncancelled_FilterButtonClick_still_opens_the_built_in_menu() {
    var grid = MakeGrid(out var backend, out var canvas);
    var raised = 0;
    grid.FilterButtonClick += (_, _) => ++raised;

    canvas.RaiseMouseDown(195, 10);

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>().Any(), Is.True);
    });
  }

  [Test]
  public void Without_filtering_the_funnel_corner_raises_no_FilterButtonClick() {
    var grid = MakeGrid(out _, out var canvas);
    grid.AllowUserToFilterColumns = false;
    var raised = 0;
    grid.FilterButtonClick += (_, _) => ++raised;

    canvas.RaiseMouseDown(195, 10);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void A_right_press_on_the_funnel_corner_is_a_header_click_not_a_filter_click() {
    var grid = MakeGrid(out _, out var canvas);
    var (header, filter) = (0, 0);
    grid.ColumnHeaderMouseClick += (_, _) => ++header;
    grid.FilterButtonClick += (_, _) => ++filter;

    Click(canvas, 195, 10, MouseButtons.Right);

    Assert.Multiple(() => {
      Assert.That(header, Is.EqualTo(1));
      Assert.That(filter, Is.Zero);
    });
  }
}
