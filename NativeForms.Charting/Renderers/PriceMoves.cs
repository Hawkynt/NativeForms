namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The moves of a price as the charts that leave time out draw them, one per slot of the category axis: from and to a
/// price, and the point that began it.
/// </summary>
/// <remarks>They live in the scratch buffers of the area's <see cref="ChartShapes"/>, as the axes ask for their number before the layout.</remarks>
internal static class PriceMoves {
  /// <summary>No chart gets more bricks: a tiny box size must not reserve the memory.</summary>
  private const int _Limit = 4096;

  /// <summary>The price of a point: the value the series picks, else the closing one, the fourth, or its only one.</summary>
  public static double PriceOf(ChartSeries series, ChartPoint point)
    => series.OptionsOrDefault.UsedYValue is >= 0 and var used ? point.Value(used, double.NaN) : point.Value(3, point.Y);

  /// <summary>The prices a point and figure chart follows up and down.</summary>
  private static (double High, double Low) PricesOf(ChartSeries series, ChartPoint point) {
    var options = series.OptionsOrDefault;
    var price = PriceOf(series, point);
    return (options.UsedHighValue >= 0 ? point.Value(options.UsedHighValue, double.NaN) : price, options.UsedLowValue >= 0 ? point.Value(options.UsedLowValue, double.NaN) : price);
  }

  public static (double From, double To, int Point) At(ChartShapes shapes, int index) => (shapes.Values[index * 2], shapes.Values[index * 2 + 1], shapes.Order[index]);

  private static void Add(ChartShapes shapes, ref int count, double from, double to, int point) {
    if (shapes.Order.Length <= count) {
      var order = shapes.Order;
      Array.Resize(ref order, Math.Max(64, order.Length * 2));
      shapes.Order = order;
    }

    if (shapes.Values.Length < count * 2 + 2) {
      var values = shapes.Values;
      Array.Resize(ref values, Math.Max(128, values.Length * 2));
      shapes.Values = values;
    }

    (shapes.Values[count * 2], shapes.Values[count * 2 + 1], shapes.Order[count]) = (from, to, point);
    ++count;
  }

  /// <summary>A line that turns once the price has gone back by <paramref name="percent"/>.</summary>
  public static int Kagi(ChartShapes shapes, ChartSeries series, double percent) {
    var count = 0;
    double from = double.NaN, extreme = 0;
    var start = 0;
    for (var i = 0; i < series.Points.Count && count < _Limit; ++i) {
      if (!ShapeRenderer.Shown(series.Points.Items[i]) || PriceOf(series, series.Points.Items[i]) is var price && !double.IsFinite(price))
        continue;

      if (double.IsNaN(from)) {
        from = extreme = price;
        start = i;
        continue;
      }

      var turn = Math.Abs(extreme) * percent / 100;
      if (extreme == from ? price != from : (price - extreme) * (extreme - from) >= 0)
        extreme = price;
      else if (Math.Abs(price - extreme) >= turn && turn > 0) {
        Add(shapes, ref count, from, extreme, start);
        (from, extreme, start) = (extreme, price, i);
      }
    }

    if (!double.IsNaN(from))
      Add(shapes, ref count, from, extreme, start);
    return count;
  }

  /// <summary>The height of a brick or box: as asked for, else a round part of the range; never so small that there are too many.</summary>
  public static double BoxOf(ChartSeries series) {
    double min = double.PositiveInfinity, max = double.NegativeInfinity, way = 0, last = double.NaN;
    foreach (var point in series.Points.Items)
      if (ShapeRenderer.Shown(point) && PriceOf(series, point) is var price && double.IsFinite(price)) {
        min = Math.Min(min, price);
        max = Math.Max(max, price);
        way += double.IsNaN(last) ? 0 : Math.Abs(price - last);
        last = price;
      }

    var box = series.OptionsOrDefault.BoxSize;
    if (box <= 0)
      box = max > min ? ChartAxis.CalculateNiceBounds(min, max, 20).Interval : 1;
    while (way / box > _Limit)
      box *= 2;
    return box;
  }

  /// <summary>A brick for every box the price goes on, or goes back after a whole brick.</summary>
  public static int Renko(ChartShapes shapes, ChartSeries series, double box) {
    var count = 0;
    double low = double.NaN, high = double.NaN;
    for (var i = 0; i < series.Points.Count; ++i) {
      if (!ShapeRenderer.Shown(series.Points.Items[i]) || PriceOf(series, series.Points.Items[i]) is var price && !double.IsFinite(price))
        continue;

      if (double.IsNaN(low)) {
        low = high = Math.Round(price / box) * box;
        continue;
      }

      for (; price >= high + box && count < _Limit; high += box, low = high - box)
        Add(shapes, ref count, high, high + box, i);
      for (; price <= low - box && count < _Limit; low -= box, high = low + box)
        Add(shapes, ref count, low, low - box, i);
    }

    return count;
  }

  /// <summary>Columns of boxes, a new one once the price has gone back by <paramref name="reversal"/> boxes.</summary>
  public static int PointFigure(ChartShapes shapes, ChartSeries series, double box, int reversal) {
    var count = 0;
    double first = double.NaN, last = 0;
    var start = 0;
    var rising = true;
    for (var i = 0; i < series.Points.Count && count < _Limit; ++i) {
      if (!ShapeRenderer.Shown(series.Points.Items[i]) || PricesOf(series, series.Points.Items[i]) is var (high, low) && !(double.IsFinite(high) && double.IsFinite(low)))
        continue;

      // Whole boxes only: rounded against the way the price goes.
      double up = Math.Floor(high / box + 1e-9), down = Math.Ceiling(low / box - 1e-9);
      if (double.IsNaN(first)) {
        first = last = up;
        start = i;
      } else if (first == last && (up != first || down < first)) {
        rising = up > first;
        last = rising ? up : down;
      } else if (rising ? up > last : down < last)
        last = rising ? up : down;
      else if (rising ? down <= last - reversal : up >= last + reversal) {
        Add(shapes, ref count, first * box, last * box, start);
        first = rising ? last - 1 : last + 1;
        last = rising ? down : up;
        rising = !rising;
        start = i;
      }
    }

    if (!double.IsNaN(first))
      Add(shapes, ref count, first * box, last * box, start);
    return count;
  }

  /// <summary>
  /// A line whenever the price leaves the last one; after <paramref name="lines"/> lines the same way only a price beyond all
  /// of those turns it. After ThreeLineBreakChart of winforms-datavisualization (MIT, see THIRD-PARTY-NOTICE.DataVisualization.txt).
  /// </summary>
  public static int LineBreak(ChartShapes shapes, ChartSeries series, int lines) {
    var count = 0;
    double low = double.NaN, high = double.NaN;
    int run = 0, way = 0;
    for (var i = 0; i < series.Points.Count && count < _Limit; ++i) {
      if (!ShapeRenderer.Shown(series.Points.Items[i]) || PriceOf(series, series.Points.Items[i]) is var price && !double.IsFinite(price))
        continue;

      if (double.IsNaN(low)) {
        low = high = price;
        continue;
      }

      var turn = price > high ? 1 : price < low ? -1 : 0;
      if (turn == 0)
        continue;

      if (turn == way)
        ++run;
      else {
        if (run >= lines && !Breaks(shapes, count, lines, price, turn))
          continue;
        run = 1;
      }

      way = turn;
      var from = turn > 0 ? high : low;
      Add(shapes, ref count, from, price, i);
      (low, high) = (Math.Min(from, price), Math.Max(from, price));
    }

    return count;
  }

  private static bool Breaks(ChartShapes shapes, int count, int lines, double price, int way) {
    for (var k = Math.Max(0, count - lines); k < count; ++k) {
      var (from, to, _) = At(shapes, k);
      if (way > 0 ? price <= Math.Max(from, to) : price >= Math.Min(from, to))
        return false;
    }

    return true;
  }
}
