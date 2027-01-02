namespace Hawkynt.NativeForms;

/// <summary>Whether a strip item may move into the strip's overflow drop-down.</summary>
public enum ToolStripItemOverflow {
  /// <summary>The item stays on the strip; when there is no room for it, it is not shown.</summary>
  Never = 0,

  /// <summary>The item always sits in the overflow drop-down.</summary>
  Always = 1,

  /// <summary>The item moves into the overflow drop-down when the strip has no room for it.</summary>
  AsNeeded = 2,
}
