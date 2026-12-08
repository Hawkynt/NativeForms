namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// A standard piece of control chrome the platform knows how to draw in its own visual style — the
/// glyphs and buttons owner-drawn controls share with the stock ones. See
/// <see cref="IGraphics.DrawThemePart"/>.
/// </summary>
public enum ThemePart {
  /// <summary>The square of a check box (or a check cell).</summary>
  CheckBox,

  /// <summary>The circle of a radio button.</summary>
  RadioButton,

  /// <summary>A scroll bar's arrow button pointing up.</summary>
  ScrollBarArrowUp,

  /// <summary>A scroll bar's arrow button pointing down.</summary>
  ScrollBarArrowDown,

  /// <summary>A scroll bar's arrow button pointing left.</summary>
  ScrollBarArrowLeft,

  /// <summary>A scroll bar's arrow button pointing right.</summary>
  ScrollBarArrowRight,

  /// <summary>The channel of a vertical scroll bar.</summary>
  ScrollBarTrackVertical,

  /// <summary>The channel of a horizontal scroll bar.</summary>
  ScrollBarTrackHorizontal,

  /// <summary>The thumb of a vertical scroll bar.</summary>
  ScrollBarThumbVertical,

  /// <summary>The thumb of a horizontal scroll bar.</summary>
  ScrollBarThumbHorizontal,

  /// <summary>A tree node's expand/collapse glyph, collapsed.</summary>
  TreeGlyphCollapsed,

  /// <summary>A tree node's expand/collapse glyph, expanded.</summary>
  TreeGlyphExpanded,

  /// <summary>One column-header cell's face.</summary>
  HeaderItem,

  /// <summary>The drop-down button at the trailing edge of a combo field.</summary>
  ComboDropDownButton,

  /// <summary>The upper button of a spin (up-down) column.</summary>
  SpinUp,

  /// <summary>The lower button of a spin (up-down) column.</summary>
  SpinDown,

  /// <summary>A progress bar's empty track.</summary>
  ProgressTrack,

  /// <summary>A progress bar's filled part.</summary>
  ProgressFill,

  /// <summary>The close button on a document tab; <see cref="ThemePartState.Hot"/> while the pointer is over it.</summary>
  TabCloseButton,
}

/// <summary>The interaction and value state a <see cref="ThemePart"/> is drawn in; flags combine.</summary>
[Flags]
public enum ThemePartState {
  /// <summary>At rest.</summary>
  Normal = 0,

  /// <summary>Under the pointer.</summary>
  Hot = 1,

  /// <summary>Held down.</summary>
  Pressed = 2,

  /// <summary>Unavailable.</summary>
  Disabled = 4,

  /// <summary>A check box or radio button that is on.</summary>
  Checked = 8,

  /// <summary>A check box in its indeterminate state.</summary>
  Mixed = 16,
}
