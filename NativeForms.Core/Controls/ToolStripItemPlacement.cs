namespace Hawkynt.NativeForms;

/// <summary>Where the last layout pass of the hosting strip put an item.</summary>
public enum ToolStripItemPlacement {
  /// <summary>On the strip itself.</summary>
  Main = 0,

  /// <summary>In the strip's overflow drop-down.</summary>
  Overflow = 1,

  /// <summary>Nowhere: hidden, unavailable, or out of room with no overflow to go to.</summary>
  None = 2,
}
