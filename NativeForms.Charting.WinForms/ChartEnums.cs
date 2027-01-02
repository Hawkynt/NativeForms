namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>How the grid lines of an axis are drawn (<c>ChartAxis.GridLineStyle</c>).</summary>
public enum ChartGridLineStyle {
  /// <summary>Whole lines, as with <see cref="Solid"/>.</summary>
  None,

  /// <summary>Whole lines.</summary>
  Solid,

  /// <summary>Dashes.</summary>
  Dashed,

  /// <summary>Dots.</summary>
  Dotted,
}

/// <summary>What shows a tip in the original; the chart shows it while the pointer rests on a point.</summary>
public enum ChartTooltipTrigger { None, Hover, Click, Both }

/// <summary>Where axis labels stand in the original; the chart keeps them outside the plot.</summary>
public enum ChartAxisLabelPosition { Outside, Inside, None }

/// <summary>How stacked values add up, for code that keeps such a value.</summary>
public enum ChartStackMode { Normal, Percentage }

/// <summary>How points are joined, for code that keeps such a value.</summary>
public enum ChartInterpolation { Linear, Spline, Step, StepBefore, StepAfter, Basis, Cardinal, Monotone }

/// <summary>Where a flow leads, for code that keeps such a value.</summary>
public enum ChartFlowDirection { LeftToRight, RightToLeft, TopToBottom, BottomToTop }

/// <summary>An outline, for code that keeps such a value.</summary>
public enum ChartShape { Rectangle, RoundedRectangle, Circle, Ellipse, Diamond, Triangle, Custom }

/// <summary>A file format, for code that keeps such a value.</summary>
public enum ChartExportFormat { Png, Jpeg, Gif, Bmp, Tiff, Svg, Pdf, Emf }
