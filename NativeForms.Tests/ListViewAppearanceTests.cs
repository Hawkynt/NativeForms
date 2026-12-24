using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The frame and surface of <see cref="ListView"/> (#451): <see cref="ListView.BorderStyle"/>,
/// <see cref="ListView.Scrollable"/>, <see cref="ListView.HideSelection"/> and the background picture
/// (<see cref="Control.BackgroundImage"/>, <see cref="ListView.BackgroundImageTiled"/>).
/// </summary>
[TestFixture]
internal sealed class ListViewAppearanceTests {
  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ListView Make(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, int items = 3) {
    var list = new ListView { Bounds = new(0, 0, 300, 110) };
    list.Columns.Add(new ColumnHeader("Name", 140));
    for (var i = 0; i < items; ++i)
      list.Items.Add(new ListViewItem($"File{i}"));

    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  private static ListView Make(out HeadlessCanvasPeer canvas, int items = 3) => Make(out canvas, out _, items);

  [Test]
  public void The_defaults_follow_WinForms() {
    var list = new ListView();

    Assert.Multiple(() => {
      Assert.That(list.BorderStyle, Is.EqualTo(BorderStyle.Fixed3D));
      Assert.That(list.Scrollable, Is.True);
      Assert.That(list.HideSelection, Is.True);
      Assert.That(list.BackgroundImage, Is.Null);
      Assert.That(list.BackgroundImageTiled, Is.False);
    });
  }

  [Test]
  public void BorderStyle_None_draws_no_frame() {
    var list = Make(out var canvas);
    var frame = $"rect {Hex(list.Theme.Border)} 0,0,299,109";
    Assert.That(canvas.RaisePaint().Operations, Does.Contain(frame));

    list.BorderStyle = BorderStyle.None;

    Assert.That(canvas.RaisePaint().Operations, Does.Not.Contain(frame));
  }

  [Test]
  public void Without_Scrollable_there_is_no_scroll_bar_and_the_list_stays_at_the_top() {
    var list = Make(out var canvas, items: 40);
    list.Scrollable = false;

    canvas.RaiseMouseWheel(-120, 10, 50);
    list.EnsureVisible(39);

    Assert.Multiple(() => {
      Assert.That(list.TopIndex, Is.Zero);
      Assert.That(canvas.RaisePaint().Operations.Any(o => o.StartsWith($"fillround {Hex(list.Theme.Border)}")), Is.False, "no thumb");
    });
  }

  [Test]
  public void Turning_Scrollable_off_scrolls_back_to_the_top() {
    var list = Make(out var canvas, items: 40);
    list.EnsureVisible(39);
    Assert.That(list.TopIndex, Is.GreaterThan(0));

    list.Scrollable = false;

    Assert.That(list.TopIndex, Is.Zero);
  }

  [Test]
  public void Given_HideSelection_an_unfocused_list_draws_its_selection_as_unselected() {
    var list = Make(out var canvas);
    list.SelectedIndex = 0;
    canvas.RaiseLostFocus(); // the form handed the list focus when it opened
    var selection = $"fill {Hex(list.Theme.SelectionBackground)}";

    Assert.That(canvas.RaisePaint().Operations.Any(o => o.StartsWith(selection)), Is.False, "hidden without focus");

    canvas.RaiseGotFocus();
    Assert.That(canvas.RaisePaint().Operations.Any(o => o.StartsWith(selection)), Is.True, "shown with focus");

    canvas.RaiseLostFocus();
    Assert.That(list.SelectedIndex, Is.Zero, "still selected, only not drawn so");
  }

  [Test]
  public void Without_HideSelection_the_selection_shows_without_focus() {
    var list = Make(out var canvas);
    list.HideSelection = false;
    list.SelectedIndex = 0;
    canvas.RaiseLostFocus();

    Assert.That(canvas.RaisePaint().Operations.Any(o => o.StartsWith($"fill {Hex(list.Theme.SelectionBackground)}")), Is.True);
  }

  [Test]
  public void A_focus_change_repaints_a_hidden_selection() {
    var list = Make(out var canvas);
    list.SelectedIndex = 0;
    canvas.RaiseLostFocus();
    var before = canvas.InvalidateCount;

    canvas.RaiseGotFocus();

    Assert.That(canvas.InvalidateCount, Is.GreaterThan(before));
  }

  [Test]
  public void BackgroundImageTiled_is_a_view_of_the_Control_BackgroundImageLayout() {
    var list = new ListView();
    var tiledReads = new List<bool>();

    list.BackgroundImageTiled = true;
    tiledReads.Add(list.BackgroundImageTiled);
    var onTile = list.BackgroundImageLayout;
    list.BackgroundImageTiled = false;
    var offLayout = list.BackgroundImageLayout;
    list.BackgroundImageLayout = ImageLayout.Tile;
    tiledReads.Add(list.BackgroundImageTiled);
    list.BackgroundImageLayout = ImageLayout.Zoom;
    tiledReads.Add(list.BackgroundImageTiled);
    list.BackgroundImageTiled = false;

    Assert.Multiple(() => {
      Assert.That(onTile, Is.EqualTo(ImageLayout.Tile));
      Assert.That(offLayout, Is.EqualTo(ImageLayout.None));
      Assert.That(tiledReads, Is.EqualTo(new[] { true, true, false }));
      Assert.That(list.BackgroundImageLayout, Is.EqualTo(ImageLayout.Zoom), "turning an already-off switch off keeps a chosen layout");
      Assert.That(((Control)list).BackgroundImage, Is.SameAs(list.BackgroundImage), "one property, Control's");
    });
  }

  [Test]
  public void A_BackgroundImage_paints_once_at_the_top_left_or_tiled() {
    var list = Make(out var canvas, out var backend);
    list.BackgroundImage = backend.CreateImage(100, 50, new int[100 * 50]);

    var once = canvas.RaisePaint().Operations.Where(o => o.StartsWith("image 100x50")).ToList();
    list.BackgroundImageTiled = true;
    var tiled = canvas.RaisePaint().Operations.Where(o => o.StartsWith("image 100x50")).ToList();

    Assert.Multiple(() => {
      Assert.That(once, Is.EqualTo(new[] { "image 100x50 @0,0,100,50" }));
      Assert.That(tiled, Has.Count.EqualTo(9), "3 across 300 px, 3 down 110 px");
      Assert.That(tiled, Does.Contain("image 100x50 @200,100,100,50"));
    });
  }
}
