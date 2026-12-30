using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A list's selected and checked rows as WinForms' collections (#765): <see cref="ListView.SelectedIndexCollection"/>
/// selects and deselects through <c>Add</c>/<c>Remove</c>/<c>Clear</c>; the item collections find by key, and all
/// answer <c>Contains</c>, <c>IndexOf</c>, <c>CopyTo</c> and <c>IsReadOnly</c>.
/// </summary>
[TestFixture]
internal sealed class ListViewSelectionCollectionTests {
  private static ListView Show(bool multiSelect = true) {
    var list = new ListView { Bounds = new(0, 0, 300, 200), MultiSelect = multiSelect, CheckBoxes = true };
    list.Columns.Add(new ColumnHeader { Text = "Name", Width = 200 });
    for (var i = 0; i < 5; ++i)
      list.Items.Add(new ListViewItem("Item " + i) { Name = "key" + i });
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, new HeadlessBackend());
    return list;
  }

  [Test]
  public void Given_rows_added_to_the_selected_indices_Then_they_are_selected_and_removing_or_clearing_deselects() {
    var list = Show();
    var changes = 0;
    list.SelectedIndexChanged += (_, _) => ++changes;
    Assert.That(list.SelectedIndices.Add(3), Is.EqualTo(1));
    Assert.That(list.SelectedIndices.Add(1), Is.EqualTo(2));
    Assert.Multiple(() => {
      Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 1, 3 }));
      Assert.That(list.Items[3].Selected, Is.True);
      Assert.That(list.SelectedIndices.Contains(3), Is.True);
      Assert.That(list.SelectedIndices.IndexOf(3), Is.EqualTo(1));
      Assert.That(list.SelectedIndices.IndexOf(2), Is.EqualTo(-1));
      Assert.That(list.SelectedIndices.IsReadOnly, Is.False);
      Assert.That(changes, Is.EqualTo(2));
    });

    list.SelectedIndices.Remove(3);
    Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 1 }));
    list.SelectedIndices.Clear();
    Assert.Multiple(() => {
      Assert.That(list.SelectedIndices, Is.Empty);
      Assert.That(list.Items[1].Selected, Is.False);
      Assert.Throws<ArgumentOutOfRangeException>(() => list.SelectedIndices.Add(5));
      Assert.Throws<ArgumentOutOfRangeException>(() => list.SelectedIndices.Remove(-1));
    });
  }

  [Test]
  public void Given_a_single_select_list_Then_adding_a_selected_index_replaces_the_selection() {
    var list = Show(multiSelect: false);
    list.SelectedIndices.Add(1);
    list.SelectedIndices.Add(4);
    Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 4 }));
  }

  [Test]
  public void Given_selected_items_Then_they_are_found_by_item_and_by_key_and_copied() {
    var list = Show();
    list.Items[0].Selected = true;
    list.Items[2].Selected = true;
    var copy = new ListViewItem[3];
    list.SelectedItems.CopyTo(copy, 1);
    Assert.Multiple(() => {
      Assert.That(list.SelectedItems.Contains(list.Items[2]), Is.True);
      Assert.That(list.SelectedItems.Contains(list.Items[1]), Is.False);
      Assert.That(list.SelectedItems.Contains(new ListViewItem("x")), Is.False);
      Assert.That(list.SelectedItems.IndexOf(list.Items[2]), Is.EqualTo(1));
      Assert.That(list.SelectedItems["KEY2"], Is.SameAs(list.Items[2]));
      Assert.That(list.SelectedItems["key1"], Is.Null, "an unselected item is not among them");
      Assert.That(list.SelectedItems.ContainsKey("key0"), Is.True);
      Assert.That(list.SelectedItems.IndexOfKey(""), Is.EqualTo(-1));
      Assert.That(list.SelectedItems.IsReadOnly, Is.True);
      Assert.That(copy, Is.EqualTo(new[] { null, list.Items[0], list.Items[2] }));
    });

    list.SelectedItems.Clear();
    Assert.That(list.SelectedItems, Is.Empty);
  }

  [Test]
  public void Given_checked_items_Then_both_checked_collections_answer_lookups() {
    var list = Show();
    list.Items[1].Checked = true;
    list.Items[4].Checked = true;
    var indices = new int[2];
    list.CheckedIndices.CopyTo(indices, 0);
    Assert.Multiple(() => {
      Assert.That(list.CheckedIndices, Is.EqualTo(new[] { 1, 4 }));
      Assert.That(list.CheckedIndices.Contains(4), Is.True);
      Assert.That(list.CheckedIndices.Contains(2), Is.False);
      Assert.That(list.CheckedIndices.Contains(9), Is.False);
      Assert.That(list.CheckedIndices.IndexOf(4), Is.EqualTo(1));
      Assert.That(list.CheckedIndices.IndexOf(0), Is.EqualTo(-1));
      Assert.That(list.CheckedIndices.IsReadOnly, Is.True);
      Assert.That(indices, Is.EqualTo(new[] { 1, 4 }));
      Assert.That(list.CheckedItems.Contains(list.Items[4]), Is.True);
      Assert.That(list.CheckedItems.IndexOf(list.Items[4]), Is.EqualTo(1));
      Assert.That(list.CheckedItems.IndexOf(list.Items[0]), Is.EqualTo(-1));
      Assert.That(list.CheckedItems["Key1"], Is.SameAs(list.Items[1]));
      Assert.That(list.CheckedItems.ContainsKey("key2"), Is.False);
      Assert.That(list.CheckedItems.IndexOfKey("key4"), Is.EqualTo(1));
      Assert.That(list.CheckedItems.IsReadOnly, Is.True);
    });
  }

  [Test]
  public void Given_the_WinForms_constructors_Then_each_collection_reads_the_given_list() {
    var list = Show();
    list.Items[2].Selected = true;
    list.Items[3].Checked = true;
    Assert.Multiple(() => {
      Assert.That(new ListView.SelectedIndexCollection(list), Is.EqualTo(new[] { 2 }));
      Assert.That(new ListView.SelectedListViewItemCollection(list), Is.EqualTo(new[] { list.Items[2] }));
      Assert.That(new ListView.CheckedIndexCollection(list), Is.EqualTo(new[] { 3 }));
      Assert.That(new ListView.CheckedListViewItemCollection(list), Is.EqualTo(new[] { list.Items[3] }));
      Assert.That(list.SelectedIndices, Is.SameAs(list.SelectedIndices));
    });
  }
}
