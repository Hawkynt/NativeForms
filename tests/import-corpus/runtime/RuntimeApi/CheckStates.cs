using System.Windows.Forms;

namespace RuntimeApi {
  // A checked list with three-state items, filled and watched at run time.
  public static class CheckStates {
    public static void Fill(CheckedListBox list) {
      list.Items.Add("Always", CheckState.Checked);
      list.Items.Add("Sometimes", CheckState.Indeterminate);
      list.Items.Add("Never", false);
      list.SetItemCheckState(2, CheckState.Unchecked);
      list.ItemCheck += (sender, e) => {
        if (e.CurrentValue == CheckState.Indeterminate && e.NewValue == CheckState.Unchecked)
          e.NewValue = CheckState.Checked;
      };
    }

    public static int Partial(CheckedListBox list) {
      var count = 0;
      for (var i = 0; i < list.Items.Count; ++i)
        if (list.GetItemCheckState(i) == CheckState.Indeterminate)
          ++count;
      return count;
    }

    public static ItemCheckEventArgs Probe() => new ItemCheckEventArgs(0, CheckState.Checked, CheckState.Unchecked);
  }
}
