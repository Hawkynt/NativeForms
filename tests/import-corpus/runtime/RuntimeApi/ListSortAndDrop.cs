using System;
using System.Collections;
using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // The classic column sorter and a drag-to-reorder icon view with an insertion mark.
  public sealed class ColumnSorter : IComparer {
    public int Column { get; set; }
    public SortOrder Order { get; set; } = SortOrder.Ascending;

    public int Compare(object x, object y) {
      var a = ((ListViewItem)x).SubItems[Column].Text;
      var b = ((ListViewItem)y).SubItems[Column].Text;
      var result = string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase);
      return Order == SortOrder.Descending ? -result : result;
    }
  }

  public static class ListSortAndDrop {
    public static void SortBy(ListView list, int column) {
      if (!(list.ListViewItemSorter is ColumnSorter sorter))
        list.ListViewItemSorter = sorter = new ColumnSorter();
      sorter.Order = sorter.Column == column && sorter.Order == SortOrder.Ascending ? SortOrder.Descending : SortOrder.Ascending;
      sorter.Column = column;
      list.Sort();
      list.RedrawItems(0, list.Items.Count - 1, false);
    }

    public static void DragOver(ListView list, Point client) {
      var index = list.InsertionMark.NearestIndex(client);
      if (index > -1) {
        var bounds = list.GetItemRect(index);
        list.InsertionMark.AppearsAfterItem = client.X > bounds.Left + bounds.Width / 2;
      }
      list.InsertionMark.Index = index;
      list.InsertionMark.Color = Color.DodgerBlue;
    }

    public static void Drop(ListView list, ListViewItem dragged) {
      var index = list.InsertionMark.Index;
      if (index == -1)
        return;
      if (list.InsertionMark.AppearsAfterItem)
        index++;
      list.Items.Insert(index, (ListViewItem)dragged.Clone());
      list.Items.Remove(dragged);
      list.InsertionMark.Index = -1;
      list.ArrangeIcons(ListViewAlignment.SnapToGrid);
    }
  }
}
