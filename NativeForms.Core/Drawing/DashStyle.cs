namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The dash pattern a stroke is drawn with. Dash and gap lengths are multiples of the stroke's
/// thickness, as with GDI+ pens: a one-pixel <see cref="Dot"/> line is one pixel on, one pixel off.
/// The pattern runs on across the corners of a polyline, polygon or curve instead of restarting at
/// every segment.
/// </summary>
public enum DashStyle {
  /// <summary>An unbroken line.</summary>
  Solid,

  /// <summary>Dashes three thicknesses long, one thickness apart.</summary>
  Dash,

  /// <summary>Dots one thickness long, one thickness apart.</summary>
  Dot,

  /// <summary>A dash and a dot, repeated.</summary>
  DashDot,

  /// <summary>A dash and two dots, repeated.</summary>
  DashDotDot,

  /// <summary>
  /// A pattern of the caller's own, as GDI+'s <c>DashStyle.Custom</c>: the caller cuts the stroke into dashes itself
  /// (the compatibility package's <c>Pen.DashPattern</c>); a surface handed it draws the line solid.
  /// </summary>
  Custom,
}
