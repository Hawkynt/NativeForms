namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms shapes of a list box's selection and a checked list's check collections (#765):
/// <c>ListBox.SelectedIndexCollection</c> and <c>SelectedObjectCollection</c> select and deselect through
/// <c>Add</c>, <c>Remove</c> and <c>Clear</c>; they and <c>CheckedListBox.CheckedIndexCollection</c> /
/// <c>CheckedItemCollection</c> answer <c>Contains</c>, <c>IndexOf</c>, <c>CopyTo</c> and read-only <c>IsReadOnly</c>.
/// </summary>
[TestFixture]
internal sealed class ListBoxSelectionCollectionTests {
  private static ListBox List() {
    var list = new ListBox { SelectionMode = SelectionMode.MultiExtended };
    list.Items.AddRange(["a", "b", "c", "d"]);
    return list;
  }

  [Test]
  public void Given_selected_indices_When_added_removed_and_cleared_Then_the_list_selects_accordingly() {
    var list = List();
    var changes = 0;
    list.SelectedIndexChanged += (_, _) => ++changes;

    list.SelectedIndices.Add(2);
    list.SelectedIndices.Add(0);
    Assert.Multiple(() => {
      Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 0, 2 }));
      Assert.That(list.SelectedIndices.Contains(2), Is.True);
      Assert.That(list.SelectedIndices.Contains(1), Is.False);
      Assert.That(list.SelectedIndices.IndexOf(2), Is.EqualTo(1), "the position within the selection");
      Assert.That(list.SelectedIndices.IndexOf(3), Is.EqualTo(-1));
      Assert.That(list.SelectedIndices.IsReadOnly, Is.True, "as WinForms reports it");
      Assert.That(changes, Is.EqualTo(2));
    });

    list.SelectedIndices.Remove(0);
    list.SelectedIndices.Remove(3);
    Assert.That(list.SelectedIndices, Is.EqualTo(new[] { 2 }), "removing an unselected index does nothing");

    list.SelectedIndices.Clear();
    Assert.That(list.SelectedIndices, Is.Empty);
  }

  [Test]
  public void Given_selected_items_When_added_removed_and_cleared_Then_the_list_selects_accordingly() {
    var list = List();
    list.SelectedItems.Add("d");
    list.SelectedItems.Add("b");
    Assert.Multiple(() => {
      Assert.That(list.SelectedItems, Is.EqualTo(new[] { "b", "d" }));
      Assert.That(list.SelectedItems.Contains("d"), Is.True);
      Assert.That(list.SelectedItems.IndexOf("d"), Is.EqualTo(1));
      Assert.That(list.SelectedItems.IndexOf("a"), Is.EqualTo(-1));
      Assert.That(list.SelectedItems.IsReadOnly, Is.True);
      Assert.That(() => list.SelectedItems[0] = "x", Throws.TypeOf<NotSupportedException>());
    });

    list.SelectedItems.Remove("b");
    Assert.That(list.SelectedItems, Is.EqualTo(new[] { "d" }));
    list.SelectedItems.Clear();
    Assert.That(list.SelectedIndices, Is.Empty);
  }

  [Test]
  public void Given_the_selection_Then_it_copies_into_an_array_at_an_offset() {
    var list = List();
    list.SetSelected(1, true);
    list.SetSelected(3, true);
    var indices = new object[3];
    var items = new object[3];
    list.SelectedIndices.CopyTo(indices, 1);
    list.SelectedItems.CopyTo(items, 1);
    Assert.Multiple(() => {
      Assert.That(indices, Is.EqualTo(new object?[] { null, 1, 3 }));
      Assert.That(items, Is.EqualTo(new object?[] { null, "b", "d" }));
    });
  }

  [Test]
  public void Given_checked_items_Then_the_checked_collections_answer_contains_index_of_and_copy() {
    var list = new CheckedListBox();
    list.Items.AddRange(["a", "b", "c"]);
    list.SetItemChecked(2, true);
    list.SetItemCheckState(0, CheckState.Indeterminate);
    var copy = new object[2];
    list.CheckedItems.CopyTo(copy, 0);
    var indices = new object[2];
    list.CheckedIndices.CopyTo(indices, 0);
    Assert.Multiple(() => {
      Assert.That(list.CheckedIndices.Contains(2), Is.True);
      Assert.That(list.CheckedIndices.Contains(1), Is.False);
      Assert.That(list.CheckedIndices.IndexOf(2), Is.EqualTo(1));
      Assert.That(list.CheckedIndices.IndexOf(1), Is.EqualTo(-1));
      Assert.That(list.CheckedIndices.IsReadOnly, Is.True);
      Assert.That(list.CheckedItems.Contains("a"), Is.True, "an indeterminate item counts as checked");
      Assert.That(list.CheckedItems.IndexOf("c"), Is.EqualTo(1));
      Assert.That(list.CheckedItems.IsReadOnly, Is.True);
      Assert.That(() => list.CheckedItems[0] = "x", Throws.TypeOf<NotSupportedException>());
      Assert.That(copy, Is.EqualTo(new object[] { "a", "c" }));
      Assert.That(indices, Is.EqualTo(new object[] { 0, 2 }));
    });
  }

  [Test]
  public void Given_the_WinForms_constructors_Then_each_collection_reads_the_given_list() {
    var list = new ListBox { SelectionMode = SelectionMode.MultiSimple };
    list.Items.AddRange(["a", "b", "c"]);
    list.SetSelected(1, true);
    Assert.Multiple(() => {
      Assert.That(new ListBox.SelectedIndexCollection(list), Is.EqualTo(new[] { 1 }));
      Assert.That(new ListBox.SelectedObjectCollection(list), Is.EqualTo(new object?[] { "b" }));
      Assert.That(() => new ListBox.SelectedIndexCollection(null!), Throws.ArgumentNullException);
      Assert.That(() => new ListBox.SelectedObjectCollection(null!), Throws.ArgumentNullException);
    });
  }
}
