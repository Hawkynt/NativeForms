using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A log view that colours its rows by severity, its size column on its own, and indents the details.
  public static class ListStyles {
    public static void Add(ListView list, string message, bool error) {
      var bold = new Font(list.Font, FontStyle.Bold);
      var item = new ListViewItem(new[] { message, "" }, 0, error ? Color.DarkRed : Color.Black, Color.Empty, error ? bold : list.Font);
      item.UseItemStyleForSubItems = false;
      item.SubItems[1].ForeColor = Color.Gray;
      item.SubItems.Add("note", Color.Blue, Color.White, list.Font);
      if (error)
        item.BackColor = Color.MistyRose;
      list.Items.Add(item);
      var detail = new ListViewItem("  " + message) { IndentCount = 1, Font = list.Font };
      detail.ForeColor = SystemColors.GrayText;
      list.Items.Add(detail);
    }

    public static void Calm(ListViewItem item) {
      foreach (ListViewItem.ListViewSubItem cell in item.SubItems)
        cell.ResetStyle();
      item.UseItemStyleForSubItems = true;
      if (item.ImageList != null && item.ForeColor != item.SubItems[0].ForeColor)
        item.Font = item.SubItems[0].Font;
    }

    public static ListViewItem.ListViewSubItem Cell(ListViewItem item) => new ListViewItem.ListViewSubItem(item, "x", Color.Red, item.BackColor, item.Font);
  }
}
