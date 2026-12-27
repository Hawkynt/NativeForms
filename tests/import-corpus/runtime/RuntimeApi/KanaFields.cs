using System.Windows.Forms;

namespace RuntimeApi {
  // A form definition that keeps which input mode each field wants, as Japanese line-of-business apps do.
  public static class KanaFields {
    public static ImeMode For(string field) => field switch {
      "name" => ImeMode.Hiragana,
      "reading" => ImeMode.KatakanaHalf,
      "code" => ImeMode.Disable,
      _ => ImeMode.NoControl,
    };

    public static bool TakesKana(ImeMode mode) => mode is ImeMode.Hiragana or ImeMode.Katakana or ImeMode.KatakanaHalf;

    public static bool IsOff(ImeMode mode) => mode == ImeMode.Off || mode == ImeMode.Disable || mode == ImeMode.Close;
  }
}
