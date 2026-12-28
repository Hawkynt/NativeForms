namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>The event of an <c>AdvancedChart</c> the toolkit's chart does not have; get it from <c>chart.FrameworkEvents</c>.</summary>
public sealed class FrameworkChartEvents {
  private readonly Chart _chart;

  internal FrameworkChartEvents(Chart chart) => _chart = chart;

  /// <summary>The arguments of a click or hover, for code that raises <c>DataPointClicked</c> or <c>DataPointHovered</c> itself.</summary>
  /// <param name="point">The point.</param>
  /// <param name="series">Its series; <see langword="null"/> looks it up.</param>
  /// <param name="button">The button pressed.</param>
  public static ChartPointEventArgs PointArgs(ChartPoint point, ChartSeries? series = null, MouseButtons button = MouseButtons.None) {
    ArgumentNullException.ThrowIfNull(point);
    series ??= point.Parent as ChartSeries ?? throw new ArgumentException("The point is in no series.", nameof(point));
    return new(series, series.Chart?.IndexOf(series) ?? -1, series.Points.IndexOf(point), default, button);
  }

  /// <summary>Raised by <c>OnZoomChanged</c> of the chart when the zoom changed.</summary>
  public event EventHandler<ChartZoomEventArgs>? ZoomChanged;

  internal void RaiseZoomChanged(ChartZoomEventArgs e) => this.ZoomChanged?.Invoke(_chart, e);
}
