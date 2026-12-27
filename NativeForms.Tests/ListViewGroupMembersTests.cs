using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms members of a <see cref="ListViewGroup"/> beyond its header parts (#765): <c>Name</c>, <c>ListView</c>,
/// <c>Items</c>, <c>HeaderAlignment</c>/<c>FooterAlignment</c>, the key and alignment constructors and
/// <c>Groups.Add(key, headerText)</c>.
/// </summary>
[TestFixture]
internal sealed class ListViewGroupMembersTests {
  private static ListView Make(out HeadlessCanvasPeer canvas, params ListViewGroup[] groups) {
    var list = new ListView { Bounds = new(0, 0, 300, 220), ShowColumnHeaders = false };
    list.Groups.AddRange(groups);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  [Test]
  public void Given_the_WinForms_constructors_Then_the_key_caption_and_alignment_are_set() {
    var keyed = new ListViewGroup("docs", "Documents");
    var aligned = new ListViewGroup("Media", ContentAlignment.MiddleRight);
    Assert.Multiple(() => {
      Assert.That(keyed.Name, Is.EqualTo("docs"));
      Assert.That(keyed.Header, Is.EqualTo("Documents"));
      Assert.That(aligned.Header, Is.EqualTo("Media"));
      Assert.That(aligned.HeaderAlignment, Is.EqualTo(ContentAlignment.MiddleRight));
      Assert.That(new ListViewGroup().Name, Is.Empty);
      Assert.That(new ListViewGroup(null, null).Header, Is.Empty);
      Assert.That(new ListViewGroup().FooterAlignment, Is.EqualTo(ContentAlignment.MiddleLeft));
    });
  }

  [Test]
  public void Given_keyed_groups_Then_GroupByKey_finds_the_first_with_the_name_case_sensitively() {
    var list = new ListView();
    var work = list.Groups.Add("work", "Work");
    list.Groups.Add("work", "Second");
    Assert.Multiple(() => {
      Assert.That(list.Groups.GroupByKey("work"), Is.SameAs(work));
      Assert.That(list.Groups.GroupByKey("Work"), Is.Null, "WinForms compares the key with its case");
      Assert.That(list.Groups.GroupByKey(null), Is.Null);
      Assert.That(list.Groups.GroupByKey("home"), Is.Null);
    });
  }

  [Test]
  public void Given_an_alignment_with_a_row_Then_only_its_column_is_kept() {
    var group = new ListViewGroup { HeaderAlignment = ContentAlignment.BottomCenter, FooterAlignment = ContentAlignment.TopRight };
    Assert.Multiple(() => {
      Assert.That(group.HeaderAlignment, Is.EqualTo(ContentAlignment.MiddleCenter));
      Assert.That(group.FooterAlignment, Is.EqualTo(ContentAlignment.MiddleRight));
    });
  }

  [Test]
  public void Given_a_group_in_a_list_Then_it_knows_its_list_until_removed() {
    var group = new ListViewGroup("Files");
    var list = Make(out _, group);
    Assert.That(group.ListView, Is.SameAs(list));
    list.Groups.Remove(group);
    Assert.Multiple(() => {
      Assert.That(group.ListView, Is.Null);
      Assert.That(new ListViewGroup().ListView, Is.Null);
    });
  }

  [Test]
  public void Given_items_added_to_a_groups_items_Then_they_join_the_group_and_its_view_lists_them() {
    var docs = new ListViewGroup("Documents");
    var media = new ListViewGroup("Media");
    var list = Make(out _, docs, media);
    var letter = new ListViewItem("Letter.txt");
    var song = new ListViewItem("Song.mp3") { Group = media };
    var report = new ListViewItem("Report.txt");
    list.Items.AddRange([letter, song, report]);

    Assert.That(docs.Items.Add(letter), Is.SameAs(letter));
    docs.Items.AddRange(report);
    Assert.Multiple(() => {
      Assert.That(letter.Group, Is.SameAs(docs));
      Assert.That(docs.Items, Is.EqualTo(new[] { letter, report }));
      Assert.That(docs.Items, Has.Count.EqualTo(2));
      Assert.That(docs.Items[1], Is.SameAs(report));
      Assert.That(docs.Items.Contains(song), Is.False);
      Assert.That(docs.Items.IndexOf(report), Is.EqualTo(1));
      Assert.That(media.Items, Is.EqualTo(new[] { song }));
      Assert.That(list.GetItemBounds(0).Y, Is.LessThan(list.GetItemBounds(1).Y), "Documents comes before Media");
    });

    docs.Items.Remove(letter);
    docs.Items.Remove(song);
    Assert.Multiple(() => {
      Assert.That(letter.Group, Is.Null);
      Assert.That(song.Group, Is.SameAs(media), "an item of another group stays there");
    });
    docs.Items.Clear();
    Assert.That(report.Group, Is.Null);
    Assert.That(new ListViewGroup().Items, Is.Empty);
  }

  [Test]
  public void Given_a_keyed_group_added_by_key_Then_the_list_shows_it() {
    var list = Make(out _);
    var group = list.Groups.Add("docs", "Documents");
    Assert.Multiple(() => {
      Assert.That(list.Groups, Is.EqualTo(new[] { group }));
      Assert.That(group.Name, Is.EqualTo("docs"));
      Assert.That(group.ListView, Is.SameAs(list));
    });
  }

  [Test]
  public void Given_a_right_aligned_header_and_a_centred_footer_Then_they_are_painted_there() {
    var group = new ListViewGroup("Docs") { Footer = "2 files", FooterAlignment = ContentAlignment.MiddleCenter };
    var list = Make(out var canvas, group);
    list.Items.Add(new ListViewItem("a") { Group = group });
    var left = canvas.RaisePaint().TextRects.Single(t => t.Text == "Docs").Bounds.X;

    group.HeaderAlignment = ContentAlignment.MiddleRight;
    var g = canvas.RaisePaint();
    var right = g.TextRects.Single(t => t.Text == "Docs").Bounds.X;
    Assert.Multiple(() => {
      Assert.That(right, Is.GreaterThan(left + 100), "the caption moved to the trailing end");
      Assert.That(g.Operations, Has.Some.Contains("text \"2 files\"").And.Contains("MiddleCenter"));
    });
  }
}
