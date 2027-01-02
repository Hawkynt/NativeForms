using System.ComponentModel;
using System.Windows.Forms;

namespace RuntimeApi {
  // A shared list of recent entries that several boxes complete from, saved whenever it changes.
  public static class RecentEntries {
    public static AutoCompleteStringCollection Shared(TextBox[] boxes, CollectionChangeEventHandler changed) {
      var recent = new AutoCompleteStringCollection();
      recent.CollectionChanged += changed;
      foreach (var box in boxes) {
        box.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
        box.AutoCompleteSource = AutoCompleteSource.CustomSource;
        box.AutoCompleteCustomSource = recent;
      }
      return recent;
    }

    public static bool IsRefresh(CollectionChangeEventArgs e) => e.Action == CollectionChangeAction.Refresh;
  }
}
