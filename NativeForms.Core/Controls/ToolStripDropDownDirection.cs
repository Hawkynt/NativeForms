namespace Hawkynt.NativeForms;

/// <summary>Where a drop-down opens relative to the point or the row it hangs from.</summary>
public enum ToolStripDropDownDirection {
  /// <summary>Above, extending to the left.</summary>
  AboveLeft,

  /// <summary>Above, extending to the right.</summary>
  AboveRight,

  /// <summary>Below, extending to the left.</summary>
  BelowLeft,

  /// <summary>Below, extending to the right.</summary>
  BelowRight,

  /// <summary>To the left, top-aligned.</summary>
  Left,

  /// <summary>To the right, top-aligned.</summary>
  Right,

  /// <summary>Whatever the surface opens with by default: below and to the right for a menu at a
  /// point, to the right for a submenu.</summary>
  Default,
}
