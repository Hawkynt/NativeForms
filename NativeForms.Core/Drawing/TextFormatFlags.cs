namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// WinForms' <c>System.Windows.Forms.TextFormatFlags</c>, with its names and values: how text sits in its box,
/// wraps and is trimmed. <see cref="ToolStripItemTextRenderEventArgs.TextFormat"/> carries it, and the
/// compatibility package's <c>TextRenderer</c>, <c>ControlPaint</c> and visual-style renderer take it.
/// </summary>
[Flags]
public enum TextFormatFlags {
  /// <summary>Top left, one line per hard break, prefixes processed.</summary>
  Default = 0,
  /// <summary>Glyph overhang padding (the default).</summary>
  GlyphOverhangPadding = 0,
  /// <summary>Left aligned.</summary>
  Left = 0,
  /// <summary>Top aligned.</summary>
  Top = 0,
  /// <summary>Centred horizontally.</summary>
  HorizontalCenter = 0x1,
  /// <summary>Right aligned.</summary>
  Right = 0x2,
  /// <summary>Centred vertically.</summary>
  VerticalCenter = 0x4,
  /// <summary>Bottom aligned.</summary>
  Bottom = 0x8,
  /// <summary>Breaks lines between words at the box's width.</summary>
  WordBreak = 0x10,
  /// <summary>One line only.</summary>
  SingleLine = 0x20,
  /// <summary>Expands tabs.</summary>
  ExpandTabs = 0x40,
  /// <summary>Not clipped.</summary>
  NoClipping = 0x100,
  /// <summary>Includes external leading.</summary>
  ExternalLeading = 0x200,
  /// <summary>Ampersands are drawn as they are.</summary>
  NoPrefix = 0x800,
  /// <summary>Uses the system font for measuring.</summary>
  Internal = 0x1000,
  /// <summary>Like an edit control.</summary>
  TextBoxControl = 0x2000,
  /// <summary>An ellipsis in the middle (at the end here).</summary>
  PathEllipsis = 0x4000,
  /// <summary>An ellipsis at the end.</summary>
  EndEllipsis = 0x8000,
  /// <summary>Changes the string to match the drawn text (ignored).</summary>
  ModifyString = 0x10000,
  /// <summary>Right to left.</summary>
  RightToLeft = 0x20000,
  /// <summary>An ellipsis after a word (at the end here).</summary>
  WordEllipsis = 0x40000,
  /// <summary>No break inside a run of full-width characters.</summary>
  NoFullWidthCharacterBreak = 0x80000,
  /// <summary>Ampersands are not drawn.</summary>
  HidePrefix = 0x100000,
  /// <summary>Only the underline of a prefix.</summary>
  PrefixOnly = 0x200000,
  /// <summary>Keeps the graphics' clip.</summary>
  PreserveGraphicsClipping = 0x1000000,
  /// <summary>Keeps the graphics' translation.</summary>
  PreserveGraphicsTranslateTransform = 0x2000000,
  /// <summary>No padding.</summary>
  NoPadding = 0x10000000,
  /// <summary>Padding left and right.</summary>
  LeftAndRightPadding = 0x20000000,
}
