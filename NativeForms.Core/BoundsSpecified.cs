namespace Hawkynt.NativeForms;

/// <summary>
/// The parts of a control's bounds a <see cref="Control.SetBounds(int, int, int, int, BoundsSpecified)"/> call
/// gives, matching <c>System.Windows.Forms.BoundsSpecified</c>; the parts not given keep their values.
/// </summary>
[Flags]
public enum BoundsSpecified {
  /// <summary>No part.</summary>
  None = 0,

  /// <summary>The left edge.</summary>
  X = 1,

  /// <summary>The top edge.</summary>
  Y = 2,

  /// <summary>Both edges of the location.</summary>
  Location = X | Y,

  /// <summary>The width.</summary>
  Width = 4,

  /// <summary>The height.</summary>
  Height = 8,

  /// <summary>Both dimensions of the size.</summary>
  Size = Width | Height,

  /// <summary>Location and size.</summary>
  All = Location | Size,
}
