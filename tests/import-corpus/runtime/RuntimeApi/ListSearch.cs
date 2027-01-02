using System.Windows.Forms;

namespace RuntimeApi {
  // A list filled in one batch and searched as the user types, scrolled to the hit.
  public static class ListSearch {
    public static void Fill(ListBox list, string[] names) {
      list.BeginUpdate();
      list.Items.Clear();
      foreach (var name in names)
        list.Items.Add(name);
      list.EndUpdate();
    }

    public static bool Jump(ListBox list, string typed) {
      var index = list.FindStringExact(typed);
      if (index == ListBox.NoMatches)
        index = list.FindString(typed, list.SelectedIndex < 0 ? -1 : list.SelectedIndex);
      if (index == ListBox.NoMatches)
        return false;
      list.TopIndex = index;
      list.SelectedIndex = index;
      return true;
    }
  }
}
