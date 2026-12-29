using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// Draws one <see cref="ChartType"/>. A renderer is shared by every chart (<see cref="ChartRenderers"/>),
/// so it keeps no state of its own: <see cref="Layout"/> turns the series of a
/// <see cref="ChartRenderContext"/> into screen geometry, stored with each series, whenever the data,
/// the size or the theme change; <see cref="Render"/> only draws that geometry, so a repaint measures
/// nothing and allocates nothing.
/// </summary>
/// <remarks>
/// To add a chart type, derive from this class and register an instance with
/// <see cref="ChartRenderers.Register(ChartRenderer)"/>; the chart, its axes, legends and hit testing pick it up
/// without any other change.
/// </remarks>
public abstract class ChartRenderer {
  /// <summary>The chart type this renderer draws.</summary>
  public abstract ChartType ChartType { get; }

  /// <summary>Whether the chart area shows axes and grid lines for this type.</summary>
  public virtual bool UsesAxes => true;

  /// <summary>Whether several series of this type share an area; a pie draws only the first.</summary>
  public virtual bool SupportsMultipleSeries => true;

  /// <summary>Whether categories run along the bottom (<see cref="ChartOrientation.Vertical"/>) or down the left edge (<see cref="ChartOrientation.Horizontal"/>).</summary>
  public virtual ChartOrientation DefaultOrientation => ChartOrientation.Vertical;

  /// <summary>Whether points sit in evenly spaced category slots (bars, columns, candles) rather than at their X value.</summary>
  public virtual bool IsCategorical => false;

  /// <summary>Whether a categorical renderer can place its points at their X values as well (<see cref="Chart.BarsAtXValues"/>).</summary>
  internal virtual bool StandsAtXValues => false;

  /// <summary>Whether horizontal categories start at the top (rows are read downwards) rather than at the bottom.</summary>
  public virtual bool FirstCategoryOnTop => false;

  /// <summary>Whether the value axis may start at zero (<see cref="ChartAxis.IsStartedFromZero"/>); prices and dates do not.</summary>
  public virtual bool StartsFromZero => true;

  /// <summary>Whether the value axis is shown; without one its values mean nothing by themselves (a stream graph's).</summary>
  public virtual bool ShowsValueAxis => true;

  /// <summary>Whether small values are at the top of the value axis (ranks).</summary>
  public virtual bool InvertsValues => false;

  /// <summary>Whether the renderer runs in a chart without series, because it draws from elsewhere.</summary>
  internal virtual bool DrawsWithoutSeries => false;

  /// <summary>Which way the axes run; a renderer that paints by itself may not follow <see cref="DefaultOrientation"/>.</summary>
  internal virtual ChartOrientation AxisOrientation => this.DefaultOrientation;

  /// <summary>Whether the renderer names the legend items of the whole chart in <see cref="AddLegendItems"/> rather than those of each series.</summary>
  internal virtual bool KeysWholeChart => false;

  /// <summary>Adds the legend items of the whole chart, when <see cref="KeysWholeChart"/>.</summary>
  internal virtual void AddLegendItems(Chart chart, IList<LegendItem> items) { }

  /// <summary>Gives a series what the renderer sets for it, before anything is measured.</summary>
  internal virtual void Prepare(ChartSeries series) { }

  /// <summary>Changes the measured value ranges of an area the renderer draws alone.</summary>
  internal virtual void AdjustRanges(ChartRenderContext context) { }

  /// <summary>Whether the renderer moves its data by <see cref="Chart.AnimationProgress"/> itself rather than being moved.</summary>
  internal virtual bool AnimatesItself => false;

  /// <summary>
  /// How many category slots the renderer lays its series out in, or 0 (the default) for one per X value.
  /// A renderer that gives a slot to each series, or orders its points, answers here and names the slots
  /// in <see cref="GetCategoryLabel"/>.
  /// </summary>
  public virtual int GetCategoryCount(ChartRenderContext context) => 0;

  /// <summary>The label of a slot of <see cref="GetCategoryCount"/>, or <see langword="null"/> for the points' own.</summary>
  public virtual string? GetCategoryLabel(ChartRenderContext context, int slot) => null;

  /// <summary>The value axis' fixed range and interval, or <see langword="null"/> (the default) for a round range around the values.</summary>
  public virtual (double Min, double Max, double Interval)? GetValueRange(ChartRenderContext context) => null;

  /// <summary>The text of a value on the value axis, or <see langword="null"/> (the default) for the axis' own format.</summary>
  public virtual string? FormatAxisValue(ChartRenderContext context, double value) => null;

  /// <summary>The symbol the series' legend item shows.</summary>
  protected virtual LegendSymbolType LegendSymbol => LegendSymbolType.Rectangle;

  /// <summary>
  /// Widens <paramref name="min"/> and <paramref name="max"/> to the values the series of
  /// <paramref name="context"/> plot against <paramref name="axis"/>; the default takes every point's
  /// first value. Stacked and financial renderers override it.
  /// </summary>
  public virtual void MeasureValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    foreach (var series in context.Series) {
      if (series.YAxisType != axis)
        continue;

      foreach (var point in series.Points.Items) {
        if (point.IsEmpty || !double.IsFinite(point.Y))
          continue;

        min = Math.Min(min, point.Y);
        max = Math.Max(max, point.Y);
      }
    }
  }

  /// <summary>
  /// Widens <paramref name="min"/> and <paramref name="max"/> to what the series of <paramref name="context"/>
  /// cover of a continuous category axis; the default takes every point's X value (its index when indexed).
  /// </summary>
  public virtual void MeasureX(ChartRenderContext context, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    foreach (var series in context.Series)
      for (var i = 0; i < series.Points.Count; ++i) {
        var x = context.PlotX(series, i);
        if (!double.IsFinite(x))
          continue;

        min = Math.Min(min, x);
        max = Math.Max(max, x);
      }
  }

  /// <summary>The values of a point as its hover tip shows them, or <see langword="null"/> (the default) for a list of its Y values.</summary>
  public virtual string? DescribeValues(ChartSeries series, int index) => null;

  /// <summary>Computes the geometry of the series of <paramref name="context"/> into their <see cref="SeriesGeometry"/>.</summary>
  public abstract void Layout(ChartRenderContext context);

  /// <summary>Draws the geometry <see cref="Layout"/> computed. Must not allocate.</summary>
  public abstract void Render(ChartRenderContext context, IGraphics graphics);

  /// <summary>Adds the legend items of one series: one for the series by default.</summary>
  public virtual void GetLegendItems(ChartSeries series, IList<LegendItem> items) {
    ArgumentNullException.ThrowIfNull(series);
    ArgumentNullException.ThrowIfNull(items);
    items.Add(new LegendItem {
      Text = series.LegendText ?? series.Name,
      Color = series.EffectiveColor,
      SymbolType = this.LegendSymbol,
      Visible = series.Visible,
      ShowMarker = series.HasMarkers,
      MarkerStyle = series.MarkerStyle,
      MarkerImage = series.MarkerImage,
      MarkerImageTransparentColor = series.MarkerImageTransparentColor,
      Series = series,
      Tag = series,
    });
  }

  /// <summary>Whether what it draws without axes is laid down in a 3-D area; the others stay flat.</summary>
  internal virtual bool LiesDown => false;

  /// <summary>Whether the series share one place in the depth of a 3-D area, as stacked ones do, instead of standing behind each other.</summary>
  internal virtual bool SharesDepth(ChartRenderContext context) => false;

  /// <summary>
  /// The point of the series of <paramref name="context"/> under <paramref name="location"/>, or
  /// <see langword="null"/>. The default tests the hit boxes <see cref="Layout"/> stored, the topmost series first.
  /// </summary>
  public virtual ChartHitTestResult? HitTest(ChartRenderContext context, Point location) {
    ArgumentNullException.ThrowIfNull(context);
    for (var s = context.Series.Count - 1; s >= 0; --s) {
      var series = context.Series[s];
      var geometry = series.Geometry;
      for (var i = geometry.HitCount - 1; i >= 0; --i)
        if (geometry.Hits[i].Contains(location))
          return new() {
            ElementType = ChartHitTestElement.DataPoint,
            Series = series,
            SeriesIndex = context.Chart!.IndexOf(series),
            PointIndex = geometry.HitPoints[i],
            DataPoint = series.Points[geometry.HitPoints[i]],
            ChartArea = context.Area,
          };
    }

    return null;
  }

  #region Helpers for renderers

  /// <summary>
  /// Draws a marker centred on <paramref name="center"/>; <paramref name="border"/> outlines it unless it is
  /// <see cref="Color.Empty"/>. Allocation-free: the vertices of the polygon shapes live on the stack.
  /// </summary>
  protected internal static void DrawMarker(IGraphics graphics, Point center, ChartMarkerStyle style, int size, Color color, Color border, int borderWidth = 1) {
    if (graphics is not IMarkerSurface { Turns: true } surface) {
      DrawFlatMarker(graphics, center, style, size, color, border, borderWidth);
      return;
    }

    surface.Pin(center);
    DrawFlatMarker(graphics, center, style, size, color, border, borderWidth);
    surface.Unpin();
  }

  private static void DrawFlatMarker(IGraphics graphics, Point center, ChartMarkerStyle style, int size, Color color, Color border, int borderWidth) {
    if (borderWidth <= 0)
      border = Color.Empty;
    ArgumentNullException.ThrowIfNull(graphics);
    var half = Math.Max(1, size / 2);
    var box = new Rectangle(center.X - half, center.Y - half, half * 2, half * 2);
    Span<Point> vertices = stackalloc Point[10];
    switch (style) {
      case ChartMarkerStyle.None:
        return;
      case ChartMarkerStyle.Circle:
        graphics.FillEllipse(color, box);
        if (!border.IsEmpty)
          graphics.DrawEllipse(border, box, borderWidth);
        return;
      case ChartMarkerStyle.Square:
        graphics.FillRectangle(color, box);
        if (!border.IsEmpty)
          graphics.DrawRectangle(border, box, borderWidth);
        return;
      case ChartMarkerStyle.Cross:
        graphics.DrawLine(color, box.Left, box.Top, box.Right, box.Bottom, 2);
        graphics.DrawLine(color, box.Left, box.Bottom, box.Right, box.Top, 2);
        return;
      case ChartMarkerStyle.Plus:
        graphics.DrawLine(color, box.Left, center.Y, box.Right, center.Y, 2);
        graphics.DrawLine(color, center.X, box.Top, center.X, box.Bottom, 2);
        return;
      default:
        Fill(graphics, vertices[..MarkerCorners(vertices, center, style, half)], color, border, borderWidth);
        return;
    }
  }

  /// <summary>The corners of a polygon marker into <paramref name="vertices"/>; returns how many.</summary>
  internal static int MarkerCorners(Span<Point> vertices, Point center, ChartMarkerStyle style, int half) {
    var box = new Rectangle(center.X - half, center.Y - half, half * 2, half * 2);
    switch (style) {
      case ChartMarkerStyle.Triangle:
        vertices[0] = new(center.X, box.Top);
        vertices[1] = new(box.Right, box.Bottom);
        vertices[2] = new(box.Left, box.Bottom);
        return 3;
      case ChartMarkerStyle.InvertedTriangle:
        vertices[0] = new(center.X, box.Bottom);
        vertices[1] = new(box.Right, box.Top);
        vertices[2] = new(box.Left, box.Top);
        return 3;
      case ChartMarkerStyle.Pentagon:
        Regular(vertices, center, half, 5, 0);
        return 5;
      case ChartMarkerStyle.Hexagon:
        Regular(vertices, center, half, 6, 0);
        return 6;
      case ChartMarkerStyle.Star:
        Regular(vertices, center, half, 5, half * 0.4);
        return 10;
      default:
        vertices[0] = new(center.X, box.Top);
        vertices[1] = new(box.Right, center.Y);
        vertices[2] = new(center.X, box.Bottom);
        vertices[3] = new(box.Left, center.Y);
        return 4;
    }
  }

  /// <summary>The vertices of a regular polygon (or, with an inner radius, a star) pointing up.</summary>
  private static void Regular(Span<Point> into, Point center, double radius, int corners, double inner) {
    var star = inner > 0;
    var count = star ? corners * 2 : corners;
    var step = Math.PI * 2 / count;
    for (var i = 0; i < count; ++i) {
      var r = star && i % 2 == 1 ? inner : radius;
      var angle = -Math.PI / 2 + i * step;
      into[i] = new(center.X + (int)Math.Round(r * Math.Cos(angle)), center.Y + (int)Math.Round(r * Math.Sin(angle)));
    }
  }

  private static void Fill(IGraphics graphics, ReadOnlySpan<Point> vertices, Color color, Color border, int borderWidth) {
    graphics.FillPolygon(color, vertices);
    if (!border.IsEmpty)
      graphics.DrawPolygon(border, vertices, borderWidth);
  }

  /// <summary>A colour with another alpha.</summary>
  protected internal static Color WithAlpha(Color color, int alpha) => Color.FromArgb(Math.Clamp(alpha, 0, 255), color);

  /// <summary>A colour moved <paramref name="factor"/> of the way to white.</summary>
  protected internal static Color Lighten(Color color, float factor = 0.3f) => Color.FromArgb(color.A,
    Math.Min(255, (int)(color.R + (255 - color.R) * factor)),
    Math.Min(255, (int)(color.G + (255 - color.G) * factor)),
    Math.Min(255, (int)(color.B + (255 - color.B) * factor)));

  /// <summary>The colour a series fills a shape with: at most this opaque, unless it fills solid.</summary>
  private protected static Color Filled(ChartSeries series, Color color, int alpha) => series.OptionsOrDefault.SolidFill ? color : WithAlpha(color, Math.Min((int)color.A, alpha));

  /// <summary>A colour moved <paramref name="factor"/> of the way to black.</summary>
  protected internal static Color Darken(Color color, float factor = 0.3f) => Color.FromArgb(color.A,
    Math.Max(0, (int)(color.R * (1 - factor))),
    Math.Max(0, (int)(color.G * (1 - factor))),
    Math.Max(0, (int)(color.B * (1 - factor))));

  /// <summary>The outline of a filled shape of the series: its border colour, or the fill darkened.</summary>
  protected internal static Color Outline(ChartSeries series, Color fill) => series.BorderColor.IsEmpty ? Darken(fill, 0.2f) : series.BorderColor;

  /// <summary>Draws the stored value labels of a series.</summary>
  protected internal static void DrawLabels(ChartRenderContext context, IGraphics graphics, ChartSeries series) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    ArgumentNullException.ThrowIfNull(series);
    var geometry = series.Geometry;
    if (geometry.LabelCount == 0)
      return;

    for (var i = 0; i < geometry.LabelCount; ++i) {
      var point = series.Points.Items[geometry.LabelPoints[i]];
      var box = geometry.LabelBounds[i];
      if (geometry.LabelCallouts is { } callouts && callouts[i].Side != 0)
        LabelArranger.PaintCallout(graphics, context.Chart!, series.SmartLabelsOrDefault, box, callouts[i]);
      if (series.Look is not null || point.Look is not null) {
        // The ground reaches a little beyond the text.
        var ground = Rectangle.Inflate(box, context.Scale(2), context.Scale(1));
        if (!point.LabelBackColor.IsEmpty)
          graphics.FillRectangle(point.LabelBackColor, ground);
        if (!point.LabelBorderColor.IsEmpty)
          PointPainter.Frame(graphics, context, ground, point.LabelBorderColor, point.LabelBorderWidth, point.LabelBorderDashStyle);
      }

      var color = !point.LabelForeColor.IsEmpty ? point.LabelForeColor : geometry.LabelInks[i].IsEmpty ? context.Theme.ControlText : geometry.LabelInks[i];
      Chart.PaintTurned(graphics, geometry.Labels[i], point.Look?.Font ?? geometry.LabelFont, color, box, point.LabelAngle);
    }
  }

  /// <summary>Draws the stored markers of a series (one per hit box), the hovered one larger, selected ones ringed.</summary>
  protected internal static void DrawMarkers(ChartRenderContext context, IGraphics graphics, ChartSeries series, ChartMarkerStyle fallback = ChartMarkerStyle.None) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    ArgumentNullException.ThrowIfNull(series);
    var geometry = series.Geometry;
    var chart = context.Chart!;
    var shadow = series.ShadowOffset == 0 || context.Scene is not null ? 0 : Math.Sign(series.ShadowOffset) * context.Scale(Math.Abs(series.ShadowOffset));
    var step = series.MarkerStep;
    for (var i = 0; i < geometry.MarkerCount; ++i) {
      var pointIndex = geometry.MarkerPoints[i];
      var point = series.Points.Items[pointIndex];
      var hovered = chart.IsHovered(series, pointIndex);
      var style = point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : fallback);
      if (step > 1 && pointIndex % step != 0 && point.MarkerStyle is null)
        style = ChartMarkerStyle.None;
      else if ((point.Look ?? series.Look) is not null && point.MarkerImage is { Length: > 0 } image && ImagePainter.Marker(graphics, chart, geometry.Markers[i], image, point.MarkerImageTransparentColor, shadow: shadow)) {
        if (chart.IsSelected(point))
          graphics.DrawEllipse(context.Theme.SelectionBackground, Rectangle.Inflate(new Rectangle(geometry.Markers[i], Size.Empty), context.Scale(point.MarkerSize), context.Scale(point.MarkerSize)), 2);
        continue;
      }

      if (style == ChartMarkerStyle.None) {
        // A line without markers still shows which point the pointer rests on.
        if (!hovered)
          continue;

        style = ChartMarkerStyle.Circle;
      }

      var size = context.Scale(point.MarkerSize);
      var color = point.MarkerColor.IsEmpty ? geometry.Colors[i] : point.MarkerColor;
      var border = point.MarkerBorderColor.IsEmpty ? context.Theme.FieldBackground : point.MarkerBorderColor;
      var center = geometry.Markers[i];
      if (shadow != 0)
        DrawMarker(graphics, new(center.X + shadow, center.Y + shadow), style, size, series.ShadowColor, Color.Empty);
      DrawMarker(graphics, center, style, hovered ? size + context.Scale(3) : size, color, border, context.Scale(point.MarkerBorderWidth));
      if (chart.IsSelected(point))
        graphics.DrawEllipse(context.Theme.SelectionBackground, Rectangle.Inflate(new Rectangle(center, Size.Empty), size, size), 2);
    }
  }

  #endregion
}

/// <summary>
/// What a renderer needs to lay out and draw the series of one chart area: the plot rectangle, the
/// value ranges, the axes, the theme. One per area, kept and reused between layout passes.
/// </summary>
public sealed class ChartRenderContext {
  private List<ChartSeries> _series = [];
  private RendererGroup? _group;

  internal ChartRenderContext() { }

  /// <summary>The chart being drawn.</summary>
  public Chart? Chart { get; internal set; }

  /// <summary>The area being drawn.</summary>
  public ChartArea? Area { get; internal set; }

  /// <summary>The theme the chart paints in.</summary>
  public ITheme Theme { get; internal set; } = DefaultTheme.Instance;

  /// <summary>The whole area, axes and labels included.</summary>
  public Rectangle Bounds { get; internal set; }

  /// <summary>What the arranged labels of the area cover, for the annotations; <see langword="null"/> without any.</summary>
  internal LabelObstacles? Labels { get; set; }

  /// <summary>The space of a 3-D area, or <see langword="null"/> for a flat one.</summary>
  internal ChartScene? Scene { get; private set; }

  private ChartScene? _scene;

  /// <summary>Makes the area a 3-D one until the next layout.</summary>
  internal ChartScene Deepen() {
    this.Scene = _scene ??= new();
    _scene.Clear();
    return _scene;
  }

  /// <summary>Makes the area a flat one.</summary>
  internal void Flatten() => this.Scene = null;

  /// <summary>Turns the context to the series of one row of a 3-D area.</summary>
  internal ChartRenderer Use(ChartScene.Row row) {
    var renderer = this.Use(row.Group);
    _series = row.Series;
    return renderer;
  }

  /// <summary>Every series of the renderer at work, also those in other rows of a 3-D area: what <see cref="Shapes"/> counts by.</summary>
  internal List<ChartSeries> GroupSeries => _group!.Series;

  /// <summary>Whether the row at work draws the shapes of a series of <see cref="GroupSeries"/>; those of no series belong to the last one.</summary>
  internal bool Draws(int series) {
    var all = _group!.Series;
    return ReferenceEquals(_series, all) || _series.Count == all.Count || _series.Contains(all[series < 0 ? all.Count - 1 : series]);
  }

  /// <summary>Where the data is drawn.</summary>
  public Rectangle PlotArea { get; internal set; }

  /// <summary>The category axis of the series at work.</summary>
  public ChartAxis XAxis => this.OnSecondX ? this.Area!.X2Axis : this.Area!.XAxis;

  /// <summary>Whether series run along the second category axis, so that it has a scale of its own.</summary>
  internal bool SplitsX { get; private set; }

  /// <summary>Whether the X range and the categories here are those of the second axis.</summary>
  internal bool OnSecondX { get; private set; }

  private sealed class XScale {
    public double Min, Max, Step;
    public double[] Categories = [];
    public int Count;
    public bool IsCategorical, AllIndexed;
  }

  /// <summary>The X range and categories of the axis that is not at work; only an area with two scales has one.</summary>
  private XScale? _otherX;

  /// <summary>Starts a layout pass with one X scale or two.</summary>
  internal void SplitX(bool split) {
    this.Turn(false);
    this.SplitsX = split;
  }

  /// <summary>Turns the context to the scale of an X axis; the value axes leave it as it is.</summary>
  internal ChartRenderContext For(ChartAxis axis) {
    if (axis.IsXAxis)
      this.Turn(axis.AxisType == ChartAxisType.Secondary);
    return this;
  }

  internal void Turn(bool second) {
    if (second == this.OnSecondX || !this.SplitsX)
      return;

    var other = _otherX ??= new();
    (this.XMin, other.Min) = (other.Min, this.XMin);
    (this.XMax, other.Max) = (other.Max, this.XMax);
    (this.BarStep, other.Step) = (other.Step, this.BarStep);
    (this.Categories, other.Categories) = (other.Categories, this.Categories);
    (this.CategoryCount, other.Count) = (other.Count, this.CategoryCount);
    (this.IsCategorical, other.IsCategorical) = (other.IsCategorical, this.IsCategorical);
    (this.AllIndexed, other.AllIndexed) = (other.AllIndexed, this.AllIndexed);
    this.OnSecondX = second;
  }

  /// <summary>The primary value axis.</summary>
  public ChartAxis YAxis => this.Area!.YAxis;

  /// <summary>The secondary value axis.</summary>
  public ChartAxis Y2Axis => this.Area!.Y2Axis;

  /// <summary>The lowest X value shown.</summary>
  public double XMin { get; internal set; }

  /// <summary>The highest X value shown.</summary>
  public double XMax { get; internal set; }

  /// <summary>The lowest primary value shown.</summary>
  public double YMin { get; internal set; }

  /// <summary>The highest primary value shown.</summary>
  public double YMax { get; internal set; }

  /// <summary>The lowest secondary value shown.</summary>
  public double Y2Min { get; internal set; }

  /// <summary>The highest secondary value shown.</summary>
  public double Y2Max { get; internal set; }

  /// <summary>Whether categories run down the left edge and values to the right (bar charts).</summary>
  public bool IsHorizontal { get; internal set; }

  /// <summary>Whether points sit in category slots: <see cref="CategoryCount"/> slots, one per X value in <see cref="Categories"/>.</summary>
  public bool IsCategorical { get; internal set; }

  /// <summary>The smallest distance of two X values where bars stand at them, which is the room of a bar; 0 otherwise.</summary>
  internal double BarStep { get; set; }

  /// <summary>Whether horizontal categories start at the top.</summary>
  internal bool FirstCategoryOnTop { get; set; }

  /// <summary>Whether small values are at the far end of the value axis.</summary>
  internal bool InvertsValues { get; set; }

  /// <summary>How many category slots there are.</summary>
  public int CategoryCount { get; internal set; }

  /// <summary>The X value of every slot, ascending; <see cref="CategoryCount"/> are valid.</summary>
  public double[] Categories { get; internal set; } = [];

  /// <summary>The series the renderer at work draws (its group in this area).</summary>
  public ChartSeriesView Series => new(_series);

  /// <summary>Whether data labels are on for the whole chart.</summary>
  public bool ShowDataLabels => this.Chart?.ShowDataLabels == true;

  /// <summary>Where data labels go when on for the whole chart.</summary>
  public ChartDataLabelPosition DataLabelPosition => this.Chart?.DataLabelPosition ?? ChartDataLabelPosition.Top;

  /// <summary>The device pixels per pixel at 96 dpi.</summary>
  public double DpiScale { get; internal set; } = 1;

  /// <summary>A length at 96 dpi in device pixels.</summary>
  public int Scale(int logical) => logical <= 0 ? logical : Math.Max(1, (int)Math.Round(logical * this.DpiScale));

  /// <summary>The shapes of the renderer at work, for a <see cref="ShapeRenderer"/>.</summary>
  public ChartShapes Shapes => _group!.Shapes;

  /// <summary>Turns the context to the series and shapes of one renderer.</summary>
  internal ChartRenderer Use(int group) {
    this.GroupIndex = group;
    _group = this.Groups[group];
    _series = _group.Series;
    this.Turn(_group.OnSecondX);
    return _group.Renderer;
  }

  /// <summary>The group <see cref="Use(int)"/> last turned to.</summary>
  internal int GroupIndex { get; private set; }

  /// <summary>Whether every series of the area is placed by index.</summary>
  internal bool AllIndexed { get; set; }

  /// <summary>The text of a category slot, as the category axis shows it.</summary>
  public string CategoryText(int slot) => this.Chart!.CategoryLabel(this, slot, this.AllIndexed);

  /// <summary>The series of the area grouped by renderer, in the order they first appear.</summary>
  internal List<RendererGroup> Groups { get; } = [];

  /// <summary>How many of <see cref="Groups"/> the last layout pass used.</summary>
  internal int GroupCount { get; set; }

  /// <summary>Whether the area draws axes (no renderer in it is a pie).</summary>
  internal bool UsesAxes { get; set; }

  /// <summary>Whether an axis shows only a part of itself, so that data lies beyond the plot.</summary>
  internal bool IsZoomed { get; set; }

  internal void SetCategories(double[] categories, int count) {
    this.Categories = categories;
    this.CategoryCount = count;
  }

  /// <summary>The X position of a value or a category slot's centre; the vertical position in a horizontal area.</summary>
  public int XToPixel(double x) {
    var position = this.XAxis.ValueToPosition(x, this.XMin, this.XMax);
    if (this.FirstCategoryOnTop && this.IsHorizontal)
      position = 1 - position;
    return this.IsHorizontal
      ? Clamp(this.PlotArea.Bottom - position * this.PlotArea.Height)
      : Clamp(this.PlotArea.Left + position * this.PlotArea.Width);
  }

  /// <summary>The Y position of a value on the series' axis; the horizontal position in a horizontal area.</summary>
  public int YToPixel(double y, ChartAxisType axis = ChartAxisType.Primary) {
    var (scale, min, max) = axis == ChartAxisType.Secondary ? (this.Y2Axis, this.Y2Min, this.Y2Max) : (this.YAxis, this.YMin, this.YMax);
    var position = scale.PlaceOf(y, min, max);
    if (this.InvertsValues)
      position = 1 - position;
    return this.IsHorizontal
      ? Clamp(this.PlotArea.Left + position * this.PlotArea.Width)
      : Clamp(this.PlotArea.Bottom - position * this.PlotArea.Height);
  }

  /// <summary>The screen point of a data value.</summary>
  public Point ToPixel(double x, double y, ChartAxisType axis = ChartAxisType.Primary)
    => this.IsHorizontal ? new(this.YToPixel(y, axis), this.XToPixel(x)) : new(this.XToPixel(x), this.YToPixel(y, axis));

  /// <summary>The X value a point is plotted at: its slot's X in a categorical area, its index when the series is indexed, its X value otherwise.</summary>
  public double PlotX(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    var point = series.Points.Items[index];
    if (this.IsCategorical)
      return this.CategoryOf(series, index);
    return series.IsXValueIndexed || this.Chart!.IsIndexed(series) ? index + 1 : point.XValue;
  }

  /// <summary>Whether a bar at its X value stands outside the range of its axis, so that neither it nor its label shows.</summary>
  internal bool IsBeyond(ChartSeries series, int index) => this.BarStep > 0 && this.PlotX(series, index) is var x && (x < this.XMin || x > this.XMax);

  /// <summary>The slot of a point in a categorical area.</summary>
  public int CategoryOf(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    if (series.IsXValueIndexed || this.Chart!.IsIndexed(series))
      return Math.Min(index, this.CategoryCount - 1);

    var x = series.Points.Items[index].XValue;
    var slot = Array.BinarySearch(this.Categories, 0, this.CategoryCount, x);
    return slot < 0 ? Math.Max(0, Math.Min(~slot, this.CategoryCount - 1)) : slot;
  }

  /// <summary>The place among the category slots of a value of the X axis: indexed points count from 1, others lie between their neighbours.</summary>
  internal double SlotOfValue(double value) {
    if (this.AllIndexed || this.CategoryCount == 0)
      return value - 1;

    var slot = Array.BinarySearch(this.Categories, 0, this.CategoryCount, value);
    if (slot >= 0)
      return slot;

    slot = ~slot;
    if (slot == 0)
      return -1;
    if (slot == this.CategoryCount)
      return slot;

    double before = this.Categories[slot - 1], after = this.Categories[slot];
    return slot - 1 + (value - before) / (after - before);
  }

  /// <summary>The value at a place among the category slots, the reverse of <see cref="SlotOfValue"/>.</summary>
  internal double ValueOfSlot(double place) {
    if (this.AllIndexed || this.CategoryCount == 0)
      return place + 1;

    var slot = Math.Clamp((int)Math.Floor(place), 0, this.CategoryCount - 1);
    if (slot == this.CategoryCount - 1)
      return this.Categories[slot];
    return place <= 0 ? this.Categories[0] : this.Categories[slot] + (place - slot) * (this.Categories[slot + 1] - this.Categories[slot]);
  }

  /// <summary>The width of one category slot in pixels, along the category axis, or of the smallest distance of bars at their X values.</summary>
  public double SlotSize => this.BarStep > 0 ? (this.IsHorizontal ? this.PlotArea.Height : this.PlotArea.Width) * this.BarStep / (this.XMax - this.XMin) : this.CategoryCount == 0 ? 0 : (this.IsHorizontal ? this.PlotArea.Height : this.PlotArea.Width) / (this.IsZoomed ? Math.Max(1, this.XMax - this.XMin) : this.CategoryCount);

  /// <summary>The value-axis pixel of zero, clamped into the plot (the base of bars and areas).</summary>
  public int Baseline(ChartAxisType axis = ChartAxisType.Primary) {
    var (min, max) = axis == ChartAxisType.Secondary ? (this.Y2Min, this.Y2Max) : (this.YMin, this.YMax);
    return this.YToPixel(Math.Clamp(0, min, max), axis);
  }

  /// <summary>Measures text with the surface the layout runs on.</summary>
  public Size MeasureText(string text, Font font) => this.Chart!.Measure(text, font);

  /// <summary>Whether the point, its series or the chart asks for a label.</summary>
  internal bool Wants(ChartSeries series, int index)
    => series.Points.Items[index] is { IsEmpty: false } point && (series.IsValueShownAsLabel || point.IsValueShownAsLabel || point.ShownLabel is not null || this.ShowDataLabels);

  /// <summary>
  /// Adds the data label of a point, when its series, the point or the chart asks for one, next to
  /// <paramref name="anchor"/> (a marker, the end of a bar) or centred in <paramref name="inside"/>.
  /// </summary>
  public void AddLabel(ChartSeries series, int index, Point anchor, Rectangle inside = default, double percent = double.NaN) {
    ArgumentNullException.ThrowIfNull(series);
    if (!this.Wants(series, index))
      return;

    if (this.IsZoomed && !(inside.IsEmpty ? this.PlotArea.Contains(anchor) || anchor.X == this.PlotArea.Right || anchor.Y == this.PlotArea.Bottom && this.PlotArea.Left <= anchor.X && anchor.X <= this.PlotArea.Right : this.PlotArea.IntersectsWith(inside)))
      return; // beyond the part of the axis that is shown

    var text = this.Chart!.FormatLabel(series, index, percent);
    this.AddLabel(series, index, text, anchor, inside);
  }

  /// <summary>Adds a label as <see cref="AddLabel(ChartSeries, int, Point, Rectangle, double)"/>, with a text of the renderer's.</summary>
  internal void AddLabel(ChartSeries series, int index, string text, Point anchor, Rectangle inside) {
    var point = series.Points.Items[index];
    if (text.Length == 0)
      return;

    var geometry = series.Geometry;
    var size = Chart.Turned(this.MeasureText(text, point.Look?.Font ?? geometry.LabelFont), point.LabelAngle);
    var gap = this.Scale(4);
    var position = this.ShowDataLabels && !series.IsValueShownAsLabel && !point.IsValueShownAsLabel ? this.DataLabelPosition : ChartDataLabelPosition.Top;
    Rectangle box;
    var placement = point.LabelPlacement;
    if (!inside.IsEmpty)
      box = new(placement == ChartLabelPlacement.Left ? inside.Left + gap : placement == ChartLabelPlacement.Right ? inside.Right - gap - size.Width : inside.Left + (inside.Width - size.Width) / 2, inside.Top + (inside.Height - size.Height) / 2, size.Width, size.Height);
    else if (placement != ChartLabelPlacement.Auto) {
      var x = placement is ChartLabelPlacement.Left or ChartLabelPlacement.TopLeft or ChartLabelPlacement.BottomLeft ? anchor.X - gap - size.Width
        : placement is ChartLabelPlacement.Right or ChartLabelPlacement.TopRight or ChartLabelPlacement.BottomRight ? anchor.X + gap
        : anchor.X - size.Width / 2;
      var y = placement is ChartLabelPlacement.Top or ChartLabelPlacement.TopLeft or ChartLabelPlacement.TopRight ? anchor.Y - gap - size.Height
        : placement is ChartLabelPlacement.Bottom or ChartLabelPlacement.BottomLeft or ChartLabelPlacement.BottomRight ? anchor.Y + gap
        : anchor.Y - size.Height / 2;
      box = new(x, y, size.Width, size.Height);
    } else
      box = position switch {
        ChartDataLabelPosition.Center => new(anchor.X - size.Width / 2, anchor.Y - size.Height / 2, size.Width, size.Height),
        ChartDataLabelPosition.Bottom => new(anchor.X - size.Width / 2, anchor.Y + gap, size.Width, size.Height),
        ChartDataLabelPosition.Left => new(anchor.X - gap - size.Width, anchor.Y - size.Height / 2, size.Width, size.Height),
        ChartDataLabelPosition.Right => new(anchor.X + gap, anchor.Y - size.Height / 2, size.Width, size.Height),
        _ => this.IsHorizontal
          ? new(anchor.X + gap, anchor.Y - size.Height / 2, size.Width, size.Height)
          : new(anchor.X - size.Width / 2, anchor.Y - gap - size.Height, size.Width, size.Height),
      };

    // Kept inside the area, so a label over the highest point does not leave the chart.
    var area = this.Bounds;
    if (!area.IsEmpty) {
      box.X = Math.Max(area.Left, Math.Min(box.X, area.Right - box.Width));
      box.Y = Math.Max(area.Top, Math.Min(box.Y, area.Bottom - box.Height));
    }

    // Inside a shape the text's ink follows the fill, not the background.
    var fill = series.ColorOf(index);
    geometry.AddLabel(text, box, index, size.Width <= inside.Width && size.Height <= inside.Height ? ShapeRenderer.InkOn(this, fill) : default, inside.IsEmpty ? anchor : SeriesGeometry.Fixed);
  }

  private static int Clamp(double pixel) => double.IsNaN(pixel) ? 0 : (int)Math.Round(Math.Clamp(pixel, -1e6, 1e6));
}

/// <summary>
/// The geometry one layout pass computed for a series, in buffers that only grow: lines, polygons,
/// rectangles, markers, hit boxes and labels. Renderers fill it in <see cref="ChartRenderer.Layout"/> and
/// read it in <see cref="ChartRenderer.Render"/>.
/// </summary>
public sealed class SeriesGeometry {
  /// <summary>Line or outline vertices.</summary>
  public Point[] Path = [];

  /// <summary>How many of <see cref="Path"/> are valid.</summary>
  public int PathCount;

  /// <summary>Where each run of <see cref="Path"/> starts (a line broken by empty points, a pie's slices).</summary>
  public int[] Runs = [];

  /// <summary>How many runs there are; a run ends where the next starts or at <see cref="PathCount"/>.</summary>
  public int RunCount;

  /// <summary>Fill vertices (areas, slices).</summary>
  public Point[] Fill = [];

  /// <summary>How many of <see cref="Fill"/> are valid.</summary>
  public int FillCount;

  /// <summary>Where each fill polygon of <see cref="Fill"/> starts.</summary>
  public int[] FillRuns = [];

  /// <summary>How many fill polygons there are.</summary>
  public int FillRunCount;

  /// <summary>Rectangles per point (bars, candle bodies, bubbles).</summary>
  public Rectangle[] Rects = [];

  /// <summary>Line segments as pairs of points (wicks, ticks).</summary>
  public Point[] Segments = [];

  /// <summary>How many of <see cref="Segments"/> are valid (twice the segments).</summary>
  public int SegmentCount;

  /// <summary>The fill colour per entry of <see cref="Rects"/>, <see cref="Markers"/> or fill polygon.</summary>
  public Color[] Colors = [];

  /// <summary>Marker centres.</summary>
  public Point[] Markers = [];

  /// <summary>The point each marker belongs to.</summary>
  public int[] MarkerPoints = [];

  /// <summary>How many markers (and rectangles) there are.</summary>
  public int MarkerCount;

  /// <summary>Hit boxes, in drawing order.</summary>
  public Rectangle[] Hits = [];

  /// <summary>The point each hit box belongs to.</summary>
  public int[] HitPoints = [];

  /// <summary>How many hit boxes there are.</summary>
  public int HitCount;

  /// <summary>Spare per-point numbers a renderer keeps (a pie's angles).</summary>
  public double[] Values = [];

  /// <summary>The label texts.</summary>
  public string[] Labels = [];

  /// <summary>Where each label goes.</summary>
  public Rectangle[] LabelBounds = [];

  /// <summary>The point each label belongs to.</summary>
  public int[] LabelPoints = [];

  /// <summary>The colour of each label; empty is the text colour.</summary>
  public Color[] LabelInks = [];

  /// <summary>How many labels there are.</summary>
  public int LabelCount;

  /// <summary>Stands in <see cref="LabelAnchors"/> for a label that keeps its place.</summary>
  internal static readonly Point Fixed = new(int.MinValue, int.MinValue);

  /// <summary>The point each label stands at and may move around, or <see cref="Fixed"/>.</summary>
  internal Point[] LabelAnchors = [];

  /// <summary>The labels that moved away from their points, by index; <see langword="null"/> while none ever did.</summary>
  internal LabelCallout[]? LabelCallouts;

  /// <summary>Puts a label in its final place, at an index at or before its own.</summary>
  internal void MoveLabel(int from, int to, Rectangle bounds, LabelCallout callout) {
    if (from != to) {
      this.Labels[to] = this.Labels[from];
      this.LabelInks[to] = this.LabelInks[from];
      this.LabelPoints[to] = this.LabelPoints[from];
      this.LabelAnchors[to] = this.LabelAnchors[from];
    }

    this.LabelBounds[to] = bounds;
    if (this.LabelCallouts is null && callout.Side == 0)
      return;

    var callouts = this.LabelCallouts ?? [];
    Grow(ref callouts, this.LabelCount);
    callouts[to] = callout;
    this.LabelCallouts = callouts;
  }

  /// <summary>The font of the labels.</summary>
  public Font LabelFont;

  /// <summary>The first point of a pie's collected slice, which stands for all of them, or -1.</summary>
  internal int CollectedPoint = -1;

  /// <summary>Starts a layout pass: every count back to zero, the buffers kept.</summary>
  public void Reset() {
    this.PathCount = this.RunCount = this.FillCount = this.FillRunCount = 0;
    this.SegmentCount = this.MarkerCount = this.HitCount = this.LabelCount = 0;
    this.CollectedPoint = -1;
  }

  /// <summary>Adds a vertex to <see cref="Path"/>.</summary>
  public void AddPath(Point point) {
    Grow(ref this.Path, this.PathCount + 1);
    this.Path[this.PathCount++] = point;
  }

  /// <summary>Starts a new run of <see cref="Path"/>.</summary>
  public void BeginRun() {
    Grow(ref this.Runs, this.RunCount + 1);
    this.Runs[this.RunCount++] = this.PathCount;
  }

  /// <summary>The vertices of a run of <see cref="Path"/>.</summary>
  public ReadOnlySpan<Point> Run(int run) {
    var start = this.Runs[run];
    var end = run + 1 < this.RunCount ? this.Runs[run + 1] : this.PathCount;
    return this.Path.AsSpan(start, end - start);
  }

  /// <summary>Starts a new fill polygon.</summary>
  public void BeginFill(Color color) {
    Grow(ref this.FillRuns, this.FillRunCount + 1);
    Grow(ref this.Colors, Math.Max(this.FillRunCount, this.MarkerCount) + 1);
    this.FillRuns[this.FillRunCount] = this.FillCount;
    this.Colors[this.FillRunCount++] = color;
  }

  /// <summary>Adds a vertex to the current fill polygon.</summary>
  public void AddFill(Point point) {
    Grow(ref this.Fill, this.FillCount + 1);
    this.Fill[this.FillCount++] = point;
  }

  /// <summary>The vertices of a fill polygon.</summary>
  public ReadOnlySpan<Point> FillRun(int run) {
    var start = this.FillRuns[run];
    var end = run + 1 < this.FillRunCount ? this.FillRuns[run + 1] : this.FillCount;
    return this.Fill.AsSpan(start, end - start);
  }

  /// <summary>Adds a marker (and its rectangle and colour) for a point.</summary>
  public void AddMarker(Point center, Rectangle rect, Color color, int pointIndex) {
    var n = this.MarkerCount + 1;
    Grow(ref this.Markers, n);
    Grow(ref this.MarkerPoints, n);
    Grow(ref this.Rects, n);
    Grow(ref this.Colors, Math.Max(n, this.FillRunCount));
    this.Markers[this.MarkerCount] = center;
    this.MarkerPoints[this.MarkerCount] = pointIndex;
    this.Rects[this.MarkerCount] = rect;
    this.Colors[this.MarkerCount] = color;
    this.MarkerCount = n;
  }

  /// <summary>Adds a line segment.</summary>
  public void AddSegment(Point from, Point to) {
    Grow(ref this.Segments, this.SegmentCount + 2);
    this.Segments[this.SegmentCount++] = from;
    this.Segments[this.SegmentCount++] = to;
  }

  /// <summary>Adds a hit box for a point.</summary>
  public void AddHit(Rectangle box, int pointIndex) {
    Grow(ref this.Hits, this.HitCount + 1);
    Grow(ref this.HitPoints, this.HitCount + 1);
    this.Hits[this.HitCount] = box;
    this.HitPoints[this.HitCount++] = pointIndex;
  }

  /// <summary>Adds a label, in an <paramref name="ink"/> of its own unless that is empty.</summary>
  public void AddLabel(string text, Rectangle bounds, int pointIndex, Color ink = default) => this.AddLabel(text, bounds, pointIndex, ink, Fixed);

  /// <summary>Adds a label that may move around <paramref name="anchor"/> to make room.</summary>
  internal void AddLabel(string text, Rectangle bounds, int pointIndex, Color ink, Point anchor) {
    var n = this.LabelCount + 1;
    Grow(ref this.LabelAnchors, n);
    this.LabelAnchors[this.LabelCount] = anchor;
    Grow(ref this.Labels, n);
    Grow(ref this.LabelBounds, n);
    Grow(ref this.LabelPoints, n);
    Grow(ref this.LabelInks, n);
    this.LabelInks[this.LabelCount] = ink;
    this.Labels[this.LabelCount] = text;
    this.LabelBounds[this.LabelCount] = bounds;
    this.LabelPoints[this.LabelCount] = pointIndex;
    this.LabelCount = n;
  }

  /// <summary>Makes room for <paramref name="count"/> values in <see cref="Values"/>.</summary>
  public double[] EnsureValues(int count) {
    Grow(ref this.Values, count);
    return this.Values;
  }

  private static void Grow<T>(ref T[] buffer, int count) {
    if (buffer.Length >= count)
      return;

    Array.Resize(ref buffer, Math.Max(count, Math.Max(8, buffer.Length * 2)));
  }
}

/// <summary>What <see cref="Chart.HitTest(int, int)"/> found at a point.</summary>
public sealed class ChartHitTestResult {
  /// <summary>The kind of element.</summary>
  public ChartHitTestElement ElementType { get; set; }

  /// <summary>The series of the point, label or legend item.</summary>
  public ChartSeries? Series { get; set; }

  /// <summary>The point.</summary>
  public ChartPoint? DataPoint { get; set; }

  /// <summary>The series' index in <see cref="Chart.Series"/>, or -1.</summary>
  public int SeriesIndex { get; set; } = -1;

  /// <summary>The point's index in its series, or -1.</summary>
  public int PointIndex { get; set; } = -1;

  /// <summary>The chart area.</summary>
  public ChartArea? ChartArea { get; set; }

  /// <summary>The axis.</summary>
  public ChartAxis? Axis { get; set; }

  /// <summary>The element itself: a title, a legend, a legend item, an axis.</summary>
  public object? Object { get; set; }
}

/// <summary>The series of an area one renderer draws.</summary>
internal sealed class RendererGroup {
  public ChartRenderer Renderer = null!;
  public readonly List<ChartSeries> Series = [];

  /// <summary>Whether its series run along the second category axis.</summary>
  public bool OnSecondX;

  /// <summary>What a <see cref="ShapeRenderer"/> laid out; the others keep their geometry with each series.</summary>
  public ChartShapes Shapes => field ??= new();
}

/// <summary>A read-only view of the series a renderer draws; <c>foreach</c> over it allocates nothing.</summary>
public readonly struct ChartSeriesView : IReadOnlyList<ChartSeries> {
  private readonly List<ChartSeries> _list;

  internal ChartSeriesView(List<ChartSeries> list) => _list = list;

  /// <inheritdoc/>
  public ChartSeries this[int index] => _list[index];

  /// <inheritdoc/>
  public int Count => _list?.Count ?? 0;

  /// <summary>An allocation-free enumerator.</summary>
  public List<ChartSeries>.Enumerator GetEnumerator() => (_list ?? []).GetEnumerator();

  IEnumerator<ChartSeries> IEnumerable<ChartSeries>.GetEnumerator() => this.GetEnumerator();

  System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => this.GetEnumerator();
}
