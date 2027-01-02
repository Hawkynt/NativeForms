using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;

namespace RuntimeApi {
  // Reads how far a masked entry is and parses its date with the invoice's own format.
  public static class MaskState {
    public static int Missing(MaskedTextBox box) {
      MaskedTextProvider provider = box.MaskedTextProvider;
      return provider == null ? 0 : provider.EditPositionCount - provider.AssignedEditPositionCount;
    }

    public static void ParseDatesWith(MaskedTextBox box, IFormatProvider format) {
      box.ValidatingType = typeof(DateTime);
      box.FormatProvider = format;
    }

    public static bool UsesCulture(MaskedTextBox box) => box.FormatProvider == null || box.FormatProvider == CultureInfo.CurrentCulture;
  }
}
