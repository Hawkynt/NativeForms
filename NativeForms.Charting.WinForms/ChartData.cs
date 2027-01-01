using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>A price bar of a candlestick or OHLC chart.</summary>
public class OHLCDataPoint : IChartItem {
  /// <summary>When it is.</summary>
  public DateTime Date { get; set; }

  /// <summary>The first price.</summary>
  public double Open { get; set; }

  /// <summary>The highest price.</summary>
  public double High { get; set; }

  /// <summary>The lowest value.</summary>
  public double Low { get; set; }

  /// <summary>The last price.</summary>
  public double Close { get; set; }

  /// <summary>How much was traded; not drawn.</summary>
  public double Volume { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>Whether the price rose.</summary>
  public bool IsBullish => this.Close >= this.Open;

  /// <summary>One without values.</summary>
  public OHLCDataPoint() { }

  /// <summary>One with its values.</summary>
  public OHLCDataPoint(DateTime date, double open, double high, double low, double close, double volume = 0) {
    this.Date = date;
    this.Open = open;
    this.High = high;
    this.Low = low;
    this.Close = close;
    this.Volume = volume;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Date);
    hash.Add(this.Open);
    hash.Add(this.High);
    hash.Add(this.Low);
    hash.Add(this.Close);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(0, this.High, this.Low, this.Open, this.Close) { AxisLabel = this.Date.ToString("d", CultureInfo.CurrentCulture) };
    point.Tag = this;
    return point;
  }
}

/// <summary>The price bars of a chart.</summary>
public sealed class OHLCDataCollection(Chart? owner) : ChartItemCollection<OHLCDataPoint>(owner);

/// <summary>A node of a treemap, sunburst or icicle chart: below another by <see cref="ParentId"/>, or in its <see cref="Children"/>.</summary>
public class HierarchicalDataPoint : IChartItem {
  /// <summary>What others refer to it by.</summary>
  public string? Id { get; set; }

  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>The <see cref="Id"/> of the node it is below.</summary>
  public string? ParentId { get; set; }

  /// <summary>How much it is.</summary>
  public double Value { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>The nodes below this one.</summary>
  public List<HierarchicalDataPoint>? Children { get; set; } = [];

  /// <summary>How deep the node stands, once <see cref="HierarchicalDataCollection.BuildTree"/> ran.</summary>
  public int Depth { get; internal set; }

  void IChartItem.AddTo(ref HashCode hash) => this.AddTo(ref hash, 0);

  private void AddTo(ref HashCode hash, int depth) {
    hash.Add(this.Id);
    hash.Add(this.Label);
    hash.Add(this.ParentId);
    hash.Add(this.Value);
    hash.Add(this.Color);
    if (this.Children is not { Count: > 0 } children || depth > MaxDepth)
      return;

    hash.Add(children.Count);
    foreach (var child in children)
      child.AddTo(ref hash, depth + 1);
  }

  /// <summary>Nodes in a circle must not hang the chart.</summary>
  internal const int MaxDepth = 64;

  ChartPoint IChartItem.ToPoint() => this.ToPoint(this.Id ?? string.Empty, this.ParentId);

  internal ChartNode ToPoint(string id, string? parentId) => new(id, this.Label ?? id, this.Value, parentId) { Color = this.Color ?? default, Tag = this };

  /// <summary>One without values.</summary>
  public HierarchicalDataPoint() { }

  /// <summary>One with its values.</summary>
  public HierarchicalDataPoint(string id, string label, double value, string? parentId = null) {
    this.Id = id;
    this.Label = label;
    this.Value = value;
    this.ParentId = parentId;
  }
}

/// <summary>The nodes of a chart.</summary>
public sealed class HierarchicalDataCollection(Chart? owner) : ChartItemCollection<HierarchicalDataPoint>(owner) {
  /// <summary>Puts every node into the <see cref="HierarchicalDataPoint.Children"/> of its parent; returns the one without a parent, the last if there are several.</summary>
  public HierarchicalDataPoint? BuildTree() {
    var lookup = new Dictionary<string, HierarchicalDataPoint>(StringComparer.Ordinal);
    HierarchicalDataPoint? root = null;
    foreach (var item in this)
      lookup[item.Id ?? string.Empty] = item;

    foreach (var item in this)
      if (string.IsNullOrEmpty(item.ParentId)) {
        root = item;
        item.Depth = 0;
      } else if (lookup.TryGetValue(item.ParentId, out var parent)) {
        (parent.Children ??= []).Add(item);
        item.Depth = parent.Depth + 1;
      }

    return root;
  }
}

/// <summary>A place of a connection map.</summary>
public class NetworkNode : IChartItem {
  /// <summary>What others refer to it by.</summary>
  public string? Id { get; set; }

  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>How large it is drawn.</summary>
  public double Size { get; set; } = 1;

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Where it is, from 0 to 100 in each direction, upwards.</summary>
  public PointF Position { get; set; }

  /// <summary>What it belongs to; not drawn.</summary>
  public string? Group { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public NetworkNode() { }

  /// <summary>One with its values.</summary>
  public NetworkNode(string id, string? label = null, double size = 1) {
    this.Id = id;
    this.Label = label ?? id;
    this.Size = size;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Id);
    hash.Add(this.Label);
    hash.Add(this.Size);
    hash.Add(this.Color);
    hash.Add(this.Position);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new ChartNode(this.Id ?? string.Empty, this.Label ?? this.Id ?? string.Empty, this.Position.Y) { XValue = this.Position.X, YValues = [this.Position.Y, this.Size] };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The places of a chart.</summary>
public sealed class NetworkNodeCollection(Chart? owner) : ChartItemCollection<NetworkNode>(owner);

/// <summary>A connection between two places of a connection map.</summary>
public class NetworkEdge : IChartItem {
  /// <summary>The <see cref="NetworkNode.Id"/> it starts from.</summary>
  public string? Source { get; set; }

  /// <summary>Where it leads: an <see cref="NetworkNode.Id"/>.</summary>
  public string? Target { get; set; }

  /// <summary>How much it counts.</summary>
  public double Weight { get; set; } = 1;

  /// <summary>Whether it leads one way; not drawn.</summary>
  public bool Directed { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public NetworkEdge() { }

  /// <summary>One with its values.</summary>
  public NetworkEdge(string source, string target, double weight = 1, bool directed = false) {
    this.Source = source;
    this.Target = target;
    this.Weight = weight;
    this.Directed = directed;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Source);
    hash.Add(this.Target);
    hash.Add(this.Weight);
    hash.Add(this.Color);
    hash.Add(this.Label);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new ChartLink(this.Source ?? string.Empty, this.Target ?? string.Empty, this.Weight) { Label = this.Label };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The connections of a chart.</summary>
public sealed class NetworkEdgeCollection(Chart? owner) : ChartItemCollection<NetworkEdge>(owner);

/// <summary>A task of a Gantt chart.</summary>
public class GanttTaskData : IChartItem {
  /// <summary>What others refer to it by.</summary>
  public string? Id { get; set; }

  /// <summary>Its name.</summary>
  public string? Name { get; set; }

  /// <summary>Where it starts.</summary>
  public DateTime Start { get; set; }

  /// <summary>Where it ends.</summary>
  public DateTime End { get; set; }

  /// <summary>How much is done, in percent.</summary>
  public double Progress { get; set; }

  /// <summary>The <see cref="Id"/>s of the tasks it waits for.</summary>
  public List<string>? Dependencies { get; set; } = [];

  /// <summary>Who does it; not drawn.</summary>
  public string? Resource { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>What it belongs to; not drawn.</summary>
  public string? Group { get; set; }

  /// <summary>Whether it is a moment rather than a stretch of time.</summary>
  public bool IsMilestone { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>How long the task takes.</summary>
  public TimeSpan Duration => this.End - this.Start;

  /// <summary>One without values.</summary>
  public GanttTaskData() { }

  /// <summary>One with its values.</summary>
  public GanttTaskData(string id, string name, DateTime start, DateTime end) {
    this.Id = id;
    this.Name = name;
    this.Start = start;
    this.End = end;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Id);
    hash.Add(this.Name);
    hash.Add(this.Start);
    hash.Add(this.End);
    hash.Add(this.Progress);
    foreach (var value in this.Dependencies ?? [])
      hash.Add(value);
    hash.Add(this.Color);
    hash.Add(this.IsMilestone);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new GanttTask(this.Id ?? string.Empty, this.Name ?? string.Empty, this.Start, this.End, this.Dependencies?.ToArray() ?? []) { Progress = this.Progress, IsMilestone = this.IsMilestone };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The tasks of a chart.</summary>
public sealed class GanttTaskCollection(Chart? owner) : ChartItemCollection<GanttTaskData>(owner);

/// <summary>An event of a timeline chart.</summary>
public class TimelineEventData : IChartItem {
  /// <summary>When it is.</summary>
  public DateTime Date { get; set; }

  /// <summary>Its heading.</summary>
  public string? Title { get; set; }

  /// <summary>The text under the heading.</summary>
  public string? Description { get; set; }

  /// <summary>A picture; not drawn.</summary>
  public IImage? Icon { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Its name.</summary>
  public string? Category { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public TimelineEventData() { }

  /// <summary>One with its values.</summary>
  public TimelineEventData(DateTime date, string title, string? description = null) {
    this.Date = date;
    this.Title = title;
    this.Description = description;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Date);
    hash.Add(this.Title);
    hash.Add(this.Description);
    hash.Add(this.Color);
    hash.Add(this.Category);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new TimelineEvent(this.Date, this.Title ?? string.Empty, this.Description);
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The events of a chart.</summary>
public sealed class TimelineEventCollection(Chart? owner) : ChartItemCollection<TimelineEventData>(owner);

/// <summary>A day of a calendar heat map.</summary>
public class CalendarHeatmapDay : IChartItem {
  /// <summary>When it is.</summary>
  public DateTime Date { get; set; }

  /// <summary>How much it is.</summary>
  public double Value { get; set; }

  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public CalendarHeatmapDay() { }

  /// <summary>One with its values.</summary>
  public CalendarHeatmapDay(DateTime date, double value) {
    this.Date = date;
    this.Value = value;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Date);
    hash.Add(this.Value);
    hash.Add(this.Label);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(this.Date.ToOADate(), this.Value) { AxisLabel = this.Label };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The days of a chart.</summary>
public sealed class CalendarHeatmapCollection(Chart? owner) : ChartItemCollection<CalendarHeatmapDay>(owner);

/// <summary>A box of a box plot or a shape of a violin plot.</summary>
public class BoxPlotData : IChartItem {
  /// <summary>Its name.</summary>
  public string? Category { get; set; }

  /// <summary>The lower whisker.</summary>
  public double Minimum { get; set; }

  /// <summary>The lower quartile.</summary>
  public double Q1 { get; set; }

  /// <summary>The middle value.</summary>
  public double Median { get; set; }

  /// <summary>The upper quartile.</summary>
  public double Q3 { get; set; }

  /// <summary>The upper end.</summary>
  public double Maximum { get; set; }

  /// <summary>The values beyond the whiskers.</summary>
  public List<double>? Outliers { get; set; } = [];

  /// <summary>The average, where it is to be marked.</summary>
  public double? Mean { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>The room between the quartiles.</summary>
  public double IQR => this.Q3 - this.Q1;

  /// <summary>The box of a list of values: whiskers as far as 1.5 times <see cref="IQR"/> from the quartiles, the rest <see cref="Outliers"/>.</summary>
  public static BoxPlotData FromValues(string category, IEnumerable<double> values) {
    var sorted = new List<double>(values);
    sorted.Sort();
    var result = new BoxPlotData { Category = category };
    if (sorted.Count == 0)
      return result;

    result.Median = Percentile(sorted, 0.5);
    result.Q1 = Percentile(sorted, 0.25);
    result.Q3 = Percentile(sorted, 0.75);
    result.Mean = sorted.Average();
    var lowerFence = result.Q1 - 1.5 * result.IQR;
    var upperFence = result.Q3 + 1.5 * result.IQR;
    result.Minimum = sorted.Find(v => v >= lowerFence);
    result.Maximum = sorted.FindLast(v => v <= upperFence);
    result.Outliers = sorted.FindAll(v => v < lowerFence || v > upperFence);
    return result;
  }

  private static double Percentile(List<double> sorted, double part) {
    var place = (sorted.Count - 1) * part;
    var below = (int)place;
    return below + 1 < sorted.Count ? sorted[below] + (place - below) * (sorted[below + 1] - sorted[below]) : sorted[below];
  }

  /// <summary>One without values.</summary>
  public BoxPlotData() { }

  /// <summary>One with its values.</summary>
  public BoxPlotData(string category, double min, double q1, double median, double q3, double max) {
    this.Category = category;
    this.Minimum = min;
    this.Q1 = q1;
    this.Median = median;
    this.Q3 = q3;
    this.Maximum = max;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Category);
    hash.Add(this.Minimum);
    hash.Add(this.Q1);
    hash.Add(this.Median);
    hash.Add(this.Q3);
    hash.Add(this.Maximum);
    foreach (var value in this.Outliers ?? [])
      hash.Add(value);
    hash.Add(this.Mean);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(0, [this.Minimum, this.Maximum, this.Q1, this.Q3, this.Mean ?? double.NaN, this.Median, .. this.Outliers ?? []]) { AxisLabel = this.Category };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The boxes of a chart.</summary>
public sealed class BoxPlotDataCollection(Chart? owner) : ChartItemCollection<BoxPlotData>(owner);

/// <summary>A bar of a histogram: how many values fall between two bounds.</summary>
public class HistogramBin : IChartItem {
  /// <summary>Where it starts.</summary>
  public double Start { get; set; }

  /// <summary>Where it ends.</summary>
  public double End { get; set; }

  /// <summary>How many values there are.</summary>
  public int Count { get; set; }

  /// <summary>The share of all values, per unit of width.</summary>
  public double Density { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>How wide the bar is.</summary>
  public double Width => this.End - this.Start;

  /// <summary>The middle of the bar.</summary>
  public double Center => (this.Start + this.End) / 2;

  /// <summary>One without values.</summary>
  public HistogramBin() { }

  /// <summary>One with its values.</summary>
  public HistogramBin(double start, double end, int count) {
    this.Start = start;
    this.End = end;
    this.Count = count;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Start);
    hash.Add(this.End);
    hash.Add(this.Count);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(this.Start, this.Count, this.End);
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The bars of a chart.</summary>
public sealed class HistogramBinCollection(Chart? owner) : ChartItemCollection<HistogramBin>(owner) {
  /// <summary>Counts values into <paramref name="binCount"/> bars of the same width.</summary>
  public static HistogramBinCollection FromValues(Chart? owner, IEnumerable<double> values, int binCount = 10) {
    var result = new HistogramBinCollection(owner);
    var all = new List<double>(values);
    if (all.Count == 0)
      return result;

    var min = all.Min();
    var width = (all.Max() - min) / binCount;
    if (width <= 0)
      width = 1;

    var counts = new int[binCount];
    foreach (var value in all)
      ++counts[Math.Clamp((int)((value - min) / width), 0, binCount - 1)];

    for (var i = 0; i < binCount; ++i) {
      var start = min + i * width;
      result.Add(new(start, start + width, counts[i]) { Density = counts[i] / (double)all.Count / width });
    }

    return result;
  }
}

/// <summary>A cell of a heat map, matrix or contour chart.</summary>
public class HeatmapCell : IChartItem {
  /// <summary>The row, from 0.</summary>
  public int Row { get; set; }

  /// <summary>The column, from 0.</summary>
  public int Column { get; set; }

  /// <summary>How much it is.</summary>
  public double Value { get; set; }

  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public HeatmapCell() { }

  /// <summary>One with its values.</summary>
  public HeatmapCell(int row, int column, double value) {
    this.Row = row;
    this.Column = column;
    this.Value = value;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Row);
    hash.Add(this.Column);
    hash.Add(this.Value);
    hash.Add(this.Label);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new ChartCell(this.Row, this.Column, this.Value) { Label = this.Label };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The cells of a chart.</summary>
public sealed class HeatmapCellCollection(Chart? owner) : ChartItemCollection<HeatmapCell>(owner);

/// <summary>A stage of a funnel chart.</summary>
public class FunnelStage : IChartItem {
  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>How much it is.</summary>
  public double Value { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public FunnelStage() { }

  /// <summary>One with its values.</summary>
  public FunnelStage(string label, double value) {
    this.Label = label;
    this.Value = value;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Label);
    hash.Add(this.Value);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(0, this.Value) { AxisLabel = this.Label };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The stages of a chart.</summary>
public sealed class FunnelStageCollection(Chart? owner) : ChartItemCollection<FunnelStage>(owner);

/// <summary>A word of a word cloud.</summary>
public class WordCloudWord : IChartItem {
  /// <summary>The word.</summary>
  public string? Text { get; set; }

  /// <summary>How much it counts.</summary>
  public double Weight { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public WordCloudWord() { }

  /// <summary>One with its values.</summary>
  public WordCloudWord(string text, double weight) {
    this.Text = text;
    this.Weight = weight;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Text);
    hash.Add(this.Weight);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(0, this.Weight) { AxisLabel = this.Text };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The words of a chart.</summary>
public sealed class WordCloudCollection(Chart? owner) : ChartItemCollection<WordCloudWord>(owner);

/// <summary>A coloured zone of a gauge.</summary>
public class GaugeZone {
  /// <summary>Where it starts.</summary>
  public double Start { get; set; }

  /// <summary>Where it ends.</summary>
  public double End { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color Color { get; set; }

  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>One without values.</summary>
  public GaugeZone() { }

  /// <summary>One with its values.</summary>
  public GaugeZone(double start, double end, Color color, string? label = null) {
    this.Start = start;
    this.End = end;
    this.Color = color;
    this.Label = label;
  }
}

/// <summary>The zones of a chart.</summary>
public sealed class GaugeZoneCollection(Chart? owner) : ChartItemCollection<GaugeZone>(owner);

/// <summary>A bar of a bullet chart.</summary>
public class BulletData : IChartItem {
  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>How much it is.</summary>
  public double Value { get; set; }

  /// <summary>The value to reach.</summary>
  public double Target { get; set; }

  /// <summary>Where the bands behind the bar end.</summary>
  public double[]? Ranges { get; set; }

  /// <summary>The colours of the bands; not drawn.</summary>
  public Color[]? RangeColors { get; set; }

  /// <summary>The upper end.</summary>
  public double Maximum { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public BulletData() { }

  /// <summary>One with its values.</summary>
  public BulletData(string label, double value, double target, double maximum, params double[] ranges) {
    this.Label = label;
    this.Value = value;
    this.Target = target;
    this.Maximum = maximum;
    this.Ranges = ranges;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Label);
    hash.Add(this.Value);
    hash.Add(this.Target);
    foreach (var value in this.Ranges ?? [])
      hash.Add(value);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(0, [this.Value, this.Target, .. this.Ranges ?? []]) { AxisLabel = this.Label };
    point.Tag = this;
    return point;
  }
}

/// <summary>The bars of a chart.</summary>
public sealed class BulletDataCollection(Chart? owner) : ChartItemCollection<BulletData>(owner);

/// <summary>A change, or a total, of a waterfall chart.</summary>
public class WaterfallStep : IChartItem {
  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>How much it is.</summary>
  public double Value { get; set; }

  /// <summary>Whether it shows the sum so far rather than a change.</summary>
  public bool IsTotal { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>Whether the step adds to the sum.</summary>
  public bool IsPositive => this.Value >= 0;

  /// <summary>One without values.</summary>
  public WaterfallStep() { }

  /// <summary>One with its values.</summary>
  public WaterfallStep(string label, double value, bool isTotal = false) {
    this.Label = label;
    this.Value = value;
    this.IsTotal = isTotal;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Label);
    hash.Add(this.Value);
    hash.Add(this.IsTotal);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = this.IsTotal ? new ChartTotal(this.Label ?? string.Empty) : new ChartPoint(0, this.Value) { AxisLabel = this.Label };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The steps of a chart.</summary>
public sealed class WaterfallStepCollection(Chart? owner) : ChartItemCollection<WaterfallStep>(owner);

/// <summary>A range of a range plot.</summary>
public class RangePoint : IChartItem {
  /// <summary>Where it is.</summary>
  public double X { get; set; }

  /// <summary>The lowest value.</summary>
  public double Low { get; set; }

  /// <summary>The highest price.</summary>
  public double High { get; set; }

  /// <summary>A value in between to mark.</summary>
  public double? Mid { get; set; }

  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public RangePoint() { }

  /// <summary>One with its values.</summary>
  public RangePoint(double x, double low, double high, double? mid = null) {
    this.X = x;
    this.Low = low;
    this.High = high;
    this.Mid = mid;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.X);
    hash.Add(this.Low);
    hash.Add(this.High);
    hash.Add(this.Mid);
    hash.Add(this.Label);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(this.X, this.Mid is { } mid ? [this.Low, this.High, mid] : [this.Low, this.High]) { AxisLabel = this.Label };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The ranges of a chart.</summary>
public sealed class RangePointCollection(Chart? owner) : ChartItemCollection<RangePoint>(owner);

/// <summary>A value on a spoke of a radar chart.</summary>
public class RadarPoint : IChartItem {
  /// <summary>The name of the spoke.</summary>
  public string? Axis { get; set; }

  /// <summary>How much it is.</summary>
  public double Value { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public RadarPoint() { }

  /// <summary>One with its values.</summary>
  public RadarPoint(string axis, double value) {
    this.Axis = axis;
    this.Value = value;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Axis);
    hash.Add(this.Value);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(0, this.Value) { AxisLabel = this.Axis };
    point.Tag = this;
    return point;
  }
}

/// <summary>The values of a chart.</summary>
public sealed class RadarPointCollection(Chart? owner) : ChartItemCollection<RadarPoint>(owner);

/// <summary>A region of a choropleth map; one without bounds is not drawn.</summary>
public class MapRegionData : IChartItem {
  /// <summary>What others refer to it by.</summary>
  public string? Id { get; set; }

  /// <summary>Its name.</summary>
  public string? Name { get; set; }

  /// <summary>How much it is.</summary>
  public double Value { get; set; }

  /// <summary>Where it is.</summary>
  public RectangleF? Bounds { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public MapRegionData() { }

  /// <summary>One with its values.</summary>
  public MapRegionData(string id, string name, double value, RectangleF? bounds = null) {
    this.Id = id;
    this.Name = name;
    this.Value = value;
    this.Bounds = bounds;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.Id);
    hash.Add(this.Name);
    hash.Add(this.Value);
    hash.Add(this.Bounds);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = this.Bounds is { } bounds ? new MapRegion(this.Name ?? string.Empty, this.Value, bounds) : new MapRegion(this.Name ?? string.Empty, this.Value);
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The regions of a chart.</summary>
public sealed class MapRegionCollection(Chart? owner) : ChartItemCollection<MapRegionData>(owner);

/// <summary>A circle on a bubble map, placed from 0 to 100 in each direction.</summary>
public class BubbleMapPoint : IChartItem {
  /// <summary>Where it is.</summary>
  public double X { get; set; }

  /// <summary>How high it is.</summary>
  public double Y { get; set; }

  /// <summary>How large it is drawn.</summary>
  public double Size { get; set; }

  /// <summary>Its name.</summary>
  public string? Label { get; set; }

  /// <summary>Its colour; <see langword="null"/> lets the chart choose.</summary>
  public Color? Color { get; set; }

  /// <summary>Any value the application wants to keep with it.</summary>
  public object? Tag { get; set; }

  /// <summary>One without values.</summary>
  public BubbleMapPoint() { }

  /// <summary>One with its values.</summary>
  public BubbleMapPoint(double x, double y, double size, string? label = null) {
    this.X = x;
    this.Y = y;
    this.Size = size;
    this.Label = label;
  }

  void IChartItem.AddTo(ref HashCode hash) {
    hash.Add(this.X);
    hash.Add(this.Y);
    hash.Add(this.Size);
    hash.Add(this.Label);
    hash.Add(this.Color);
  }

  ChartPoint IChartItem.ToPoint() {
    ChartPoint point = new(this.X, this.Y, this.Size) { AxisLabel = this.Label };
    point.Color = this.Color ?? default;
    point.Tag = this;
    return point;
  }
}

/// <summary>The circles of a chart.</summary>
public sealed class BubbleMapPointCollection(Chart? owner) : ChartItemCollection<BubbleMapPoint>(owner);
