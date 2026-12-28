namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>The points a <see cref="FrameworkChartEvents.SelectionChanged"/> is about.</summary>
public class ChartSelectionEventArgs(IList<ChartPoint> selectedPoints) : EventArgs {
  /// <summary>The selected points.</summary>
  public IList<ChartPoint> SelectedPoints { get; } = selectedPoints;
}

/// <summary>How far a <see cref="FrameworkChartEvents.ZoomChanged"/> brought the data closer.</summary>
public class ChartZoomEventArgs(double xZoomFactor, double yZoomFactor) : EventArgs {
  /// <summary>How many times the whole range of X values is wider than the one shown.</summary>
  public double XZoomFactor { get; } = xZoomFactor;

  /// <summary>How many times the whole range of Y values is higher than the one shown.</summary>
  public double YZoomFactor { get; } = yZoomFactor;
}

/// <summary>The events of an <c>AdvancedChart</c> the toolkit's chart does not raise in that form; get them from <c>chart.FrameworkEvents</c>.</summary>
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

  private EventHandler<ChartSelectionEventArgs>? _selectionChanged;

  /// <summary>Raised when the selected points changed.</summary>
  public event EventHandler<ChartSelectionEventArgs>? SelectionChanged {
    add {
      if (_selectionChanged is null)
        _chart.SelectionChanged += this.OnSelectionChanged;
      _selectionChanged += value;
    }
    remove {
      _selectionChanged -= value;
      if (_selectionChanged is null)
        _chart.SelectionChanged -= this.OnSelectionChanged;
    }
  }

  /// <summary>Raised when the zoom changed.</summary>
  public event EventHandler<ChartZoomEventArgs>? ZoomChanged;

  private void OnSelectionChanged(object? sender, EventArgs e) => _selectionChanged?.Invoke(_chart, new([.. _chart.SelectedPoints]));

  internal void OnZoomChanged(double x, double y) => this.ZoomChanged?.Invoke(_chart, new(x, y));
}
