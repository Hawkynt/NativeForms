using System.Collections;
using System.Windows.Forms;

namespace RuntimeApi {
  // A list box subclass that refreshes edited entries and reads a column off its rows.
  public class LiveListBox : ListBox {
    public int Refreshes { get; private set; }

    public void Edited(int index) => RefreshItem(index);

    public void Reload(IList rows) {
      SetItemsCore(rows);
      RefreshItems();
    }

    public object Column(object row, string field) => AllowSelection ? FilterItemOnProperty(row, field) : FilterItemOnProperty(row);

    public int Position => DataManager != null ? DataManager.Position : -1;

    protected override void RefreshItems() {
      Refreshes++;
      base.RefreshItems();
    }

    protected override void SetItemCore(int index, object value) => base.SetItemCore(index, value);
  }
}
