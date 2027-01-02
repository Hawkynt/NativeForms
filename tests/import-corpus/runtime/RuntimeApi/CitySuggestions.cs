using System.Windows.Forms;

namespace RuntimeApi {
  // A combo box whose suggestions come from a shared list, swapped in at run time.
  public class CitySuggestions : ComboBox {
    public CitySuggestions() {
      AutoCompleteMode = AutoCompleteMode.SuggestAppend;
      AutoCompleteSource = AutoCompleteSource.CustomSource;
    }

    public void Offer(AutoCompleteStringCollection cities) => AutoCompleteCustomSource = cities;

    public void Forget() => AutoCompleteCustomSource = null;
  }
}
