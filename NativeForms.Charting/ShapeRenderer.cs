using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A renderer that describes its series as <see cref="ChartShapes"/>: <see cref="LayoutShapes"/> adds them,
/// and drawing, hover, selection and hit testing follow from what was added.
/// </summary>
public abstract class ShapeRenderer : ChartRenderer {
  /// <summary>Whether the points of a series, rather than the series, carry the palette's colours and the legend's items (as a pie's slices do).</summary>
  protected virtual bool ColorsByPoint => false;

  internal bool GivesPointsColors => this.ColorsByPoint;

  /// <summary>Adds the shapes of the context's series to <see cref="ChartRenderContext.Shapes"/>.</summary>
  protected abstract void LayoutShapes(ChartRenderContext context, ChartShapes shapes);

  /// <inheritdoc/>
  public sealed override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    context.Shapes.Reset();
    if (context.Series.Count > 0)
      this.LayoutShapes(context, context.Shapes);
  }

  /// <inheritdoc/>
  public sealed override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    context.Shapes.Draw(context, graphics);
  }

  /// <inheritdoc/>
  public override ChartHitTestResult? HitTest(ChartRenderContext context, Point location) {
    ArgumentNullException.ThrowIfNull(context);
    if (!context.Shapes.HitTest(context, location, context.Scale(5), out var index, out var point))
      return null;

    var series = context.GroupSeries[index];
    return new() {
      ElementType = ChartHitTestElement.DataPoint,
      Series = series,
      SeriesIndex = context.Chart!.IndexOf(series),
      PointIndex = point,
      DataPoint = series.Points[point],
      ChartArea = context.Area,
    };
  }

  /// <inheritdoc/>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) {
    if (this.ColorsByPoint)
      Renderers.PieRenderer.Pie.GetLegendItems(series, items);
    else
      base.GetLegendItems(series, items);
  }

  /// <summary>Whether a point is drawn: not empty, not hidden by its legend item, and with a finite value.</summary>
  protected static bool IsShown(ChartPoint point) {
    ArgumentNullException.ThrowIfNull(point);
    return !point.IsEmpty && !point.Hidden && double.IsFinite(point.Y);
  }

  /// <summary>The fill of a point: its own colour, else its palette colour or its series', by <see cref="ColorsByPoint"/>.</summary>
  protected Color ColorOf(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    if (this.ColorsByPoint)
      return Renderers.PieRenderer.SliceColor(series, index);

    return series.ColorOf(index);
  }

  /// <summary>The name of a point: its axis label, the axis' category at its index, or its X value (its number when it has none).</summary>
  protected static string NameOf(ChartRenderContext context, ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(series);
    var point = series.Points.Items[index];
    if (!string.IsNullOrEmpty(point.ShownAxisLabel))
      return point.ShownAxisLabel;
    if (context.XAxis.Categories is { } categories && index < categories.Length)
      return categories[index];

    return context.Chart!.IsIndexed(series) ? (index + 1).ToString(CultureInfo.CurrentCulture) : context.XAxis.FormatValue(point.XValue);
  }

  internal static string PointName(ChartRenderContext context, ChartSeries series, int index) => NameOf(context, series, index);

  /// <summary>Most types lay all series out together; one whose series only overlap gives each a row of its own.</summary>
  internal override bool SharesDepth(ChartRenderContext context) => true;

  internal static bool Shown(ChartPoint point) => IsShown(point);

  internal static void MeasureEvery(ChartRenderContext context, ref double min, ref double max) {
    MeasureAllValues(context, ChartAxisType.Primary, ref min, ref max);
    MeasureAllValues(context, ChartAxisType.Secondary, ref min, ref max);
  }

  internal static (double Min, double Max, double Interval) ScaleOfRadius(ChartRenderContext context, double min, double max) => RadialScale(context, min, max);

  internal static Color ShadeOf(ChartRenderContext context, Color color, double share) => Shade(context, color, share);

  internal static Color SurfaceOf(ChartRenderContext context) => Surface(context);

  /// <summary>The text of a value in the series' label format.</summary>
  protected static string ValueText(ChartSeries series, double value) {
    ArgumentNullException.ThrowIfNull(series);
    return Chart.FormatNumber(string.IsNullOrEmpty(series.LabelFormat) ? Significant(value) : value, series.LabelFormat);
  }

  /// <summary>A computed number without the digits nobody reads: four significant ones, whole numbers in full.</summary>
  private static double Significant(double value) {
    if (value == 0 || !double.IsFinite(value) || Math.Abs(value) >= 1000)
      return Math.Round(value);

    return Math.Round(value, Math.Clamp(3 - (int)Math.Floor(Math.Log10(Math.Abs(value))), 0, 10));
  }

  /// <summary>Whether a point asks for its value label.</summary>
  protected static bool WantsLabel(ChartRenderContext context, ChartSeries series, ChartPoint point) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(series);
    ArgumentNullException.ThrowIfNull(point);
    return series.IsValueShownAsLabel || point.IsValueShownAsLabel || point.ShownLabel is not null || context.ShowDataLabels;
  }

  /// <summary>Adds the value label of a point inside its shape, when one is asked for and fits.</summary>
  protected static void LabelInside(ChartRenderContext context, ChartSeries series, int index, Rectangle box, Color fill, double percent = double.NaN) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(series);
    if (WantsLabel(context, series, series.Points.Items[index]))
      TextInside(context, context.Chart!.FormatLabel(series, index, percent), series.Geometry.LabelFont, fill, box, series.LabelForeColor);
  }

  /// <summary>Widens a range to every value of the points of an axis' series, not only the first.</summary>
  protected static void MeasureAllValues(ChartRenderContext context, ChartAxisType axis, ref double min, ref double max) {
    ArgumentNullException.ThrowIfNull(context);
    foreach (var series in context.Series)
      if (series.YAxisType == axis)
        foreach (var point in series.Points.Items)
          if (IsShown(point))
            foreach (var value in point.YValues)
              if (double.IsFinite(value)) {
                min = Math.Min(min, value);
                max = Math.Max(max, value);
              }
  }

  /// <summary>The offset of a series' lane from the middle of its category slot, and the lane's width, in pixels.</summary>
  protected static (double Offset, double Width) Lane(ChartRenderContext context, int series, double share = 0.8) {
    ArgumentNullException.ThrowIfNull(context);
    var width = context.SlotSize * share / Math.Max(1, context.Series.Count);
    return ((series - (context.Series.Count - 1) / 2.0) * width, width);
  }

  /// <summary>The indices of the points of a series that are drawn, by their place on the category axis.</summary>
  protected static int[] ShownByX(ChartRenderContext context, ChartSeries series) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(series);
    var order = new List<int>(series.Points.Count);
    for (var i = 0; i < series.Points.Count; ++i)
      if (IsShown(series.Points.Items[i]) && double.IsFinite(series.Points.Items[i].XValue))
        order.Add(i);
    order.Sort((a, b) => {
      var by = context.PlotX(series, a).CompareTo(context.PlotX(series, b));
      return by != 0 ? by : a.CompareTo(b);
    });
    return [.. order];
  }

  /// <summary>Adds the vertices of a band between two edges with as many points each, smoothed or straight; the caller ends the polygon.</summary>
  protected static void Ribbon(ChartShapes shapes, Span<Point> upper, Span<Point> lower, bool smooth, bool level = false) {
    ArgumentNullException.ThrowIfNull(shapes);
    lower.Reverse();
    if (smooth) {
      shapes.CurveVertices(upper, level);
      shapes.CurveVertices(lower, level);
      return;
    }

    foreach (var point in upper)
      shapes.Vertex(point);
    foreach (var point in lower)
      shapes.Vertex(point);
  }

  /// <summary>The distance to the nearer neighbour of each point along the category axis, halved: how far a point's hit area reaches.</summary>
  protected static int Reach(ReadOnlySpan<Point> points, int index) {
    var reach = int.MaxValue;
    if (index > 0)
      reach = Math.Abs(points[index].X - points[index - 1].X);
    if (index < points.Length - 1)
      reach = Math.Min(reach, Math.Abs(points[index + 1].X - points[index].X));
    return reach == int.MaxValue ? 6 : Math.Max(3, (reach + 1) / 2);
  }

  /// <summary>A rectangle from a value range and a place across it, whichever way the categories run.</summary>
  protected static Rectangle Box(ChartRenderContext context, int from, int to, double across, double thickness) {
    ArgumentNullException.ThrowIfNull(context);
    var start = (int)Math.Round(across - thickness / 2);
    var size = Math.Max(1, (int)Math.Round(across + thickness / 2) - start);
    var length = Math.Abs(to - from);
    return context.IsHorizontal ? new(Math.Min(from, to), start, length, size) : new(start, Math.Min(from, to), size, length);
  }

  /// <summary>A point from a value's pixel and a place across it, whichever way the categories run.</summary>
  protected static Point At(ChartRenderContext context, int value, double across) {
    ArgumentNullException.ThrowIfNull(context);
    var place = (int)Math.Round(across);
    return context.IsHorizontal ? new(value, place) : new(place, value);
  }

  /// <summary>
  /// The range of a radial value scale around <paramref name="min"/> and <paramref name="max"/>: from zero, round,
  /// with the value axis' own bounds and interval where they are set.
  /// </summary>
  protected static (double Min, double Max, double Interval) RadialScale(ChartRenderContext context, double min, double max) {
    ArgumentNullException.ThrowIfNull(context);
    var axis = context.YAxis;
    if (min > max)
      (min, max) = (0, 1);
    if (axis.IsStartedFromZero)
      (min, max) = (Math.Min(0, min), Math.Max(0, max));
    var scale = ChartAxis.CalculateNiceBounds(min, max);
    if (!axis.AutoMinimum)
      scale.Min = axis.Minimum;
    if (!axis.AutoMaximum)
      scale.Max = axis.Maximum;
    if (axis.Interval > 0)
      scale.Interval = axis.Interval;
    if (scale.Max <= scale.Min)
      scale.Max = scale.Min + 1;
    return scale;
  }

  /// <summary>Adds a text centred in <paramref name="box"/> in <paramref name="ink"/>, or what reads on <paramref name="fill"/>, unless it does not fit.</summary>
  protected static bool TextInside(ChartRenderContext context, string text, Font font, Color fill, Rectangle box, Color ink = default) {
    ArgumentNullException.ThrowIfNull(context);
    if (string.IsNullOrEmpty(text))
      return false;

    var size = context.MeasureText(text, font);
    if (size.Width + context.Scale(4) > box.Width || size.Height > box.Height)
      return false;

    context.Shapes.Text(text, font, ink.IsEmpty ? InkOn(context, fill) : ink, box);
    return true;
  }

  /// <summary>The colour of a series' value labels: its own, else what reads on <paramref name="fill"/>, or on the background when there is none.</summary>
  protected static Color LabelInk(ChartRenderContext context, ChartSeries series, Color fill = default) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(series);
    return !series.LabelForeColor.IsEmpty ? series.LabelForeColor : fill.IsEmpty ? context.Theme.ControlText : InkOn(context, fill);
  }

  /// <summary>Black or white, whichever has more contrast on <paramref name="fill"/> over the chart's background.</summary>
  protected internal static Color InkOn(ChartRenderContext context, Color fill) {
    ArgumentNullException.ThrowIfNull(context);
    return Luminance(Mix(context.Chart!.BackColor, fill, fill.A / 255.0)) > 0.179 ? Color.Black : Color.White;
  }

  /// <summary>The relative luminance of a colour, 0 to 1.</summary>
  protected static double Luminance(Color color) {
    return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);

    static double Linear(byte channel) {
      var c = channel / 255.0;
      return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
  }

  /// <summary>The opaque colour <paramref name="share"/> of the way from one colour to another.</summary>
  protected internal static Color Mix(Color from, Color to, double share) {
    share = double.IsNaN(share) ? 0 : Math.Clamp(share, 0, 1);
    return Color.FromArgb(255, Channel(from.R, to.R), Channel(from.G, to.G), Channel(from.B, to.B));

    int Channel(int a, int b) => (int)Math.Round(a + (b - a) * share);
  }

  /// <summary>
  /// A step of the sequential scale from the chart's background to <paramref name="color"/>; the lowest
  /// value keeps enough of the colour to stay visible. One hue on light and dark backgrounds alike.
  /// </summary>
  protected static Color Shade(ChartRenderContext context, Color color, double share) {
    ArgumentNullException.ThrowIfNull(context);
    return Mix(context.Chart!.BackColor, color, 0.12 + 0.88 * Math.Clamp(double.IsNaN(share) ? 0 : share, 0, 1));
  }

  /// <summary>
  /// Adds a text centred on the middle of a ring's slice in the ink that reads on <paramref name="fill"/>, unless
  /// one of its corners would leave the slice.
  /// </summary>
  protected static bool TextInSector(ChartRenderContext context, string text, Font font, Color fill, Point center, double inner, double outer, double start, double sweep, Color ink = default) {
    ArgumentNullException.ThrowIfNull(context);
    if (string.IsNullOrEmpty(text))
      return false;

    var size = context.MeasureText(text, font);
    var middle = ChartShapes.OnCircle(center, inner <= 0 && sweep >= 360 ? 0 : inner <= 0 ? outer * 0.62 : (inner + outer) / 2, start + sweep / 2);
    var box = new Rectangle(middle.X - size.Width / 2, middle.Y - size.Height / 2, size.Width, size.Height);
    foreach (var corner in (ReadOnlySpan<Point>)[box.Location, new(box.Right, box.Top), new(box.Left, box.Bottom), new(box.Right, box.Bottom)]) {
      double dx = corner.X - center.X, dy = corner.Y - center.Y;
      var distance = Math.Sqrt(dx * dx + dy * dy);
      if (distance > outer - 1 || distance < inner + 1)
        return false;

      var angle = Math.Atan2(dy, dx) * 180 / Math.PI + 90 - start;
      angle -= Math.Floor(angle / 360) * 360;
      if (sweep < 360 && angle > sweep)
        return false;
    }

    context.Shapes.Text(text, font, ink.IsEmpty ? InkOn(context, fill) : ink, box);
    return true;
  }

  /// <summary>Whether a series is the first of the chart that a renderer draws and the legend lists: the one that names what all of them share.</summary>
  protected bool IsFirstOfItsKind(ChartSeries series) {
    ArgumentNullException.ThrowIfNull(series);
    if (series.Chart is not { } chart)
      return true;

    foreach (var other in chart.Series.Items)
      if (ReferenceEquals(other.Renderer, series.Renderer) && ReferenceEquals(chart.AreaOf(other), chart.AreaOf(series)) && other.IsVisibleInLegend && other.Visible)
        return ReferenceEquals(other, series);

    return true;
  }

  /// <summary>A quiet surface for tracks, bands and map backgrounds: the background with a little of the text colour.</summary>
  protected static Color Surface(ChartRenderContext context, double strength = 0.08) {
    ArgumentNullException.ThrowIfNull(context);
    return Mix(context.Chart!.BackColor, context.Theme.ControlText, context.Theme.IsHighContrast ? strength * 1.4 : strength);
  }

  /// <summary>
  /// Moves the middles of texts apart, each as little as it takes, so that they are at least <paramref name="line"/>
  /// apart and stay between <paramref name="top"/> and <paramref name="bottom"/> as far as there is room.
  /// </summary>
  protected internal static void Spread(Span<int> middles, int line, int top, int bottom) {
    Span<int> order = middles.Length <= 64 ? stackalloc int[middles.Length] : new int[middles.Length];
    for (var i = 0; i < order.Length; ++i)
      order[i] = i;
    // An insertion sort: few texts, and equal ones keep their order.
    for (var i = 1; i < order.Length; ++i)
      for (var k = i; k > 0 && middles[order[k]] < middles[order[k - 1]]; --k)
        (order[k], order[k - 1]) = (order[k - 1], order[k]);

    for (var i = 0; i < order.Length; ++i)
      middles[order[i]] = Math.Max(middles[order[i]], i == 0 ? top + line / 2 : middles[order[i - 1]] + line);
    for (var i = order.Length - 1; i >= 0; --i)
      middles[order[i]] = Math.Min(middles[order[i]], i == order.Length - 1 ? bottom - line / 2 : middles[order[i + 1]] - line);
  }

  /// <summary>The largest square centred in the area, less a margin; it becomes the plot.</summary>
  protected static (Point Center, int Radius) Disc(ChartRenderContext context, int margin) {
    ArgumentNullException.ThrowIfNull(context);
    var bounds = context.Bounds;
    var radius = Math.Max(1, Math.Min(bounds.Width, bounds.Height) / 2 - margin);
    var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    context.PlotArea = new(center.X - radius, center.Y - radius, radius * 2, radius * 2);
    return (center, radius);
  }
}
