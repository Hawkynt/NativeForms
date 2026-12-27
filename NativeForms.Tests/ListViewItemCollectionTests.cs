namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The Windows Forms shapes of <c>ListView.ListViewItemCollection</c> on <see cref="ListView.Items"/> (#765): the
/// <c>Add</c>/<c>Insert</c> overloads with key and icon, the keyed lookups on <see cref="ListViewItem.Name"/>, <c>Find</c>
/// and <c>Items[key]</c> as <c>ItemByKey</c>.
/// </summary>
[TestFixture]
internal sealed class ListViewItemCollectionTests {
  [Test]
  public void Given_the_add_overloads_Then_each_item_gets_what_it_was_given() {
    var list = new ListView();
    var plain = list.Items.Add("Plain");
    var indexed = list.Items.Add("Indexed", 2);
    var imaged = list.Items.Add("Imaged", "folder");
    var keyedIndexed = list.Items.Add("k1", "Keyed", 3);
    var keyedImaged = list.Items.Add("k2", "Keyed too", "file");
    Assert.Multiple(() => {
      Assert.That(list.Items, Is.EqualTo(new[] { plain, indexed, imaged, keyedIndexed, keyedImaged }));
      Assert.That((plain.Text, plain.Name, plain.ImageIndex, plain.ImageKey), Is.EqualTo(("Plain", "", -1, (string?)null)));
      Assert.That((indexed.ImageIndex, imaged.ImageKey, imaged.ImageIndex), Is.EqualTo((2, "folder", -1)));
      Assert.That((keyedIndexed.Name, keyedIndexed.Text, keyedIndexed.ImageIndex), Is.EqualTo(("k1", "Keyed", 3)));
      Assert.That((keyedImaged.Name, keyedImaged.ImageKey, keyedImaged.ListView), Is.EqualTo(("k2", "file", list)));
    });
  }

  [Test]
  public void Given_the_insert_overloads_Then_the_items_land_where_asked_and_are_returned() {
    var list = new ListView();
    list.Items.Add("Last");
    var a = list.Items.Insert(0, "A");
    var b = list.Items.Insert(0, "B", 1);
    var c = list.Items.Insert(0, "C", "icon");
    var d = list.Items.Insert(0, "d", "D", 4);
    var e = list.Items.Insert(0, "e", "E", "pic");
    Assert.Multiple(() => {
      Assert.That(list.Items.Select(static i => i.Text), Is.EqualTo(new[] { "E", "D", "C", "B", "A", "Last" }));
      Assert.That((a.Index, b.ImageIndex, c.ImageKey), Is.EqualTo((4, 1, "icon")));
      Assert.That((d.Name, d.ImageIndex, e.Name, e.ImageKey), Is.EqualTo(("d", 4, "e", "pic")));
    });
  }

  [Test]
  public void Given_keyed_items_When_looked_up_Then_the_key_matches_ignoring_case() {
    var list = new ListView();
    list.Items.Add("Plain");
    var docs = list.Items.Add("docs", "Documents", 0);
    list.Items.Add("DOCS", "Second", 0);
    Assert.Multiple(() => {
      Assert.That(list.Items.IndexOfKey("Docs"), Is.EqualTo(1));
      Assert.That(list.Items.ItemByKey("dOcS"), Is.SameAs(docs));
      Assert.That((list.Items.ContainsKey("docs"), list.Items.ContainsKey("none")), Is.EqualTo((true, false)));
      Assert.That((list.Items.IndexOfKey(""), list.Items.IndexOfKey(null), list.Items.ItemByKey(null)), Is.EqualTo((-1, -1, (ListViewItem?)null)));
    });
  }

  [Test]
  public void Given_a_key_When_removed_by_it_Then_only_the_first_match_goes() {
    var list = new ListView();
    list.Items.Add("a", "A", 0);
    list.Items.Add("b", "B", 0);
    list.Items.Add("A", "Again", 0);
    list.Items.RemoveByKey("A");
    list.Items.RemoveByKey("missing");
    Assert.That(list.Items.Select(static i => i.Text), Is.EqualTo(new[] { "B", "Again" }));
  }

  [Test]
  public void Given_keyed_cells_When_found_with_all_sub_items_Then_their_items_come_back_once_in_order() {
    var list = new ListView();
    var named = list.Items.Add("total", "Named", 0);
    var cell = new ListViewItem(["Cell", "x", "y"]);
    cell.Cells[1].Name = "TOTAL";
    cell.Cells[2].Name = "total";
    list.Items.Add(cell);
    list.Items.Add("Other");
    Assert.Multiple(() => {
      Assert.That(list.Items.Find("Total", searchAllSubItems: false), Is.EqualTo(new[] { named }));
      Assert.That(list.Items.Find("Total", searchAllSubItems: true), Is.EqualTo(new[] { named, cell }));
      Assert.That(list.Items.Find("none", true), Is.Empty);
      Assert.That(() => list.Items.Find("", true), Throws.ArgumentException);
      Assert.That(() => list.Items.Find(null!, true), Throws.InstanceOf<ArgumentNullException>());
    });
  }
}
