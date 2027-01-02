using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A details list refilled in one batch, its items copied, focused and scrolled to from code.
  public static class ListItems {
    public static void Refill(ListView list, string[] names) {
      list.BeginUpdate();
      list.Clear();
      list.Columns.Add(new ColumnHeader());
      foreach (var name in names)
        list.Items.Add(new ListViewItem(name) { Name = name });
      list.EndUpdate();
    }

    public static Rectangle Duplicate(ListView list, ListViewItem item) {
      var copy = (ListViewItem)item.Clone();
      list.Items.Add(copy);
      copy.Focused = true;
      copy.EnsureVisible();
      if (list.FocusedItem == copy && copy.ListView == list && copy.Index > 0)
        list.TopItem = list.Items[copy.Index - 1];
      var where = list.GetItemRect(copy.Index);
      item.Remove();
      return where.IsEmpty ? copy.Bounds : where;
    }
  }
}
