using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A column per series as wide as its share of everything, divided from the top by the shares of its points
/// (<see cref="ChartType.Mosaic"/> and <see cref="ChartType.Marimekko"/>), so every area is in proportion. Points
/// of the same index share a colour; the column's name is below it.
/// </summary>
public sealed class MosaicRenderer : ShapeRenderer {
  /// <summary>The mosaic chart.</summary>
  public static MosaicRenderer Mosaic { get; } = new(ChartType.Mosaic);

  /// <summary>The Marimekko chart: the same.</summary>
  public static MosaicRenderer Marimekko { get; } = new(ChartType.Marimekko);

  private MosaicRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  protected override bool ColorsByPoint => true;

  /// <summary>The points of the first series: the others share their colours.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) {
    if (this.IsFirstOfItsKind(series))
      base.GetLegendItems(series, items);
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var all = context.Series;
    var totals = new double[all.Count];
    var total = 0d;
    for (var s = 0; s < all.Count; ++s) {
      for (var i = 0; i < all[s].Points.Count; ++i)
        totals[s] += RingRenderer.Size(context, all[s], i);
      total += totals[s];
    }

    if (total <= 0)
      return;

    var font = context.Chart!.Font;
    var line = context.MeasureText("0", font).Height;
    var bounds = context.Bounds;
    var plot = new Rectangle(bounds.X, bounds.Y, bounds.Width, Math.Max(1, bounds.Height - line - context.Scale(6)));
    context.PlotArea = plot;
    var x = (double)plot.X;
    for (var s = 0; s < all.Count; ++s) {
      if (totals[s] <= 0)
        continue;

      var series = all[s];
      int left = (int)Math.Round(x), right = (int)Math.Round(x += plot.Width * totals[s] / total);
      var y = (double)plot.Y;
      for (var i = 0; i < series.Points.Count; ++i) {
        var size = RingRenderer.Size(context, series, i);
        if (size <= 0)
          continue;

        int top = (int)Math.Round(y), bottom = (int)Math.Round(y += plot.Height * size / totals[s]);
        var box = new Rectangle(left, top, right - left, bottom - top);
        if (box.Width <= 0 || box.Height <= 0)
          continue;

        var color = this.ColorOf(series, i);
        shapes.Rectangle(s, i, box, color, series.BorderColor.IsEmpty ? context.Chart.BackColor : series.BorderColor, context.Scale(1));
        LabelInside(context, series, i, box, color, size / totals[s]);
      }

      if (right - left > context.Scale(16))
        shapes.Text(series.LegendText ?? series.Name, font, context.Theme.ControlText, new(left, plot.Bottom + context.Scale(4), right - left, line));
    }
  }
}
