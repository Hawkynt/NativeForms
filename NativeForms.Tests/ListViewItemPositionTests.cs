using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ListViewItem.Position"/> (#765): where an item's cell is, and in the icon views a move of the item to the
/// cell nearest a point, since the list keeps its icons on a grid.
/// </summary>
[TestFixture]
internal sealed class ListViewItemPositionTests {
  private static ListView Show(ListViewView view) {
    var list = new ListView { Bounds = new(0, 0, 400, 300), View = view };
    list.Columns.Add(new ColumnHeader { Text = "Name", Width = 200 });
    for (var i = 0; i < 6; ++i)
      list.Items.Add(new ListViewItem("Item " + i));
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, new HeadlessBackend());
    return list;
  }

  [Test]
  public void Given_an_item_in_a_list_Then_its_position_is_its_cell_corner() {
    var list = Show(ListViewView.LargeIcon);
    Assert.Multiple(() => {
      Assert.That(list.Items[3].Position, Is.EqualTo(list.GetItemRect(3).Location));
      Assert.That(new ListViewItem("loose").Position, Is.EqualTo(new Point(-1, -1)), "as WinForms, an item in no list is at (-1, -1)");
    });
  }

  [Test]
  public void Given_an_icon_view_When_a_position_is_set_Then_the_item_moves_to_the_cell_nearest_it() {
    var list = Show(ListViewView.LargeIcon);
    var moved = list.Items[0];
    var target = list.GetItemRect(4);

    moved.Position = new Point(target.X + 2, target.Y + 2);

    Assert.Multiple(() => {
      Assert.That(moved.Index, Is.EqualTo(4));
      Assert.That(moved.Position, Is.EqualTo(target.Location));
      Assert.That(list.Items[0].Text, Is.EqualTo("Item 1"));
    });
  }

  [Test]
  public void Given_a_point_past_the_last_cell_Then_the_item_moves_to_the_end() {
    var list = Show(ListViewView.SmallIcon);
    var moved = list.Items[1];

    moved.Position = new Point(390, 290);

    Assert.That(moved.Index, Is.EqualTo(5));
  }

  [Test]
  public void Given_the_details_view_When_a_position_is_set_Then_nothing_moves_as_in_WinForms() {
    var list = Show(ListViewView.Details);
    var item = list.Items[0];

    item.Position = list.GetItemRect(4).Location;

    Assert.That(item.Index, Is.Zero);
  }
}
