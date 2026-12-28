using System.Windows.Forms;

namespace RuntimeApi {
  // A box that pastes a typed value when the clipboard holds one.
  public class TypedPasteBox : TextBox {
    public bool PasteTyped() {
      var data = Clipboard.GetDataObject() as ITypedDataObject;
      if (data != null && data.TryGetData(DataFormats.UnicodeText, true, out string text)) {
        SelectedText = text;
        return true;
      }
      return false;
    }
  }
}
