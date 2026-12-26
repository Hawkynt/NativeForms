using System;
using System.Windows.Forms;

namespace RuntimeApi {
  // Pickers that react to programmatic selection and size themselves to their text.
  public class AuditedCombo : ComboBox {
    public int Changes { get; private set; }

    protected override void OnSelectedItemChanged(EventArgs e) {
      Changes++;
      base.OnSelectedItemChanged(e);
    }

    public int Fit() => Height = PreferredHeight;
  }

  public class AuditedDomain : DomainUpDown {
    public void Pick(int index) {
      Items.Add("x");
      SelectedIndex = index;
      OnSelectedItemChanged(this, EventArgs.Empty);
    }
  }
}
