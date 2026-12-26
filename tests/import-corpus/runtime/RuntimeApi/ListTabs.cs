using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A two-column price list laid out with custom tab stops, sized to its items and kept in its own order.
  public class PriceList : ListBox {
    public PriceList() {
      UseTabStops = true;
      UseCustomTabOffsets = true;
      CustomTabOffsets.Add(120);
      ItemHeight = DefaultItemHeight + 3;
    }

    public void Fit() => Height = PreferredHeight;

    public string At(Point where) => IndexFromPoint(where) is var index && index >= 0 ? (string)Items[index] : "";

    protected override void Sort() {
      if (CustomTabOffsets.Count > 0 && CustomTabOffsets.Contains(120))
        base.Sort();
    }
  }
}
