using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Virtual mode beyond <see cref="ListView.RetrieveVirtualItem"/> (#451): the <see cref="ListView.CacheVirtualItems"/>
/// hint and <see cref="ListView.SearchForVirtualItem"/> behind <see cref="ListView.FindItemWithText(string, bool, int, bool)"/>.
/// List view, 22 px rows, 220 px tall: ten rows shown in full.
/// </summary>
[TestFixture]
internal sealed class ListViewVirtualEventTests {
  private static ListView MakeVirtual(out HeadlessCanvasPeer canvas, List<string> log) {
    var list = new ListView { Bounds = new(0, 0, 300, 220), View = ListViewView.List, VirtualMode = true, VirtualListSize = 1000 };
    list.RetrieveVirtualItem += (_, e) => {
      log.Add($"row {e.ItemIndex}");
      e.Item = new ListViewItem("Row" + e.ItemIndex);
    };
    list.CacheVirtualItems += (_, e) => log.Add($"cache {e.StartIndex}-{e.EndIndex}");
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return list;
  }

  [Test]
  public void CacheVirtualItems_names_the_visible_rows_before_they_are_fetched() {
    var log = new List<string>();
    MakeVirtual(out var canvas, log);
    log.Clear();

    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(log[0], Is.EqualTo("cache 0-10"), "ten whole rows and the partial eleventh");
      Assert.That(log.Count(l => l.StartsWith("cache", StringComparison.Ordinal)), Is.EqualTo(1));
    });
  }

  [Test]
  public void CacheVirtualItems_comes_first_and_only_when_the_rows_change() {
    var log = new List<string>();
    var list = new ListView { Bounds = new(0, 0, 300, 220), View = ListViewView.List, VirtualMode = true, VirtualListSize = 1000 };
    list.RetrieveVirtualItem += (_, e) => {
      log.Add($"row {e.ItemIndex}");
      e.Item = new ListViewItem("Row" + e.ItemIndex);
    };
    list.CacheVirtualItems += (_, e) => log.Add($"cache {e.StartIndex}-{e.EndIndex}");
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();

    log.Clear();
    list.EnsureVisible(500);
    canvas.RaisePaint();
    var first = log.ToList();
    log.Clear();
    canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(first[0], Is.EqualTo($"cache {list.TopIndex}-{list.TopIndex + 10}"), "the hint precedes the fetches");
      Assert.That(first.Skip(1).All(l => l.StartsWith("row", StringComparison.Ordinal)), Is.True);
      Assert.That(log.Any(l => l.StartsWith("cache", StringComparison.Ordinal)), Is.False, "the same rows again: no hint");
    });
  }

  [Test]
  public void FindItemWithText_in_virtual_mode_asks_SearchForVirtualItem() {
    var log = new List<string>();
    var list = MakeVirtual(out _, log);
    SearchForVirtualItemEventArgs? asked = null;
    list.SearchForVirtualItem += (_, e) => {
      asked = e;
      e.Index = 42;
    };

    var found = list.FindItemWithText("Row4", includeSubItemsInSearch: true, startIndex: 7, isPrefixSearch: false);

    Assert.Multiple(() => {
      Assert.That(found?.Text, Is.EqualTo("Row42"));
      Assert.That(asked!.IsTextSearch, Is.True);
      Assert.That(asked.Text, Is.EqualTo("Row4"));
      Assert.That(asked.StartIndex, Is.EqualTo(7));
      Assert.That(asked.IncludeSubItemsInSearch, Is.True);
      Assert.That(asked.IsPrefixSearch, Is.False);
      Assert.That(asked.Direction, Is.EqualTo(SearchDirectionHint.Down));
    });
  }

  [Test]
  public void A_virtual_search_nobody_answers_finds_nothing() {
    var list = MakeVirtual(out _, []);

    Assert.That(list.FindItemWithText("Row4"), Is.Null);
  }

  [Test]
  public void FindItemWithText_searches_the_items_by_prefix_ignoring_case() {
    var list = new ListView();
    list.Items.AddRange([new ListViewItem("Alpha", "first"), new ListViewItem("beta", "second"), new ListViewItem("Bravo", "third")]);

    Assert.Multiple(() => {
      Assert.That(list.FindItemWithText("B")?.Text, Is.EqualTo("beta"));
      Assert.That(list.FindItemWithText("b", false, 2)?.Text, Is.EqualTo("Bravo"));
      Assert.That(list.FindItemWithText("thi", true, 0)?.Text, Is.EqualTo("Bravo"), "sub-items count when asked");
      Assert.That(list.FindItemWithText("thi"), Is.Null, "and only then");
      Assert.That(list.FindItemWithText("Bra", false, 0, isPrefixSearch: false), Is.Null, "a whole-text search");
      Assert.That(new ListView().FindItemWithText("x"), Is.Null);
      Assert.That(() => list.FindItemWithText("x", false, 3), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }
}
