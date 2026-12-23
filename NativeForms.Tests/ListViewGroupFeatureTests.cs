using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The Vista-era group features of <see cref="ListView"/> (#451), owner-drawn on every backend: collapsing
/// with <see cref="ListView.GroupCollapsedStateChanged"/>, the task link with
/// <see cref="ListView.GroupTaskLinkClick"/>, the subtitle and the footer row. Details without a column
/// header, 22 px rows: Documents (0), Letter (22), Report (44), Media (66), Song (88), Default (110), Loose (132).
/// </summary>
[TestFixture]
internal sealed class ListViewGroupFeatureTests {
  private static ListView Make(out HeadlessCanvasPeer canvas) {
    var list = new ListView { Bounds = new(0, 0, 300, 220), ShowColumnHeaders = false };
    var docs = new ListViewGroup("Documents");
    var media = new ListViewGroup("Media");
    list.Groups.AddRange([docs, media]);
    list.Items.AddRange(
    [
        new ListViewItem("Song.mp3") { Group = media },
        new ListViewItem("Letter.txt") { Group = docs },
        new ListViewItem("Loose.bin"),
        new ListViewItem("Report.txt") { Group = docs },
    ]);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  [Test]
  public void A_group_cannot_collapse_by_default() {
    var list = Make(out var canvas);
    var changes = 0;
    list.GroupCollapsedStateChanged += (_, _) => ++changes;

    canvas.RaiseMouseDown(20, 5);

    Assert.Multiple(() => {
      Assert.That(list.Groups[0].CollapsedState, Is.EqualTo(ListViewGroupCollapsedState.Default));
      Assert.That(changes, Is.Zero);
      Assert.That(list.GetItemBounds(1).Y, Is.EqualTo(22));
    });
  }

  [Test]
  public void Collapsing_a_group_hides_its_items_and_moves_the_rest_up() {
    var list = Make(out var canvas);
    list.Groups[0].CollapsedState = ListViewGroupCollapsedState.Collapsed;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrewText("Letter.txt"), Is.False);
      Assert.That(list.GetItemBounds(0).Y, Is.EqualTo(44), "Song.mp3 now under Media at row 1");
      Assert.That(list.GetItemBounds(1), Is.EqualTo(Rectangle.Empty), "a hidden item has no bounds");
    });
  }

  [Test]
  public void A_click_on_a_collapsible_header_toggles_it_and_raises_GroupCollapsedStateChanged() {
    var list = Make(out var canvas);
    list.Groups[1].CollapsedState = ListViewGroupCollapsedState.Expanded;
    var changed = new List<string>();
    list.GroupCollapsedStateChanged += (_, e) => changed.Add($"{e.GroupIndex} {list.Groups[e.GroupIndex].CollapsedState}");

    canvas.RaiseMouseDown(20, 70);   // the Media header
    canvas.RaiseMouseUp(20, 70);
    canvas.RaiseMouseDown(20, 70);

    Assert.Multiple(() => {
      Assert.That(changed, Is.EqualTo(new[] { "1 Collapsed", "1 Expanded" }));
      Assert.That(list.SelectedIndex, Is.EqualTo(-1), "a header press selects nothing");
    });
  }

  [Test]
  public void A_collapsible_header_shows_its_glyph() {
    var list = Make(out var canvas);
    var before = canvas.RaisePaint().Operations.Count(o => o.StartsWith("fillpolygon") || o.StartsWith("polygon") || o.StartsWith("line"));

    list.Groups[0].CollapsedState = ListViewGroupCollapsedState.Expanded;
    var after = canvas.RaisePaint().Operations.Count(o => o.StartsWith("fillpolygon") || o.StartsWith("polygon") || o.StartsWith("line"));

    Assert.That(after, Is.GreaterThan(before));
  }

  [Test]
  public void Keyboard_navigation_skips_a_collapsed_group() {
    var list = Make(out var canvas);
    list.Groups[0].CollapsedState = ListViewGroupCollapsedState.Collapsed;

    canvas.RaiseKeyDown(Keys.Down); // the first shown item
    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaiseKeyDown(Keys.Down); // clamps at the last shown item

    Assert.That(list.SelectedItem?.Text, Is.EqualTo("Loose.bin"));
  }

  [Test]
  public void A_click_on_the_task_link_raises_GroupTaskLinkClick_and_does_not_collapse() {
    var list = Make(out var canvas);
    list.Groups[0].TaskLink = "More";
    list.Groups[0].CollapsedState = ListViewGroupCollapsedState.Expanded;
    var clicks = new List<int>();
    list.GroupTaskLinkClick += (_, e) => clicks.Add(e.GroupIndex);

    var link = canvas.RaisePaint().TextRects.Single(t => t.Text == "More").Bounds;
    canvas.RaiseMouseDown(link.X + 2, 5);

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(new[] { 0 }));
      Assert.That(list.Groups[0].CollapsedState, Is.EqualTo(ListViewGroupCollapsedState.Expanded));
      Assert.That(link.Right, Is.LessThanOrEqualTo(300 - 2 - 18), "left of the collapse glyph");
    });
  }

  [Test]
  public void The_subtitle_follows_the_caption_in_the_quiet_colour() {
    var list = Make(out var canvas);
    list.Groups[0].Subtitle = "2 files";

    var g = canvas.RaisePaint();
    var caption = g.TextRects.Single(t => t.Text == "Documents").Bounds;
    var subtitle = g.TextRects.Single(t => t.Text == "2 files").Bounds;

    Assert.Multiple(() => {
      Assert.That(subtitle.X, Is.GreaterThan(caption.X + ("Documents".Length * 7)));
      Assert.That(g.Operations.Any(o => o.StartsWith("text \"2 files\" " + $"#{list.Theme.DisabledText.ToArgb():X8}")), Is.True);
    });
  }

  [Test]
  public void A_footer_adds_a_row_under_the_groups_items() {
    var list = Make(out var canvas);
    list.Groups[0].Footer = "End of documents";

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.TextRects.Single(t => t.Text == "End of documents").Bounds.Y, Is.EqualTo(66));
      Assert.That(list.GetItemBounds(0).Y, Is.EqualTo(110), "Song.mp3 one row further down");
      Assert.That(list.GetItemAt(20, 70), Is.Null, "the footer is no item");
    });
  }

  [Test]
  public void A_group_change_repaints_and_a_removed_group_no_longer_does() {
    var list = Make(out var canvas);
    var group = list.Groups[0];
    var before = canvas.InvalidateCount;
    group.Header = "Docs";
    Assert.That(canvas.InvalidateCount, Is.GreaterThan(before));

    list.Groups.Remove(group);
    var removed = canvas.InvalidateCount;
    group.Header = "Gone";

    Assert.That(canvas.InvalidateCount, Is.EqualTo(removed));
  }
}
