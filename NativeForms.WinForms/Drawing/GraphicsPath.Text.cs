using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>Text turned into figures.</summary>
public sealed partial class GraphicsPath {
  /// <summary>
  /// Adds the outlines of <paramref name="s"/>, each contour a closed figure, with the baseline of the first line the
  /// font's ascent below <paramref name="origin"/>. <paramref name="emSize"/> is the size of the font's em in the units
  /// of the path, not in points.
  /// </summary>
  /// <remarks>Fill the path with <see cref="FillMode.Winding"/> where letters overlap.</remarks>
  /// <exception cref="PlatformNotSupportedException">The running backend gives no outlines of the font.</exception>
  public void AddString(string s, FontFamily family, int style, float emSize, PointF origin, StringFormat? format)
    => this.AddString(s, family, style, emSize, new RectangleF(origin.X, origin.Y, 0, 0), format);

  /// <inheritdoc cref="AddString(string, FontFamily, int, float, PointF, StringFormat?)"/>
  public void AddString(string s, FontFamily family, int style, float emSize, Point origin, StringFormat? format)
    => this.AddString(s, family, style, emSize, new RectangleF(origin.X, origin.Y, 0, 0), format);

  /// <summary>
  /// Adds the outlines of <paramref name="s"/>, each contour a closed figure, wrapped, aligned and trimmed in
  /// <paramref name="layoutRect"/> as <paramref name="format"/> says; a width or height of 0 sets no limit.
  /// <paramref name="emSize"/> is the size of the font's em in the units of the path, not in points.
  /// </summary>
  /// <exception cref="PlatformNotSupportedException">The running backend gives no outlines of the font.</exception>
  public void AddString(string s, FontFamily family, int style, float emSize, RectangleF layoutRect, StringFormat? format) {
    ArgumentNullException.ThrowIfNull(s);
    ArgumentNullException.ThrowIfNull(family);
    if (s.Length == 0)
      return;
    if (OpenTypeFace.Of(family.Name, (FontStyle)style) is not { } face)
      throw new PlatformNotSupportedException($"The platform gives no outlines of the font '{family.Name}'.");

    TextLayout.Append(this, s, face, (FontStyle)style, emSize, layoutRect, format);
  }

  /// <inheritdoc cref="AddString(string, FontFamily, int, float, RectangleF, StringFormat?)"/>
  public void AddString(string s, FontFamily family, int style, float emSize, Rectangle layoutRect, StringFormat? format)
    => this.AddString(s, family, style, emSize, (RectangleF)layoutRect, format);

  /// <summary>Adds closed figures as they are.</summary>
  internal void AddOutline(ReadOnlySpan<PointF> points, ReadOnlySpan<byte> types) {
    _points.AddRange(points);
    _types.AddRange(types);
    _open = true; // GDI+ goes on from the last outline, closed or not
    _flat = null;
  }
}
