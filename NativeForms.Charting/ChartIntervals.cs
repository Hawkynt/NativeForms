using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>The unit of a distance on an axis.</summary>
public enum ChartIntervalType : byte {
  /// <summary>Chosen from the range of the axis; a number where the distance is set.</summary>
  Auto,

  /// <summary>A number; on an axis of dates it counts days.</summary>
  Number,

  /// <summary>Calendar years.</summary>
  Years,

  /// <summary>Calendar months.</summary>
  Months,

  /// <summary>Weeks.</summary>
  Weeks,

  /// <summary>Days.</summary>
  Days,

  /// <summary>Hours.</summary>
  Hours,

  /// <summary>Minutes.</summary>
  Minutes,

  /// <summary>Seconds.</summary>
  Seconds,

  /// <summary>Milliseconds.</summary>
  Milliseconds,

  /// <summary>As for the axis.</summary>
  NotSet,
}

/// <summary>What the values of a series are, which decides how an axis steps through and shows them.</summary>
public enum ChartValueType : byte {
  /// <summary>Taken from the values added: dates are dates, anything else is a number.</summary>
  Auto,

  /// <summary>Numbers.</summary>
  Double,

  /// <summary>Numbers.</summary>
  Single,

  /// <summary>Numbers.</summary>
  Int32,

  /// <summary>Numbers.</summary>
  Int64,

  /// <summary>Numbers.</summary>
  UInt32,

  /// <summary>Numbers.</summary>
  UInt64,

  /// <summary>Texts: the points' axis labels.</summary>
  String,

  /// <summary>Dates with a time (OLE automation dates).</summary>
  DateTime,

  /// <summary>Dates.</summary>
  Date,

  /// <summary>Times of a day.</summary>
  Time,

  /// <summary>Dates with a time and an offset.</summary>
  DateTimeOffset,
}

/// <summary>Whether an axis is shown.</summary>
public enum ChartAxisEnabled : byte {
  /// <summary>A primary axis always, a secondary one when a series uses it.</summary>
  Auto,

  /// <summary>Always.</summary>
  True,

  /// <summary>Never.</summary>
  False,
}

/// <summary>Where a tick mark is drawn.</summary>
public enum ChartTickMarkStyle : byte {
  /// <summary>Nowhere.</summary>
  None,

  /// <summary>From the axis to the outside.</summary>
  OutsideArea,

  /// <summary>From the axis into the plot.</summary>
  InsideArea,

  /// <summary>Half to each side.</summary>
  AcrossAxis,
}

/// <summary>Something repeated along an axis: its labels, grid lines or tick marks, or the axis itself.</summary>
public abstract class ChartIntervalElement : ChartElement {
  private protected ChartIntervalElement(ChartIntervalType type) => this.IntervalType = this.IntervalOffsetType = type;

  /// <summary>The distance; 0 or <see cref="double.NaN"/> (the default) follows the axis, and on the axis picks a round one.</summary>
  public double Interval {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How far the first one is moved from its place; 0 or <see cref="double.NaN"/> not at all.</summary>
  public double IntervalOffset {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The unit of <see cref="Interval"/>.</summary>
  public ChartIntervalType IntervalType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The unit of <see cref="IntervalOffset"/>; automatic or not set takes that of <see cref="IntervalType"/>.</summary>
  public ChartIntervalType IntervalOffsetType {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether it is repeated otherwise than its axis.</summary>
  internal bool HasOwnInterval => this.Interval > 0 || ChartIntervals.IsDate(this.IntervalType) || this.IntervalOffset is not (0 or double.NaN);

  private protected void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }
}

/// <summary>The marks at the values of an axis (<see cref="ChartAxis.MajorTickMark"/>, <see cref="ChartAxis.MinorTickMark"/>).</summary>
public sealed class ChartTickMark : ChartGrid {
  /// <summary>Which side of the axis the marks are on.</summary>
  public ChartTickMarkStyle TickMarkStyle {
    get => field;
    set => this.Set(ref field, value);
  } = ChartTickMarkStyle.OutsideArea;

  /// <summary>The length in percent of the chart's height (of its width at an upright axis); 0 (the default) takes <see cref="ChartAxis.MajorTickLength"/>.</summary>
  public float Size {
    get => field;
    set => this.Set(ref field, float.IsFinite(value) ? Math.Max(0, value) : 0);
  }
}

/// <summary>Distances in calendar units, as DataVisualization steps through and aligns them.</summary>
internal static class ChartIntervals {
  /// <summary>The dates an OLE automation date can hold with room to step.</summary>
  private const double Earliest = -657000, Latest = 2958000;

  /// <summary>More lines than this are none.</summary>
  public const int Limit = 1000;

  public static bool IsDate(ChartIntervalType type) => type is > ChartIntervalType.Number and < ChartIntervalType.NotSet;

  public static bool IsDate(ChartValueType type) => type >= ChartValueType.DateTime;

  public static bool Holds(double date) => date is >= Earliest and <= Latest;

  /// <summary>The distance from <paramref name="at"/> to the next of a unit.</summary>
  public static double Step(double at, double size, ChartIntervalType type) {
    if (!IsDate(type) || !Holds(at) || !double.IsFinite(size))
      return size;

    switch (type) {
      case ChartIntervalType.Years or ChartIntervalType.Months: {
        var months = size * (type == ChartIntervalType.Years ? 12 : 1);
        var whole = Math.Truncate(months);
        // Limited, so that no calendar ends before the range does.
        var date = DateTime.FromOADate(at);
        var length = Math.Clamp(whole, -12 * (date.Year - 100), 12 * (9998 - date.Year));
        return date.AddMonths((int)length).ToOADate() - at + (months - whole) * 30;
      }
      case ChartIntervalType.Weeks:
        return size * 7;
      case ChartIntervalType.Hours:
        return size / 24;
      case ChartIntervalType.Minutes:
        return size / (24 * 60);
      case ChartIntervalType.Seconds:
        return size / (24 * 60 * 60);
      case ChartIntervalType.Milliseconds:
        return size / (24 * 60 * 60 * 1000d);
      default:
        return size;
    }
  }

  /// <summary>The start of the unit <paramref name="at"/> is in.</summary>
  public static double Align(double at, double size, ChartIntervalType type) {
    if (!IsDate(type) || !Holds(at))
      return at;

    var date = DateTime.FromOADate(at);
    size = Math.Max(1, size);
    DateTime start;
    switch (type) {
      case ChartIntervalType.Years:
        start = new(Math.Max(100, Down(date.Year)), 1, 1);
        break;
      case ChartIntervalType.Months:
        start = new(date.Year, size <= 12 ? 1 + Down(date.Month - 1) : 1, 1);
        break;
      case ChartIntervalType.Weeks:
        start = date.Date.AddDays(-(int)date.DayOfWeek);
        break;
      case ChartIntervalType.Days:
        start = new(date.Year, date.Month, Math.Max(1, Down(date.Day)));
        break;
      case ChartIntervalType.Hours:
        start = date.Date.AddHours(Down(date.Hour));
        break;
      case ChartIntervalType.Minutes:
        start = date.Date.AddHours(date.Hour).AddMinutes(Down(date.Minute));
        break;
      case ChartIntervalType.Seconds:
        start = date.Date.AddHours(date.Hour).AddMinutes(date.Minute).AddSeconds(Down(date.Second));
        break;
      default:
        start = date.Date.AddHours(date.Hour).AddMinutes(date.Minute).AddSeconds(date.Second).AddMilliseconds(Down(date.Millisecond));
        break;
    }

    return start.ToOADate();

    int Down(int value) => (int)(Math.Floor(value / size) * size);
  }

  /// <summary>The distance between the labels of a range of dates; a range of whole dates never goes below a day.</summary>
  public static (double Size, ChartIntervalType Type) Automatic(double min, double max, bool wholeDays = false) {
    var minutes = (max - min) * 24 * 60;
    if (!wholeDays && minutes <= 60 * 24 * 3)
      return minutes switch {
        <= 10 / 60000d => (1, ChartIntervalType.Milliseconds),
        <= 50 / 60000d => (4, ChartIntervalType.Milliseconds),
        <= 200 / 60000d => (20, ChartIntervalType.Milliseconds),
        <= 500 / 60000d => (50, ChartIntervalType.Milliseconds),
        <= 7 / 60d => (1, ChartIntervalType.Seconds),
        <= 15 / 60d => (2, ChartIntervalType.Seconds),
        <= 30 / 60d => (5, ChartIntervalType.Seconds),
        <= 1 => (10, ChartIntervalType.Seconds),
        <= 2 => (20, ChartIntervalType.Seconds),
        <= 3 => (30, ChartIntervalType.Seconds),
        <= 10 => (1, ChartIntervalType.Minutes),
        <= 20 => (2, ChartIntervalType.Minutes),
        <= 60 => (5, ChartIntervalType.Minutes),
        <= 120 => (10, ChartIntervalType.Minutes),
        <= 180 => (30, ChartIntervalType.Minutes),
        <= 60 * 12 => (1, ChartIntervalType.Hours),
        <= 60 * 24 => (4, ChartIntervalType.Hours),
        <= 60 * 24 * 2 => (6, ChartIntervalType.Hours),
        _ => (12, ChartIntervalType.Hours),
      };

    var days = max - min;
    return days switch {
      <= 10 => (1, ChartIntervalType.Days),
      <= 20 => (2, ChartIntervalType.Days),
      <= 30 => (3, ChartIntervalType.Days),
      <= 30.5 * 2 => (1, ChartIntervalType.Weeks),
      <= 30.5 * 5 => (2, ChartIntervalType.Weeks),
      <= 30.5 * 12 => (1, ChartIntervalType.Months),
      <= 30.5 * 24 => (3, ChartIntervalType.Months),
      <= 30.5 * 48 => (6, ChartIntervalType.Months),
      _ => (Years(days / 365), ChartIntervalType.Years),
    };

    static double Years(double years) => years switch {
      <= 5 => 1,
      <= 10 => 2,
      _ => Math.Max(1, Math.Floor(years / 5)),
    };
  }

  /// <summary>How many of a unit make about ten steps of a range.</summary>
  public static double SizeFor(double min, double max, ChartIntervalType type) {
    var size = 1d;
    while (size < 1e9 && (max - min) / Step(min, size, type) > 12)
      size *= 2;
    return size;
  }

  /// <summary>Where the steps of an interval start: at zero, or at the minimum of the axis where <see cref="Chart.StepsFromMinimum"/> asks for it.</summary>
  public static double Start(ChartAxis axis, ChartIntervalElement? element)
    => !axis.AutoMinimum && axis.Layout.Slots == 0 && (axis.Interval > 0 || element is { Interval: > 0 }) && axis.Chart is { StepsFromMinimum: true } ? axis.Minimum : 0;

  /// <summary>The unit an element counts in on its axis, and how it is moved.</summary>
  public static TickWalk Walk(ChartAxis axis, ChartIntervalElement? element) {
    var layout = axis.Layout;
    var (size, type) = (layout.Interval, layout.IntervalType);
    if (element is not null) {
      var unit = element.IntervalType == ChartIntervalType.NotSet ? axis.IntervalType : element.IntervalType;
      if (element.Interval > 0)
        (size, type) = (element.Interval, IsDate(unit) ? unit : ChartIntervalType.Number);
      else if (IsDate(unit) && unit != type)
        (size, type) = (SizeFor(layout.Min, layout.Max, unit), unit);
    }

    var mover = element is { IntervalOffset: not (0 or double.NaN) } ? element : axis;
    var offset = mover.IntervalOffset is double.NaN ? 0 : mover.IntervalOffset;
    if (!IsDate(type))
      offset += Start(axis, element);
    return new(layout, size, type, offset, IsDate(mover.IntervalOffsetType) ? mover.IntervalOffsetType : mover.IntervalOffsetType == ChartIntervalType.Number ? ChartIntervalType.Number : type);
  }
}

/// <summary>Goes through the values of an axis at which something is repeated. Nothing here allocates.</summary>
internal struct TickWalk {
  private readonly double _min, _max, _size, _first;
  private readonly ChartIntervalType _type;
  private int _index;
  private double _date;

  public TickWalk(AxisLayout layout, double size, ChartIntervalType type, double offset, ChartIntervalType offsetType) {
    (_min, _max, _size) = (layout.Min, layout.Max, size);
    _index = -1;
    if (layout.Slots > 0) {
      // Slots of categories are numbered from 0 and stand in the middle of their place.
      _type = ChartIntervalType.Number;
      _size = Math.Max(1, Math.Round(size));
      _first = Math.Max(0, Math.Round(offset));
      (_min, _max) = (Math.Max(0, Math.Ceiling(layout.Min)), Math.Min(layout.Slots - 1, Math.Floor(layout.Max)));
      if (_min > _first)
        _first += Math.Ceiling((_min - _first) / _size) * _size;
      return;
    }

    _type = ChartIntervals.Holds(_min) && ChartIntervals.Holds(_max) ? type : ChartIntervalType.Number;
    if (!(size > 0) || (_max - _min) / Math.Max(double.Epsilon, ChartIntervals.Step(_min, size, _type)) > ChartIntervals.Limit)
      _size = 0;
    else if (ChartIntervals.IsDate(_type)) {
      var start = ChartIntervals.Align(_min, size, _type);
      _date = start + ChartIntervals.Step(start, offset, offsetType);
    } else
      _first = Math.Ceiling((_min - offset) / size - 1e-9) * size + offset;
  }

  /// <summary>The distance to the next one.</summary>
  public readonly double Distance => ChartIntervals.Step(this.Current, _size, _type);

  public double Current { get; private set; }

  public bool MoveNext() {
    if (!(_size > 0) || ++_index > ChartIntervals.Limit)
      return false;

    if (!ChartIntervals.IsDate(_type)) {
      this.Current = Math.Round(_first + _index * _size, 10) + 0d; // never -0
      return this.Current <= _max + _size * 1e-9;
    }

    if (_index > 0)
      _date += ChartIntervals.Step(_date, _size, _type);
    for (var skipped = 0; _date < _min - 1e-9 && skipped < ChartIntervals.Limit; ++skipped)
      _date += ChartIntervals.Step(_date, _size, _type);
    this.Current = _date;
    return _date <= _max + 1e-9;
  }
}
