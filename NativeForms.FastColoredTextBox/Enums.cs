namespace FastColoredTextBoxNS;

public enum WordWrapMode {
  /// <summary>
  /// Word wrapping by control width
  /// </summary>
  WordWrapControlWidth,

  /// <summary>
  /// Word wrapping by preferred line width (PreferredLineWidth)
  /// </summary>
  WordWrapPreferredWidth,

  /// <summary>
  /// Char wrapping by control width
  /// </summary>
  CharWrapControlWidth,

  /// <summary>
  /// Char wrapping by preferred line width (PreferredLineWidth)
  /// </summary>
  CharWrapPreferredWidth,

  /// <summary>
  /// Custom wrap (by event WordWrapNeeded)
  /// </summary>
  Custom
}

/// <summary>
/// Type of highlighting
/// </summary>
public enum HighlightingRangeType {
  /// <summary>
  /// Highlight only changed range of text. Highest performance.
  /// </summary>
  ChangedRange,

  /// <summary>
  /// Highlight visible range of text. Middle performance.
  /// </summary>
  VisibleRange,

  /// <summary>
  /// Highlight all (visible and invisible) text. Lowest performance.
  /// </summary>
  AllTextRange
}

/// <summary>
/// Strategy of search of end of folding block
/// </summary>
public enum FindEndOfFoldingBlockStrategy {
  Strategy1,
  Strategy2
}

/// <summary>
/// Strategy of search of brackets to highlighting
/// </summary>
public enum BracketsHighlightStrategy {
  Strategy1,
  Strategy2
}

public enum TextAreaBorderType {
  None,
  Single,
  Shadow
}

[Flags]
public enum ScrollDirection : ushort {
  None = 0,
  Left = 1,
  Right = 2,
  Up = 4,
  Down = 8
}
