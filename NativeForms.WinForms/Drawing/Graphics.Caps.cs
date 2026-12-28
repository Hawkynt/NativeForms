using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

public sealed partial class Graphics {
  /// <summary>What drawing anchors, custom caps and compound pens needs, kept for the next line.</summary>
  private sealed class ShapedStroke {
    internal readonly List<PointF> Body = [];
    internal readonly List<PointF> Points = [];
    internal readonly List<byte> Types = [];
    internal readonly List<PointF> Flat = [];
    internal readonly List<byte> FlatTypes = [];
    internal readonly List<int> Counts = [];
    internal readonly Stroke Outline;

    internal ShapedStroke() => this.Outline = new(default, this.Points, this.Types);
  }

  private ShapedStroke? _shaped;

  /// <summary>
  /// Strokes device points with a pen that has more than a plain line: the line itself, cut short for its caps, as any
  /// other or as the outlines of its lines side by side, then the caps' figures, filled in the pen's colour.
  /// </summary>
  private void StrokeShaped(Pen pen, ReadOnlySpan<Point> points, int width, bool closed) {
    var shaped = _shaped ??= new();
    shaped.Body.Clear();
    shaped.Points.Clear();
    shaped.Types.Clear();
    foreach (var point in points)
      shaped.Body.Add(point);
    if (!closed)
      PathWidener.TakeCaps(shaped.Body, pen.StartShape, pen.EndShape, width, shaped.Points, shaped.Types);

    if (pen.IsCompound) {
      var style = pen.Style(width);
      shaped.Outline.Begin(style);
      PathWidener.Add(shaped.Outline, shaped.Body, closed, pen, style);
    } else if (shaped.Body.Count > 1) {
      var line = this.Buffer(shaped.Body.Count);
      for (var i = 0; i < line.Length; ++i)
        line[i] = new(Round(shaped.Body[i].X), Round(shaped.Body[i].Y));
      this.StrokePlain(pen, line, width, closed);
    }

    if (shaped.Points.Count == 0)
      return;

    shaped.Flat.Clear();
    shaped.FlatTypes.Clear();
    shaped.Counts.Clear();
    BezierFlattener.Flatten(CollectionsMarshal.AsSpan(shaped.Points), CollectionsMarshal.AsSpan(shaped.Types), Affine.Identity, BezierFlattener.DefaultFlatness, shaped.Flat, shaped.FlatTypes);
    var device = this.Buffer(shaped.Flat.Count);
    for (var i = 0; i < device.Length; ++i) {
      device[i] = new(Round(shaped.Flat[i].X), Round(shaped.Flat[i].Y));
      if (GraphicsPath.Kind(shaped.FlatTypes[i]) == PathPointType.Start)
        shaped.Counts.Add(0);
      ++shaped.Counts[^1];
    }

    _surface.FillPath(pen.Ink, device, CollectionsMarshal.AsSpan(shaped.Counts), FillMode.Winding);
  }
}
