using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// How the icon views of <see cref="ListView"/> lay out (#451): <see cref="ListView.TileSize"/>,
/// <see cref="ListView.LabelWrap"/>, <see cref="ListView.Alignment"/> and <see cref="ListView.AutoArrange"/>.
/// Headless text is 7 px per character, so a 64 px LargeIcon cell holds 8 characters per label line.
/// </summary>
[TestFixture]
internal sealed class ListViewLayoutTests {
  private static ListView Make(ListViewView view, int count, out HeadlessCanvasPeer canvas, int width = 300, int height = 220) {
    var list = new ListView { Bounds = new(0, 0, width, height), View = view };
    for (var i = 0; i < count; ++i)
      list.Items.Add(new ListViewItem("Item" + i, "Sub" + i));

    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  [Test]
  public void The_defaults_follow_WinForms() {
    var list = new ListView();

    Assert.Multiple(() => {
      Assert.That(list.TileSize, Is.EqualTo(Size.Empty));
      Assert.That(list.LabelWrap, Is.True);
      Assert.That(list.Alignment, Is.EqualTo(ListViewAlignment.Top));
      Assert.That(list.AutoArrange, Is.True);
    });
  }

  [Test]
  public void TileSize_sets_the_Tile_cell() {
    var list = Make(ListViewView.Tile, 4, out _);
    list.TileSize = new(100, 50);

    Assert.Multiple(() => {
      Assert.That(list.GetItemBounds(1), Is.EqualTo(new Rectangle(100, 0, 100, 50)));
      Assert.That(list.GetItemBounds(3), Is.EqualTo(new Rectangle(0, 50, 100, 50)), "three per 300 px row");
    });
  }

  [Test]
  public void A_wrapped_LargeIcon_label_breaks_at_a_space_and_shortens_the_second_line() {
    var list = Make(ListViewView.LargeIcon, 0, out var canvas);
    list.Items.Add(new ListViewItem("Alpha Beta Gamma Delta"));

    var texts = canvas.RaisePaint().TextRects;

    Assert.Multiple(() => {
      Assert.That(texts.Any(t => t.Text == "Alpha"), Is.True, "first line, whole words");
      var second = texts.Single(t => t.Text.StartsWith("Beta", StringComparison.Ordinal));
      Assert.That(second.Text, Does.EndWith("…"));
      Assert.That(second.Bounds.Y, Is.EqualTo(texts.Single(t => t.Text == "Alpha").Bounds.Y + 16), "one line further down");
    });
  }

  [Test]
  public void A_single_long_word_wraps_by_character() {
    var list = Make(ListViewView.LargeIcon, 0, out var canvas);
    list.Items.Add(new ListViewItem("Supercalifragilistic"));

    var texts = canvas.RaisePaint().TextRects;

    Assert.That(texts.Any(t => t.Text == "Supercal"), Is.True, "eight characters fill the first line");
  }

  [Test]
  public void Without_LabelWrap_a_LargeIcon_label_is_one_shortened_line_in_a_shorter_cell() {
    var list = Make(ListViewView.LargeIcon, 0, out var canvas);
    list.LabelWrap = false;
    list.Items.Add(new ListViewItem("Alpha Beta Gamma Delta"));

    var texts = canvas.RaisePaint().TextRects;

    Assert.Multiple(() => {
      Assert.That(texts.Single(t => t.Text.StartsWith("Alpha", StringComparison.Ordinal)).Text, Does.EndWith("…"));
      Assert.That(list.GetItemBounds(0).Height, Is.EqualTo(58), "icon, gap and one 22 px line");
    });
  }

  [Test]
  public void Alignment_Left_fills_columns_top_to_bottom() {
    // 64×68 cells: 4 per 300 px row, 3 rows in 220 px; seven items fill a column of three, then the next.
    var list = Make(ListViewView.LargeIcon, 7, out _);
    list.Alignment = ListViewAlignment.Left;

    Assert.Multiple(() => {
      Assert.That(list.GetItemBounds(0).Location, Is.EqualTo(new Point(0, 0)));
      Assert.That(list.GetItemBounds(1).Location, Is.EqualTo(new Point(0, 68)));
      Assert.That(list.GetItemBounds(2).Location, Is.EqualTo(new Point(0, 136)));
      Assert.That(list.GetItemBounds(3).Location, Is.EqualTo(new Point(64, 0)));
      Assert.That(list.GetItemBounds(6).Location, Is.EqualTo(new Point(128, 0)));
    });
  }

  [Test]
  public void Alignment_Left_hit_tests_and_navigates_by_what_is_shown() {
    var list = Make(ListViewView.LargeIcon, 7, out var canvas);
    list.Alignment = ListViewAlignment.Left;

    canvas.RaiseMouseDown(70, 10); // second column, first row: item 3
    Assert.That(list.SelectedIndex, Is.EqualTo(3));

    canvas.RaiseMouseUp(70, 10);
    canvas.RaiseKeyDown(Keys.Down); // the cell below it: item 4
    Assert.That(list.SelectedIndex, Is.EqualTo(4));
  }

  [Test]
  public void Alignment_Top_and_SnapToGrid_fill_rows() {
    var list = Make(ListViewView.LargeIcon, 7, out _);
    list.Alignment = ListViewAlignment.SnapToGrid;

    Assert.That(list.GetItemBounds(1).Location, Is.EqualTo(new Point(64, 0)));
  }

  [Test]
  public void Without_AutoArrange_a_resize_keeps_the_cells_per_row() {
    var list = Make(ListViewView.LargeIcon, 8, out _);
    list.AutoArrange = false;
    Assert.That(list.GetItemBounds(4).Location, Is.EqualTo(new Point(0, 68)), "four per row");

    list.Width = 140;

    Assert.That(list.GetItemBounds(4).Location, Is.EqualTo(new Point(0, 68)), "still four per row");

    list.ArrangeIcons();
    Assert.That(list.GetItemBounds(2).Location, Is.EqualTo(new Point(0, 68)), "two per 140 px row once arranged");
  }

  [Test]
  public void With_AutoArrange_a_resize_reflows() {
    var list = Make(ListViewView.LargeIcon, 8, out _);

    list.Width = 140;

    Assert.That(list.GetItemBounds(2).Location, Is.EqualTo(new Point(0, 68)));
  }
}
