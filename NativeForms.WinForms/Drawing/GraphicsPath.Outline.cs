using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

public sealed partial class GraphicsPath {
  /// <summary>How far GDI+ lets a widened path's chords lie off its curves unless told otherwise.</summary>
  private const float _WidenFlatness = 2f / 3;

  /// <summary>Replaces the path by the outline <paramref name="pen"/> would stroke along it.</summary>
  public void Widen(Pen pen) => this.Widen(pen, null, _WidenFlatness);

  /// <summary>Replaces the path by the outline <paramref name="pen"/> would stroke along it, mapped through <paramref name="matrix"/>.</summary>
  public void Widen(Pen pen, Matrix? matrix) => this.Widen(pen, matrix, _WidenFlatness);

  /// <summary>
  /// Replaces the path by the outline <paramref name="pen"/> would stroke along it, mapped through <paramref name="matrix"/>:
  /// its width, corners, caps, dashes and lines side by side. Curves become chords that lie at most
  /// <paramref name="flatness"/> off them, and the outline is filled by the winding rule. Its points are GDI+'s.
  /// </summary>
  public void Widen(Pen pen, Matrix? matrix, float flatness) {
    ArgumentNullException.ThrowIfNull(pen);
    if (_points.Count == 0)
      return;

    List<PointF> points = [];
    List<byte> types = [];
    PathWidener.Widen(this, pen, matrix?.Value ?? Affine.Identity, flatness, points, types);
    this.Become(points, types);
    this.FillMode = Hawkynt.NativeForms.Drawing.FillMode.Winding;
  }

  /// <summary>Warps the path from <paramref name="srcRect"/> into a quadrilateral, in perspective.</summary>
  public void Warp(PointF[] destPoints, RectangleF srcRect) => this.Warp(destPoints, srcRect, null);

  /// <summary>Warps the path from <paramref name="srcRect"/> into a quadrilateral, in perspective, and maps it through <paramref name="matrix"/>.</summary>
  public void Warp(PointF[] destPoints, RectangleF srcRect, Matrix? matrix) => this.Warp(destPoints, srcRect, matrix, WarpMode.Perspective);

  /// <summary>Warps the path from <paramref name="srcRect"/> into a quadrilateral and maps it through <paramref name="matrix"/>.</summary>
  public void Warp(PointF[] destPoints, RectangleF srcRect, Matrix? matrix, WarpMode warpMode) => this.Warp(destPoints, srcRect, matrix, warpMode, BezierFlattener.DefaultFlatness);

  /// <summary>
  /// Warps the path so that <paramref name="srcRect"/> fills the quadrilateral whose top left, top right, bottom left and,
  /// unless it is a parallelogram, bottom right corners <paramref name="destPoints"/> are, then maps it through
  /// <paramref name="matrix"/>. Curves become chords, and so do the lines that a
  /// <see cref="WarpMode.Bilinear"/> warp bends; how finely is GDI+'s own choice, which passes over <paramref name="flatness"/>.
  /// </summary>
  public void Warp(PointF[] destPoints, RectangleF srcRect, Matrix? matrix, WarpMode warpMode, float flatness) {
    ArgumentNullException.ThrowIfNull(destPoints);
    this.Warp((ReadOnlySpan<PointF>)destPoints, srcRect, matrix, warpMode, flatness);
  }

  /// <inheritdoc cref="Warp(PointF[], RectangleF, Matrix?, WarpMode, float)"/>
  public void Warp(ReadOnlySpan<PointF> destPoints, RectangleF srcRect, Matrix? matrix = null, WarpMode warpMode = WarpMode.Perspective, float flatness = BezierFlattener.DefaultFlatness) {
    if (_points.Count == 0)
      return;

    List<PointF> points = [];
    List<byte> types = [];
    PathWarp.Warp(this, destPoints, srcRect, matrix?.Value ?? Affine.Identity, warpMode, points, types);
    this.Become(points, types);
  }

  private void Become(List<PointF> points, List<byte> types) {
    _points.Clear();
    _types.Clear();
    _points.AddRange(points);
    _types.AddRange(types);
    _open = _types.Count > 0 && (_types[^1] & (byte)PathPointType.CloseSubpath) == 0;
    _flat = null;
  }

  /// <summary>Takes over a run of another path's points, as a <see cref="GraphicsPathIterator"/> copies them.</summary>
  internal void Take(GraphicsPath source, int start, int count) {
    this.Reset();
    _points.AddRange(source.RawPoints.Slice(start, count));
    _types.AddRange(source.RawTypes.Slice(start, count));
    _open = count > 0 && (_types[^1] & (byte)PathPointType.CloseSubpath) == 0;
  }
}
