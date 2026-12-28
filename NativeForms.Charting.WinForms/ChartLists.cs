namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>
/// A list of series that belongs to no chart, for code that creates or derives from the original's
/// <c>ChartSeriesCollection</c>. As there, <paramref name="owner"/> repaints when the list changes but does not show it:
/// it shows <see cref="Chart.Series"/>. A series in the list stays with the chart it is in.
/// </summary>
/// <param name="owner">The chart to repaint, or <see langword="null"/>.</param>
public class ChartSeriesList(Chart? owner) : ChartSeriesCollection(null!) {
  private protected sealed override void Adopt(ChartSeries item) { }

  private protected sealed override void Release(ChartSeries item) { }

  private protected sealed override void OnChanged() => owner?.Invalidate();
}

/// <summary>
/// A list of points that belongs to no series, for code that creates or derives from the original's
/// <c>ChartPointCollection</c>. As there, <paramref name="owner"/> repaints when the list changes but does not show it:
/// it shows the <see cref="ChartSeries.Points"/> of its series. A point in the list stays with the series it is in.
/// </summary>
/// <param name="owner">The chart to repaint, or <see langword="null"/>.</param>
public class ChartPointList(Chart? owner) : ChartPointCollection(null!) {
  private protected sealed override void Adopt(ChartPoint item) { }

  private protected sealed override void Release(ChartPoint item) { }

  private protected sealed override void OnChanged() => owner?.Invalidate();
}
