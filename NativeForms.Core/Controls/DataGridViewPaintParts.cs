namespace Hawkynt.NativeForms;

/// <summary>The parts of a grid cell or row that paint, as WinForms' <c>DataGridViewPaintParts</c> names them.</summary>
[Flags]
public enum DataGridViewPaintParts {
  /// <summary>Nothing.</summary>
  None = 0,

  /// <summary>The background of the cell or row.</summary>
  Background = 1,

  /// <summary>The cell borders and grid lines.</summary>
  Border = 2,

  /// <summary>The background behind the content (a check box's or button's face).</summary>
  ContentBackground = 4,

  /// <summary>The content itself: text, glyphs, images.</summary>
  ContentForeground = 8,

  /// <summary>The error glyph.</summary>
  ErrorIcon = 16,

  /// <summary>The focus ring of the current cell.</summary>
  Focus = 32,

  /// <summary>The background of a selected cell or row.</summary>
  SelectionBackground = 64,

  /// <summary>Every part.</summary>
  All = Background | Border | ContentBackground | ContentForeground | ErrorIcon | Focus | SelectionBackground,
}
