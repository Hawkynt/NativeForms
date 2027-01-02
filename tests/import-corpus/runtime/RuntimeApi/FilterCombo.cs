using System;
using System.Windows.Forms;

namespace RuntimeApi {
  // A combo box that remembers the last choice, by overriding the selection change.
  public class FilterCombo : ComboBox {
    public object LastChoice { get; private set; }

    protected override void OnSelectedIndexChanged(EventArgs e) {
      LastChoice = SelectedItem;
      base.OnSelectedIndexChanged(e);
    }
  }
}
