namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="CheckBox"/> or <see cref="RadioButton"/> presents itself.</summary>
public enum Appearance {
  /// <summary>A check glyph or radio ring beside the caption. The default.</summary>
  Normal,

  /// <summary>A toggle button in the platform's button style, drawn pressed while it is checked.</summary>
  Button,
}
