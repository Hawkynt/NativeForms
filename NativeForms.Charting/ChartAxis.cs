using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// One axis of a <see cref="ChartArea"/>: its range (automatic unless <see cref="Minimum"/> or
/// <see cref="Maximum"/> is set), interval, scale, title, labels and grid lines.
/// </summary>
public partial class ChartAxis : ChartIntervalElement {
  internal ChartAxis(bool isXAxis, ChartAxisType axisType) : base(ChartIntervalType.Auto) {
    this.IsXAxis = isXAxis;
    this.AxisType = axisType;
    this.MajorGrid = new() { Parent = this };
    this.MinorGrid = new() { Parent = this, Enabled = false };
    this.LabelStyle = new() { Parent = this };
  }

  /// <summary>The part of the axis that is shown.</summary>
  public ChartScaleView ScaleView => this.View ??= new(this);

  /// <summary>The scroll bar the axis has while only a part of it is shown.</summary>
  public ChartScrollBar ScrollBar => this.Bar ??= new(this);

  internal ChartScaleView? View { get; private set; }
  internal ChartScrollBar? Bar { get; private set; }

  /// <summary>The layout brought up to date, or <see langword="null"/> while the axis is in no chart.</summary>
  internal AxisLayout? Laid => this.Chart is { } chart ? chart.Laid(this) : null;

  /// <summary>The value at a pixel of the chart, across at a level axis and down at an upright one; categories and indexed points count from 1.</summary>
  public double PixelPositionToValue(double position) {
    if (this.Laid is not { Shown: true } || this.Parent is not ChartArea { Context: { PlotArea: { Width: > 0, Height: > 0 } } context })
      return double.NaN;

    return this.ValueAt(context, position);
  }

  /// <summary>The pixel of the chart a value is at, across at a level axis and down at an upright one; categories and indexed points count from 1.</summary>
  public double ValueToPixelPosition(double axisValue) {
    if (this.Laid is not { Shown: true } || this.Parent is not ChartArea { Context: var context })
      return double.NaN;

    return this.IsXAxis ? context.For(this).XToPixel(context.IsCategorical ? context.SlotOfValue(axisValue) : axisValue) : context.YToPixel(axisValue, this.AxisType);
  }

  /// <summary>Where a value is in percent of the chart, across at a level axis and down at an upright one.</summary>
  public double ValueToPosition(double axisValue) => this.ValueToPixelPosition(axisValue) * 100 / this.Extent;

  /// <summary>The value at a place in percent of the chart, across at a level axis and down at an upright one.</summary>
  public double PositionToValue(double position) => this.PixelPositionToValue(position * this.Extent / 100);

  /// <summary>The chart's size in the direction of the axis.</summary>
  private int Extent => this.Chart is { } chart ? Math.Max(1, this.Layout.Edge is AxisEdge.Bottom or AxisEdge.Top ? chart.Extent.Width : chart.Extent.Height) : 1;

  internal double ValueAt(ChartRenderContext context, double pixel) {
    var plot = context.PlotArea;
    var layout = this.Layout;
    var level = layout.Edge is AxisEdge.Bottom or AxisEdge.Top;
    var position = level ? (pixel - plot.Left) / plot.Width : (plot.Bottom - pixel) / plot.Height;
    if (this.IsXAxis ? context.FirstCategoryOnTop && context.IsHorizontal : context.InvertsValues)
      position = 1 - position;
    var value = this.ValueOf(position, layout.Min, layout.Max);
    return this.IsXAxis && context.For(this).IsCategorical ? context.ValueOfSlot(value) : value;
  }

  /// <summary>Whether this is the category (X) axis.</summary>
  public bool IsXAxis { get; }

  /// <summary>Whether this is a primary or a secondary axis.</summary>
  public ChartAxisType AxisType { get; }

  /// <summary>Which of its area's axes this is.</summary>
  public ChartAxisName AxisName => (this.IsXAxis, this.AxisType) switch {
    (true, ChartAxisType.Primary) => ChartAxisName.X,
    (true, _) => ChartAxisName.X2,
    (_, ChartAxisType.Primary) => ChartAxisName.Y,
    _ => ChartAxisName.Y2,
  };

  /// <summary>What code calls the axis; never shown. Which axis it is, as DataVisualization words it, until set.</summary>
  [DesignerBrowsable(false)]
  public string Name {
    get => _name ?? this.AxisName switch {
      ChartAxisName.X => "X axis",
      ChartAxisName.Y => "Y (Value) axis",
      ChartAxisName.X2 => "Secondary X axis",
      _ => "Secondary Y (Value) axis",
    };
    set => _name = value;
  }

  private string? _name;

  /// <summary>The axis title; empty shows none.</summary>
  public string Title {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = string.Empty;

  /// <summary>The title's font; <see langword="null"/> takes the chart's, bold.</summary>
  public Font? TitleFont {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The title's colour; <see cref="Color.Empty"/> takes the theme's text colour.</summary>
  public Color TitleColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The axis line's colour; <see cref="Color.Empty"/> takes the theme's border colour.</summary>
  public Color LineColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The axis line's width in pixels at 96 dpi; 0 hides the line.</summary>
  public int LineWidth {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  } = 1;

  /// <summary>Whether the axis (line, ticks, labels, title) is shown: automatic, always or never.</summary>
  public ChartAxisEnabled Enabled {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether the axis is shown. The secondary axis is hidden until a series uses it; setting this sets <see cref="Enabled"/>.</summary>
  public bool Visible {
    get => this.Enabled == ChartAxisEnabled.True || this.Enabled == ChartAxisEnabled.Auto && this.AxisType == ChartAxisType.Primary;
    set => this.Enabled = value ? ChartAxisEnabled.True : ChartAxisEnabled.False;
  }

  /// <summary>How values map to positions.</summary>
  public ChartScaleType ScaleType {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The lowest value shown; <see cref="double.NaN"/> (the default) follows the data.</summary>
  public double Minimum {
    get => field;
    set {
      if (field.Equals(value))
        return;

      field = value;
      this.Changed();
    }
  } = double.NaN;

  /// <summary>The highest value shown; <see cref="double.NaN"/> (the default) follows the data.</summary>
  public double Maximum {
    get => field;
    set {
      if (field.Equals(value))
        return;

      field = value;
      this.Changed();
    }
  } = double.NaN;

  /// <summary>Whether the axis runs backwards (right to left, top to bottom).</summary>
  public bool Inverted {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether an automatic value range includes zero.</summary>
  public bool IsStartedFromZero {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>Whether an automatic X range leaves one interval of room before the first and after the last point.</summary>
  public bool IsMarginVisible {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>The length of the tick marks at the labels in pixels at 96 dpi; 0 draws none.</summary>
  public int MajorTickLength {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 4;

  /// <summary>The marks at the axis' values.</summary>
  public ChartTickMark MajorTickMark => this.MajorMark ??= new() { Parent = this };

  /// <summary>Finer marks between the major ones (off by default; five per interval unless their own interval is set).</summary>
  public ChartTickMark MinorTickMark => this.MinorMark ??= new() { Parent = this, Enabled = false };

  /// <summary>The marks, or <see langword="null"/> while nobody asked for them.</summary>
  internal ChartTickMark? MajorMark { get; private set; }

  internal ChartTickMark? MinorMark { get; private set; }

  /// <summary>The labels of a <see cref="ChartScaleType.Category"/> axis, by index.</summary>
  public string[]? Categories {
    get => field;
    set {
      field = value;
      this.Changed();
    }
  }

  /// <summary>
  /// Labels of the application's own. Those of the first row take the place of the automatic ones, further rows lie beyond.
  /// </summary>
  public ChartCustomLabelCollection CustomLabels => this.Custom ??= new(this);

  /// <summary>The custom labels, or <see langword="null"/> while nobody asked for them.</summary>
  internal ChartCustomLabelCollection? Custom { get; private set; }

  /// <summary>The grid lines at every label.</summary>
  public ChartGrid MajorGrid { get; }

  /// <summary>Finer grid lines between the major ones (off by default; five per interval unless its own interval is set).</summary>
  public ChartGrid MinorGrid { get; }

  /// <summary>How the labels look and are formatted.</summary>
  public ChartLabelStyle LabelStyle { get; }

  /// <summary>
  /// Whether the labels change their look where they would touch each other (<see cref="LabelAutoFitStyle"/>). An
  /// <see cref="ChartLabelStyle.Angle"/> or <see cref="ChartLabelStyle.IsStaggered"/> of the style comes first.
  /// </summary>
  public bool IsLabelAutoFit {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>
  /// What crowded labels may do, tried in this order: a smaller font, two rows, line breaks, turned text. When nothing
  /// helps they keep their look, and those in the way of another are left out.
  /// </summary>
  public ChartLabelAutoFitStyles LabelAutoFitStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = ChartLabelAutoFitStyles.DecreaseFont | ChartLabelAutoFitStyles.StaggeredLabels | ChartLabelAutoFitStyles.LabelsAngleStep30 | ChartLabelAutoFitStyles.WordWrap;

  /// <summary>The smallest font auto-fit takes, in points.</summary>
  public int LabelAutoFitMinFontSize {
    get => field;
    set {
      value = Math.Max(5, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 6;

  /// <summary>The largest font auto-fit takes when it may increase it, in points.</summary>
  public int LabelAutoFitMaxFontSize {
    get => field;
    set {
      value = Math.Max(5, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 10;

  /// <summary>Bands and lines across the plot at values of the axis; the zones of a gauge on the value axis.</summary>
  public ChartStripLineCollection StripLines => this.Strips ??= new(this);

  /// <summary>The strip lines, or <see langword="null"/> while nobody asked for them.</summary>
  internal ChartStripLineCollection? Strips { get; private set; }

  /// <summary>Whether <see cref="Minimum"/> follows the data.</summary>
  public bool AutoMinimum => double.IsNaN(this.Minimum);

  /// <summary>Whether <see cref="Maximum"/> follows the data.</summary>
  public bool AutoMaximum => double.IsNaN(this.Maximum);

  /// <summary>Converts a value to its position along the axis, 0 at the start and 1 at the end.</summary>
  public double ValueToPosition(double value, double min, double max) {
    if (Math.Abs(max - min) < double.Epsilon)
      return 0.5;

    double position;
    if (this.ScaleType == ChartScaleType.Logarithmic) {
      if (value <= 0 || min <= 0)
        return 0;

      var logMin = Math.Log10(min);
      position = (Math.Log10(value) - logMin) / (Math.Log10(max) - logMin);
    } else
      position = (value - min) / (max - min);

    return this.Inverted ? 1 - position : position;
  }

  /// <summary>Converts a position along the axis (0 to 1) back to a value.</summary>
  public double PositionToValue(double position, double min, double max) {
    if (this.Inverted)
      position = 1 - position;

    if (this.ScaleType == ChartScaleType.Logarithmic) {
      if (min <= 0)
        return min;

      var logMin = Math.Log10(min);
      return Math.Pow(10, logMin + position * (Math.Log10(max) - logMin));
    }

    return min + position * (max - min);
  }

  /// <summary>Round bounds and an interval for a data range: about <paramref name="targetTickCount"/> labels at 1, 2 or 5 × 10ⁿ.</summary>
  public static (double Min, double Max, double Interval) CalculateNiceBounds(double dataMin, double dataMax, int targetTickCount = 5) {
    if (double.IsNaN(dataMin) || double.IsInfinity(dataMin) || double.IsNaN(dataMax) || double.IsInfinity(dataMax))
      return (0, 1, 0.2);

    if (dataMin >= dataMax) {
      dataMax = dataMin + 1;
      if (dataMin > 0)
        dataMin = 0;
    }

    var range = NiceNumber(dataMax - dataMin, false);
    var interval = NiceNumber(range / Math.Max(1, targetTickCount - 1), true);
    var min = Math.Floor(dataMin / interval) * interval;
    var max = Math.Ceiling(dataMax / interval) * interval;
    return (min, max, interval);
  }

  /// <summary>A label for <paramref name="value"/>: a category, a date, or the number in <see cref="ChartLabelStyle.Format"/>.</summary>
  public string FormatValue(double value) {
    if (this.ScaleType == ChartScaleType.Category && this.Categories is { } categories) {
      var index = (int)Math.Round(value);
      if (index >= 0 && index < categories.Length)
        return categories[index];
    }

    var format = this.LabelStyle.Format;
    if ((this.ScaleType == ChartScaleType.DateTime || ChartIntervals.IsDate(this.Layout.ValueType)) && value is >= -657435 and <= 2958465)
      return DateTime.FromOADate(value).ToString(!string.IsNullOrEmpty(format) ? format
        : this.Layout.ValueType == ChartValueType.Time || this.Layout.IntervalType is ChartIntervalType.Hours or ChartIntervalType.Minutes ? "t"
        : this.Layout.IntervalType is ChartIntervalType.Seconds or ChartIntervalType.Milliseconds ? "T" : "d", CultureInfo.CurrentCulture);

    if (string.IsNullOrEmpty(format))
      return Math.Round(value, 10).ToString(CultureInfo.CurrentCulture);

    try {
      return value.ToString(format, CultureInfo.CurrentCulture);
    } catch (FormatException) {
      return value.ToString(CultureInfo.CurrentCulture);
    }
  }

  /// <summary>The ticks, labels and extent the last layout pass computed.</summary>
  internal AxisLayout Layout { get; } = new();

  private static double NiceNumber(double range, bool round) {
    var exponent = Math.Floor(Math.Log10(range));
    var fraction = range / Math.Pow(10, exponent);
    var nice = round
      ? fraction < 1.5 ? 1 : fraction < 3 ? 2 : fraction < 7 ? 5 : 10
      : fraction <= 1 ? 1 : fraction <= 2 ? 2 : fraction <= 5 ? 5 : 10;
    return nice * Math.Pow(10, exponent);
  }
}

/// <summary>The grid lines of an axis.</summary>
public class ChartGrid : ChartIntervalElement {
  /// <summary>Lines at the values of the axis.</summary>
  public ChartGrid() : base(ChartIntervalType.NotSet) { }

  /// <summary>Whether the lines are drawn.</summary>
  public bool Enabled {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>The lines' colour; <see cref="Color.Empty"/> takes the theme's grid colour.</summary>
  public Color LineColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>The lines' width in pixels at 96 dpi.</summary>
  public int LineWidth {
    get => field;
    set {
      value = Math.Max(1, value);
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  } = 1;

  /// <summary>The lines' dash pattern.</summary>
  public ChartLineStyle LineDashStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  internal DashStyle Dash => this.LineDashStyle switch {
    ChartLineStyle.Dash => DashStyle.Dash,
    ChartLineStyle.Dot => DashStyle.Dot,
    ChartLineStyle.DashDot => DashStyle.DashDot,
    ChartLineStyle.DashDotDot => DashStyle.DashDotDot,
    _ => DashStyle.Solid,
  };
}

/// <summary>How the labels of an axis look.</summary>
public sealed class ChartLabelStyle : ChartIntervalElement {
  /// <summary>Labels at the values of the axis.</summary>
  public ChartLabelStyle() : base(ChartIntervalType.NotSet) { }

  /// <summary>
  /// Whether the labels at the ends of the axis are shown. Labels of numbers have ends only where the first stands at the
  /// start of the axis; dates less than half an interval from an end count as one.
  /// </summary>
  public bool IsEndLabelVisible {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>Whether the labels are shown.</summary>
  public bool Enabled {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>The number or date format (<c>N1</c>, <c>C0</c>, <c>d</c>); empty uses the general format.</summary>
  public string? Format {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The labels' colour; <see cref="Color.Empty"/> takes the theme's text colour.</summary>
  public Color ForeColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Repaint();
    }
  }

  /// <summary>How far the labels are turned in degrees, clockwise, -90 to 90. Anything but 0 ends <see cref="ChartAxis.IsLabelAutoFit"/>'s choice.</summary>
  public int Angle {
    get => field;
    set {
      value = Math.Clamp(value, -90, 90);
      if (field == value)
        return;

      field = value;
      if (value is not (0 or 90 or -90))
        this.IsStaggered = false;
      this.Changed();
    }
  }

  /// <summary>Whether the labels stand in two rows by turns; sets <see cref="Angle"/> back to 0.</summary>
  public bool IsStaggered {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value)
        this.Angle = 0;
      this.Changed();
    }
  }

  /// <summary>The labels' font; <see langword="null"/> takes the chart's.</summary>
  public Font? Font {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }
}

/// <summary>What the labels of a crowded axis may do to find room (<see cref="ChartAxis.LabelAutoFitStyle"/>).</summary>
[Flags]
public enum ChartLabelAutoFitStyles {
  /// <summary>Nothing.</summary>
  None = 0,

  /// <summary>Start with the largest font allowed instead of their own.</summary>
  IncreaseFont = 1,

  /// <summary>Take a smaller font.</summary>
  DecreaseFont = 2,

  /// <summary>Stand in two rows by turns.</summary>
  StaggeredLabels = 4,

  /// <summary>Turn by 30, 60 or 90 degrees.</summary>
  LabelsAngleStep30 = 8,

  /// <summary>Turn by 45 or 90 degrees.</summary>
  LabelsAngleStep45 = 16,

  /// <summary>Turn by 90 degrees.</summary>
  LabelsAngleStep90 = 32,

  /// <summary>Break lines at spaces.</summary>
  WordWrap = 64,
}

/// <summary>The ticks and labels of an axis as the last layout pass computed them.</summary>
internal sealed class AxisLayout {
  public double[] Values = [];
  public int[] Pixels = [];
  public string[] Labels = [];
  public Rectangle[] LabelBounds = [];
  public int Count;

  /// <summary>The look of the labels: their own, or the one auto-fit chose.</summary>
  public Font Font;
  public int Angle;
  public bool Staggered;
  public bool Fitted;

  /// <summary>Whether labels beside the plot were too long in every look and end in an ellipsis.</summary>
  public bool Cut;

  /// <summary>The lines of the labels broken into several, or <see langword="null"/> while none is.</summary>
  public string[]?[]? Lines;

  /// <summary>Whether the axis is drawn at all in its area.</summary>
  public bool Shown;

  /// <summary>Which edge of the plot the axis runs along.</summary>
  public AxisEdge Edge;

  /// <summary>Where the line of the axis runs, and where its marks and labels start: the edge of the plot unless axes cross.</summary>
  public int Line, Marks;

  /// <summary>The parts of an axis with scale breaks, or <see langword="null"/> while it is whole.</summary>
  public ScaleSegment[]? Segments;

  /// <summary>The range and interval in effect.</summary>
  public double Min, Max, Interval;

  /// <summary>The first and the last value of the whole axis, and those shown, in the terms of the application: categories count from 1.</summary>
  public double First, Last, ViewStart, ViewEnd;

  /// <summary>Whether only a part of the axis is shown.</summary>
  public bool Zoomed;

  /// <summary>The unit of <see cref="Interval"/>.</summary>
  public ChartIntervalType IntervalType;

  /// <summary>What the values along the axis are.</summary>
  public ChartValueType ValueType;

  /// <summary>How many slots of categories there are, or 0 on an axis of values.</summary>
  public int Slots;

  /// <summary>Whether the labels are repeated otherwise than the axis, so that its lines and marks are not at the labels.</summary>
  public bool OwnLabels;

  /// <summary>Whether the area has nothing to show and leaves the axis out with all that belongs to it.</summary>
  public bool Off;

  /// <summary>Whether the labels are custom ones.</summary>
  public bool HasCustomLabels;

  /// <summary>Where the labels and the title went; hit testing uses it.</summary>
  public Rectangle Bounds;

  /// <summary>Where the title went.</summary>
  public Rectangle TitleBounds;

  public void Reset() {
    this.Count = this.Slots = 0;
    this.Segments = null;
    this.Shown = this.Off = this.Cut = this.OwnLabels = this.HasCustomLabels = this.Zoomed = false;
    this.IntervalType = ChartIntervalType.Number;
    this.ValueType = ChartValueType.Auto;
    this.Bounds = this.TitleBounds = Rectangle.Empty;
  }

  public void Add(double value, string label) {
    if (this.Values.Length <= this.Count) {
      var size = Math.Max(8, this.Values.Length * 2);
      Array.Resize(ref this.Values, size);
      Array.Resize(ref this.Pixels, size);
      Array.Resize(ref this.Labels, size);
      Array.Resize(ref this.LabelBounds, size);
    }

    this.Values[this.Count] = value;
    this.Labels[this.Count++] = label;
  }
}

/// <summary>The edge of the plot an axis runs along.</summary>
internal enum AxisEdge { Bottom, Left, Right, Top }
