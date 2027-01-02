using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The price in steps of <see cref="ChartSeriesOptions.BoxSize"/>, without a scale of time: a brick each time it has moved
/// by one (<see cref="ChartType.Renko"/>), or a column of crosses while it rises and of circles while it falls, the next one
/// after it turned by <see cref="ChartSeriesOptions.ReversalAmount"/> boxes (<see cref="ChartType.PointFigure"/>); or a line
/// for every new high or low, turning once it breaks <see cref="ChartSeriesOptions.LinesInBreak"/> lines (<see cref="ChartType.ThreeLineBreak"/>).
/// </summary>
public sealed class BrickRenderer : ShapeRenderer {
  /// <summary>Bricks.</summary>
  public static BrickRenderer Renko { get; } = new(ChartType.Renko);

  /// <summary>Crosses and circles.</summary>
  public static BrickRenderer PointFigure { get; } = new(ChartType.PointFigure);

  /// <summary>Lines of any height.</summary>
  public static BrickRenderer ThreeLineBreak { get; } = new(ChartType.ThreeLineBreak);

  private BrickRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  public override bool StartsFromZero => false;

  private int Build(ChartRenderContext context, double box) {
    var series = context.Series[0];
    if (this.ChartType == ChartType.Renko)
      return PriceMoves.Renko(context.Shapes, series, box);
    if (this.ChartType == ChartType.ThreeLineBreak)
      return PriceMoves.LineBreak(context.Shapes, series, series.OptionsOrDefault.LinesInBreak);

    var reversal = series.OptionsOrDefault.ReversalAmount;
    return PriceMoves.PointFigure(context.Shapes, series, box, reversal > 0 ? (int)Math.Clamp(Math.Round(reversal), 1, 1000) : 3);
  }

  /// <inheritdoc/>
  public override int GetCategoryCount(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    return context.Series.Count == 0 ? 0 : this.Build(context, PriceMoves.BoxOf(context.Series[0]));
  }

  /// <inheritdoc/>
  public override string? GetCategoryLabel(ChartRenderContext context, int slot) {
    ArgumentNullException.ThrowIfNull(context);
    return slot < context.Shapes.Order.Length ? NameOf(context, context.Series[0], context.Shapes.Order[slot]) : null;
  }

  /// <summary>Room for the whole boxes, half a box above and below the middles of the outermost.</summary>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    if (context.Series.Count == 0 || context.Series[0].YAxisType != axis)
      return;

    var box = PriceMoves.BoxOf(context.Series[0]);
    var count = this.Build(context, box);
    var pad = this.ChartType == ChartType.PointFigure ? box / 2 : 0;
    for (var k = 0; k < count; ++k) {
      var (from, to, _) = PriceMoves.At(context.Shapes, k);
      min = Math.Min(min, Math.Min(from, to) - pad);
      max = Math.Max(max, Math.Max(from, to) + pad);
    }

    if (count == 0)
      base.MeasureValues(context, axis, ref min, ref max);
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    var box = PriceMoves.BoxOf(series);
    var count = this.Build(context, box);
    var width = Math.Max(1, context.SlotSize);
    // With a colour of its own only for rising prices, those stand in outlines of the other one, as DataVisualization draws them.
    var outlined = !series.OptionsOrDefault.RisingColor.IsEmpty && series.OptionsOrDefault.FallingColor.IsEmpty;
    for (var k = 0; k < count; ++k) {
      var (from, to, point) = PriceMoves.At(shapes, k);
      var rising = to >= from;
      var color = FinancialRenderer.TrendColor(series, rising);
      var x = context.XToPixel(k);
      if (this.ChartType != ChartType.PointFigure) {
        var place = Box(context, Pixel(from), Pixel(to), x, width);
        if (outlined) {
          shapes.Rectangle(0, point, place, color, FinancialRenderer.TrendColor(series, false));
          continue;
        }

        // A falling brick is hollow: the way shows without the colour.
        shapes.Rectangle(0, point, place, rising ? color : Mix(context.Chart!.BackColor, color, 0.25), rising && width > 9 ? context.Chart!.BackColor : color);
        continue;
      }

      var boxes = (int)Math.Round(Math.Abs(to - from) / box);
      shapes.Hit(0, point, Box(context, Pixel(Math.Min(from, to) - box / 2), Pixel(Math.Max(from, to) + box / 2), x, width));
      for (var b = 0; b <= boxes; ++b) {
        var price = from + (rising ? b : -b) * box;
        int top = Pixel(price + box / 2), bottom = Pixel(price - box / 2);
        var cell = Box(context, top, bottom, x, series.OptionsOrDefault.ProportionalSymbols ? Math.Min(width, Math.Abs(bottom - top) * 1.1) : width);
        cell.Inflate(cell.Width > 6 ? -1 : 0, cell.Height > 6 ? -1 : 0);
        if (rising) {
          shapes.Line(0, -1, cell.Location, new(cell.Right, cell.Bottom), color, context.Scale(2));
          shapes.Line(0, -1, new(cell.Left, cell.Bottom), new(cell.Right, cell.Top), color, context.Scale(2));
        } else
          shapes.Ellipse(0, -1, cell, default, color, context.Scale(2));
      }
    }

    int Pixel(double price) => context.YToPixel(price, series.YAxisType);
  }
}
