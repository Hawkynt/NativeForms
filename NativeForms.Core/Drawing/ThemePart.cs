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

  /// <summary>A push button's face; <see cref="ThemePartState.Default"/> for the button Enter presses.</summary>
  PushButton,

  /// <summary>A group box's frame.</summary>
  GroupBox,

  /// <summary>
  /// A text field's background and border; <see cref="ThemePartState.Focused"/> while it has the focus,
  /// <see cref="ThemePartState.ReadOnly"/> for a field that cannot be edited.
  /// </summary>
  TextField,

  /// <summary>A horizontal track bar's channel.</summary>
  TrackBarTrackHorizontal,

  /// <summary>A vertical track bar's channel.</summary>
  TrackBarTrackVertical,

  /// <summary>The thumb of a horizontal track bar with ticks on both sides.</summary>
  TrackBarThumbHorizontal,

  /// <summary>The thumb of a vertical track bar with ticks on both sides.</summary>
  TrackBarThumbVertical,

  /// <summary>A horizontal track bar's thumb pointing up, toward ticks above the channel.</summary>
  TrackBarThumbUp,

  /// <summary>A horizontal track bar's thumb pointing down, toward ticks below the channel.</summary>
  TrackBarThumbDown,

  /// <summary>A vertical track bar's thumb pointing left, toward ticks left of the channel.</summary>
  TrackBarThumbLeft,

  /// <summary>A vertical track bar's thumb pointing right, toward ticks right of the channel.</summary>
  TrackBarThumbRight,

  /// <summary>A tab's header; <see cref="ThemePartState.Checked"/> for the selected tab.</summary>
  TabItem,

  /// <summary>The page area under a row of tabs.</summary>
  TabPane,

  /// <summary>The square where a horizontal and a vertical scroll bar meet, with the sizing grip.</summary>
  ScrollBarSizeBox,

  /// <summary>The grip lines on a horizontal scroll bar's thumb.</summary>
  ScrollBarGripperHorizontal,

  /// <summary>The grip lines on a vertical scroll bar's thumb.</summary>
  ScrollBarGripperVertical,

  /// <summary>A vertical progress bar's empty track.</summary>
  ProgressTrackVertical,

  /// <summary>A vertical progress bar's filled part.</summary>
  ProgressFillVertical,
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

  /// <summary>The push button Enter presses (a form's accept button).</summary>
  Default = 32,

  /// <summary>Holding the keyboard focus.</summary>
  Focused = 64,

  /// <summary>A text field that shows its text but cannot be edited.</summary>
  ReadOnly = 128,
}
