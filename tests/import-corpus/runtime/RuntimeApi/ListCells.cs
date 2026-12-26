using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A file list built from text arrays and sub-items, its cells read, renamed and located from code.
  public static class ListCells {
    public static void Fill(ListView list, string[] row) {
      list.Items.Add(new ListViewItem(row));
      list.Items.Add(new ListViewItem(row, 1));
      list.Items.Add(new ListViewItem(row, "file"));
      list.Items.Add(new ListViewItem("Readme", 0));
      list.Items.Add(new ListViewItem("Notes", "file"));
      var item = new ListViewItem(new[] { new ListViewItem.ListViewSubItem(null, "Logo.png"), new ListViewItem.ListViewSubItem(null, "48 KB") }, 2);
      item.SubItems.Add("Image").Name = "kind";
      item.SubItems.Add(new ListViewItem.ListViewSubItem(item, "Today") { Name = "date", Tag = 7 });
      list.Items.Add(item);
    }

    public static string Size(ListViewItem item) => item.SubItems.Count > 1 ? item.SubItems[1].Text : item.SubItems[0].Text;

    public static void Rename(ListViewItem item, string kind) {
      if (item.SubItems.ContainsKey("kind"))
        item.SubItems["kind"].Text = kind;
      if (item.SubItems.IndexOfKey("date") is var date and >= 0)
        item.SubItems.RemoveAt(date);
      item.SubItems.RemoveByKey("missing");
      foreach (ListViewItem.ListViewSubItem cell in item.SubItems)
        cell.Text = cell.Text.Trim();
    }

    public static Rectangle Where(ListViewItem item, int column) {
      var cell = item.SubItems[column];
      return item.SubItems.IndexOf(cell) == column && item.SubItems.Contains(cell) ? cell.Bounds : Rectangle.Empty;
    }
  }
}
