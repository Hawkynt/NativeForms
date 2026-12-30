namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// Which points <see cref="IGraphics.FillPath(System.Drawing.Color, ReadOnlySpan{System.Drawing.Point}, ReadOnlySpan{int}, FillMode)"/> counts as inside, with the names and values of GDI+'s
/// <c>System.Drawing.Drawing2D.FillMode</c>.
/// </summary>
public enum FillMode {
  /// <summary>
  /// The even-odd rule: a point is inside when a ray from it crosses the outlines an odd number of times,
  /// so a figure inside another cuts a hole whichever way it is wound. GDI+'s default for a path.
  /// </summary>
  Alternate,

  /// <summary>The nonzero winding rule: a point is inside unless the outlines wind around it as often one way as the other.</summary>
  Winding,
}
