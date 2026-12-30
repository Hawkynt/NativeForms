using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A file view that tells which part of an item was clicked and walks the icon grid by direction.
  public static class ListHitTests {
    public static string Describe(ListView list, Point where) {
      ListViewHitTestInfo hit = list.HitTest(where);
      if (hit.Item == null || hit.Location == ListViewHitTestLocations.None)
        return "nothing";
      if ((hit.Location & ListViewHitTestLocations.StateImage) != 0)
        return "check of " + hit.Item.Text;
      var cell = hit.Item.GetSubItemAt(where.X, where.Y) ?? hit.SubItem;
      var label = list.GetItemRect(hit.Item.Index, ItemBoundsPortion.Label);
      return (hit.Location == ListViewHitTestLocations.Image ? "icon of " : "label of ") + hit.Item.Text
        + (cell != null ? " / " + cell.Text : "") + " at " + label.X + "," + hit.Item.GetBounds(ItemBoundsPortion.Icon).Width;
    }

    public static ListViewItem Next(ListView list, ListViewItem item, Keys key) {
      if (list.View != View.LargeIcon && list.View != View.SmallIcon)
        return item;
      var direction = key == Keys.Left ? SearchDirectionHint.Left : key == Keys.Right ? SearchDirectionHint.Right
        : key == Keys.Up ? SearchDirectionHint.Up : SearchDirectionHint.Down;
      return item.FindNearestItem(direction) ?? list.FindNearestItem(direction, item.Bounds.Location) ?? item;
    }

    public static Rectangle Whole(ListView list, int index) => Rectangle.Union(list.GetItemRect(index, ItemBoundsPortion.Entire), list.GetItemRect(index, ItemBoundsPortion.ItemOnly));
  }
}
