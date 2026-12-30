using System.Windows.Forms;

namespace RuntimeApi {
  // A download list whose selection and ticks are driven and read from code.
  public static class ListSelections {
    public static int SelectFirstAndLast(ListView list) {
      list.SelectedIndices.Clear();
      if (list.Items.Count == 0)
        return 0;
      list.SelectedIndices.Add(0);
      if (!list.SelectedIndices.Contains(list.Items.Count - 1))
        list.SelectedIndices.Add(list.Items.Count - 1);
      return list.SelectedIndices.IndexOf(0);
    }

    public static bool IsPicked(ListView list, ListViewItem item)
      => list.SelectedItems.Contains(item) || list.SelectedItems.ContainsKey(item.Name) || list.SelectedItems.IndexOf(item) >= 0;

    public static string[] Ticked(ListView list) {
      var names = new string[list.CheckedItems.Count];
      var items = new ListViewItem[list.CheckedItems.Count];
      list.CheckedItems.CopyTo(items, 0);
      for (var i = 0; i < items.Length; ++i)
        names[i] = list.CheckedIndices.Contains(items[i].Index) && list.CheckedIndices.IndexOf(items[i].Index) == i ? items[i].Name : "";
      if (list.CheckedItems.ContainsKey("all") && list.CheckedItems.IndexOfKey("all") >= 0)
        list.SelectedItems.Clear();
      return names;
    }
  }
}
