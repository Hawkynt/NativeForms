namespace Hawkynt.NativeForms;

/// <summary>How a <see cref="TabControl"/> sizes its tabs, matching <c>System.Windows.Forms.TabSizeMode</c>.</summary>
public enum TabSizeMode {
  /// <summary>Each tab is as wide as its icon and caption need (the default).</summary>
  Normal,

  /// <summary>
  /// Like <see cref="Normal"/>, but when <see cref="TabControl.Multiline"/> wraps the tabs into more
  /// than one row, every row is stretched to fill the strip.
  /// </summary>
  FillToRight,

  /// <summary>Every tab has the same width: <see cref="TabControl.ItemSize"/>'s width, or the widest caption while that is 0.</summary>
  Fixed,
}
