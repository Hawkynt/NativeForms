using System.Collections;
using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// One data point of a <see cref="ChartSeries"/>: an X value and one or more Y values (one for line,
/// bar and pie charts, two for a bubble's position and size, four for a candle's high, low, open and
/// close), plus what is shown for it. Unset appearance comes from the series.
/// </summary>
public partial class ChartPoint : ChartElement {
  private double[] _yValues;

  /// <summary>A point at 0 with the value 0.</summary>
  public ChartPoint() => _yValues = [0];

  /// <summary>A point at 0 with as many values as those of a series, all 0.</summary>
  public ChartPoint(ChartSeries series) {
    ArgumentNullException.ThrowIfNull(series);
    _yValues = new double[ChartDataManipulator.ValuesOf(series)];
  }

  /// <summary>A point at <paramref name="x"/> with the value <paramref name="y"/>.</summary>
  public ChartPoint(double x, double y) {
    this.XValue = x;
    _yValues = [y];
  }

  /// <summary>A point at <paramref name="x"/> with the value <paramref name="y"/> and a label.</summary>
  public ChartPoint(double x, double y, string? label) : this(x, y) => this.Label = label;

  /// <summary>A point at <paramref name="x"/> with several values.</summary>
  public ChartPoint(double x, params double[] yValues) {
    ArgumentNullException.ThrowIfNull(yValues);
    this.XValue = x;
    _yValues = yValues.Length == 0 ? [0] : yValues;
  }

  /// <summary>A point at <paramref name="x"/> with values written as text, separated by commas (<c>"5,3"</c>).</summary>
  public ChartPoint(double x, string yValues) {
    ArgumentNullException.ThrowIfNull(yValues);
    this.XValue = x;
    var parts = TrimmedSplit.Split(yValues, ',');
    _yValues = parts.Length == 0 ? [0] : Array.ConvertAll(parts, static p => double.Parse(p, CultureInfo.InvariantCulture));
  }

  /// <summary>The position on the X axis. Points added with only a value (<see cref="ChartPointCollection.AddY(double)"/>) keep 0 and are placed by their index.</summary>
  public double XValue {
    get => field;
    set {
      if (field.Equals(value))
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The values; the first is the one line, bar and pie charts show.</summary>
  public double[] YValues {
    get => _yValues;
    set {
      ArgumentNullException.ThrowIfNull(value);
      _yValues = value.Length == 0 ? [0] : value;
      this.Changed();
    }
  }

  /// <summary>Adds zeros until there are <paramref name="count"/> values.</summary>
  internal void Widen(int count) {
    if (_yValues.Length < count)
      Array.Resize(ref _yValues, count);
  }

  /// <summary>Takes values a layout pass worked out, without asking for another.</summary>
  internal void SetValues(double[] values) => _yValues = values;

  /// <summary>Shorthand for <see cref="XValue"/>.</summary>
  public double X {
    get => this.XValue;
    set => this.XValue = value;
  }

  /// <summary>Shorthand for the first of <see cref="YValues"/>.</summary>
  public double Y {
    get => _yValues[0];
    set {
      if (_yValues[0].Equals(value))
        return;

      _yValues[0] = value;
      this.Changed();
    }
  }

  /// <summary>The <paramref name="index"/>th value, or <paramref name="fallback"/> when the point has fewer.</summary>
  internal double Value(int index, double fallback) => index < _yValues.Length ? _yValues[index] : fallback;

  /// <summary>
  /// The point's data label; <c>#VALY</c>, <c>#VALX</c>, <c>#PERCENT</c>, <c>#AXISLABEL</c>,
  /// <c>#SERIESNAME</c>, <c>#LEGENDTEXT</c>, <c>#INDEX</c> and <c>#TOTAL</c> are replaced, each with an optional
  /// format (<c>#PERCENT{P0}</c>). Setting it shows the label.
  /// </summary>
  public string? Label {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The label shown: the point's own, or that of its series.</summary>
  internal string? ShownLabel => this.Label ?? (this.Parent as ChartSeries)?.Label;

  /// <summary>The axis label shown: the point's own, or that of its series.</summary>
  internal string? ShownAxisLabel => string.IsNullOrEmpty(this.AxisLabel) ? (this.Parent as ChartSeries)?.AxisLabel : this.AxisLabel;

  /// <summary>The text the category axis shows for the point instead of its X value.</summary>
  public string? AxisLabel {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The point's text in the legend of a pie or donut; its axis label or X value by default.</summary>
  public string? LegendText {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The text of the point's hover tip; the series' tip, or "name: value", by default.</summary>
  public string? ToolTip { get; set; }

  /// <summary>The point's colour; <see cref="Color.Empty"/> takes the series' (or, in a pie, the palette's).</summary>
  public Color Color {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The point's marker; <see langword="null"/> takes the series'.</summary>
  public ChartMarkerStyle? MarkerStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether the point's value is drawn as a label, as for the whole series with <see cref="ChartSeries.IsValueShownAsLabel"/>.</summary>
  public bool IsValueShownAsLabel {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether the point is a gap: it keeps its place but draws nothing.</summary>
  public bool IsEmpty {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether a legend click hid the point (a pie slice).</summary>
  internal bool Hidden { get; set; }

  /// <inheritdoc/>
  public override string ToString() => Culture.Format(CultureInfo.InvariantCulture, $"{this.XValue}, {string.Join(";", _yValues)}");
}

/// <summary>
/// The points of a series, with the ways Windows Forms charting fills them: <see cref="AddXY(double, double)"/>,
/// <see cref="AddY(double)"/> and binding to value sequences (<see cref="DataBindY"/>, <see cref="DataBindXY"/>)
/// or to items through selectors (<see cref="DataBind{T}(IEnumerable{T}, Func{T, double}, Func{T, double})"/>).
/// Nothing reads members by name, so it is trim- and NativeAOT-safe.
/// </summary>
public partial class ChartPointCollection : ChartElementCollection<ChartPoint> {
  private readonly ChartSeries? _series;

  internal ChartPointCollection(ChartSeries owner) : base(owner) => _series = owner;

  private protected override void Adopt(ChartPoint item) {
    base.Adopt(item);
    if (_series is not null)
      item.Widen(_series.YValuesPerPoint);
  }

  /// <summary>Takes what the values are from the first one that tells, unless the application said it.</summary>
  private void Note(object? x, object? y) {
    if (_series is null)
      return; // a list of the application's own

    if (_series.XValueType == ChartValueType.Auto && x is DateTime or DateTimeOffset or TimeSpan)
      _series.XValueType = TypeOf(x);
    if (_series.YValueType == ChartValueType.Auto && y is DateTime or DateTimeOffset or TimeSpan)
      _series.YValueType = TypeOf(y);

    static ChartValueType TypeOf(object value) => value is TimeSpan ? ChartValueType.Time : ChartValueType.DateTime;
  }

  /// <summary>Adds a point with one or several values, placed by its index; returns the point.</summary>
  public ChartPoint Add(params double[] y) {
    var point = new ChartPoint(0, y);
    this.Add(point);
    return point;
  }

  /// <summary>Adds a point at <paramref name="x"/> with the value <paramref name="y"/>; returns its index.</summary>
  public int AddXY(double x, double y) {
    this.Add(new ChartPoint(x, y));
    return this.Count - 1;
  }

  /// <summary>Adds a point at <paramref name="x"/> with several values (a bubble's or a candle's); returns its index.</summary>
  public int AddXY(double x, params double[] yValues) {
    this.Add(new ChartPoint(x, yValues));
    return this.Count - 1;
  }

  /// <summary>
  /// Adds a point from values of any simple type: numbers, dates (as OLE automation dates) or text (as
  /// the point's axis label, the point then placed by its index). Returns its index.
  /// </summary>
  public int AddXY(object xValue, params object[] yValues) {
    ArgumentNullException.ThrowIfNull(yValues);
    var point = new ChartPoint(0, Array.ConvertAll(yValues, ToDouble));
    if (xValue is string text)
      point.AxisLabel = text;
    else
      point.XValue = ToDouble(xValue);
    this.Note(xValue, yValues.Length > 0 ? yValues[0] : null);
    this.Add(point);
    return this.Count - 1;
  }

  /// <summary>Adds a point with the value <paramref name="y"/>, placed by its index; returns the index.</summary>
  public int AddY(double y) {
    this.Add(new ChartPoint(0, y));
    return this.Count - 1;
  }

  /// <summary>Adds a point with several values, placed by its index; returns the index.</summary>
  public int AddY(params double[] yValues) {
    this.Add(new ChartPoint(0, yValues));
    return this.Count - 1;
  }

  /// <summary>Replaces the points with one per value of the sequences (one sequence per Y value), placed by index.</summary>
  public void DataBindY(params IEnumerable[] yValues) => this.DataBindXY(null, yValues);

  /// <summary>
  /// Replaces the points with one per element of <paramref name="xValues"/> and the matching elements of
  /// <paramref name="yValues"/> (one sequence per Y value). Text X values become axis labels.
  /// </summary>
  public void DataBindXY(IEnumerable? xValues, params IEnumerable[] yValues) {
    ArgumentNullException.ThrowIfNull(yValues);
    if (yValues.Length == 0)
      throw new ArgumentException("At least one sequence of Y values is needed.", nameof(yValues));

    var columns = Array.ConvertAll(yValues, static s => s.Cast<object?>().ToArray());
    var xs = xValues?.Cast<object?>().ToArray();
    var count = columns.Min(static c => c.Length);
    if (xs is not null)
      count = Math.Min(count, xs.Length);

    var points = new ChartPoint[count];
    for (var i = 0; i < count; ++i) {
      var ys = new double[columns.Length];
      for (var c = 0; c < columns.Length; ++c)
        ys[c] = ToDouble(columns[c][i]);
      var point = new ChartPoint(0, ys);
      switch (xs?[i]) {
        case null:
          break;
        case string text:
          point.AxisLabel = text;
          break;
        case var x:
          point.XValue = ToDouble(x);
          break;
      }

      points[i] = point;
    }

    if (count > 0)
      this.Note(xs?[0], columns[0][0]);
    this.Replace(points);
  }

  /// <summary>Replaces the points with one per item, its X and Y read by the selectors.</summary>
  public void DataBind<T>(IEnumerable<T> items, Func<T, double> x, Func<T, double> y) {
    ArgumentNullException.ThrowIfNull(items);
    ArgumentNullException.ThrowIfNull(x);
    ArgumentNullException.ThrowIfNull(y);
    this.Replace(items.Select(i => new ChartPoint(x(i), y(i))));
  }

  /// <summary>Replaces the points with one per item, its axis label and value read by the selectors.</summary>
  public void DataBind<T>(IEnumerable<T> items, Func<T, string?> label, Func<T, double> y) {
    ArgumentNullException.ThrowIfNull(items);
    ArgumentNullException.ThrowIfNull(label);
    ArgumentNullException.ThrowIfNull(y);
    this.Replace(items.Select(i => new ChartPoint(0, y(i)) { AxisLabel = label(i) }));
  }

  /// <summary>Replaces the points with one per item, its value read by the selector and placed by index.</summary>
  public void DataBindY<T>(IEnumerable<T> items, Func<T, double> y) {
    ArgumentNullException.ThrowIfNull(items);
    ArgumentNullException.ThrowIfNull(y);
    this.Replace(items.Select(i => new ChartPoint(0, y(i))));
  }

  /// <summary>Adds a point a layout pass worked out, without asking for another.</summary>
  internal void Fill(ChartPoint point) {
    point.Parent = _series;
    this.Items.Add(point);
  }

  private void Replace(IEnumerable<ChartPoint> points) {
    foreach (var p in this.Items)
      this.Release(p);
    this.Items.Clear();
    this.AddRange(points);
  }

  /// <summary>A value as a double: numbers as they are, dates as OLE automation dates, text parsed; anything else is 0.</summary>
  internal static double ToDouble(object? value) => value switch {
    null => 0,
    double d => d,
    DateTime date => date.ToOADate(),
    DateTimeOffset offset => offset.UtcDateTime.ToOADate(),
    TimeSpan span => span.TotalDays,
    string text => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0,
    IConvertible convertible => convertible.ToDouble(CultureInfo.InvariantCulture),
    _ => 0,
  };
}
