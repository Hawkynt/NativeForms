namespace Hawkynt.NativeForms;

/// <summary>What a <see cref="TableLayoutSplitter"/> resizes.</summary>
public enum TableResizeDirection {
  /// <summary>By its place in the cell, else by its shape. The default.</summary>
  Auto,

  /// <summary>The columns beside it.</summary>
  Columns,

  /// <summary>The rows above and below it.</summary>
  Rows,
}

/// <summary>Which two tracks a <see cref="TableLayoutSplitter"/> resizes, seen from its own.</summary>
public enum TableResizeBehavior {
  /// <summary>
  /// At the left or top of its cell the one before and its own, at the right or bottom its own and the next, else those
  /// before and after. The default.
  /// </summary>
  BasedOnAlignment,

  /// <summary>Its own and the next one.</summary>
  CurrentAndNext,

  /// <summary>The one before and its own.</summary>
  PreviousAndCurrent,

  /// <summary>The one before and the next one; for a splitter with a track of its own.</summary>
  PreviousAndNext,
}
