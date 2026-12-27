using System.Windows.Forms;

namespace RuntimeApi {
  // Files the list's items under groups found by their key.
  public static class ListGroupKeys {
    public static void File(ListView list, ListViewItem item, string key) {
      var group = list.Groups[key] ?? list.Groups.Add(key, key);
      item.Group = group;
    }

    public static string HeaderOf(ListView list, string key) => list.Groups[key]?.Header ?? "";
  }
}
