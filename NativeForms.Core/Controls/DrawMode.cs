namespace Hawkynt.NativeForms;

/// <summary>
/// Who paints the rows of a <see cref="ListBox"/> or <see cref="ComboBox"/>, matching
/// <c>System.Windows.Forms.DrawMode</c>.
/// </summary>
public enum DrawMode {
  /// <summary>The control paints every row itself, in the theme (the default).</summary>
  Normal,

  /// <summary>Every row is painted by a <c>DrawItem</c> handler; all rows share <c>ItemHeight</c>.</summary>
  OwnerDrawFixed,

  /// <summary>
  /// Every row is painted by a <c>DrawItem</c> handler, and each row's height comes from a
  /// <c>MeasureItem</c> handler, asked once per item and remembered.
  /// </summary>
  OwnerDrawVariable,
}
