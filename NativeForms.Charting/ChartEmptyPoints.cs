using System.Buffers;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>Holds the look of a series' empty points: what it leaves unset is not the series', and its changes still reach the chart.</summary>
internal sealed class EmptyPointHolder : ChartElement {
  public EmptyPointHolder(ChartSeries series) {
    this.Parent = series;
    this.Style = new() { Parent = this };
  }

  public ChartPoint Style { get; }

  /// <summary>Whether empty points show at all: a line in a colour of its own, or a marker.</summary>
  public bool Draws => !this.Style.Color.IsEmpty || this.HasMarkers;

  private bool HasMarkers => this.Style.MarkerStyle is not (null or ChartMarkerStyle.None) || this.Style.MarkerImage.Length > 0;

  /// <summary>The line over the gaps, a stretch after the other.</summary>
  public readonly List<Point> Path = [];

  /// <summary>Where in <see cref="Path"/> each stretch starts.</summary>
  public readonly List<int> Runs = [];

  /// <summary>The empty points themselves.</summary>
  public readonly List<Point> Markers = [];

  /// <summary>Lays out the lines from the last point before a gap over the empty ones to the next.</summary>
  public void Layout(ChartRenderContext context, ChartSeries series, bool steps, bool lines) {
    this.Path.Clear();
    this.Runs.Clear();
    this.Markers.Clear();
    if (!this.Draws)
      return;

    var points = series.Points.Items;
    for (var i = 0; i < points.Count; ++i) {
      if (!IsGap(points[i]))
        continue;

      this.Runs.Add(this.Path.Count);
      if (i > 0)
        Add(i - 1);
      for (; i < points.Count && IsGap(points[i]); ++i) {
        Add(i);
        this.Markers.Add(this.Path[^1]);
      }

      if (i < points.Count)
        Add(i);
      if (!lines)
        this.Path.RemoveRange(this.Runs[^1], this.Path.Count - this.Runs[^1]);
    }

    void Add(int index) {
      var pixel = context.ToPixel(context.PlotX(series, index), IsGap(points[index]) ? this.ValueAt(series, points, index) : points[index].Y, series.YAxisType);
      if (steps && this.Path.Count > this.Runs[^1])
        this.Path.Add(context.IsHorizontal ? new(this.Path[^1].X, pixel.Y) : new(pixel.X, this.Path[^1].Y));
      this.Path.Add(pixel);
    }
  }

  private static bool IsGap(ChartPoint point) => point.IsEmpty || !double.IsFinite(point.Y);

  /// <summary>Between the points around a gap, or at 0 with the property <c>EmptyPointValue=Zero</c>, as DataVisualization's GetEmptyPointValue has it (THIRD-PARTY-NOTICE.DataVisualization.txt).</summary>
  private double ValueAt(ChartSeries series, List<ChartPoint> points, int index) {
    const string name = "EmptyPointValue";
    if (string.Equals(this.Style.IsCustomPropertySet(name) ? this.Style.GetCustomProperty(name) : series.GetCustomProperty(name), "Zero", StringComparison.OrdinalIgnoreCase))
      return 0;

    int before = index, after = index;
    while (before >= 0 && IsGap(points[before]))
      --before;
    while (after < points.Count && IsGap(points[after]))
      ++after;
    if (before < 0)
      return after < points.Count ? points[after].Y : 0;
    if (after >= points.Count)
      return points[before].Y;

    double from = points[before].Y, to = points[after].Y, start = points[before].XValue, end = points[after].XValue;
    return start.Equals(end) ? (from + to) / 2 : from + (to - from) * (points[index].XValue - start) / (end - start);
  }

  /// <summary>Draws the lines, or the areas down to <paramref name="baseline"/>, and the markers. Allocates nothing.</summary>
  public void Render(ChartRenderContext context, IGraphics graphics, ChartSeries series, bool smooth, int? baseline = null) {
    var style = this.Style;
    var width = context.Scale(style.BorderWidth);
    if (!style.Color.IsEmpty && width > 0) {
      var path = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(this.Path);
      for (var r = 0; r < this.Runs.Count; ++r) {
        var run = path[this.Runs[r]..(r + 1 < this.Runs.Count ? this.Runs[r + 1] : path.Length)];
        if (run.Length < 2)
          continue;

        if (baseline is { } ground) {
          var corners = ArrayPool<Point>.Shared.Rent(run.Length + 2);
          run.CopyTo(corners);
          corners[run.Length] = context.IsHorizontal ? new(ground, run[^1].Y) : new(run[^1].X, ground);
          corners[run.Length + 1] = context.IsHorizontal ? new(ground, run[0].Y) : new(run[0].X, ground);
          graphics.FillPolygon(style.Color, corners.AsSpan(0, run.Length + 2));
          ArrayPool<Point>.Shared.Return(corners);
        } else if (smooth && run.Length > 2)
          Renderers.LineRenderer.Curve(graphics, run, series.OptionsOrDefault.LineTension, style.Color, width, Chart.ToDash(style.BorderDashStyle), 0);
        else
          graphics.DrawPolyline(style.Color, run, width, Chart.ToDash(style.BorderDashStyle));
      }
    }

    if (!this.HasMarkers)
      return;

    var color = !style.MarkerColor.IsEmpty ? style.MarkerColor : !style.Color.IsEmpty ? style.Color : series.EffectiveColor;
    var border = style.MarkerBorderColor.IsEmpty ? context.Theme.FieldBackground : style.MarkerBorderColor;
    foreach (var at in this.Markers)
      if (style.MarkerImage.Length == 0 || !ImagePainter.Marker(graphics, context.Chart!, at, style.MarkerImage, style.MarkerImageTransparentColor))
        ChartRenderer.DrawMarker(graphics, at, style.MarkerStyle ?? default, context.Scale(style.MarkerSize), color, border, context.Scale(style.MarkerBorderWidth));
  }
}
