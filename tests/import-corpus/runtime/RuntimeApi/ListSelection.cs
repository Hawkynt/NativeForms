using System.Windows.Forms;

namespace RuntimeApi {
  // Moving the selection of a multi-select list from code, and reading what a checked list holds.
  public static class ListSelection {
    public static int SelectEven(ListBox list) {
      list.SelectedIndices.Clear();
      for (var i = 0; i < list.Items.Count; i += 2)
        list.SelectedIndices.Add(i);
      if (list.SelectedIndices.Contains(0))
        list.SelectedIndices.Remove(0);
      if (list.Items.Count > 1 && !list.SelectedItems.Contains(list.Items[1]))
        list.SelectedItems.Add(list.Items[1]);
      var copy = new object[list.SelectedItems.Count];
      list.SelectedItems.CopyTo(copy, 0);
      return list.SelectedIndices.IndexOf(2) + copy.Length;
    }

    public static bool HasChecked(CheckedListBox list, object item) {
      var indices = new int[list.CheckedIndices.Count];
      list.CheckedIndices.CopyTo(indices, 0);
      return list.CheckedItems.Contains(item) && list.CheckedItems.IndexOf(item) >= 0 && list.CheckedIndices.IsReadOnly && indices.Length > 0;
    }
  }
}
