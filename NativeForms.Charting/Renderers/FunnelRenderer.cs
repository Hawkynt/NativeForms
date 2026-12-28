using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Stages on top of each other: a <see cref="ChartType.Funnel"/> is as wide as the values, each stage narrowing to the
/// next, a <see cref="ChartType.Pyramid"/> is a triangle cut into layers as high as the values. Names stand on the left.
/// </summary>
public sealed class FunnelRenderer : ShapeRenderer {
  /// <summary>The funnel.</summary>
  public static FunnelRenderer Funnel { get; } = new(ChartType.Funnel);

  /// <summary>The pyramid.</summary>
  public static FunnelRenderer Pyramid { get; } = new(ChartType.Pyramid);

  private FunnelRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  protected override bool ColorsByPoint => true;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    var points = series.Points.Items;
    var font = context.Chart!.Font;
    double total = 0, most = 0;
    int stages = 0, names = 0;
    for (var i = 0; i < points.Count; ++i) {
      if (!IsShown(points[i]) || points[i].Y < 0)
        continue;

      ++stages;
      total += points[i].Y;
      most = Math.Max(most, points[i].Y);
      names = Math.Max(names, context.MeasureText(NameOf(context, series, i), font).Width);
    }

    if (total <= 0)
      return;

    var bounds = context.Bounds;
    names = Math.Min(names, bounds.Width / 3);
    var gap = context.Scale(2);
    var plot = new Rectangle(bounds.X + names + context.Scale(8), bounds.Y, Math.Max(1, bounds.Width - names - context.Scale(8) - 2), Math.Max(1, bounds.Height - 1));
    context.PlotArea = plot;
    var isFunnel = this.ChartType == ChartType.Funnel;
    var middle = plot.X + plot.Width / 2;
    var used = 0d;
    for (var i = 0; i < points.Count; ++i) {
      if (!IsShown(points[i]) || points[i].Y < 0)
        continue;

      var share = isFunnel ? 1.0 / stages : points[i].Y / total;
      int top = plot.Y + (int)Math.Round(plot.Height * used), bottom = plot.Y + (int)Math.Round(plot.Height * (used + share));
      double wide = used, narrow = used + share;
      if (isFunnel) {
        wide = points[i].Y / most;
        narrow = Next(points, i) / most;
        if (series.OptionsOrDefault is { NeckWidth: >= 0 } options)
          (wide, narrow) = Neck(wide, used, used + share, options.NeckWidth, 1 - options.NeckHeight);
      }

      used += share;
      bottom = Math.Max(top + 1, used < 1 - 1e-9 ? bottom - gap : bottom);
      // The gap is cut out of the layer, so the slanted sides stay one line.
      if (!isFunnel)
        narrow = (bottom - plot.Y) / (double)plot.Height;
      int upper = (int)Math.Round(plot.Width * wide / 2), lower = (int)Math.Round(plot.Width * narrow / 2);
      var color = this.ColorOf(series, i);
      shapes.Vertex(new(middle - upper, top));
      shapes.Vertex(new(middle + upper, top));
      shapes.Vertex(new(middle + lower, bottom));
      shapes.Vertex(new(middle - lower, bottom));
      shapes.EndPolygon(0, i, color, series.BorderColor);

      var line = context.MeasureText("0", font).Height;
      if (bottom - top >= line * 2 / 3)
        shapes.Text(NameOf(context, series, i), font, context.Theme.ControlText, new(bounds.X, (top + bottom - line) / 2, names, line), Drawing.ContentAlignment.MiddleRight);
      if (!WantsLabel(context, series, points[i]))
        continue;

      var text = context.Chart.FormatLabel(series, i, points[i].Y / (isFunnel ? most : total));
      var room = (upper + lower) / 2;
      if (TextInside(context, text, series.Geometry.LabelFont, color, new(middle - room, top, room * 2, bottom - top), series.LabelForeColor))
        continue;

      var size = context.MeasureText(text, series.Geometry.LabelFont);
      var beside = new Rectangle(middle + Math.Max(upper, lower) + context.Scale(4), (top + bottom - size.Height) / 2, size.Width, size.Height);
      if (beside.Right <= bounds.Right && bottom - top >= size.Height * 2 / 3)
        shapes.Text(text, series.Geometry.LabelFont, LabelInk(context, series), beside);
    }
  }

  /// <summary>
  /// The shares of the plot's width a stage begins and ends with above a neck: as wide as its value, less the further
  /// down it stands; from <paramref name="start"/> on the neck.
  /// </summary>
  private static (double Wide, double Narrow) Neck(double value, double from, double to, double neck, double start) {
    return (At(from), At(to));

    double At(double height) => height >= start - 1e-9 ? neck : value * (1 - height / start * (1 - neck));
  }

  /// <summary>The value the stage after <paramref name="index"/> starts with; the last stage keeps its own.</summary>
  private static double Next(List<ChartPoint> points, int index) {
    for (var i = index + 1; i < points.Count; ++i)
      if (IsShown(points[i]) && points[i].Y >= 0)
        return points[i].Y;
    return points[index].Y;
  }
}
