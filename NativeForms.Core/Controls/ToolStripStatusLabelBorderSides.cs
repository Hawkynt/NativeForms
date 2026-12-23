namespace Hawkynt.NativeForms;

/// <summary>Which edges of a <see cref="ToolStripStatusLabel"/> carry a border.</summary>
[Flags]
public enum ToolStripStatusLabelBorderSides {
  /// <summary>No border.</summary>
  None = 0,

  /// <summary>The left edge.</summary>
  Left = 1,

  /// <summary>The top edge.</summary>
  Top = 2,

  /// <summary>The right edge.</summary>
  Right = 4,

  /// <summary>The bottom edge.</summary>
  Bottom = 8,

  /// <summary>All four edges.</summary>
  All = Left | Top | Right | Bottom,
}
