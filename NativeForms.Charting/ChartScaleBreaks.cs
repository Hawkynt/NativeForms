using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>How the two edges of a scale break look.</summary>
public enum ChartBreakLineStyle : byte {
  /// <summary>Not at all: only the gap shows.</summary>
  None,

  /// <summary>Straight.</summary>
  Straight,

  /// <summary>In waves.</summary>
  Wave,

  /// <summary>Torn.</summary>
  Ragged,
}

/// <summary>Whether a part of an axis with scale breaks starts at 0.</summary>
public enum ChartStartFromZero : byte {
  /// <summary>When its values are near enough.</summary>
  Auto,

  /// <summary>Always.</summary>
  Yes,

  /// <summary>Never.</summary>
  No,
}

/// <summary>
/// How a value axis leaves out the ranges its data skips (<see cref="ChartAxis.ScaleBreakStyle"/>), so that a few high
/// values do not flatten all others. Axes with stacked series, a logarithmic scale or a zoomed view have no breaks.
/// </summary>
public sealed class ChartScaleBreakStyle : ChartElement {
  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }

  /// <summary>Whether the axis may be broken.</summary>
  public bool Enabled {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How the edges of a break look.</summary>
  public ChartBreakLineStyle BreakLineStyle {
    get => field;
    set => this.Set(ref field, value);
  } = ChartBreakLineStyle.Ragged;

  /// <summary>How wide a break is, 0 to 10 percent of the axis.</summary>
  public double Spacing {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? Math.Clamp(value, 0, 10) : 1.5);
  } = 1.5;

  /// <summary>How many breaks there may be, 1 to 5.</summary>
  public int MaxNumberOfBreaks {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 1, 5));
  } = 2;

  /// <summary>How much of the axis has to be without data for a break, 10 to 90 percent.</summary>
  public int CollapsibleSpaceThreshold {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 10, 90));
  } = 25;

  /// <summary>Whether the lowest part starts at 0.</summary>
  public ChartStartFromZero StartFromZero {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of the edges; <see cref="Color.Empty"/> takes the theme's text colour.</summary>
  public Color LineColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The width of the edges in pixels at 96 dpi, 1 to 10.</summary>
  public int LineWidth {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 1, 10));
  } = 1;

  /// <summary>How the edges are broken.</summary>
  public ChartLineStyle LineDashStyle {
    get => field;
    set => this.Set(ref field, value);
  }
}

/// <summary>A part of an axis between two breaks: its values and where they are along the axis, 0 to 1.</summary>
internal record struct ScaleSegment(double Min, double Max, double Interval, double From, double To, int Points);

/// <summary>
/// Finds the breaks of an axis: the range of the data in a hundred bins, the longest runs of empty ones left out while they
/// are long enough, and the rest shared out by the number of points. After AxisScaleBreakStyle of
/// winforms-datavisualization (MIT, see THIRD-PARTY-NOTICE.DataVisualization.txt).
/// </summary>
internal static class ScaleBreaks {
  private const int Bins = 100;
  private const double LeastSize = 10;

  private static bool Suits(ChartType type) => type is ChartType.Line or ChartType.Spline or ChartType.Step or ChartType.Area or ChartType.SplineArea or ChartType.StepArea or ChartType.Bar or ChartType.Column
    or ChartType.Scatter or ChartType.Bubble or ChartType.Candlestick or ChartType.OHLC or ChartType.Lollipop or ChartType.DotPlot or ChartType.RangeArea or ChartType.SplineRange or ChartType.CategoricalScatter
    or ChartType.ConnectedScatter or ChartType.RangeColumn or ChartType.RangeBar or ChartType.ErrorBar;

  /// <summary>The parts of a value axis, or <see langword="null"/> when it stays whole.</summary>
  public static ScaleSegment[]? Find(ChartRenderContext context, ChartAxis axis, double min, double max, int steps) {
    if (axis is not { Breaks: { Enabled: true } style, ScaleType: ChartScaleType.Linear, View: not { IsZoomed: true }, Interval: not > 0 } || !(max > min))
      return null;

    double low = double.PositiveInfinity, high = double.NegativeInfinity;
    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].Series)
        if (series.YAxisType == axis.AxisType) {
          if (!Suits(series.ChartType ?? context.Chart!.ChartType))
            return null;
          Measure(series, ref low, ref high, null, 0);
        }

    if (!(high > low))
      return null;

    var size = (high - low) / Bins;
    var bins = new (int Count, double Min, double Max)[Bins];
    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].Series)
        if (series.YAxisType == axis.AxisType)
          Measure(series, ref low, ref high, bins, size);

    // A break has to save its share of the whole axis, not of the data alone.
    var least = (int)(style.CollapsibleSpaceThreshold * (max - min) / (high - low));
    var parts = new List<ScaleSegment>();
    while (parts.Count - 1 < style.MaxNumberOfBreaks) {
      var (start, length) = Longest(bins);
      if (length == 0 || length < least && !HalvesPart(parts, bins, start, length, least))
        break;

      for (var i = start; i < start + length; ++i)
        bins[i].Count = -1;
      Split(bins, size, parts);
      ShareOut(parts);
    }

    return parts.Count < 2 ? null : Round(axis, style, parts, steps);
  }

  private static void Measure(ChartSeries series, ref double low, ref double high, (int Count, double Min, double Max)[]? bins, double size) {
    var several = series.ChartType is ChartType.Candlestick or ChartType.OHLC or ChartType.RangeArea or ChartType.SplineRange or ChartType.RangeColumn or ChartType.RangeBar or ChartType.ErrorBar;
    foreach (var point in series.Points.Items) {
      if (point.IsEmpty)
        continue;

      for (var v = 0; v < (several ? point.YValues.Length : 1); ++v) {
        var value = point.YValues[v];
        if (!double.IsFinite(value))
          continue;

        if (bins is null) {
          (low, high) = (Math.Min(low, value), Math.Max(high, value));
          continue;
        }

        ref var bin = ref bins[Math.Clamp((int)Math.Floor((value - low) / size), 0, Bins - 1)];
        bin = bin.Count == 0 ? (1, value, value) : (bin.Count + 1, Math.Min(bin.Min, value), Math.Max(bin.Max, value));
      }
    }
  }

  private static (int Start, int Length) Longest((int Count, double Min, double Max)[] bins) {
    int best = 0, bestLength = 0, start = 0;
    for (var i = 0; i <= bins.Length; ++i)
      if (i == bins.Length || bins[i].Count != 0) {
        if (i - start > bestLength)
          (best, bestLength) = (start, i - start);
        start = i + 1;
      }

    return (best, bestLength);
  }

  /// <summary>Whether a shorter gap takes enough of the part it is in, now that others are gone.</summary>
  private static bool HalvesPart(List<ScaleSegment> parts, (int Count, double Min, double Max)[] bins, int start, int length, int least) {
    if (start == 0 || start + length >= bins.Length || length <= LeastSize)
      return false;

    double from = bins[start - 1].Max, to = bins[start + length].Min;
    foreach (var part in parts)
      if (from >= part.Min && to <= part.Max && (to - from) / (part.Max - part.Min) * (part.To - part.From) * 100 > least)
        return true;
    return false;
  }

  private static void Split((int Count, double Min, double Max)[] bins, double size, List<ScaleSegment> parts) {
    parts.Clear();
    double from = double.NaN, to = double.NaN;
    var points = 0;
    for (var i = 0; i <= bins.Length; ++i) {
      if (i < bins.Length && bins[i].Count >= 0) {
        if (bins[i].Count > 0) {
          if (double.IsNaN(from))
            from = bins[i].Min;
          to = bins[i].Max;
          points += bins[i].Count;
        }

        continue;
      }

      if (!double.IsNaN(from))
        parts.Add(from == to ? new(from - size, to + size, 0, 0, 0, points) : new(from, to, 0, 0, 0, points));
      (from, to, points) = (double.NaN, double.NaN, 0);
    }
  }

  /// <summary>Gives each part its share of the axis by its points, but a tenth at least.</summary>
  private static void ShareOut(List<ScaleSegment> parts) {
    if (parts.Count == 0)
      return;

    var total = parts.Sum(static p => p.Points);
    var least = Math.Min(LeastSize, 100d / parts.Count) / 100;
    var sizes = parts.ConvertAll(p => Math.Max(least, (double)p.Points / total));
    for (var over = sizes.Sum() - 1; over > 1e-9; over = sizes.Sum() - 1) {
      var largest = sizes.IndexOf(sizes.Max());
      sizes[largest] = Math.Max(least, sizes[largest] - over);
    }

    var at = 0d;
    for (var i = 0; i < parts.Count; ++i) {
      parts[i] = parts[i] with { From = at, To = at + sizes[i] };
      at += sizes[i];
    }
  }

  /// <summary>Rounds the ends of the parts, joins those that meet, and puts the gaps between them.</summary>
  private static ScaleSegment[]? Round(ChartAxis axis, ChartScaleBreakStyle style, List<ScaleSegment> parts, int steps) {
    var zero = ZeroPart(style, parts);
    for (var i = 0; i < parts.Count; ++i) {
      var part = parts[i];
      double min = i == zero && part.Min > 0 ? 0 : part.Min, max = i == zero && part.Max < 0 ? 0 : part.Max;
      var nice = ChartAxis.CalculateNiceBounds(min, max, Math.Max(3, (int)Math.Round(steps * (part.To - part.From)) + 1));
      parts[i] = part with { Min = axis.AutoMinimum ? nice.Min : Math.Max(axis.Minimum, nice.Min), Max = axis.AutoMaximum ? nice.Max : Math.Min(axis.Maximum, nice.Max), Interval = nice.Interval };
    }

    var joined = false;
    for (var i = 1; i < parts.Count; ++i)
      if (parts[i].Min <= parts[i - 1].Max) {
        var (first, second) = (parts[i - 1], parts[i]);
        parts[i - 1] = first with { Max = Math.Max(first.Max, second.Max), Interval = Math.Max(first.Interval, second.Interval), Points = first.Points + second.Points };
        parts.RemoveAt(i--);
        joined = true;
      }

    if (joined)
      ShareOut(parts);
    if (parts.Count < 2 || parts.Exists(static p => !(p.Max > p.Min)))
      return null;

    var gap = style.Spacing / 100;
    var rest = 1 - gap * (parts.Count - 1);
    var result = parts.ToArray();
    for (var i = 0; i < result.Length; ++i)
      result[i] = result[i] with { From = result[i].From * rest + gap * i, To = result[i].To * rest + gap * i };
    result[^1].To = 1;
    return result;
  }

  /// <summary>The part that starts at 0, or -1.</summary>
  private static int ZeroPart(ChartScaleBreakStyle style, List<ScaleSegment> parts) {
    if (style.StartFromZero == ChartStartFromZero.No)
      return -1;

    for (var i = 0; i < parts.Count; ++i) {
      if (parts[i] is { Min: < 0, Max: > 0 })
        return -1;
      if (parts[i].Min > 0 || i == parts.Count - 1)
        return style.StartFromZero == ChartStartFromZero.Auto && parts[i].Min > 2 * (parts[i].Max - parts[i].Min) ? -1 : i;
    }

    return -1;
  }
}
