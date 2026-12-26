using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms members code reaches for on a <see cref="ListViewItem"/> and its list at run time (#765): the item's
/// <c>Name</c>, <c>Index</c>, <c>ListView</c>, <c>Bounds</c>, <c>Focused</c>, <c>EnsureVisible</c>, <c>Remove</c> and
/// <c>Clone</c>; the list's <c>FocusedItem</c>, <c>TopItem</c>, <c>GetItemRect</c>, <c>Clear</c> and the
/// <c>BeginUpdate</c>/<c>EndUpdate</c> bracket.
/// </summary>
[TestFixture]
internal sealed class ListViewItemMembersTests {
  private static ListView Show(int count = 50, ListViewView view = ListViewView.Details) {
    var list = new ListView { Bounds = new(0, 0, 300, 200), View = view };
    list.Columns.Add(new ColumnHeader { Text = "Name", Width = 200 });
    for (var i = 0; i < count; ++i)
      list.Items.Add(new ListViewItem("Item " + i));
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, new HeadlessBackend());
    return list;
  }

  [Test]
  public void Given_an_item_Then_its_name_is_empty_until_set_and_null_reads_back_empty() {
    var item = new ListViewItem("x");
    Assert.That(item.Name, Is.Empty);
    item.Name = "key";
    Assert.That(item.Name, Is.EqualTo("key"));
    item.Name = null!;
    Assert.That(item.Name, Is.Empty);
  }

  [Test]
  public void Given_an_item_in_a_list_Then_it_knows_its_list_and_index_and_removes_itself() {
    var list = Show(3);
    var item = list.Items[1];
    Assert.Multiple(() => {
      Assert.That(item.ListView, Is.SameAs(list));
      Assert.That(item.Index, Is.EqualTo(1));
      Assert.That(new ListViewItem().Index, Is.EqualTo(-1));
      Assert.That(new ListViewItem().ListView, Is.Null);
    });

    item.Remove();
    Assert.Multiple(() => {
      Assert.That(list.Items, Has.Count.EqualTo(2));
      Assert.That(item.ListView, Is.Null);
      Assert.That(item.Index, Is.EqualTo(-1));
    });
    Assert.DoesNotThrow(item.Remove, "a detached item has nothing to leave");
  }

  [Test]
  public void Given_an_item_Then_its_bounds_are_its_cell_and_the_list_reports_the_same_rectangle() {
    var list = Show(3);
    Assert.Multiple(() => {
      Assert.That(list.Items[2].Bounds, Is.EqualTo(list.GetItemBounds(2)));
      Assert.That(list.GetItemRect(2), Is.EqualTo(list.GetItemBounds(2)));
      Assert.That(list.Items[2].Bounds.Y, Is.GreaterThan(list.Items[1].Bounds.Y));
      Assert.That(new ListViewItem().Bounds.IsEmpty, Is.True);
    });
  }

  [Test]
  public void Given_a_long_list_When_an_item_is_made_visible_or_put_on_top_Then_the_list_scrolls_to_it() {
    var list = Show();
    Assert.That(list.TopItem, Is.SameAs(list.Items[0]));

    list.Items[40].EnsureVisible();
    Assert.That(list.TopIndex, Is.GreaterThan(0));
    Assert.That(list.GetItemAt(10, list.Items[40].Bounds.Y + 1), Is.SameAs(list.Items[40]), "the item is on screen");

    list.TopItem = list.Items[20];
    Assert.Multiple(() => {
      Assert.That(list.TopItem, Is.SameAs(list.Items[20]));
      Assert.That(list.TopIndex, Is.EqualTo(20));
    });

    list.TopItem = null;
    Assert.That(list.TopItem, Is.SameAs(list.Items[20]), "null changes nothing");
  }

  [Test]
  public void Given_an_icon_view_Then_the_top_item_is_refused_as_in_winforms() {
    var list = Show(5, ListViewView.LargeIcon);
    Assert.Multiple(() => {
      Assert.That(() => list.TopItem, Throws.InvalidOperationException);
      Assert.That(() => list.TopItem = list.Items[1], Throws.InvalidOperationException);
    });
  }

  [Test]
  public void Given_a_focused_item_Then_the_list_and_the_item_agree_on_it() {
    var list = Show(5);
    Assert.That(list.FocusedItem, Is.Null);

    list.Items[3].Focused = true;
    Assert.Multiple(() => {
      Assert.That(list.FocusedItem, Is.SameAs(list.Items[3]));
      Assert.That(list.FocusedIndex, Is.EqualTo(3));
      Assert.That(list.Items[3].Focused, Is.True);
      Assert.That(list.Items[2].Focused, Is.False);
      Assert.That(list.Items[3].Selected, Is.False, "focus does not select");
    });

    list.FocusedItem = list.Items[1];
    Assert.That(list.FocusedIndex, Is.EqualTo(1));

    list.Items[1].Focused = false;
    Assert.That(list.FocusedItem, Is.Null);
  }

  [Test]
  public void Given_a_list_When_cleared_Then_its_items_and_its_columns_are_gone() {
    var list = Show(5);
    list.BeginUpdate();
    list.Items.Add(new ListViewItem("late"));
    list.EndUpdate();
    Assert.That(list.Items, Has.Count.EqualTo(6));

    list.Clear();
    Assert.Multiple(() => {
      Assert.That(list.Items, Is.Empty);
      Assert.That(list.Columns, Is.Empty);
    });
  }

  [Test]
  public void Given_an_item_When_cloned_Then_the_copy_has_its_texts_images_state_and_group_but_no_list() {
    var group = new ListViewGroup("Group");
    var tag = new object();
    var list = Show(0);
    list.Groups.Add(group);
    var original = new ListViewItem("Text", "Sub 1", "Sub 2") {
      Name = "key", ImageIndex = 2, ImageKey = "image", StateImageIndex = 1, ToolTipText = "Tip", Tag = tag, Group = group, Checked = true,
    };
    list.Items.Add(original);

    var copy = original.Clone();

    Assert.Multiple(() => {
      Assert.That(copy, Is.Not.SameAs(original));
      Assert.That(copy.Text, Is.EqualTo("Text"));
      Assert.That(copy.SubItems, Is.EqualTo(new[] { "Sub 1", "Sub 2" }));
      Assert.That(copy.SubItems, Is.Not.SameAs(original.SubItems));
      Assert.That((copy.ImageIndex, copy.ImageKey, copy.StateImageIndex), Is.EqualTo((2, "image", 1)));
      Assert.That(copy.ToolTipText, Is.EqualTo("Tip"));
      Assert.That(copy.Tag, Is.SameAs(tag));
      Assert.That(copy.Group, Is.SameAs(group));
      Assert.That(copy.Checked, Is.True);
      Assert.That(copy.Name, Is.Empty, "WinForms' Clone leaves the key behind");
      Assert.That(copy.ListView, Is.Null);
      Assert.That(copy.Selected, Is.False);
    });
  }
}
