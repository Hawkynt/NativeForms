using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// WinForms' list view geometry queries (#765): <c>GetItemRect(int, ItemBoundsPortion)</c>, <c>ListViewItem.GetBounds</c>,
/// <c>HitTest</c> with <c>ListViewHitTestInfo</c>/<c>ListViewHitTestLocations</c>, <c>ListViewItem.GetSubItemAt</c> and
/// <c>FindNearestItem</c>.
/// </summary>
[TestFixture]
internal sealed class ListViewHitTestTests {
  private static ListView Show(ListViewView view, int items = 3, bool checkBoxes = false) {
    var list = new ListView { Bounds = new(0, 0, 400, 200), View = view, CheckBoxes = checkBoxes, SmallImageList = new ImageList(), LargeImageList = new ImageList() };
    list.Columns.Add(new ColumnHeader("Name", 120));
    list.Columns.Add(new ColumnHeader("Size", 80));
    for (var i = 0; i < items; ++i)
      list.Items.Add(new ListViewItem([$"File{i}", $"{i} KB"]));

    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, new HeadlessBackend());
    return list;
  }

  [Test]
  public void Given_the_portions_Then_icon_and_label_lie_in_the_cell_and_item_only_spans_both() {
    var list = Show(ListViewView.LargeIcon);
    var entire = list.GetItemRect(1, ItemBoundsPortion.Entire);
    var icon = list.GetItemRect(1, ItemBoundsPortion.Icon);
    var label = list.GetItemRect(1, ItemBoundsPortion.Label);
    Assert.Multiple(() => {
      Assert.That(entire, Is.EqualTo(list.GetItemRect(1)));
      Assert.That(entire.Contains(icon) && entire.Contains(label), Is.True, $"{entire} {icon} {label}");
      Assert.That(icon.Bottom, Is.LessThanOrEqualTo(label.Top), "the label sits under the icon");
      Assert.That(list.GetItemRect(1, ItemBoundsPortion.ItemOnly), Is.EqualTo(Rectangle.Union(icon, label)));
      Assert.That(list.Items[1].GetBounds(ItemBoundsPortion.Label), Is.EqualTo(label));
      Assert.That(new ListViewItem("free").GetBounds(ItemBoundsPortion.Entire), Is.EqualTo(Rectangle.Empty));
    });
  }

  [Test]
  public void Given_bad_arguments_Then_GetItemRect_throws_as_WinForms() {
    var list = Show(ListViewView.Details);
    Assert.Multiple(() => {
      Assert.That(() => list.GetItemRect(3, ItemBoundsPortion.Entire), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => list.GetItemRect(-1, ItemBoundsPortion.Icon), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => list.GetItemRect(0, (ItemBoundsPortion)7), Throws.InstanceOf<InvalidEnumArgumentException>());
    });
  }

  [Test]
  public void Given_an_item_without_an_icon_in_details_Then_its_icon_is_empty_and_its_label_starts_there() {
    var list = Show(ListViewView.Details);
    var icon = list.GetItemRect(0, ItemBoundsPortion.Icon);
    Assert.That(icon.Width, Is.Zero);
  }

  [Test]
  public void Given_a_point_on_a_details_row_Then_the_hit_names_the_item_its_cell_and_the_part() {
    var list = Show(ListViewView.Details);
    var row = list.GetItemRect(1);
    var label = list.GetItemRect(1, ItemBoundsPortion.Label);
    var onLabel = list.HitTest(new Point(label.X + 2, label.Y + 2));
    var onSize = list.HitTest(130, row.Y + 2);
    var nowhere = list.HitTest(5, 199);
    Assert.Multiple(() => {
      Assert.That((onLabel.Item, onLabel.SubItem, onLabel.Location), Is.EqualTo((list.Items[1], list.Items[1].Cells[0], ListViewHitTestLocations.Label)));
      Assert.That((onSize.Item, onSize.SubItem?.Text, onSize.Location), Is.EqualTo((list.Items[1], "1 KB", ListViewHitTestLocations.Label)));
      Assert.That((nowhere.Item, nowhere.SubItem, nowhere.Location), Is.EqualTo(((ListViewItem?)null, (ListViewItem.ListViewSubItem?)null, ListViewHitTestLocations.None)));
      Assert.That(list.HitTest(-5, 10).Location, Is.EqualTo(ListViewHitTestLocations.None));
      Assert.That(list.Items[1].GetSubItemAt(130, row.Y + 2), Is.SameAs(list.Items[1].Cells[1]));
      Assert.That(list.Items[0].GetSubItemAt(130, row.Y + 2), Is.Null, "the point is on another item");
    });
  }

  [Test]
  public void Given_check_boxes_and_icons_Then_the_hit_tells_the_state_image_from_the_icon() {
    var list = Show(ListViewView.LargeIcon, checkBoxes: true);
    var icon = list.GetItemRect(0, ItemBoundsPortion.Icon);
    var cell = list.GetItemRect(0);
    Assert.Multiple(() => {
      Assert.That(list.HitTest(icon.X + (icon.Width / 2), icon.Y + (icon.Height / 2)).Location, Is.EqualTo(ListViewHitTestLocations.Image));
      Assert.That(list.HitTest(cell.X + 3, cell.Y + 3).Location, Is.EqualTo(ListViewHitTestLocations.StateImage));
      Assert.That(list.HitTest(icon.X, icon.Y).SubItem, Is.Null, "cells are the Details view's");
    });
  }

  [Test]
  public void Given_an_icon_grid_Then_the_nearest_item_lies_in_the_direction() {
    var list = Show(ListViewView.LargeIcon, items: 8);
    var first = list.GetItemRect(0);
    var perRow = list.Items.Count(i => i.Bounds.Y == first.Y);
    Assume.That(perRow, Is.InRange(2, 7), "the grid has more than one row and column");
    var second = list.Items[1];
    Assert.Multiple(() => {
      Assert.That(second.FindNearestItem(SearchDirectionHint.Left), Is.SameAs(list.Items[0]));
      Assert.That(second.FindNearestItem(SearchDirectionHint.Right), Is.SameAs(list.Items[2]));
      Assert.That(second.FindNearestItem(SearchDirectionHint.Down), Is.SameAs(list.Items[1 + perRow]));
      Assert.That(second.FindNearestItem(SearchDirectionHint.Up), Is.Null);
      Assert.That(list.FindNearestItem(SearchDirectionHint.Down, new Point(first.X + 2, first.Y + 2)), Is.SameAs(list.Items[perRow]));
      Assert.That(() => list.FindNearestItem((SearchDirectionHint)1, 0, 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });

    list.View = ListViewView.Details;
    Assert.That(() => list.FindNearestItem(SearchDirectionHint.Up, 0, 0), Throws.InvalidOperationException);
  }
}
