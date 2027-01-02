namespace Hawkynt.NativeForms;

/// <summary>
/// The input method states WinForms names, with its values, so code that carries an <see cref="ImeMode"/> (a setting,
/// a parameter, a comparison) keeps compiling after the import. NativeForms leaves the input method to the platform:
/// a text widget composes with whatever method the user has switched on, and no control takes a mode.
/// </summary>
public enum ImeMode {
  /// <summary>The parent's mode; without a parent, <see cref="NoControl"/>.</summary>
  Inherit = -1,

  /// <summary>The input method is left as the user set it.</summary>
  NoControl = 0,

  /// <summary>The input method is on (Chinese and Japanese).</summary>
  On = 1,

  /// <summary>The input method is off: plain Latin entry (Chinese and Japanese).</summary>
  Off = 2,

  /// <summary>The input method is off and cannot be turned on from the keyboard (Japanese).</summary>
  Disable = 3,

  /// <summary>Hiragana, double-byte (Japanese).</summary>
  Hiragana = 4,

  /// <summary>Katakana, double-byte (Japanese).</summary>
  Katakana = 5,

  /// <summary>Katakana, single-byte (Japanese).</summary>
  KatakanaHalf = 6,

  /// <summary>Alphanumeric, double-byte (Japanese).</summary>
  AlphaFull = 7,

  /// <summary>Alphanumeric, single-byte (Japanese).</summary>
  Alpha = 8,

  /// <summary>Hangul, double-byte (Korean).</summary>
  HangulFull = 9,

  /// <summary>Hangul, single-byte (Korean).</summary>
  Hangul = 10,

  /// <summary>The input method is closed (Chinese).</summary>
  Close = 11,

  /// <summary>On, half-width shapes (Chinese).</summary>
  OnHalf = 12,
}
