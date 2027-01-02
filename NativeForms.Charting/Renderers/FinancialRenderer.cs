using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Price bars from four values per point in the order of Windows Forms stock charts — high, low,
/// open, close: a body between open and close with a wick to high and low (<see cref="ChartType.Candlestick"/>),
/// or a high-low line with an open tick to the left and a close tick to the right (<see cref="ChartType.OHLC"/>).
/// Rising points are drawn in the rising colour, falling ones in the falling colour.
/// </summary>
public sealed class FinancialRenderer : ChartRenderer {
  /// <summary>Candles.</summary>
  public static FinancialRenderer Candlestick { get; } = new(ChartType.Candlestick);

  /// <summary>Open-high-low-close bars.</summary>
  public static FinancialRenderer Ohlc { get; } = new(ChartType.OHLC);

  private FinancialRenderer(ChartType type) => this.ChartType = type;

  /// <summary>The colour of points that closed above their open, unless the point sets its own.</summary>
  public static Color RisingColor { get; set; } = Color.FromArgb(38, 166, 91);

  /// <summary>The colour of points that closed below their open, unless the point sets its own.</summary>
  public static Color FallingColor { get; set; } = Color.FromArgb(214, 69, 65);

  /// <summary>
  /// The colour of a way up or down: the series' own, or the one of all charts. A series with a colour and one for rising
  /// prices falls in the former, as in DataVisualization.
  /// </summary>
  internal static Color TrendColor(ChartSeries series, bool rising) {
    var options = series.OptionsOrDefault;
    var own = rising ? options.RisingColor : options.FallingColor;
    return !own.IsEmpty ? own : !rising && !options.RisingColor.IsEmpty && !series.Color.IsEmpty ? series.Color : rising ? RisingColor : FallingColor;
  }

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    foreach (var series in context.Series) {
      if (series.YAxisType != axis)
        continue;

      foreach (var point in series.Points.Items) {
        if (point.IsEmpty)
          continue;

        foreach (var value in point.YValues)
          if (double.IsFinite(value)) {
            min = Math.Min(min, value);
            max = Math.Max(max, value);
          }
      }
    }
  }

  /// <inheritdoc/>
  public override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var count = 0;
    foreach (var series in context.Series)
      count = Math.Max(count, series.Points.Count);

    var along = context.IsHorizontal ? context.PlotArea.Height : context.PlotArea.Width;
    var width = Math.Clamp((int)(along / (count + 1.0) * 0.6), context.Scale(1), context.Scale(24));
    var half = Math.Max(1, width / 2);
    foreach (var series in context.Series) {
      var geometry = series.Geometry;
      var points = series.Points.Items;
      var marks = this.IsCandle(series) ? (Open: false, Close: false) : Marks(series);
      for (var i = 0; i < points.Count; ++i) {
        var point = points[i];
        if (point.IsEmpty)
          continue;

        var high = point.Value(0, double.NaN);
        var low = point.Value(1, high);
        var open = point.Value(2, low);
        var close = point.Value(3, open);
        if (!double.IsFinite(high) || !double.IsFinite(low))
          continue;

        var x = context.PlotX(series, i);
        var pHigh = context.ToPixel(x, high, series.YAxisType);
        var pLow = context.ToPixel(x, low, series.YAxisType);
        var pOpen = context.ToPixel(x, open, series.YAxisType);
        var pClose = context.ToPixel(x, close, series.YAxisType);
        var rising = close >= open;
        var color = !point.Color.IsEmpty ? point.Color
          : context.Theme.IsHighContrast && (rising ? series.OptionsOrDefault.RisingColor : series.OptionsOrDefault.FallingColor).IsEmpty ? (rising ? Color.Lime : Color.Red)
          : TrendColor(series, rising);

        Rectangle body;
        if (context.IsHorizontal) {
          body = new(Math.Min(pOpen.X, pClose.X), pOpen.Y - half, Math.Max(1, Math.Abs(pClose.X - pOpen.X)), half * 2);
          geometry.AddSegment(pLow, pHigh);
          if (marks.Open)
            geometry.AddSegment(pOpen, new(pOpen.X, pOpen.Y + half));
          if (marks.Close)
            geometry.AddSegment(pClose, new(pClose.X, pClose.Y - half));
        } else {
          body = new(pOpen.X - half, Math.Min(pOpen.Y, pClose.Y), half * 2, Math.Max(1, Math.Abs(pClose.Y - pOpen.Y)));
          geometry.AddSegment(pHigh, pLow);
          if (marks.Open)
            geometry.AddSegment(pOpen, new(pOpen.X - half, pOpen.Y));
          if (marks.Close)
            geometry.AddSegment(pClose, new(pClose.X + half, pClose.Y));
        }

        geometry.AddMarker(pHigh, body, color, i);
        var extent = Rectangle.Union(body, Rectangle.FromLTRB(Math.Min(pHigh.X, pLow.X) - half, Math.Min(pHigh.Y, pLow.Y), Math.Max(pHigh.X, pLow.X) + half + 1, Math.Max(pHigh.Y, pLow.Y) + 1));
        geometry.AddHit(extent, i);
        context.AddLabel(series, i, pHigh);
      }
    }
  }

  private bool IsCandle(ChartSeries series) => this.ChartType == ChartType.Candlestick || series.OptionsOrDefault.OpenCloseStyle == ChartOpenCloseStyle.Candlestick;

  private static (bool Open, bool Close) Marks(ChartSeries series) {
    var marks = series.OptionsOrDefault.OpenCloseMarks;
    return (marks != ChartOpenCloseMarks.Close, marks != ChartOpenCloseMarks.Open);
  }

  /// <summary>Fills a triangle with its tip at the price and its base, as high as it is long, at the side.</summary>
  private static void Triangle(IGraphics graphics, Color color, Point tip, Point side) {
    int x = (side.Y - tip.Y) / 2, y = (side.X - tip.X) / 2;
    ReadOnlySpan<Point> corners = [tip, new(side.X - x, side.Y - y), new(side.X + x, side.Y + y)];
    graphics.FillPolygon(color, corners);
  }

  /// <inheritdoc/>
  public override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    var chart = context.Chart!;
    foreach (var series in context.Series) {
      var geometry = series.Geometry;
      var width = Math.Max(1, context.Scale(Math.Max(1, series.LineWidth / 2)));
      var candle = this.IsCandle(series);
      var perPoint = candle ? 1 : Marks(series) is (true, true) ? 3 : 2;
      var triangles = series.OptionsOrDefault.OpenCloseStyle == ChartOpenCloseStyle.Triangle;
      for (var i = 0; i < geometry.MarkerCount; ++i) {
        var pointIndex = geometry.MarkerPoints[i];
        var color = geometry.Colors[i];
        if (chart.IsHovered(series, pointIndex))
          color = Lighten(color, 0.25f);

        for (var k = 0; k < perPoint; ++k) {
          var from = geometry.Segments[(i * perPoint + k) * 2];
          var to = geometry.Segments[(i * perPoint + k) * 2 + 1];
          if (k > 0 && triangles)
            Triangle(graphics, color, from, to);
          else
            graphics.DrawLine(color, from.X, from.Y, to.X, to.Y, candle ? width : Math.Max(2, width));
        }

        if (candle) {
          graphics.FillRectangle(color, geometry.Rects[i]);
          graphics.DrawRectangle(Darken(color, 0.25f), geometry.Rects[i]);
        }

        if (chart.IsSelected(series.Points.Items[pointIndex]))
          graphics.DrawRectangle(context.Theme.SelectionBackground, Rectangle.Inflate(geometry.Rects[i], 2, 2), 2);
      }
    }
  }
}
