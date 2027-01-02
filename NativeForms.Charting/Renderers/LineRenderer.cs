using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>Lines through the points: straight (<see cref="ChartType.Line"/>), smoothed (<see cref="ChartType.Spline"/>) or in steps (<see cref="ChartType.Step"/>).</summary>
public sealed class LineRenderer : ChartRenderer {
  /// <summary>Straight lines.</summary>
  public static LineRenderer Line { get; } = new(ChartType.Line);

  /// <summary>Smoothed lines through every point.</summary>
  public static LineRenderer Spline { get; } = new(ChartType.Spline);

  /// <summary>Horizontal then vertical steps.</summary>
  public static LineRenderer Step { get; } = new(ChartType.Step);

  private LineRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  /// <inheritdoc/>
  public override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    foreach (var series in context.Series)
      LayoutPoints(context, series, this.ChartType == ChartType.Step);
  }

  /// <summary>One path run per stretch of non-empty points, a marker, a hit box and a label per point.</summary>
  internal static void LayoutPoints(ChartRenderContext context, ChartSeries series, bool steps) {
    var geometry = series.Geometry;
    var hit = Math.Max(context.Scale(series.MarkerSize), context.Scale(8)) / 2 + context.Scale(2);
    var open = false;
    var previous = Point.Empty;
    var points = series.Points.Items;
    for (var i = 0; i < points.Count; ++i) {
      var point = points[i];
      if (point.IsEmpty || !double.IsFinite(point.Y)) {
        open = false;
        continue;
      }

      var pixel = context.ToPixel(context.PlotX(series, i), point.Y, series.YAxisType);
      if (!open) {
        geometry.BeginRun();
        open = true;
      } else if (steps)
        geometry.AddPath(context.IsHorizontal ? new(previous.X, pixel.Y) : new(pixel.X, previous.Y));

      geometry.AddPath(pixel);
      previous = pixel;
      geometry.AddMarker(pixel, Rectangle.Empty, series.ColorOf(i), i);
      geometry.AddHit(new(pixel.X - hit, pixel.Y - hit, hit * 2, hit * 2), i);
      context.AddLabel(series, i, pixel);
    }

    series.Look?.Empty?.Layout(context, series, steps, true);
  }

  /// <inheritdoc/>
  public override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    foreach (var series in context.Series) {
      DrawLines(context, graphics, series, series.EffectiveColor, this.ChartType == ChartType.Spline, true);
      series.Look?.Empty?.Render(context, graphics, series, this.ChartType == ChartType.Spline);
      DrawMarkers(context, graphics, series);
    }
  }

  /// <summary>Draws the path runs of a series, as Catmull-Rom splines when <paramref name="smooth"/>.</summary>
  internal static void DrawLines(ChartRenderContext context, IGraphics graphics, ChartSeries series, Color color, bool smooth, bool shadow = false) {
    if (series.LineWidth <= 0)
      return;

    var width = context.Scale(series.LineWidth) + (context.Chart!.IsHighlighted(series) ? context.Scale(2) : 0);
    var geometry = series.Geometry;
    for (var r = 0; r < geometry.RunCount; ++r) {
      var run = geometry.Run(r);
      if (run.Length < 2)
        continue;

      if (shadow && series.ShadowOffset != 0 && context.Scene is null) {
        var offset = Math.Sign(series.ShadowOffset) * context.Scale(Math.Abs(series.ShadowOffset));
        if (smooth && run.Length > 2)
          Curve(graphics, run, series.OptionsOrDefault.LineTension, series.ShadowColor, width, series.Dash, offset);
        else
          PointPainter.Shadow(graphics, context, run, series, false);
      }

      if (smooth && run.Length > 2)
        Curve(graphics, run, series.OptionsOrDefault.LineTension, color, width, series.Dash, 0);
      else
        graphics.DrawPolyline(color, run, width, series.Dash);
    }
  }

  /// <summary>A smooth line through every point of a run, moved to the right and down by <paramref name="offset"/>.</summary>
  internal static void Curve(IGraphics graphics, ReadOnlySpan<Point> run, double tension, Color color, int width, DashStyle dash, int offset) {
    var swing = tension / 3;
    for (var i = 0; i < run.Length - 1; ++i) {
      var p0 = run[Math.Max(0, i - 1)];
      var p1 = run[i];
      var p2 = run[i + 1];
      var p3 = run[Math.Min(run.Length - 1, i + 2)];
      var c1 = new Point(p1.X + Swing(p2.X - p0.X, swing) + offset, p1.Y + Swing(p2.Y - p0.Y, swing) + offset);
      var c2 = new Point(p2.X - Swing(p3.X - p1.X, swing) + offset, p2.Y - Swing(p3.Y - p1.Y, swing) + offset);
      graphics.DrawBezier(color, new(p1.X + offset, p1.Y + offset), c1, c2, new(p2.X + offset, p2.Y + offset), width, dash);
    }
  }

  /// <summary>The curve of <see cref="Curve"/> as points close to each other, for the outline of a filled shape.</summary>
  internal static Point[] Smooth(ReadOnlySpan<Point> run, double tension) {
    const int steps = 12;
    if (run.Length < 3)
      return run.ToArray();

    var swing = tension / 3;
    var points = new Point[(run.Length - 1) * steps + 1];
    points[0] = run[0];
    for (var i = 0; i < run.Length - 1; ++i) {
      Point p0 = run[Math.Max(0, i - 1)], p1 = run[i], p2 = run[i + 1], p3 = run[Math.Min(run.Length - 1, i + 2)];
      for (var k = 1; k <= steps; ++k) {
        var t = k / (double)steps;
        points[i * steps + k] = new(
          At(p1.X, p1.X + Swing(p2.X - p0.X, swing), p2.X - Swing(p3.X - p1.X, swing), p2.X, t),
          At(p1.Y, p1.Y + Swing(p2.Y - p0.Y, swing), p2.Y - Swing(p3.Y - p1.Y, swing), p2.Y, t));
      }
    }

    return points;

    static int At(int a, int b, int c, int d, double t) {
      var u = 1 - t;
      return (int)Math.Round(a * u * u * u + 3 * b * u * u * t + 3 * c * u * t * t + d * t * t * t);
    }
  }

  /// <summary>How far a control point of a spline lies from its point.</summary>
  private static int Swing(int distance, double tension) => (int)Math.Round(distance * tension, 6);
}
