namespace Hawkynt.NativeForms;

/// <summary>
/// The Rich Edit language options (<c>IMF_*</c>) <see cref="RichTextBox.LanguageOption"/> holds; the values are the
/// WinForms ones. They steer the Win32 rich edit's font and keyboard switching; Pango and Core Text pick fallback fonts
/// on their own, so GTK and Cocoa keep the value without acting on it.
/// </summary>
[Flags]
public enum RichTextBoxLanguageOptions {
  /// <summary>Switches the keyboard layout to match the script of the text at the caret.</summary>
  AutoKeyboard = 0x0001,

  /// <summary>Switches to a font that has the script being typed or pasted.</summary>
  AutoFont = 0x0002,

  /// <summary>Completes an IME composition that is cancelled, rather than dropping it.</summary>
  ImeCancelComplete = 0x0004,

  /// <summary>Sends IME notifications to the parent even while the editor handles them.</summary>
  ImeAlwaysSendNotify = 0x0008,

  /// <summary>Scales a font switched by <see cref="AutoFont"/> to the size of the text around it.</summary>
  AutoFontSizeAdjust = 0x0010,

  /// <summary>Uses the user-interface fonts for text the editor switches fonts for.</summary>
  UIFonts = 0x0020,

  /// <summary>Uses an English font for ASCII text inside East Asian text.</summary>
  DualFont = 0x0080,
}
