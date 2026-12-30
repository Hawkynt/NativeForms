using System.Windows.Forms;

namespace RuntimeApi {
  // An editor for mixed scripts that keeps the font the user chose instead of switching it.
  public static class RtfLanguage {
    public static void KeepFont(RichTextBox box)
        => box.LanguageOption &= ~(RichTextBoxLanguageOptions.AutoFont | RichTextBoxLanguageOptions.AutoFontSizeAdjust);

    public static void FollowKeyboard(RichTextBox box)
        => box.LanguageOption = RichTextBoxLanguageOptions.AutoKeyboard | RichTextBoxLanguageOptions.AutoFont | RichTextBoxLanguageOptions.DualFont;
  }
}
