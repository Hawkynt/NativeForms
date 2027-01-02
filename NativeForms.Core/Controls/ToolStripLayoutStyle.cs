namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="ToolStrip"/> arranges its items.</summary>
public enum ToolStripLayoutStyle {
  /// <summary>A stack with an overflow button, horizontal or vertical as the strip is docked: vertical
  /// when docked left or right, horizontal otherwise.</summary>
  StackWithOverflow = 0,

  /// <summary>One row, with the items that do not fit in the overflow drop-down.</summary>
  HorizontalStackWithOverflow = 1,

  /// <summary>One column, with the items that do not fit in the overflow drop-down.</summary>
  VerticalStackWithOverflow = 2,

  /// <summary>Rows that wrap at the strip's width; nothing overflows.</summary>
  Flow = 3,

  /// <summary>A table; with no table settings, one item per row, as Windows Forms lays it out.</summary>
  Table = 4,
}
