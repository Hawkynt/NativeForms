using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The Details header of <see cref="ListView"/> (#451): grid lines, the header style, divider resizing
/// with <see cref="ListView.ColumnWidthChanging"/>/<see cref="ListView.ColumnWidthChanged"/>, header
/// reordering with <see cref="ListView.ColumnReordered"/> and <see cref="ColumnHeader.DisplayIndex"/>, and
/// header icons. The header is 22 px tall and rows follow at 22 px each; "Name" is 0..140, "Size" 140..220.
/// </summary>
[TestFixture]
internal sealed class ListViewColumnTests {
  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ListView Make(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var list = new ListView { Bounds = new(0, 0, 300, 220) };
    list.Columns.AddRange([new ColumnHeader("Name", 140), new ColumnHeader("Size", 80)]);
    list.Items.AddRange(
    [
        new ListViewItem("File1", "1 KB"),
        new ListViewItem("File2", "2 KB"),
        new ListViewItem("File3", "3 KB"),
    ]);
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  private static ListView Make(out HeadlessCanvasPeer canvas) => Make(out canvas, out _);

  private static (string Text, Rectangle Bounds) TextRect(RecordingGraphics g, string text)
      => g.TextRects.First(t => t.Text == text);

  // --- grid lines --------------------------------------------------------------------------------

  [Test]
  public void GridLines_is_off_by_default_and_draws_no_grid() {
    var list = Make(out var canvas);
    var grid = Hex(list.Theme.GridLine);

    Assert.Multiple(() => {
      Assert.That(list.GridLines, Is.False);
      Assert.That(canvas.RaisePaint().Operations.Any(o => o.StartsWith($"line {grid}")), Is.False);
    });
  }

  [Test]
  public void Given_GridLines_in_Details_then_lines_separate_rows_and_columns() {
    var list = Make(out var canvas);
    list.GridLines = true;
    var grid = Hex(list.Theme.GridLine);

    var lines = canvas.RaisePaint().Operations.Where(o => o.StartsWith($"line {grid}")).ToList();

    Assert.Multiple(() => {
      Assert.That(lines, Does.Contain($"line {grid} 0,43-300,43"), "under the first row");
      Assert.That(lines, Does.Contain($"line {grid} 0,87-300,87"), "under the third row");
      Assert.That(lines, Does.Contain($"line {grid} 0,109-300,109"), "the rhythm continues below the last item");
      Assert.That(lines, Does.Contain($"line {grid} 139,22-139,220"), "after the first column");
      Assert.That(lines, Does.Contain($"line {grid} 219,22-219,220"), "after the second column");
    });
  }

  [Test]
  public void GridLines_are_a_Details_view_feature() {
    var list = Make(out var canvas);
    list.GridLines = true;
    list.View = ListViewView.List;
    var grid = Hex(list.Theme.GridLine);

    Assert.That(canvas.RaisePaint().Operations.Any(o => o.StartsWith($"line {grid}")), Is.False);
  }

  // --- header style ------------------------------------------------------------------------------

  [Test]
  public void HeaderStyle_defaults_to_Clickable_and_None_hides_the_header() {
    var list = Make(out var canvas);
    Assert.That(list.HeaderStyle, Is.EqualTo(ColumnHeaderStyle.Clickable));

    list.HeaderStyle = ColumnHeaderStyle.None;

    Assert.Multiple(() => {
      Assert.That(list.ShowColumnHeaders, Is.False);
      Assert.That(canvas.RaisePaint().DrewText("Name"), Is.False);
      Assert.That(list.GetItemBounds(0).Y, Is.EqualTo(0), "rows start at the top");
    });
  }

  [Test]
  public void ShowColumnHeaders_and_HeaderStyle_are_one_setting() {
    var list = new ListView { ShowColumnHeaders = false };
    Assert.That(list.HeaderStyle, Is.EqualTo(ColumnHeaderStyle.None));

    list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
    Assert.That(list.ShowColumnHeaders, Is.True);

    list.ShowColumnHeaders = true;
    Assert.That(list.HeaderStyle, Is.EqualTo(ColumnHeaderStyle.Nonclickable), "already shown, so the style stays");
  }

  [Test]
  public void A_Nonclickable_header_shows_but_neither_raises_ColumnClick_nor_sorts() {
    var list = Make(out var canvas);
    list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
    list.Sorting = SortOrder.Descending;
    var order = string.Join(",", list.Items.Select(i => i.Text));
    var clicks = 0;
    list.ColumnClick += (_, _) => ++clicks;

    canvas.RaiseMouseDown(10, 5);
    canvas.RaiseMouseUp(10, 5);

    Assert.Multiple(() => {
      Assert.That(canvas.RaisePaint().DrewText("Name"), Is.True);
      Assert.That(clicks, Is.Zero);
      Assert.That(string.Join(",", list.Items.Select(i => i.Text)), Is.EqualTo(order));
    });
  }

  // --- resizing ----------------------------------------------------------------------------------

  [Test]
  public void Dragging_a_header_divider_resizes_the_column_and_raises_Changing_then_Changed() {
    var list = Make(out var canvas);
    var log = new List<string>();
    list.ColumnWidthChanging += (_, e) => log.Add($"changing {e.ColumnIndex} {e.NewWidth}");
    list.ColumnWidthChanged += (_, e) => log.Add($"changed {e.ColumnIndex} {list.Columns[e.ColumnIndex].Width}");

    canvas.RaiseMouseDown(140, 5);
    canvas.RaiseMouseMove(160, 5);
    canvas.RaiseMouseUp(160, 5);

    Assert.Multiple(() => {
      Assert.That(list.Columns[0].Width, Is.EqualTo(160));
      Assert.That(log, Is.EqualTo(new[] { "changing 0 160", "changed 0 160" }));
      Assert.That(list.SelectedIndex, Is.EqualTo(-1), "a header gesture selects nothing");
    });
  }

  [Test]
  public void ColumnWidthChanging_can_adjust_or_cancel_the_new_width() {
    var list = Make(out var canvas);
    list.ColumnWidthChanging += (_, e) => {
      if (e.ColumnIndex == 0)
        e.NewWidth = Math.Min(e.NewWidth, 150);
      else
        e.Cancel = true;
    };

    canvas.RaiseMouseDown(140, 5);
    canvas.RaiseMouseMove(200, 5);
    canvas.RaiseMouseUp(200, 5);
    canvas.RaiseMouseDown(220 + 10, 5); // the second divider moved with the first column: 150 + 80
    canvas.RaiseMouseMove(260, 5);
    canvas.RaiseMouseUp(260, 5);

    Assert.Multiple(() => {
      Assert.That(list.Columns[0].Width, Is.EqualTo(150), "clamped by the handler");
      Assert.That(list.Columns[1].Width, Is.EqualTo(80), "cancelled");
    });
  }

  [Test]
  public void Setting_a_width_in_code_raises_ColumnWidthChanged_and_repaints() {
    var list = Make(out var canvas);
    canvas.RaisePaint();
    var changed = new List<int>();
    list.ColumnWidthChanged += (_, e) => changed.Add(e.ColumnIndex);
    var before = canvas.InvalidateCount;

    list.Columns[1].Width = 100;

    Assert.Multiple(() => {
      Assert.That(changed, Is.EqualTo(new[] { 1 }));
      Assert.That(canvas.InvalidateCount, Is.GreaterThan(before), "a column change repaints the list");
    });
  }

  [Test]
  public void A_removed_column_no_longer_reports_to_the_list() {
    var list = Make(out _);
    var column = list.Columns[1];
    list.Columns.RemoveAt(1);
    var changed = 0;
    list.ColumnWidthChanged += (_, _) => ++changed;

    column.Width = 10;

    Assert.That(changed, Is.Zero);
  }

  [Test]
  public void The_resize_cursor_shows_over_a_divider_only() {
    var list = Make(out var canvas);

    canvas.RaiseMouseMove(141, 5);
    var over = canvas.Cursor;
    canvas.RaiseMouseMove(60, 5);

    Assert.Multiple(() => {
      Assert.That(over, Is.SameAs(Cursors.SizeWE));
      Assert.That(canvas.Cursor, Is.Not.SameAs(Cursors.SizeWE));
    });
  }

  // --- reordering --------------------------------------------------------------------------------

  [Test]
  public void DisplayIndex_follows_the_column_order_until_reordered() {
    var list = Make(out _);

    Assert.Multiple(() => {
      Assert.That(list.Columns[0].DisplayIndex, Is.EqualTo(0));
      Assert.That(list.Columns[1].DisplayIndex, Is.EqualTo(1));
      Assert.That(list.AllowColumnReorder, Is.False);
    });
  }

  [Test]
  public void Given_AllowColumnReorder_when_a_header_is_dragged_then_ColumnReordered_fires_and_DisplayIndex_updates() {
    var list = Make(out var canvas);
    list.AllowColumnReorder = true;
    ColumnReorderedEventArgs? reordered = null;
    list.ColumnReordered += (_, e) => reordered = e;
    var clicks = 0;
    list.ColumnClick += (_, _) => ++clicks;

    canvas.RaiseMouseDown(30, 5);   // "Name"
    canvas.RaiseMouseMove(60, 5);
    canvas.RaiseMouseMove(215, 5);  // past the middle of "Size"
    canvas.RaiseMouseUp(215, 5);

    Assert.Multiple(() => {
      Assert.That(reordered, Is.Not.Null);
      Assert.That(reordered!.Header, Is.SameAs(list.Columns[0]));
      Assert.That(reordered.OldDisplayIndex, Is.EqualTo(0));
      Assert.That(reordered.NewDisplayIndex, Is.EqualTo(1));
      Assert.That(list.Columns[0].DisplayIndex, Is.EqualTo(1));
      Assert.That(list.Columns[1].DisplayIndex, Is.EqualTo(0));
      Assert.That(list.Columns[0].Text, Is.EqualTo("Name"), "the collection keeps its order");
      Assert.That(clicks, Is.Zero, "a drag is not a click");
    });
  }

  [Test]
  public void A_reordered_column_paints_where_it_is_shown_with_its_own_cells() {
    var list = Make(out var canvas);
    list.Columns[1].DisplayIndex = 0; // "Size" first: 0..80, then "Name" 80..220

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(TextRect(g, "Size").Bounds.X, Is.LessThan(TextRect(g, "Name").Bounds.X));
      Assert.That(TextRect(g, "1 KB").Bounds.X, Is.LessThan(80));
      Assert.That(TextRect(g, "File1").Bounds.X, Is.GreaterThanOrEqualTo(80));
    });
  }

  [Test]
  public void A_reorder_the_handler_cancels_keeps_the_order() {
    var list = Make(out var canvas);
    list.AllowColumnReorder = true;
    list.ColumnReordered += (_, e) => e.Cancel = true;

    canvas.RaiseMouseDown(30, 5);
    canvas.RaiseMouseMove(215, 5);
    canvas.RaiseMouseUp(215, 5);

    Assert.That(list.Columns[0].DisplayIndex, Is.Zero);
  }

  [Test]
  public void With_AllowColumnReorder_a_header_click_lands_on_release() {
    var list = Make(out var canvas);
    list.AllowColumnReorder = true;
    var clicks = new List<int>();
    list.ColumnClick += (_, e) => clicks.Add(e.Column);

    canvas.RaiseMouseDown(150, 5);
    Assert.That(clicks, Is.Empty, "a press may still become a drag");
    canvas.RaiseMouseUp(150, 5);

    Assert.That(clicks, Is.EqualTo(new[] { 1 }));
  }

  [Test]
  public void A_reorder_drag_shows_the_drop_marker() {
    var list = Make(out var canvas);
    list.AllowColumnReorder = true;
    var accent = Hex(list.Theme.Accent);

    canvas.RaiseMouseDown(30, 5);
    canvas.RaiseMouseMove(215, 5);

    Assert.That(canvas.RaisePaint().Operations, Does.Contain($"fill {accent} 219,0,2,22"));
  }

  [Test]
  public void DisplayIndex_set_before_the_column_is_added_is_kept() {
    var list = new ListView();
    var name = new ColumnHeader("Name") { DisplayIndex = 1 };
    var size = new ColumnHeader("Size") { DisplayIndex = 0 };

    list.Columns.AddRange([name, size]);

    Assert.Multiple(() => {
      Assert.That(name.DisplayIndex, Is.EqualTo(1));
      Assert.That(size.DisplayIndex, Is.EqualTo(0));
    });
  }

  [Test]
  public void Setting_DisplayIndex_shifts_the_columns_in_between() {
    var list = new ListView();
    list.Columns.AddRange([new ColumnHeader("A"), new ColumnHeader("B"), new ColumnHeader("C")]);

    list.Columns[2].DisplayIndex = 0;

    Assert.That(list.Columns.Select(c => c.DisplayIndex), Is.EqualTo(new[] { 1, 2, 0 }));
    Assert.That(() => list.Columns[0].DisplayIndex = 3, Throws.InstanceOf<ArgumentOutOfRangeException>());
  }

  [Test]
  public void A_header_click_after_a_reorder_names_the_column_under_the_pointer() {
    var list = Make(out var canvas);
    list.Columns[1].DisplayIndex = 0;
    var clicks = new List<int>();
    list.ColumnClick += (_, e) => clicks.Add(e.Column);

    canvas.RaiseMouseDown(30, 5);

    Assert.That(clicks, Is.EqualTo(new[] { 1 }), "\"Size\" is shown first now");
  }

  // --- column members ----------------------------------------------------------------------------

  [Test]
  public void ColumnHeader_carries_an_image_and_a_tag() {
    var tag = new object();
    var column = new ColumnHeader("Name") { ImageIndex = 2, ImageKey = "doc", Tag = tag };

    Assert.Multiple(() => {
      Assert.That(column.ImageIndex, Is.EqualTo(2));
      Assert.That(column.ImageKey, Is.EqualTo("doc"));
      Assert.That(column.Tag, Is.SameAs(tag));
      Assert.That(new ColumnHeader().ImageIndex, Is.EqualTo(-1));
    });
  }

  [Test]
  public void A_header_image_from_the_small_image_list_paints_before_the_caption() {
    var list = Make(out var canvas);
    using var images = new ImageList(16);
    images.Add(new int[16 * 16]);
    list.SmallImageList = images;
    list.Columns[1].ImageIndex = 0;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Any(o => o.StartsWith("image 16x16 @144,")), Is.True, "icon at the start of the \"Size\" header");
      Assert.That(TextRect(g, "Size").Bounds.X, Is.GreaterThanOrEqualTo(144 + 16));
    });
  }
}
