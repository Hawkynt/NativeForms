namespace Hawkynt.NativeForms;

/// <summary>Which way the text of a strip or strip item runs.</summary>
public enum ToolStripTextDirection {
  /// <summary>Whatever the hosting strip says; a strip itself treats it as <see cref="Horizontal"/>.</summary>
  Inherit = 0,

  /// <summary>Left to right, as usual.</summary>
  Horizontal = 1,

  /// <summary>Turned a quarter clockwise, reading top to bottom.</summary>
  Vertical90 = 2,

  /// <summary>Turned a quarter anticlockwise, reading bottom to top.</summary>
  Vertical270 = 3,
}
