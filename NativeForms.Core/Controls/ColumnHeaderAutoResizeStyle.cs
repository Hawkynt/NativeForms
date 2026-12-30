namespace Hawkynt.NativeForms;

/// <summary>How <see cref="ListView.AutoResizeColumn"/> sizes a column, as WinForms' <c>ColumnHeaderAutoResizeStyle</c>.</summary>
public enum ColumnHeaderAutoResizeStyle {
  /// <summary>The width stays.</summary>
  None = 0,

  /// <summary>The column fits its caption; the last column also reaches the list's right edge.</summary>
  HeaderSize = 1,

  /// <summary>The column fits the longest text of its cells.</summary>
  ColumnContent = 2,
}
