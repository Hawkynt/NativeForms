using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The price as one line that only turns when it has gone back by <see cref="ChartSeriesOptions.ReversalAmount"/> percent
/// (<see cref="ChartType.Kagi"/>). Above the last high it is thick and in the rising colour (yang), below the last low thin
/// and in the falling one (yin), so it reads without colour too. Time has no scale: each stretch takes a slot.
/// </summary>
public sealed class KagiRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static KagiRenderer Kagi { get; } = new();

  private KagiRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Kagi;

  /// <inheritdoc/>
  public override bool IsCategorical => true;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  public override bool StartsFromZero => false;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Line;

  private static int Build(ChartRenderContext context) {
    var percent = context.Series[0].OptionsOrDefault.ReversalAmount;
    return PriceMoves.Kagi(context.Shapes, context.Series[0], percent > 0 ? percent : 4);
  }

  /// <inheritdoc/>
  public override int GetCategoryCount(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    return context.Series.Count == 0 ? 0 : Build(context);
  }

  /// <inheritdoc/>
  public override string? GetCategoryLabel(ChartRenderContext context, int slot) {
    ArgumentNullException.ThrowIfNull(context);
    return slot < context.Shapes.Order.Length ? NameOf(context, context.Series[0], context.Shapes.Order[slot]) : null;
  }

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    if (context.Series.Count == 0 || context.Series[0].YAxisType != axis)
      return;

    var count = Build(context);
    for (var k = 0; k < count; ++k) {
      var (from, to, _) = PriceMoves.At(context.Shapes, k);
      min = Math.Min(min, Math.Min(from, to));
      max = Math.Max(max, Math.Max(from, to));
    }
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    var count = Build(context);
    double shoulder = double.PositiveInfinity, waist = double.NegativeInfinity;
    var yang = count > 0 && PriceMoves.At(shapes, 0) is var first && first.To >= first.From;
    for (var k = 0; k < count; ++k) {
      var (from, to, point) = PriceMoves.At(shapes, k);
      var x = context.XToPixel(k);
      var at = from;
      if (yang ? to < waist : to > shoulder) {
        // Breaking the last low or high changes the line where it happens.
        at = yang ? waist : shoulder;
        Piece(x, from, at);
        yang = !yang;
      }

      Piece(x, at, to);
      shapes.Hit(0, point, Box(context, Pixel(from), Pixel(to), x, Math.Max(4, context.SlotSize * 0.6)), At(context, Pixel(to), x));
      if (k + 1 < count)
        shapes.Line(0, -1, At(context, Pixel(to), x), At(context, Pixel(to), context.XToPixel(k + 1)), Color(), Width());
      if (to >= from)
        (shoulder, waist) = (to, k == 0 ? from : waist);
      else
        (waist, shoulder) = (to, k == 0 ? from : shoulder);

      void Piece(int across, double start, double end) {
        if (start != end)
          shapes.Line(0, -1, At(context, Pixel(start), across), At(context, Pixel(end), across), Color(), Width());
      }
    }

    int Pixel(double price) => context.YToPixel(price, series.YAxisType);

    Color Color() => yang ? FinancialRenderer.RisingColor : FinancialRenderer.FallingColor;

    int Width() => yang ? context.Scale(3) : Math.Max(1, context.Scale(1));
  }
}
