namespace Hawkynt.NativeForms;

/// <summary>Which end of a stacking strip an item sits at.</summary>
public enum ToolStripItemAlignment {
  /// <summary>The leading end: left in a horizontal strip, top in a vertical one.</summary>
  Left = 0,

  /// <summary>The trailing end: right in a horizontal strip, bottom in a vertical one. The first such
  /// item in <see cref="ToolStripBase.Items"/> is the outermost.</summary>
  Right = 1,
}
