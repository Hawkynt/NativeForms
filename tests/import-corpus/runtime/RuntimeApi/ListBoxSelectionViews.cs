using System.Windows.Forms;

namespace RuntimeApi {
  // Reads a list box's selection through views made for it.
  public static class ListBoxSelectionViews {
    public static int CountPicked(ListBox list) => new ListBox.SelectedIndexCollection(list).Count;

    public static bool IsPicked(ListBox list, object item) => new ListBox.SelectedObjectCollection(list).Contains(item);
  }
}
