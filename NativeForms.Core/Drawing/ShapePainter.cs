using System.Buffers;
using System.Drawing;
using System.Numerics;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// Paints the shapes of <see cref="ShapeBox"/> the platform does not draw by itself: as pixels at the resolution of the
/// surface, which fill a rectangle. What it works with is reused, one set for each thread with a window.
/// </summary>
internal sealed class ShapePainter {
  [ThreadStatic]
  private static ShapePainter? _current;

  internal static ShapePainter Current => _current ??= new();

  private readonly Contours _lines = new();
  private readonly Contours _outline = new();
  private readonly Contours _pieces = new();
  private readonly ScanConverter _inside = new();
  private readonly ScanConverter _along = new();
  private readonly int[] _ramp = new int[GradientFill.RampSize + 1];
  private readonly ScaledGraphics _moved = new();

  /// <summary>The surface with its origin somewhere else, until it is asked for again.</summary>
  internal IGraphics Moved(IGraphics g, int x, int y) => _moved.Bind(g, x, y, 1, 1);

  internal void Paint(IGraphics g, ShapeBox shape, Size size) {
    var scale = g.DeviceScale is var s && s > 0 && !double.IsInfinity(s) ? s : 1;
    var nonZero = shape.WriteLines(_lines, size, scale);
    shape.WriteOutline(_lines, _outline, _pieces, scale);

    var inner = _lines.Bounds;
    var all = _outline.Count == 0 ? inner : RectangleF.Union(inner, _outline.Bounds);
    var (left, top) = ((int)Math.Floor(Math.Max(0, all.Left)), (int)Math.Floor(Math.Max(0, all.Top)));
    var (right, bottom) = ((int)Math.Ceiling(Math.Min(size.Width, all.Right)), (int)Math.Ceiling(Math.Min(size.Height, all.Bottom)));
    if (right <= left || bottom <= top)
      return;

    var (width, height) = ((int)Math.Ceiling((right - left) * scale), (int)Math.Ceiling((bottom - top) * scale));
    _lines.Map(1, 1, -left, -top);
    _outline.Map(1, 1, -left, -top);
    inner.Offset(-left, -top);

    var pixels = ArrayPool<int>.Shared.Rent(width * height);
    var covered = ArrayPool<float>.Shared.Rent(width * 2);
    try {
      pixels.AsSpan(0, width * height).Clear();
      this.Fill(pixels, covered.AsSpan(0, width), shape, inner, nonZero, scale, height);
      this.Outline(pixels, covered.AsSpan(0, width), shape.StrokeColor.ToArgb(), scale, height);
      ReadOnlySpan<Point> corners = [new(left, top), new(right, top), new(right, bottom), new(left, bottom)];
      ReadOnlySpan<int> figure = [4];
      var place = Matrix3x2.CreateScale((float)(1 / scale)) * Matrix3x2.CreateTranslation(left, top);
      g.FillPath(new PixelPattern(pixels.AsSpan(0, width * height), width, height, place, PatternWrap.Clamp), corners, figure);
    } finally {
      ArrayPool<int>.Shared.Return(pixels);
      ArrayPool<float>.Shared.Return(covered);
    }
  }

  private void Fill(Span<int> pixels, Span<float> covered, ShapeBox shape, RectangleF bounds, bool nonZero, double scale, int height) {
    var colour = shape.FillColor.ToArgb();
    var measure = default(GradientFill.Measure);
    if (shape.Fill is { } gradient) {
      gradient.WriteRamp(_ramp);
      measure = gradient.MeasureIn(bounds);
    } else if (shape.FillColor.A == 0)
      return;
    else
      gradient = null;

    _inside.Begin(_lines, nonZero, scale, covered.Length);
    for (var y = 0; y < height; ++y) {
      if (!_inside.Row(y, covered))
        continue;

      var row = pixels.Slice(y * covered.Length, covered.Length);
      for (var x = 0; x < row.Length; ++x)
        if (covered[x] > 0)
          row[x] = Faded(gradient is null ? colour : _ramp[gradient.Step(measure.At((x + 0.5) / scale, (y + 0.5) / scale))], covered[x]);
    }
  }

  private void Outline(Span<int> pixels, Span<float> covered, int colour, double scale, int height) {
    if (_outline.Count == 0)
      return;

    _along.Begin(_outline, true, scale, covered.Length);
    for (var y = 0; y < height; ++y) {
      if (!_along.Row(y, covered))
        continue;

      var row = pixels.Slice(y * covered.Length, covered.Length);
      for (var x = 0; x < row.Length; ++x)
        if (covered[x] > 0)
          row[x] = Over(Faded(colour, covered[x]), row[x]);
    }
  }

  private static int Faded(int argb, float part) => part >= 1 ? argb : (argb & 0xFFFFFF) | ((int)(((uint)argb >> 24) * part + 0.5f) << 24);

  /// <summary>One colour over another, both with straight alpha.</summary>
  private static int Over(int top, int bottom) {
    var (a, b) = ((int)((uint)top >> 24), (int)((uint)bottom >> 24));
    if (a == 255 || b == 0)
      return top;
    if (a == 0)
      return bottom;

    var rest = b * (255 - a) / 255f;
    var sum = a + rest;
    return ((int)(sum + 0.5f) << 24) | (Mix(16) << 16) | (Mix(8) << 8) | Mix(0);

    int Mix(int shift) => Math.Min(255, (int)((((top >> shift & 255) * a) + ((bottom >> shift & 255) * rest)) / sum + 0.5f));
  }
}
