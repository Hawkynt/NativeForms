using System.Windows.Forms;

namespace RuntimeApi {
  // Event arguments built in code: a column resize vetoed up front and a label edit without a text.
  public static class ColumnArgs {
    public static bool Vetoed(ListView list) {
      var resize = new ColumnWidthChangingEventArgs(0, 40, true);
      var edit = new LabelEditEventArgs(0);
      return resize.Cancel && resize.NewWidth == 40 && edit.Label == null && !edit.CancelEdit && list.Columns.Count > resize.ColumnIndex;
    }
  }
}
