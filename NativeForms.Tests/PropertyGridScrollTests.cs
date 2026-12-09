using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #127: <see cref="PropertyGrid.SelectedRow"/> is settable and reveals the row it selects, and
/// <see cref="PropertyGrid.EnsureVisible"/> scrolls minimally. The grid scrolls by whole lines
/// (<see cref="PropertyGrid.TopIndex"/>), a header counting as a line.
/// </summary>
[TestFixture]
internal sealed class PropertyGridScrollTests {
  private const int _RowHeight = 22;
  private const int _Viewport = 10;          // whole lines between the top and the description strip
  private const int _DescriptionHeight = 54; // name + two description lines of 16 px, 3 px padding each side

  /// <summary>One "Misc" header (line 0) and <paramref name="count"/> rows: Rows[k] is line k + 1.</summary>
  private static PropertyGrid Create(int count, out HeadlessCanvasPeer canvas, int every = 0) {
    var grid = new PropertyGrid { Bounds = new(0, 0, 300, (_Viewport * _RowHeight) + _DescriptionHeight) };
    for (var i = 0; i < count; ++i) {
      var name = $"Row {i}";
      grid.AddRow(new PropertyGridRow(name, () => name, _ => { }) { Category = every > 0 ? $"Cat {i / every}" : "Misc" });
    }

    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return grid;
  }

  private static bool FullyVisible(PropertyGrid grid, int line) => line >= grid.TopIndex && line < grid.TopIndex + _Viewport;

  [Test]
  public void TopIndex_starts_at_zero()
      => Assert.That(Create(80, out _).TopIndex, Is.Zero);

  [Test]
  public void Given_80_rows_when_SelectedRow_is_set_to_row_70_then_it_is_selected_and_fully_visible() {
    var grid = Create(80, out var canvas);

    grid.SelectedRow = grid.Rows[70];

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRow, Is.SameAs(grid.Rows[70]));
      Assert.That(FullyVisible(grid, 71), Is.True, $"TopIndex {grid.TopIndex}");
      Assert.That(grid.TopIndex, Is.EqualTo(71 - _Viewport + 1), "it lands at the bottom edge — the nearest one");
      Assert.That(canvas.RaisePaint().DrewText("\"Row 70\""), Is.True);
    });
  }

  [Test]
  public void Given_row_3_already_visible_when_EnsureVisible_then_the_scroll_offset_is_unchanged() {
    var grid = Create(80, out _);

    grid.EnsureVisible(grid.Rows[3]);

    Assert.That(grid.TopIndex, Is.Zero);
  }

  [Test]
  public void Given_the_last_fully_visible_line_when_EnsureVisible_then_nothing_scrolls() {
    var grid = Create(80, out _);

    grid.EnsureVisible(grid.Rows[_Viewport - 2]); // line Viewport - 1, the last whole one

    Assert.That(grid.TopIndex, Is.Zero);
  }

  [Test]
  public void Given_the_first_line_below_the_viewport_when_EnsureVisible_then_it_scrolls_by_one() {
    var grid = Create(80, out _);

    grid.EnsureVisible(grid.Rows[_Viewport - 1]); // line Viewport

    Assert.That(grid.TopIndex, Is.EqualTo(1));
  }

  [Test]
  public void Given_the_last_row_when_it_is_revealed_then_it_is_aligned_at_the_bottom_edge() {
    var grid = Create(80, out _);

    grid.EnsureVisible(grid.Rows[79]);

    Assert.Multiple(() => {
      Assert.That(grid.TopIndex + _Viewport - 1, Is.EqualTo(80));
      Assert.That(FullyVisible(grid, 80), Is.True);
    });
  }

  [Test]
  public void Given_a_row_above_the_viewport_when_it_is_revealed_then_it_lands_at_the_top_edge() {
    var grid = Create(80, out _);
    grid.EnsureVisible(grid.Rows[79]);

    grid.EnsureVisible(grid.Rows[10]);

    Assert.That(grid.TopIndex, Is.EqualTo(11));
  }

  [Test]
  public void Given_a_row_in_a_collapsed_category_when_it_is_selected_then_the_category_expands() {
    var grid = Create(20, out var canvas, every: 5); // Cat 0 header at line 0
    canvas.RaiseMouseDown(8, 11);                   // collapse Cat 0
    Assert.That(canvas.RaisePaint().DrewText("\"Row 2\""), Is.False, "precondition: collapsed");

    grid.SelectedRow = grid.Rows[2];

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRow, Is.SameAs(grid.Rows[2]));
      Assert.That(canvas.RaisePaint().DrewText("\"Row 2\""), Is.True);
    });
  }

  [Test]
  public void Given_a_row_of_another_grid_then_setting_it_throws_ArgumentException() {
    var grid = Create(5, out _);
    var foreign = new PropertyGridRow("Other", () => "x");

    Assert.Multiple(() => {
      Assert.That(() => grid.SelectedRow = foreign, Throws.ArgumentException);
      Assert.That(() => grid.EnsureVisible(foreign), Throws.ArgumentException);
      Assert.That(grid.SelectedRow, Is.Null, "the selection is untouched");
    });
  }

  [Test]
  public void EnsureVisible_of_null_throws_ArgumentNullException()
      => Assert.That(() => Create(5, out _).EnsureVisible(null!), Throws.ArgumentNullException);

  [Test]
  public void Given_null_then_nothing_is_selected_and_the_change_is_raised_once() {
    var grid = Create(5, out _);
    grid.SelectedRow = grid.Rows[1];
    var raised = 0;
    grid.SelectedRowChanged += (_, _) => ++raised;

    grid.SelectedRow = null;
    grid.SelectedRow = null;

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRow, Is.Null);
      Assert.That(raised, Is.EqualTo(1));
    });
  }

  [Test]
  public void Setting_SelectedRow_raises_SelectedRowChanged_once_per_change() {
    var grid = Create(5, out _);
    var raised = 0;
    grid.SelectedRowChanged += (_, _) => ++raised;

    grid.SelectedRow = grid.Rows[1];
    grid.SelectedRow = grid.Rows[1];
    grid.SelectedRow = grid.Rows[2];

    Assert.That(raised, Is.EqualTo(2));
  }

  [Test]
  public void Given_a_row_the_filter_hides_then_selecting_or_revealing_it_throws_InvalidOperationException() {
    var grid = Create(5, out _);
    grid.RowFilter = r => r.Name != "Row 2";

    Assert.Multiple(() => {
      Assert.That(() => grid.SelectedRow = grid.Rows[2], Throws.InvalidOperationException);
      Assert.That(() => grid.EnsureVisible(grid.Rows[2]), Throws.InvalidOperationException);
    });
  }

  [Test]
  public void Given_a_scrolled_grid_then_a_click_selects_the_row_under_the_pointer() {
    var grid = Create(80, out var canvas);
    grid.EnsureVisible(grid.Rows[79]); // TopIndex 71 → line 71 (Rows[70]) at the top

    canvas.RaiseMouseDown(20, 11);

    Assert.That(grid.SelectedRow, Is.SameAs(grid.Rows[70]));
  }

  [Test]
  public void The_mouse_wheel_scrolls_three_lines_and_stops_at_either_end() {
    var grid = Create(80, out var canvas);

    canvas.RaiseMouseWheel(-120);
    Assert.That(grid.TopIndex, Is.EqualTo(3));

    canvas.RaiseMouseWheel(120);
    canvas.RaiseMouseWheel(120);
    Assert.That(grid.TopIndex, Is.Zero, "clamped at the top");

    for (var i = 0; i < 40; ++i)
      canvas.RaiseMouseWheel(-120);
    Assert.That(grid.TopIndex, Is.EqualTo(81 - _Viewport), "clamped at the bottom");
  }

  [Test]
  public void Given_fewer_rows_than_the_viewport_then_the_wheel_does_not_scroll() {
    var grid = Create(3, out var canvas);

    canvas.RaiseMouseWheel(-120);

    Assert.That(grid.TopIndex, Is.Zero);
  }

  [Test]
  public void The_arrow_keys_scroll_the_selection_into_view() {
    var grid = Create(80, out var canvas);
    grid.SelectedRow = grid.Rows[_Viewport - 2]; // the last whole line

    canvas.RaiseKeyDown(Keys.Down);

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRow, Is.SameAs(grid.Rows[_Viewport - 1]));
      Assert.That(grid.TopIndex, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_a_scrolled_grid_when_a_value_is_edited_then_the_editor_sits_on_the_rows_line() {
    var grid = Create(80, out var canvas);
    grid.EnsureVisible(grid.Rows[79]);
    var editor = grid.Controls.OfType<TextBox>().Single();

    canvas.RaiseMouseDown(200, (2 * _RowHeight) + 5); // third visible line: Rows[72]

    Assert.Multiple(() => {
      Assert.That(editor.Visible, Is.True);
      Assert.That(editor.Top, Is.EqualTo(2 * _RowHeight));
      Assert.That(editor.Text, Is.EqualTo("Row 72"));
    });
  }
}
