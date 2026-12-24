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
      geometry.AddMarker(pixel, Rectangle.Empty, point.Color.IsEmpty ? series.EffectiveColor : point.Color, i);
      geometry.AddHit(new(pixel.X - hit, pixel.Y - hit, hit * 2, hit * 2), i);
      context.AddLabel(series, i, pixel);
    }
  }

  /// <inheritdoc/>
  public override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    foreach (var series in context.Series) {
      DrawLines(context, graphics, series, series.EffectiveColor, this.ChartType == ChartType.Spline);
      DrawMarkers(context, graphics, series);
    }
  }

  /// <summary>Draws the path runs of a series, as Catmull-Rom splines when <paramref name="smooth"/>.</summary>
  internal static void DrawLines(ChartRenderContext context, IGraphics graphics, ChartSeries series, Color color, bool smooth) {
    if (series.LineWidth <= 0)
      return;

    var width = context.Scale(series.LineWidth) + (context.Chart!.IsHighlighted(series) ? context.Scale(2) : 0);
    var geometry = series.Geometry;
    for (var r = 0; r < geometry.RunCount; ++r) {
      var run = geometry.Run(r);
      if (run.Length < 2)
        continue;

      if (!smooth || run.Length < 3) {
        graphics.DrawPolyline(color, run, width, series.Dash);
        continue;
      }

      for (var i = 0; i < run.Length - 1; ++i) {
        var p0 = run[Math.Max(0, i - 1)];
        var p1 = run[i];
        var p2 = run[i + 1];
        var p3 = run[Math.Min(run.Length - 1, i + 2)];
        var c1 = new Point(p1.X + (p2.X - p0.X) / 6, p1.Y + (p2.Y - p0.Y) / 6);
        var c2 = new Point(p2.X - (p3.X - p1.X) / 6, p2.Y - (p3.Y - p1.Y) / 6);
        graphics.DrawBezier(color, p1, c1, c2, p2, width, series.Dash);
      }
    }
  }
}
