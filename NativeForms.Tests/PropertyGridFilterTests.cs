using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #125: a <see cref="PropertyGrid"/> trims a name wider than its column with an ellipsis and shows the
/// full name as a hover tip, raises <see cref="PropertyGrid.SelectedRowChanged"/> once per change, and
/// hides rows through <see cref="PropertyGrid.RowFilter"/> without rebuilding them.
/// </summary>
[TestFixture]
internal sealed class PropertyGridFilterTests {
  private const string _LongName = "Minimize button visible when docked";

  // Visual lines at 22 px: General header (0), A (1), B (2), Layout header (3), C (4).
  private const int _AY = 33;
  private const int _BY = 55;

  private static PropertyGrid Create(out HeadlessBackend backend, out HeadlessCanvasPeer canvas, string aName = "A") {
    var grid = new PropertyGrid { Bounds = new(0, 0, 300, 300) };
    grid.AddRow(new PropertyGridRow(aName, () => "a") { Category = "General" });
    grid.AddRow(new PropertyGridRow("B", () => "b") { Category = "General" });
    grid.AddRow(new PropertyGridRow("C", () => "c") { Category = "Layout" });

    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(grid);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return grid;
  }

  private static string? NameOp(RecordingGraphics g, string prefix)
      => g.Operations.Find(o => o.StartsWith($"text \"{prefix}", StringComparison.Ordinal));

  private static string TextOf(string op) {
    var start = op.IndexOf('"') + 1;
    return op[start..op.IndexOf('"', start)];
  }

  // --- ellipsis + tooltip ----------------------------------------------------------------------

  [Test]
  public void Given_a_name_wider_than_its_column_then_it_is_painted_with_an_ellipsis_inside_the_column() {
    var grid = Create(out _, out var canvas, _LongName);

    var op = NameOp(canvas.RaisePaint(), "Minimize");

    Assert.That(op, Is.Not.Null);
    var painted = TextOf(op!);
    var column = (int)(grid.Width * 0.42) - 16 - 8; // split minus indent minus the cell padding
    Assert.Multiple(() => {
      Assert.That(painted, Does.EndWith("…"));
      Assert.That(painted, Is.Not.EqualTo(_LongName));
      Assert.That(RecordingGraphics.Measure(painted).Width, Is.LessThanOrEqualTo(column));
    });
  }

  [Test]
  public void Given_a_name_that_fits_then_it_is_painted_whole() {
    Create(out _, out var canvas);

    Assert.That(NameOp(canvas.RaisePaint(), "A\""), Is.Not.Null);
  }

  [Test]
  public void Given_a_trimmed_name_when_the_pointer_rests_on_it_then_the_tip_shows_the_full_name() {
    Create(out var backend, out var canvas, _LongName);

    canvas.RaiseMouseMove(40, _AY);
    var timer = backend.Timers.Single(t => t.StartedIntervals.Contains(500));
    timer.FireTick();

    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single(p => p.IsShown);
    Assert.That(popup.RaisePaint().DrewText(_LongName), Is.True);
  }

  [Test]
  public void Given_a_name_that_fits_when_the_pointer_rests_on_it_then_no_tip_is_armed() {
    Create(out var backend, out var canvas);

    canvas.RaiseMouseMove(20, _AY);

    Assert.That(backend.Timers.Exists(t => t.StartedIntervals.Contains(500)), Is.False);
  }

  [Test]
  public void Given_a_shown_tip_when_the_pointer_leaves_then_it_hides() {
    Create(out var backend, out var canvas, _LongName);
    canvas.RaiseMouseMove(40, _AY);
    backend.Timers.Single(t => t.StartedIntervals.Contains(500)).FireTick();
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single(p => p.IsShown);

    canvas.RaiseMouseLeave();

    Assert.That(popup.IsShown, Is.False);
  }

  // --- SelectedRowChanged ----------------------------------------------------------------------

  [Test]
  public void When_the_selection_moves_A_to_B_then_SelectedRowChanged_fires_once_per_change_and_not_on_reselect() {
    var grid = Create(out _, out var canvas);
    var raised = 0;
    grid.SelectedRowChanged += (_, _) => ++raised;

    canvas.RaiseMouseDown(20, _AY);
    Assert.That(raised, Is.EqualTo(1), "nothing → A");

    canvas.RaiseMouseDown(20, _BY);
    Assert.That(raised, Is.EqualTo(2), "A → B");
    Assert.That(grid.SelectedRow!.Name, Is.EqualTo("B"));

    canvas.RaiseMouseDown(20, _BY);
    Assert.That(raised, Is.EqualTo(2), "B again is no change");
  }

  [Test]
  public void Keyboard_navigation_raises_SelectedRowChanged_but_not_at_the_end_of_the_list() {
    var grid = Create(out _, out var canvas);
    canvas.RaiseMouseDown(20, _AY);
    var raised = 0;
    grid.SelectedRowChanged += (_, _) => ++raised;

    canvas.RaiseKeyDown(Keys.Down); // A → B
    canvas.RaiseKeyDown(Keys.Down); // B → C (over the Layout header)
    canvas.RaiseKeyDown(Keys.Down); // C is last: no move

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(2));
      Assert.That(grid.SelectedRow!.Name, Is.EqualTo("C"));
    });
  }

  [Test]
  public void Clearing_the_rows_raises_SelectedRowChanged_only_when_a_row_was_selected() {
    var grid = Create(out _, out var canvas);
    var raised = 0;
    grid.SelectedRowChanged += (_, _) => ++raised;

    grid.ClearRows();
    Assert.That(raised, Is.Zero, "nothing was selected");

    grid.AddRow(new PropertyGridRow("X", () => "x"));
    canvas.RaiseMouseDown(20, _AY);
    grid.ClearRows();

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(2));
      Assert.That(grid.SelectedRow, Is.Null);
    });
  }

  [Test]
  public void Collapsing_another_category_keeps_the_selection() {
    var grid = Create(out _, out var canvas);
    canvas.RaiseMouseDown(20, _AY);

    canvas.RaiseMouseDown(8, 77); // the Layout header

    Assert.That(grid.SelectedRow!.Name, Is.EqualTo("A"));
  }

  [Test]
  public void Collapsing_the_selected_rows_category_clears_the_selection() {
    var grid = Create(out _, out var canvas);
    canvas.RaiseMouseDown(20, _AY);
    var raised = 0;
    grid.SelectedRowChanged += (_, _) => ++raised;

    canvas.RaiseMouseDown(8, 11); // the General header

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRow, Is.Null);
      Assert.That(raised, Is.EqualTo(1));
    });
  }

  // --- RowFilter -------------------------------------------------------------------------------

  [Test]
  public void RowFilter_is_null_by_default()
      => Assert.That(new PropertyGrid().RowFilter, Is.Null);

  [Test]
  public void Given_a_filter_hiding_B_then_B_is_neither_painted_nor_reachable_and_clearing_it_brings_B_back() {
    var grid = Create(out _, out var canvas);

    grid.RowFilter = r => r.Name != "B";

    Assert.That(canvas.RaisePaint().DrewText("\"B\""), Is.False, "B is not painted");
    Assert.That(grid.Rows, Has.Count.EqualTo(3), "the rows are not rebuilt");

    canvas.RaiseMouseDown(20, _AY);
    canvas.RaiseKeyDown(Keys.Down);
    Assert.That(grid.SelectedRow!.Name, Is.EqualTo("C"), "the arrow key skips B");

    grid.RowFilter = null;

    Assert.That(canvas.RaisePaint().DrewText("\"B\""), Is.True, "B is back");
  }

  [Test]
  public void Given_a_filter_hiding_every_row_of_a_category_then_its_header_is_hidden() {
    var grid = Create(out _, out var canvas);

    grid.RowFilter = r => r.Category != "General";

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.DrewText("\"General\""), Is.False);
      Assert.That(g.DrewText("\"Layout\""), Is.True);
    });
  }

  [Test]
  public void Given_a_filter_hiding_everything_then_only_the_frame_is_painted_and_keys_select_nothing() {
    var grid = Create(out _, out var canvas);

    grid.RowFilter = _ => false;
    canvas.RaiseKeyDown(Keys.Down);

    Assert.Multiple(() => {
      Assert.That(canvas.RaisePaint().DrewText("\"Layout\""), Is.False);
      Assert.That(grid.SelectedRow, Is.Null);
    });
  }

  [Test]
  public void Given_the_selected_row_when_a_filter_hides_it_then_the_selection_clears_once() {
    var grid = Create(out _, out var canvas);
    canvas.RaiseMouseDown(20, _BY);
    var raised = 0;
    grid.SelectedRowChanged += (_, _) => ++raised;

    grid.RowFilter = r => r.Name != "B";

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRow, Is.Null);
      Assert.That(raised, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_the_selected_row_when_a_filter_keeps_it_then_the_selection_stays() {
    var grid = Create(out _, out var canvas);
    canvas.RaiseMouseDown(20, _AY);
    var raised = 0;
    grid.SelectedRowChanged += (_, _) => ++raised;

    grid.RowFilter = r => r.Name != "B";

    Assert.Multiple(() => {
      Assert.That(grid.SelectedRow!.Name, Is.EqualTo("A"));
      Assert.That(raised, Is.Zero);
    });
  }

  [Test]
  public void A_filter_sees_the_rows_current_state_when_reassigned() {
    var grid = Create(out _, out var canvas);
    var hide = "B";
    Predicate<PropertyGridRow> filter = r => r.Name != hide;
    grid.RowFilter = filter;

    hide = "C";
    grid.RowFilter = filter; // the same delegate again re-applies it

    var g = canvas.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(g.DrewText("\"B\""), Is.True);
      Assert.That(g.DrewText("\"C\""), Is.False);
    });
  }
}
