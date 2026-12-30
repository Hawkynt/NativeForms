using System.Windows.Forms;

namespace RuntimeApi {
  // A file list grouped by kind, groups made by key and filled from code.
  public static class ListGroups {
    public static ListViewGroup Kind(ListView list, string key, string caption) {
      var group = list.Groups.Add(key, caption);
      group.HeaderAlignment = HorizontalAlignment.Center;
      group.FooterAlignment = HorizontalAlignment.Right;
      return group;
    }

    public static int Fill(ListViewGroup group, ListViewItem[] items) {
      var other = new ListViewGroup("other", "Other");
      var right = new ListViewGroup("Right", HorizontalAlignment.Right);
      foreach (var item in items)
        group.Items.Add(item);
      if (group.ListView != null && group.Name == "docs" && !group.Items.Contains(items[0]))
        other.Items.Add(items[0]);
      return group.Items.Count + right.Items.Count;
    }
  }
}
