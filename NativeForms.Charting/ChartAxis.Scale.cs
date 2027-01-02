using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>What an axis ends in (<see cref="ChartAxis.ArrowStyle"/>).</summary>
public enum ChartAxisArrowStyle : byte {
  /// <summary>Nothing.</summary>
  None,

  /// <summary>A filled triangle.</summary>
  Triangle,

  /// <summary>A longer triangle with a notch.</summary>
  SharpTriangle,

  /// <summary>Two lines.</summary>
  Lines,
}

/// <summary>How many steps an axis without an interval of its own takes (<see cref="ChartAxis.IntervalAutoMode"/>).</summary>
public enum ChartIntervalAutoMode : byte {
  /// <summary>About five, whatever the size of the chart.</summary>
  FixedCount,

  /// <summary>As many as the length of the axis has room for.</summary>
  VariableCount,
}

/// <content>Where an axis runs, what it ends in, and how it counts.</content>
public partial class ChartAxis {
  /// <summary>
  /// The value of this axis at which the axis across it runs: <see cref="double.NaN"/> (the default) at the edge of the
  /// plot, <see cref="double.MinValue"/> and <see cref="double.MaxValue"/> at the ends of the range.
  /// </summary>
  public double Crossing {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>Whether marks and labels go with an axis moved into the plot by <see cref="Crossing"/> of the other one, or stay at the edge.</summary>
  public bool IsMarksNextToAxis {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>What the axis ends in at its high values.</summary>
  public ChartAxisArrowStyle ArrowStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  private ChartIntervalAutoMode? _intervalMode;

  /// <summary>How many steps the axis takes without an <see cref="ChartIntervalElement.Interval"/>; value axes follow their length, category axes take about five.</summary>
  public ChartIntervalAutoMode IntervalAutoMode {
    get => _intervalMode ?? (this.IsXAxis ? ChartIntervalAutoMode.FixedCount : ChartIntervalAutoMode.VariableCount);
    set {
      if (this.IntervalAutoMode == value)
        return;

      _intervalMode = value;
      this.Changed();
    }
  }

  /// <summary>How many ticks to aim at along a length; fewer than three would leave most of a short plot empty.</summary>
  internal int StepsFor(int length, int stepLength) => this.IntervalAutoMode == ChartIntervalAutoMode.FixedCount ? 5 : Math.Clamp(length / stepLength, 3, 10);

  /// <summary>The base of a logarithmic axis: the factor between two of its steps.</summary>
  public double LogarithmBase {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, 2);
      this.Set(ref field, value);
    }
  } = 10;

  /// <summary>How the axis line is broken.</summary>
  public ChartLineStyle LineDashStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where along a level axis its title is; an upright one has it above.</summary>
  public ChartAlignment TitleAlignment {
    get => field;
    set => this.Set(ref field, value);
  } = ChartAlignment.Center;

  /// <summary>The tip shown while the pointer rests on the axis, its labels or its title.</summary>
  public string ToolTip {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>Whether every second step of the axis is a band across the plot.</summary>
  public bool IsInterlaced {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of the bands of <see cref="IsInterlaced"/>; <see cref="Color.Empty"/> takes a shade of the theme.</summary>
  public Color InterlacedColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How a value axis leaves out ranges without data.</summary>
  public ChartScaleBreakStyle ScaleBreakStyle {
    get => this.Breaks ??= new() { Parent = this };
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (this.Breaks == value)
        return;

      value.Parent = this;
      this.Breaks = value;
      this.Changed();
    }
  }

  /// <summary>The scale breaks, or <see langword="null"/> while nobody asked for them.</summary>
  internal ChartScaleBreakStyle? Breaks { get; private set; }

  /// <summary>Converts a value to its position along the axis as last laid out, scale breaks and all.</summary>
  internal double PlaceOf(double value, double min, double max) {
    if (this.Layout.Segments is not { } segments)
      return this.ValueToPosition(value, min, max);

    var place = 0d;
    for (var i = 0; i < segments.Length; ++i) {
      ref readonly var segment = ref segments[i];
      if (value <= segment.Max || i == segments.Length - 1) {
        place = value >= segment.Min || i == 0
          ? segment.From + (value - segment.Min) / (segment.Max - segment.Min) * (segment.To - segment.From)
          : segments[i - 1].To + (value - segments[i - 1].Max) / (segment.Min - segments[i - 1].Max) * (segment.From - segments[i - 1].To);
        break;
      }
    }

    return this.Inverted ? 1 - place : place;
  }

  /// <summary>The value at a position along the axis as last laid out.</summary>
  internal double ValueOf(double position, double min, double max) {
    if (this.Layout.Segments is not { } segments)
      return this.PositionToValue(position, min, max);

    if (this.Inverted)
      position = 1 - position;
    for (var i = 0; i < segments.Length; ++i) {
      ref readonly var segment = ref segments[i];
      if (position > segment.To && i < segments.Length - 1)
        continue;

      if (position >= segment.From || i == 0)
        return segment.Min + (position - segment.From) / (segment.To - segment.From) * (segment.Max - segment.Min);
      return segments[i - 1].Max + (position - segments[i - 1].To) / (segment.From - segments[i - 1].To) * (segment.Min - segments[i - 1].Max);
    }

    return max;
  }
}
