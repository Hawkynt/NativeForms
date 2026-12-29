using System.Buffers;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>Paints and probes the shapes of annotations.</summary>
internal static class ShapePainter {
  public static Color LineColor(Chart chart, ChartAnnotation annotation) => annotation.LineColor.IsEmpty ? chart.Theme.ControlText : annotation.LineColor;

  /// <summary>The shadow, the surface and the line of a closed shape.</summary>
  public static void Paint(IGraphics g, Chart chart, ChartAnnotation annotation, ReadOnlySpan<Point> corners, Color? back = null, bool shadow = true, int lineWidth = -1) {
    if (corners.Length < 3)
      return;

    var fill = back ?? annotation.BackColor;
    var filled = fill.A > 0 || annotation.Surface is { Fills: true };
    if (filled && shadow && annotation.ShadowOffset != 0) {
      var moved = Moved(corners, chart.ScaledOffset(annotation.ShadowOffset));
      g.FillPolygon(annotation.ShadowColor, moved.AsSpan(0, corners.Length));
      ArrayPool<Point>.Shared.Return(moved);
    }

    if (annotation.BackHatchStyle != ChartHatchStyle.None)
      PointPainter.Hatch(g, corners, fill, annotation.BackHatchStyle, annotation.BackSecondaryColor);
    else if (filled)
      SurfacePainter.FillPolygon(g, corners, fill, annotation.BackGradientStyle, annotation.BackSecondaryColor);
    if (annotation.Surface?.Image is { } image)
      ImagePainter.FillPolygon(g, chart, corners, image.Name, image.Transparent ?? default, image.Wrap ?? default, image.Alignment ?? default);
    if (lineWidth < 0)
      lineWidth = annotation.LineWidth;
    if (lineWidth > 0)
      g.DrawPolygon(LineColor(chart, annotation), corners, chart.Scaled(lineWidth), Chart.ToDash(annotation.LineDashStyle));
  }

  /// <summary>A line with its shadow and what stands at its ends.</summary>
  public static void PaintLine(IGraphics g, Chart chart, ChartAnnotation annotation, ReadOnlySpan<Point> points, ChartLineCapStyle start, ChartLineCapStyle end) {
    if (points.Length < 2 || annotation.LineWidth <= 0)
      return;

    var width = chart.Scaled(annotation.LineWidth);
    if (annotation.ShadowOffset != 0) {
      var moved = Moved(points, chart.ScaledOffset(annotation.ShadowOffset));
      Draw(g, annotation.ShadowColor, moved.AsSpan(0, points.Length));
      ArrayPool<Point>.Shared.Return(moved);
    }

    Draw(g, LineColor(chart, annotation), points);

    void Draw(IGraphics g, Color color, ReadOnlySpan<Point> points) {
      g.DrawPolyline(color, points, width, Chart.ToDash(annotation.LineDashStyle));
      Cap(g, chart, color, points[0], points[1], start, annotation.LineWidth);
      Cap(g, chart, color, points[^1], points[^2], end, annotation.LineWidth);
    }
  }

  /// <summary>A line between two points.</summary>
  public static void PaintLine(IGraphics g, Chart chart, ChartAnnotation annotation, Point from, Point to, ChartLineCapStyle start, ChartLineCapStyle end)
    => PaintLine(g, chart, annotation, [from, to], start, end);

  private static void Cap(IGraphics g, Chart chart, Color color, Point at, Point next, ChartLineCapStyle style, int lineWidth) {
    if (style == ChartLineCapStyle.None)
      return;

    float dx = next.X - at.X, dy = next.Y - at.Y;
    var length = MathF.Sqrt(dx * dx + dy * dy);
    if (length <= 0)
      return;

    // A thin line's cap is three lines wide at least; a head under six pixels could not be told from the line.
    (dx, dy) = (dx / length, dy / length);
    float size = Math.Max(chart.Scaled(6), 3f * chart.Scaled(lineWidth)), half = size / 2;
    switch (style) {
      case ChartLineCapStyle.Arrow:
        g.FillPolygon(color, [at, At(size, half), At(size, -half)]);
        break;
      case ChartLineCapStyle.Diamond:
        g.FillPolygon(color, [At(half, 0), At(0, half), At(-half, 0), At(0, -half)]);
        break;
      case ChartLineCapStyle.Square:
        g.FillPolygon(color, [At(half, half), At(-half, half), At(-half, -half), At(half, -half)]);
        break;
      case ChartLineCapStyle.Round:
        g.FillEllipse(color, new((int)MathF.Round(at.X - half), (int)MathF.Round(at.Y - half), (int)MathF.Round(size), (int)MathF.Round(size)));
        break;
    }

    Point At(float along, float across) => Point.Round(new PointF(at.X + dx * along - dy * across, at.Y + dy * along + dx * across));
  }

  private static Point[] Moved(ReadOnlySpan<Point> points, int offset) {
    var moved = ArrayPool<Point>.Shared.Rent(points.Length);
    for (var i = 0; i < points.Length; ++i)
      moved[i] = new(points[i].X + offset, points[i].Y + offset);
    return moved;
  }

  /// <summary>The corners of an ellipse.</summary>
  public static Point[] Ellipse(Rectangle box, int corners = 72) {
    var points = new Point[corners];
    float x = box.Width / 2f, y = box.Height / 2f;
    for (var i = 0; i < points.Length; ++i)
      points[i] = Point.Round(new PointF(box.X + x + x * MathF.Cos(i * MathF.Tau / points.Length), box.Y + y + y * MathF.Sin(i * MathF.Tau / points.Length)));
    return points;
  }

  /// <summary>A rounded rectangle, its sides in ten steps each, so that a tip can stand on any of them.</summary>
  public static Point[] Rounded(Rectangle box, float radius) {
    const int side = 10, arc = 6;
    var points = new List<Point>(4 * (side + arc));
    ReadOnlySpan<PointF> centers = [new(box.Right - radius, box.Top + radius), new(box.Right - radius, box.Bottom - radius), new(box.Left + radius, box.Bottom - radius), new(box.Left + radius, box.Top + radius)];
    for (var corner = 0; corner < 4; ++corner) {
      PointF first = At(centers[corner], corner - 1, 0), last = At(centers[(corner + 3) % 4], corner - 1, 0);
      for (var i = 0; i < side; ++i)
        points.Add(Point.Round(new PointF(last.X + (first.X - last.X) * i / side, last.Y + (first.Y - last.Y) * i / side)));
      for (var i = 0; i < arc; ++i)
        points.Add(Point.Round(At(centers[corner], corner - 1, i / (float)arc)));
    }

    return [.. points];

    PointF At(PointF center, int quarter, float share) => new(center.X + radius * MathF.Cos((quarter + share) * MathF.PI / 2), center.Y + radius * MathF.Sin((quarter + share) * MathF.PI / 2));
  }

  /// <summary>Whether a point is inside a closed shape.</summary>
  public static bool Inside(ReadOnlySpan<Point> corners, Point at) {
    var inside = false;
    for (int i = 0, last = corners.Length - 1; i < corners.Length; last = i++) {
      Point a = corners[i], b = corners[last];
      if (a.Y > at.Y != b.Y > at.Y && at.X < (long)(b.X - a.X) * (at.Y - a.Y) / (double)(b.Y - a.Y) + a.X)
        inside = !inside;
    }

    return inside;
  }

  /// <summary>Whether a point is no further than <paramref name="reach"/> pixels from a line.</summary>
  public static bool Near(ReadOnlySpan<Point> points, Point at, int reach) {
    for (var i = 1; i < points.Length; ++i) {
      double dx = points[i].X - points[i - 1].X, dy = points[i].Y - points[i - 1].Y, x = at.X - points[i - 1].X, y = at.Y - points[i - 1].Y;
      var length = dx * dx + dy * dy;
      var share = length == 0 ? 0 : Math.Clamp((x * dx + y * dy) / length, 0, 1);
      (x, y) = (x - share * dx, y - share * dy);
      if (x * x + y * y <= (double)reach * reach)
        return true;
    }

    return false;
  }
}

/// <summary>The shapes of callouts, as DataVisualization's CalloutAnnotation builds them (THIRD-PARTY-NOTICE.DataVisualization.txt).</summary>
internal static class CalloutShapes {
  /// <summary>The corners of a cloud as curves of four points each.</summary>
  private static ReadOnlySpan<float> CloudCurves => [
    1689.5f, 1998.6f, 1581.8f, 2009.4f, 1500, 2098.1f, 1500, 2204,
    1500, 2204, 1499.9f, 2277.2f, 1539.8f, 2345.1f, 1604.4f, 2382.1f,
    1603.3f, 2379.7f, 1566.6f, 2417.8f, 1546.2f, 2468.1f, 1546.2f, 2520.1f,
    1546.2f, 2520.1f, 1546.2f, 2633.7f, 1641.1f, 2725.7f, 1758.1f, 2725.7f,
    1758.1f, 2725.7f, 1766.3f, 2725.6f, 1774.6f, 2725.2f, 1782.8f, 2724.2f,
    1781.7f, 2725.6f, 1848.5f, 2839.4f, 1972.8f, 2909.7f, 2107.3f, 2909.7f,
    2107.3f, 2909.7f, 2175.4f, 2909.7f, 2242.3f, 2891.6f, 2300.6f, 2857.4f,
    2300, 2857.6f, 2360.9f, 2946.5f, 2463.3f, 2999.7f, 2572.9f, 2999.7f,
    2572.9f, 2999.7f, 2717.5f, 2999.7f, 2845.2f, 2907.4f, 2887.1f, 2772.5f,
    2887.4f, 2774.3f, 2932.1f, 2801.4f, 2983.6f, 2815.7f, 3036.3f, 2815.7f,
    3036.3f, 2815.7f, 3190.7f, 2815.7f, 3316.3f, 2694.8f, 3317.5f, 2544.8f,
    3317, 2544.1f, 3479.2f, 2521.5f, 3599.7f, 2386.5f, 3599.7f, 2227.2f,
    3599.7f, 2227.2f, 3599.7f, 2156.7f, 3575.7f, 2088.1f, 3531.6f, 2032.2f,
    3530.9f, 2032, 3544.7f, 2000.6f, 3551.9f, 1966.7f, 3551.9f, 1932.5f,
    3551.9f, 1932.5f, 3551.9f, 1818.6f, 3473.5f, 1718.8f, 3360.7f, 1688.8f,
    3361.6f, 1688.3f, 3341.4f, 1579.3f, 3243.5f, 1500, 3129.3f, 1500,
    3129.3f, 1500, 3059.8f, 1499.9f, 2994, 1529.6f, 2949.1f, 1580.9f,
    2949.5f, 1581.3f, 2909.4f, 1530, 2847, 1500, 2780.8f, 1500,
    2780.8f, 1500, 2700.4f, 1499.9f, 2626.8f, 1544.2f, 2590.9f, 1614.2f,
    2591.7f, 1617.6f, 2543.2f, 1571.1f, 2477.9f, 1545.1f, 2409.8f, 1545.1f,
    2409.8f, 1545.1f, 2313.9f, 1545.1f, 2225.9f, 1596.6f, 2180.8f, 1679,
    2180.1f, 1680.7f, 2129.7f, 1652, 2072.4f, 1636.9f, 2014.1f, 1636.9f,
    2014.1f, 1636.9f, 1832.8f, 1636.9f, 1685.9f, 1779.8f, 1685.9f, 1956,
    1685.9f, 1956, 1685.8f, 1970.4f, 1686.9f, 1984.8f, 1688.8f, 1999,
  ];

  /// <summary>The folds inside the cloud.</summary>
  private static ReadOnlySpan<float> FoldCurves => [
    1604.4f, 2382.1f, 1636.8f, 2400.6f, 1673.6f, 2410.3f, 1711.2f, 2410.3f,
    1711.2f, 2410.3f, 1716.6f, 2410.3f, 1722.2f, 2410.2f, 1727.6f, 2409.8f,
    1782.8f, 2724.2f, 1801.3f, 2722.2f, 1819.4f, 2717.7f, 1836.7f, 2711,
    2267.6f, 2797.2f, 2276.1f, 2818.4f, 2287, 2838.7f, 2300, 2857.6f,
    2887.1f, 2772.5f, 2893.8f, 2750.9f, 2898.1f, 2728.7f, 2900, 2706.3f,
    3460.5f, 2124.9f, 3491, 2099.7f, 3515, 2067.8f, 3530.9f, 2032,
    3365.3f, 1732.2f, 3365.3f, 1731.1f, 3365.4f, 1730.1f, 3365.4f, 1729,
    3365.4f, 1729, 3365.4f, 1715.3f, 3364.1f, 1701.7f, 3361.6f, 1688.3f,
    2949.1f, 1580.9f, 2934.4f, 1597.8f, 2922.3f, 1616.6f, 2913.1f, 1636.9f,
    2590.9f, 1614.2f, 2583.1f, 1629.6f, 2577.2f, 1645.8f, 2573.4f, 1662.5f,
    2243.3f, 1727.5f, 2224.2f, 1709.4f, 2203, 1693.8f, 2180.1f, 1680.7f,
    1688.8f, 1999, 1691.1f, 2015.7f, 1694.8f, 2032.2f, 1699.9f, 2048.3f,
  ];

  private const int Steps = 8;

  // The cloud is drawn in the square from 1500 to 3000 or 3600.
  private static Point InCloud(PointF at, Rectangle box) => new(box.X + (int)MathF.Round((at.X - 1500) * box.Width / 2100), box.Y + (int)MathF.Round((at.Y - 1500) * box.Height / 1500));

  public static PointF Bezier(PointF a, PointF b, PointF c, PointF d, float share) {
    var rest = 1 - share;
    float first = rest * rest * rest, second = 3 * rest * rest * share, third = 3 * rest * share * share, last = share * share * share;
    return new(a.X * first + b.X * second + c.X * third + d.X * last, a.Y * first + b.Y * second + c.Y * third + d.Y * last);
  }

  private static PointF Curve(ReadOnlySpan<float> curve, float share) => Bezier(new(curve[0], curve[1]), new(curve[2], curve[3]), new(curve[4], curve[5]), new(curve[6], curve[7]), share);

  /// <summary>A cloud that fills a box.</summary>
  public static Point[] Cloud(Rectangle box) {
    var curves = CloudCurves;
    var points = new Point[curves.Length / 8 * Steps];
    for (var i = 0; i < points.Length; ++i)
      points[i] = InCloud(Curve(curves.Slice(i / Steps * 8, 8), i % Steps / (float)Steps), box);
    return points;
  }

  /// <summary>Draws the folds of the cloud.</summary>
  public static void PaintFolds(IGraphics g, Rectangle box, Color color, int width) {
    if (width <= 0)
      return;

    Span<Point> line = stackalloc Point[Steps + 1];
    for (var curves = FoldCurves; !curves.IsEmpty; curves = curves[8..]) {
      for (var i = 0; i <= Steps; ++i)
        line[i] = InCloud(Curve(curves[..8], i / (float)Steps), box);
      g.DrawPolyline(color, line, width);
    }
  }

  /// <summary>Three bubbles that grow from the anchor to the cloud.</summary>
  public static void Bubbles(List<Point[]> shapes, Rectangle box, Point anchor) {
    float x = box.X + box.Width / 2f, y = box.Y + box.Height / 2f, dx = anchor.X - x, dy = anchor.Y - y;

    // Where the way to the anchor leaves the box.
    var share = Math.Min(dx == 0 ? 1 : box.Width / 2f / Math.Abs(dx), dy == 0 ? 1 : box.Height / 2f / Math.Abs(dy));
    (dx, dy) = (dx * (1 - share), dy * (1 - share));
    float width = box.Width / 10f, height = box.Height / 10f;
    var at = new PointF(anchor.X, anchor.Y);
    for (var i = 0; i < 3; ++i) {
      shapes.Add(ShapePainter.Ellipse(Rectangle.Round(new RectangleF(at.X - width / 2, at.Y - height / 2, width, height))));
      (width, height) = (width * 1.5f, height * 1.5f);
      at = new(at.X - dx / 3 - i * dx / 10, at.Y - dy / 3 - i * dy / 10);
    }
  }

  /// <summary>The sides of a box that run to the anchor.</summary>
  public static void Sides(List<Point[]> shapes, Rectangle box, Point anchor) {
    if (anchor.Y < box.Top)
      shapes.Add([box.Location, new(box.Right, box.Top), anchor]);
    else if (anchor.Y > box.Bottom)
      shapes.Add([new(box.Left, box.Bottom), new(box.Right, box.Bottom), anchor]);
    if (anchor.X < box.Left)
      shapes.Add([new(box.Left, box.Bottom), box.Location, anchor]);
    else if (anchor.X > box.Right)
      shapes.Add([new(box.Right, box.Bottom), new(box.Right, box.Top), anchor]);
  }

  /// <summary>A box with a tip at the anchor: from the middle of a side, or from a corner.</summary>
  public static Point[] Tip(Rectangle box, Point anchor) {
    int size = Math.Min(box.Width, box.Height) / 4, x = box.X + box.Width / 2, y = box.Y + box.Height / 2;
    Point topLeft = box.Location, topRight = new(box.Right, box.Top), bottomRight = new(box.Right, box.Bottom), bottomLeft = new(box.Left, box.Bottom);
    return (anchor.X < box.Left ? 0 : anchor.X > box.Right ? 2 : 1, anchor.Y < box.Top ? 0 : anchor.Y > box.Bottom ? 2 : 1) switch {
      (0, 0) => [anchor, new(box.Left + size, box.Top), topRight, bottomRight, bottomLeft, new(box.Left, box.Top + size)],
      (1, 0) => [topLeft, new(x - size, box.Top), anchor, new(x + size, box.Top), topRight, bottomRight, bottomLeft],
      (2, 0) => [topLeft, new(box.Right - size, box.Top), anchor, new(box.Right, box.Top + size), bottomRight, bottomLeft],
      (2, 1) => [topLeft, topRight, new(box.Right, y - size), anchor, new(box.Right, y + size), bottomRight, bottomLeft],
      (2, 2) => [topLeft, topRight, new(box.Right, box.Bottom - size), anchor, new(box.Right - size, box.Bottom), bottomLeft],
      (1, 2) => [topLeft, topRight, bottomRight, new(x + size, box.Bottom), anchor, new(x - size, box.Bottom), bottomLeft],
      (0, 2) => [topLeft, topRight, bottomRight, new(box.Left + size, box.Bottom), anchor, new(box.Left, box.Bottom - size)],
      _ => [topLeft, topRight, bottomRight, bottomLeft, new(box.Left, y + size), anchor, new(box.Left, y - size)],
    };
  }
}
