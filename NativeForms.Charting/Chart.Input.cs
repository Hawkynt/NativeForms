using System.Drawing;
using System.Globalization;
using System.Text;

namespace Hawkynt.NativeForms.Charting;

public partial class Chart {
  private HoverTip? _tip;
  private ChartSeries? _hotSeries;
  private int _hotPoint = -1;
  private LegendItem? _hotLegendItem;
  private string? _askedTip;
  private string? _armedTip;
  private HashSet<ChartPoint>? _selected;
  private Point _pointer;
  private bool _pointerInside;

  /// <summary>Raised when a point is clicked.</summary>
  public event EventHandler<ChartPointEventArgs>? DataPointClicked;

  /// <summary>Raised when the pointer comes to rest on another point.</summary>
  public event EventHandler<ChartPointEventArgs>? DataPointHovered;

  /// <summary>Raised when a legend item is clicked, before the chart toggles what it stands for.</summary>
  public event EventHandler<ChartLegendItemEventArgs>? LegendItemClicked;

  /// <summary>Raised when <see cref="SelectedPoints"/> changed.</summary>
  public event EventHandler<ChartSelectionEventArgs>? SelectionChanged;

  /// <summary>Raises <see cref="DataPointClicked"/>.</summary>
  protected virtual void OnDataPointClicked(ChartPointEventArgs e) => this.DataPointClicked?.Invoke(this, e);

  /// <summary>Raises <see cref="DataPointHovered"/>.</summary>
  protected virtual void OnDataPointHovered(ChartPointEventArgs e) => this.DataPointHovered?.Invoke(this, e);

  /// <summary>Raises <see cref="SelectionChanged"/>.</summary>
  protected virtual void OnSelectionChanged(ChartSelectionEventArgs e) => this.SelectionChanged?.Invoke(this, e);

  /// <summary>Raises the <c>ZoomChanged</c> event of <c>FrameworkEvents</c>; the zoom is part of the package <c>Hawkynt.NativeForms.Charting.WinForms</c>.</summary>
  protected internal virtual void OnZoomChanged(ChartZoomEventArgs e) => this.Companion?.RaiseZoomChanged(e);

  /// <summary>The selected points, in no particular order.</summary>
  public IReadOnlyCollection<ChartPoint> SelectedPoints => (IReadOnlyCollection<ChartPoint>?)_selected ?? [];

  /// <summary>The series and point under the pointer, or <see langword="null"/>.</summary>
  public (ChartSeries Series, int PointIndex)? HoveredPoint => _hotSeries is { } series && _hotPoint >= 0 ? (series, _hotPoint) : null;

  /// <summary>Unselects every point.</summary>
  public void ClearSelection() {
    if (_selected is not { Count: > 0 })
      return;

    _selected.Clear();
    this.Invalidate();
    this.OnSelectionChanged(new([.. this.SelectedPoints]));
  }

  /// <summary>Selects or unselects a point.</summary>
  public void SetSelected(ChartPoint point, bool selected) {
    ArgumentNullException.ThrowIfNull(point);
    var changed = selected ? (_selected ??= []).Add(point) : _selected?.Remove(point) == true;
    if (!changed)
      return;

    this.Invalidate();
    this.OnSelectionChanged(new([.. this.SelectedPoints]));
  }

  /// <summary>Whether a point is selected.</summary>
  public bool IsSelected(ChartPoint point) => _selected is { Count: > 0 } selected && selected.Contains(point);

  /// <summary>Whether the pointer rests on a point.</summary>
  internal bool IsHovered(ChartSeries series, int pointIndex) => ReferenceEquals(series, _hotSeries) && pointIndex == _hotPoint && !this.IsStill;

  /// <summary>Whether the pointer rests on a series' legend item, which brings the series forward.</summary>
  internal bool IsHighlighted(ChartSeries series) => _hotLegendItem is { } item && ReferenceEquals(item.Series, series) && item.PointIndex < 0 && !this.IsStill;

  /// <summary>What lies at a point of the chart: a data point, a legend item, a title, an axis, a plot.</summary>
  public ChartHitTestResult HitTest(int x, int y) {
    this.EnsureLayout(null);
    var location = new Point(x, y);
    if (this.AnnotationAt(location) is { } annotation)
      return new() { ElementType = ChartHitTestElement.Annotation, Object = annotation };

    foreach (var legend in this.ShownLegends()) {
      if (!legend.Bounds.Contains(location))
        continue;

      var index = legend.HitTest(location);
      if (index < 0)
        return new() {
          ElementType = legend.Details is not { } details ? ChartHitTestElement.Legend
            : details.TitleBounds.Contains(location) ? ChartHitTestElement.LegendTitle
            : details.HeaderBounds.Contains(location) ? ChartHitTestElement.LegendHeader : ChartHitTestElement.Legend,
          Object = legend,
        };

      var item = legend.Items[index];
      return new() {
        ElementType = ChartHitTestElement.LegendItem,
        Series = item.Series,
        SeriesIndex = item.Series is { } s ? this.IndexOf(s) : -1,
        PointIndex = item.PointIndex,
        DataPoint = item.Series is { } owner && item.PointIndex >= 0 ? owner.Points[item.PointIndex] : null,
        Object = item,
      };
    }

    if (_titleBounds.Contains(location) || _subtitleBounds.Contains(location))
      return new() { ElementType = ChartHitTestElement.Title, Object = this };

    if (_titles is not null)
      foreach (var title in _titles.Items)
        if (title.Bounds.Contains(location))
          return new() { ElementType = ChartHitTestElement.Title, Object = title };

    foreach (var area in this.ShownAreas()) {
      var context = area.Context;
      if (!area.Visible || !context.Bounds.Contains(location))
        continue;

      if (this.BarAt(location) is { } bar)
        return new() { ElementType = ChartHitTestElement.ScrollBarThumbTracker + (int)bar.PartAt(location), ChartArea = area, Axis = bar.Axis, Object = bar };

      for (var g = context.GroupCount - 1; g >= 0 && (!context.IsZoomed || context.PlotArea.Contains(location)); --g)
        if (context.Use(g).HitTest(context, location) is { } hit)
          return hit;

      for (var g = 0; g < context.GroupCount; ++g)
        foreach (var series in context.Groups[g].Series) {
          var geometry = series.Geometry;
          for (var i = 0; i < geometry.LabelCount; ++i)
            if (geometry.LabelBounds[i].Contains(location))
              return new() {
                ElementType = ChartHitTestElement.DataPointLabel,
                Series = series,
                SeriesIndex = this.IndexOf(series),
                PointIndex = geometry.LabelPoints[i],
                DataPoint = series.Points[geometry.LabelPoints[i]],
                ChartArea = area,
              };
        }

      if (context.UsesAxes)
        foreach (var axis in (ReadOnlySpan<ChartAxis?>)[area.XAxis, area.YAxis, area.Y2Axis, area.SecondX])
          if (axis is not null && axis.Layout.Shown && axis.Layout.Bounds.Contains(location))
            return this.HitAxis(context, axis, location);

      if (context.PlotArea.Contains(location))
        return context.UsesAxes && this.HitLines(area, context, location) is { } line ? line : new() { ElementType = ChartHitTestElement.PlotArea, ChartArea = area, Object = area };
    }

    return new Rectangle(0, 0, this.Width, this.Height).Contains(location)
      ? new() { ElementType = ChartHitTestElement.Chart, Object = this }
      : new() { ElementType = ChartHitTestElement.None };
  }

  /// <summary>The grid line or, below it, the strip line at a point of the plot, or <see langword="null"/>.</summary>
  private ChartHitTestResult? HitLines(ChartArea area, ChartRenderContext context, Point location) {
    ReadOnlySpan<ChartAxis?> axes = [area.XAxis, area.YAxis, area.Y2Axis, area.SecondX];
    foreach (var axis in axes)
      if (axis is not null && (axis.AxisType == ChartAxisType.Primary || axis.Layout.Shown))
        if ((this.PaintMajorGrid(null, this.Theme, context, axis, location) ? axis.MajorGrid : this.PaintMinorGrid(null, this.Theme, context, axis, location) ? axis.MinorGrid : null) is { } grid)
          return new() { ElementType = ChartHitTestElement.Gridlines, Axis = axis, ChartArea = area, Object = grid };

    foreach (var axis in axes)
      if (axis is not null && this.PaintStrips(null, this.Theme, context, axis, location) is { } strip)
        return new() { ElementType = ChartHitTestElement.StripLines, Axis = axis, ChartArea = area, Object = strip };
    return null;
  }

  /// <summary>The category axis a series runs along.</summary>
  internal ChartAxis XAxisOf(ChartSeries series) => this.AreaOf(series) is var area && series.XAxisType == ChartAxisType.Secondary ? area.X2Axis : area.XAxis;

  /// <summary>What lies at a point of the chart.</summary>
  public ChartHitTestResult HitTest(Point location) => this.HitTest(location.X, location.Y);

  /// <inheritdoc/>
  protected override void OnMouseMove(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    base.OnMouseMove(e);
    _pointer = new(e.X, e.Y);
    _pointerInside = true;
    if (this.DragAnnotation(_pointer) || this.DragView(_pointer))
      return;

    var hit = this.HitTest(e.X, e.Y);
    var legendItem = hit.ElementType == ChartHitTestElement.LegendItem ? hit.Object as LegendItem : null;
    var (series, point) = hit.ElementType is ChartHitTestElement.DataPoint or ChartHitTestElement.DataPointLabel ? (hit.Series, hit.PointIndex) : (null, -1);
    var label = hit.Object switch {
      ChartCustomLabel { ToolTip.Length: > 0 } custom => custom,
      ChartTitle { ToolTip.Length: > 0 } title => title,
      ChartAnnotation { ToolTip.Length: > 0 } annotation => annotation,
      LegendItem item when this.TipOf(item).Length > 0 => item,
      _ when hit is { Axis: { ToolTip.Length: > 0 } axis, ElementType: ChartHitTestElement.Axis or ChartHitTestElement.AxisLabel or ChartHitTestElement.AxisTitle or ChartHitTestElement.TickMarks } => axis,
      _ => (ChartElement?)null,
    };
    var onLabel = hit.ElementType == ChartHitTestElement.DataPointLabel;
    var changed = !ReferenceEquals(series, _hotSeries) || point != _hotPoint || !ReferenceEquals(label, _hotLabel) || onLabel != _hotOnLabel;
    _hotOnLabel = onLabel;
    _hotLabel = label;
    var legendChanged = !ReferenceEquals(legendItem, _hotLegendItem);
    _hotSeries = series;
    _hotPoint = point;
    _hotLegendItem = legendItem;
    if (changed || legendChanged || this.EnableCrosshair)
      this.Invalidate();
    if (this.GetToolTipText is { } ask)
      this.AskTip(ask, hit);

    if (!changed)
      return;

    if (series is not null)
      this.OnDataPointHovered(new(series, hit.SeriesIndex, point, _pointer, MouseButtons.None));

    if (!this.EnableTooltips || this.GetToolTipText is not null)
      return;

    if (series is null && label is null) {
      _tip?.Hide();
      return;
    }

    var tip = _tip ??= new HoverTip(this, this.HoveredTipText);
    tip.Location = _pointer;
    tip.Arm();
  }

  /// <summary>Lets the application say the tip of what the pointer is on, with every move, and shows it anew where it changed.</summary>
  private void AskTip(EventHandler<ChartToolTipEventArgs> ask, ChartHitTestResult hit) {
    _askedTip = null;
    var args = new ChartToolTipEventArgs(_pointer.X, _pointer.Y, this.HoveredTipText() ?? string.Empty, hit);
    ask(this, args);
    var text = args.Text?.Trim() ?? string.Empty;
    _askedTip = text;
    if (!this.EnableTooltips || text.Length == 0) {
      _tip?.Hide();
      _armedTip = null;
      return;
    }

    if (text == _armedTip)
      return;

    _armedTip = text;
    var tip = _tip ??= new HoverTip(this, this.HoveredTipText);
    tip.Location = _pointer;
    tip.Arm();
  }

  /// <inheritdoc/>
  protected override void OnMouseLeave(EventArgs e) {
    base.OnMouseLeave(e);
    _pointerInside = false;
    _hotLabel = null;
    _askedTip = _armedTip = null;
    _tip?.Hide();
    if (_hotSeries is null && _hotLegendItem is null && !this.EnableCrosshair)
      return;

    _hotSeries = null;
    _hotPoint = -1;
    _hotLegendItem = null;
    this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnMouseDown(MouseEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    base.OnMouseDown(e);
    if (this.PressAnnotation(new(e.X, e.Y), e.Button, e.Modifiers) || e.Button == MouseButtons.Left && this.PressView(new(e.X, e.Y)))
      return;

    var hit = this.HitTest(e.X, e.Y);
    switch (hit.ElementType) {
      case ChartHitTestElement.LegendItem when hit.Object is LegendItem item && e.Button == MouseButtons.Left:
        this.ToggleLegendItem(item);
        return;
      case ChartHitTestElement.DataPoint or ChartHitTestElement.DataPointLabel when hit.Series is { } series:
        this.OnDataPointClicked(new(series, hit.SeriesIndex, hit.PointIndex, new(e.X, e.Y), e.Button));
        if (e.Button == MouseButtons.Left)
          this.Select(series, hit.PointIndex, (e.Modifiers & KeyModifiers.Control) != 0);
        return;
      default:
        if (e.Button == MouseButtons.Left && (e.Modifiers & KeyModifiers.Control) == 0)
          this.ClearSelection();
        return;
    }
  }

  private void ToggleLegendItem(LegendItem item) {
    var args = new ChartLegendItemEventArgs(item);
    this.LegendItemClicked?.Invoke(this, args);
    if (args.Handled || item.Series is not { } series)
      return;

    var legend = this.LegendOf(series);
    if (legend is null || !legend.AllowToggle)
      return;

    if (item.PointIndex >= 0) {
      var point = series.Points[item.PointIndex];
      point.Hidden = !point.Hidden;
      this.ModelChanged();
    } else
      series.Visible = !series.Visible;
  }

  private void Select(ChartSeries series, int pointIndex, bool add) {
    switch (this.SelectionMode) {
      case ChartSelectionMode.None:
        return;
      case ChartSelectionMode.Series: {
        var selected = _selected ??= [];
        selected.Clear();
        foreach (var point in series.Points.Items)
          selected.Add(point);
        break;
      }
      case ChartSelectionMode.Multiple when add: {
        var point = series.Points[pointIndex];
        var selected = _selected ??= [];
        if (!selected.Remove(point))
          selected.Add(point);
        break;
      }
      default: {
        var selected = _selected ??= [];
        selected.Clear();
        selected.Add(series.Points[pointIndex]);
        break;
      }
    }

    this.Invalidate();
    this.OnSelectionChanged(new([.. this.SelectedPoints]));
  }

  /// <summary>The tip of the hovered point: its own, its series', or "series: x, y".</summary>
  private string? HoveredTipText() {
    if (_askedTip is { } asked)
      return asked.Length > 0 ? asked : null;

    switch (_hotLabel) {
      case ChartCustomLabel label:
        return label.ToolTip;
      case ChartTitle title:
        return title.ToolTip;
      case ChartAnnotation annotation:
        return annotation.ToolTip;
      case LegendItem item:
        return this.TipOf(item);
      case ChartAxis axis:
        return axis.ToolTip;
    }

    if (_hotSeries is not { } series || _hotPoint < 0 || _hotPoint >= series.Points.Count)
      return null;

    if (_hotOnLabel && series.Points[_hotPoint].LabelToolTip is { Length: > 0 } tip)
      return this.Expand(tip, series, _hotPoint, double.NaN);

    return this.ToolTipText(series, _hotPoint);
  }

  /// <summary>The tip of a legend item at the pointer: its cell's, its own, or that of the point or the series it stands for.</summary>
  private string TipOf(LegendItem item) {
    if (item.TipAt(_pointer) is { Length: > 0 } own)
      return own;
    if (item.Series is not { } series)
      return string.Empty;

    var tip = item.PointIndex >= 0 && item.PointIndex < series.Points.Count ? series.Points[item.PointIndex].LegendToolTip : series.LegendToolTip;
    return tip.Length == 0 || series.Points.Count == 0 ? tip : this.Expand(tip, series, Math.Max(0, item.PointIndex), double.NaN);
  }

  private bool _hotOnLabel;

  /// <summary>The tip text of a point, keywords filled in.</summary>
  internal string ToolTipText(ChartSeries series, int index) {
    var point = series.Points[index];
    if (index == series.Geometry.CollectedPoint)
      return series.Options.CollectedToolTip is { Length: > 0 } tip ? tip : series.Options.CollectedLegendText;
    if (!string.IsNullOrEmpty(point.ToolTip))
      return this.Expand(point.ToolTip, series, index, double.NaN);
    if (!string.IsNullOrEmpty(series.ToolTip))
      return this.Expand(series.ToolTip, series, index, double.NaN);

    var x = !string.IsNullOrEmpty(point.ShownAxisLabel) ? point.ShownAxisLabel
      : series.Indexed ? (index + 1).ToString(CultureInfo.CurrentCulture)
      : this.XAxisOf(series).FormatValue(point.XValue);
    var y = series.Renderer?.DescribeValues(series, index) is { } described ? described : point.YValues.Length == 1 ? FormatNumber(point.Y, point.LabelFormat) : JoinValues(point.YValues, point.LabelFormat);
    return string.IsNullOrEmpty(series.Name) ? $"{x}: {y}" : $"{series.Name}\n{x}: {y}";
  }

  /// <summary>The data label of a point: its label with keywords filled in, or its value in the series' format.</summary>
  internal string FormatLabel(ChartSeries series, int index, double percent) {
    var point = series.Points.Items[index];
    if (point.ShownLabel is { } label)
      return this.Expand(label, series, index, percent);
    if (this.DataLabelsShowNames && point.AxisLabel is { Length: > 0 } name)
      return name;

    return FormatNumber(series.OptionsOrDefault.LabelPrice is { } price ? point.Value((int)price, point.Y) : point.Y, point.LabelFormat);
  }

  private static string JoinValues(double[] values, string? format) {
    var text = new StringBuilder();
    for (var i = 0; i < values.Length; ++i) {
      if (i > 0)
        text.Append(", ");
      text.Append(FormatNumber(values[i], format));
    }

    return text.ToString();
  }

  internal static string FormatNumber(double value, string? format) {
    if (string.IsNullOrEmpty(format))
      return Math.Round(value, 10).ToString(CultureInfo.CurrentCulture);

    try {
      return value.ToString(format, CultureInfo.CurrentCulture);
    } catch (FormatException) {
      return value.ToString(CultureInfo.CurrentCulture);
    }
  }

  /// <summary>
  /// Fills in the keywords of Windows Forms charts: #VALY (#VALY2…), #VALX, #PERCENT, #TOTAL, #INDEX,
  /// #AXISLABEL, #SERIESNAME, #SER, #LEGENDTEXT and #LABEL, each with an optional {format}.
  /// </summary>
  internal string Expand(string text, ChartSeries series, int index, double percent) {
    if (!text.Contains('#', StringComparison.Ordinal))
      return text;

    var point = series.Points.Items[index];
    var result = new StringBuilder(text.Length + 16);
    for (var i = 0; i < text.Length; ++i) {
      if (text[i] != '#' || !TryKeyword(text, i + 1, out var keyword, out var length)) {
        result.Append(text[i]);
        continue;
      }

      var end = i + 1 + length;
      string? format = null;
      if (end < text.Length && text[end] == '{') {
        var close = text.IndexOf('}', end);
        if (close > end) {
          format = text[(end + 1)..close];
          end = close + 1;
        }
      }

      result.Append(keyword switch {
        "VALY" or "VAL" => FormatNumber(point.Y, format ?? point.LabelFormat),
        "VALY2" => FormatNumber(point.Value(1, double.NaN), format ?? point.LabelFormat),
        "VALY3" => FormatNumber(point.Value(2, double.NaN), format ?? point.LabelFormat),
        "VALY4" => FormatNumber(point.Value(3, double.NaN), format ?? point.LabelFormat),
        "VALX" => series.Indexed && point.ShownAxisLabel is { Length: > 0 } axisLabel ? axisLabel : FormatNumber(series.Indexed ? index + 1 : point.XValue, format),
        "PERCENT" => FormatNumber(double.IsNaN(percent) ? Percent(series, point) : percent, format ?? "P2"),
        "TOTAL" => FormatNumber(Total(series), format ?? series.LabelFormat),
        "INDEX" => index.ToString(CultureInfo.CurrentCulture),
        "AXISLABEL" => point.ShownAxisLabel ?? string.Empty,
        "SERIESNAME" or "SER" => series.Name,
        "LEGENDTEXT" => point.LegendText ?? series.LegendText ?? series.Name,
        "LABEL" => point.ShownLabel ?? string.Empty,
        _ => string.Empty,
      });
      i = end - 1;
    }

    return result.ToString();
  }

  private static readonly string[] _keywords = ["SERIESNAME", "LEGENDTEXT", "AXISLABEL", "PERCENT", "VALY2", "VALY3", "VALY4", "INDEX", "LABEL", "TOTAL", "VALY", "VALX", "SER", "VAL"];

  private static bool TryKeyword(string text, int start, out string keyword, out int length) {
    foreach (var candidate in _keywords)
      if (string.CompareOrdinal(text, start, candidate, 0, candidate.Length) == 0) {
        keyword = candidate;
        length = candidate.Length;
        return true;
      }

    keyword = string.Empty;
    length = 0;
    return false;
  }

  private static double Total(ChartSeries series) {
    var total = 0d;
    foreach (var point in series.Points.Items)
      if (!point.IsEmpty && double.IsFinite(point.Y))
        total += point.Y;

    return total;
  }

  private static double Percent(ChartSeries series, ChartPoint point) {
    var total = 0d;
    foreach (var p in series.Points.Items)
      if (!p.IsEmpty && double.IsFinite(p.Y))
        total += Math.Abs(p.Y);

    return total == 0 ? 0 : Math.Abs(point.Y) / total;
  }

  private IEnumerable<ChartLegend> ShownLegends() {
    if (_legends is { Count: > 0 } legends)
      return legends.Items;

    return this.ShowLegend ? [this.ImplicitLegend] : [];
  }

  private IEnumerable<ChartArea> ShownAreas() {
    if (_areas is { Count: > 0 } areas)
      return areas.Items;

    return [this.ImplicitArea];
  }
}
