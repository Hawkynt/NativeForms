namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// What a package on top of the chart keeps with it: data it holds outside <see cref="Chart.Series"/>, a renderer of
/// the one chart, a zoomed view. The chart asks at every layout pass; <see cref="Chart.Series"/> stays the application's.
/// </summary>
internal interface IChartCompanion {
  /// <summary>Whether data changed that cannot announce it, as a plain list inside an item.</summary>
  bool IsOutdated { get; }

  /// <summary>The renderer that draws every series of the chart, whatever their type, or <see langword="null"/>.</summary>
  ChartRenderer? Renderer { get; }

  /// <summary>The series to draw for a chart of <paramref name="type"/>, or <see langword="null"/> for <see cref="Chart.Series"/>.</summary>
  ChartSeriesCollection? SeriesFor(ChartType type);

  /// <summary>Changes the value ranges of an area after they were measured and before the axes are laid out.</summary>
  void AdjustRanges(ChartRenderContext context);

  /// <summary>Raises the event of a changed zoom.</summary>
  void RaiseZoomChanged(ChartZoomEventArgs e);
}
