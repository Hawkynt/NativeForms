using System.Buffers;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The points of one series as slices of a circle (<see cref="ChartType.Pie"/>) or of a ring
/// (<see cref="ChartType.Donut"/>), clockwise from the top, each in its palette colour.
/// </summary>
public sealed class PieRenderer : ChartRenderer {
  /// <summary>A full pie.</summary>
  public static PieRenderer Pie { get; } = new(ChartType.Pie);

  /// <summary>A ring.</summary>
  public static PieRenderer Donut { get; } = new(ChartType.Donut);

  private PieRenderer(ChartType type) => this.ChartType = type;

  /// <summary>The inner radius of a ring, as a share of the outer.</summary>
  public const double DonutRatio = 0.5;

  /// <summary>The longest arc one polygon edge spans, in degrees.</summary>
  private const double _ArcStep = 3;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) {
    ArgumentNullException.ThrowIfNull(series);
    ArgumentNullException.ThrowIfNull(items);
    var chart = series.Chart;
    var points = series.Points.Items;
    var threshold = Threshold(series, Total(series));
    var collected = -1;
    for (var i = 0; i < points.Count; ++i) {
      var point = points[i];
      if (Counts(point) && Math.Abs(point.Y) < threshold) {
        if (collected < 0)
          collected = i;
        continue;
      }

      if (!point.IsVisibleInLegend)
        continue;

      items.Add(new LegendItem {
        Text = point.LegendText ?? point.ShownAxisLabel ?? Labelled(i) ?? (series.Indexed || chart is null ? (i + 1).ToString(System.Globalization.CultureInfo.CurrentCulture) : chart.XAxisOf(series).FormatValue(point.XValue)),
        Color = SliceColor(series, i),
        SymbolType = LegendSymbolType.Rectangle,
        Visible = series.Visible && !point.Hidden,
        Series = series,
        PointIndex = i,
        Tag = point,
      });
    }

    if (collected >= 0)
      items.Add(new LegendItem {
        Text = series.OptionsOrDefault.CollectedLegendText,
        Color = CollectedColor(series, collected),
        SymbolType = LegendSymbolType.Rectangle,
        Visible = series.Visible,
        Series = series,
        PointIndex = collected,
        Tag = points[collected],
      });

    // Its data label, if it has one of its own.
    string? Labelled(int index) => chart is null || points[index].Label is not { Length: > 0 } ? null
      : chart.FormatLabel(series, index, Math.Abs(points[index].Y) / Math.Max(Total(series), 1e-300));
  }

  private static double Total(ChartSeries series) {
    var total = 0d;
    foreach (var point in series.Points.Items)
      if (Counts(point))
        total += Math.Abs(point.Y);
    return total;
  }

  /// <summary>The value below which slices are drawn as one; 0 when fewer than two are.</summary>
  private static double Threshold(ChartSeries series, double total) {
    var options = series.OptionsOrDefault;
    if (options.CollectedThreshold <= 0)
      return 0;

    var threshold = options.CollectedThresholdUsePercent ? total * options.CollectedThreshold / 100 : options.CollectedThreshold;
    var small = 0;
    foreach (var point in series.Points.Items)
      if (Counts(point) && Math.Abs(point.Y) < threshold)
        ++small;
    return small > 1 ? threshold : 0;
  }

  private static Color CollectedColor(ChartSeries series, int first)
    => series.OptionsOrDefault.CollectedColor is { IsEmpty: false } color ? color : SliceColor(series, first);

  /// <summary>A slice's colour: its own, else the palette's at its index.</summary>
  internal static Color SliceColor(ChartSeries series, int index) {
    var point = series.Points.Items[index];
    if (!point.Color.IsEmpty)
      return point.Color;

    return series.Palette != ChartColorPalette.Custom ? series.ColorOf(index) : series.Chart?.PaletteColor(index) ?? series.EffectiveColor;
  }

  /// <summary>A pie lies down in a 3-D area.</summary>
  internal override bool LiesDown => true;

  private static bool Counts(ChartPoint point) => !point.IsEmpty && !point.Hidden && double.IsFinite(point.Y) && point.Y != 0;

  /// <inheritdoc/>
  public override void Layout(ChartRenderContext context) {
    ArgumentNullException.ThrowIfNull(context);
    if (context.Series.Count == 0)
      return;

    var series = context.Series[0];
    var geometry = series.Geometry;
    var points = series.Points.Items;
    var total = Total(series);
    var options = series.OptionsOrDefault;
    var threshold = Threshold(series, total);
    var bounds = context.Bounds;
    var height = 0d;
    if (context.Scene is not null && context.Area!.Style3D is { } style) {
      // Lying down it needs less room: as high as the slant leaves it, plus its side.
      height = Math.Min(bounds.Width * 0.1 * style.PointDepth / 100, bounds.Height / 2.0);
      var (sin, cos) = Math.SinCos(Math.Abs(style.Inclination) * Math.PI / 180);
      var room = Math.Min(bounds.Width, (bounds.Height - height * sin) / Math.Max(cos, 0.01));
      bounds = new(bounds.X, bounds.Y + (int)((bounds.Height - room) / 2), bounds.Width, (int)room);
    }

    var radius = Math.Max(1, Math.Min(bounds.Width, bounds.Height) / 2 - context.Scale(4));
    var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);

    // Room for the slices pulled out and for the labels beside the pie, which leave it at least 30 % of its size.
    var pulled = options.CollectedSliceExploded && threshold > 0;
    var outside = Size.Empty;
    var stretch = context.Scene is null ? 1 : ChartScene.Stretch(context.Area!.Style3D!);
    for (var i = 0; i < points.Count; ++i) {
      var point = points[i];
      if (!Counts(point))
        continue;

      pulled |= point.Exploded;
      if (point.PieLabelStyle == ChartPieLabelStyle.Outside && context.Wants(series, i)) {
        var size = Chart.Turned(context.MeasureText(context.Chart!.FormatLabel(series, i, Math.Abs(point.Y) / Math.Max(total, 1e-300)), point.Look?.Font ?? series.Geometry.LabelFont), point.LabelAngle);
        outside = new(Math.Max(outside.Width, size.Width), Math.Max(outside.Height, size.Height));
      }
    }

    double radial = 0, level = 0;
    if (!outside.IsEmpty) {
      var least = (int)(radius * options.MinPieSize / 100);
      var gap = (int)(context.Scale(6) * stretch);
      var side = (int)(height * stretch / 2);
      var lines = 1 + options.LabelsRadialLineSize / 100;
      radius = Math.Max(1, Math.Max(least, (int)Math.Min(
        (bounds.Width / 2 - outside.Width - 2 * gap) / (lines + options.LabelsHorizontalLineSize / 100),
        (bounds.Height / 2 - outside.Height * stretch - gap - side) / lines)));
      radial = radius * options.LabelsRadialLineSize / 100 + gap;
      level = radius * options.LabelsHorizontalLineSize / 100 + context.Scale(6);
    }

    var shift = 0;
    if (pulled) {
      shift = Math.Max(1, radius / 10);
      radius = Math.Max(1, radius - shift);
    }

    var inner = this.ChartType == ChartType.Donut ? radius * (double.IsNaN(options.HoleRatio) ? DonutRatio : options.HoleRatio) : 0;
    context.PlotArea = new(center.X - radius, center.Y - radius, radius * 2, radius * 2);
    if (context.Scene is { } scene) {
      if (scene.RowCount == 0) {
        var row = scene.Add(0);
        row.Series.Add(series);
      }

      scene.Lay(context.PlotArea, context.Area!.Style3D!, height);
    }

    // Values: centre, radii, then per slice in marker order: start and sweep in degrees; after those of all, their centres.
    var values = geometry.EnsureValues(4 + points.Count * 4);
    var centers = 4 + points.Count * 2;
    values[0] = center.X;
    values[1] = center.Y;
    values[2] = radius;
    values[3] = inner;
    if (total <= 0)
      return;

    // Counted from the right, the turn of a 3-D area is where a pie starts that says nothing else.
    var start = ((context.Scene is not null && options.PieStartAngle == 0 ? context.Area!.Style3D!.Rotation + 90 : options.PieStartAngle) + 360) % 360;
    var rest = 0d;
    for (var i = 0; i < points.Count; ++i) {
      var point = points[i];
      if (!Counts(point))
        continue;

      if (Math.Abs(point.Y) < threshold) {
        rest += Math.Abs(point.Y);
        if (geometry.CollectedPoint < 0)
          geometry.CollectedPoint = i;
        continue;
      }

      Slice(i, Math.Abs(point.Y), SliceColor(series, i), point.Exploded, null);
    }

    if (geometry.CollectedPoint is var first and >= 0)
      Slice(first, rest, CollectedColor(series, first), options.CollectedSliceExploded, options.CollectedLabel.Length > 0 ? options.CollectedLabel : Chart.FormatNumber(rest, series.LabelFormat));
    if (!outside.IsEmpty)
      Separate(context, series, stretch);

    void Slice(int index, double value, Color color, bool exploded, string? text) {
      var sweep = value / total * 360;
      var middleAngle = start + sweep / 2;
      var from = exploded ? OnCircle(center, shift, middleAngle) : center;
      geometry.BeginFill(color);
      var steps = Math.Max(2, (int)Math.Ceiling(sweep / _ArcStep));
      if (inner <= 0 && sweep < 360)
        geometry.AddFill(from);
      for (var k = 0; k <= steps; ++k)
        geometry.AddFill(OnCircle(from, radius, start + sweep * k / steps));
      if (inner > 0)
        for (var k = steps; k >= 0; --k)
          geometry.AddFill(OnCircle(from, inner, start + sweep * k / steps));

      var middle = OnCircle(from, inner > 0 ? (radius + inner) / 2 : radius * 0.62, middleAngle);
      var marker = geometry.MarkerCount;
      geometry.AddMarker(middle, context.PlotArea, color, index);
      values[4 + marker * 2] = start % 360;
      values[5 + marker * 2] = sweep;
      values[centers + marker * 2] = from.X;
      values[centers + 1 + marker * 2] = from.Y;
      start += sweep;

      var point = points[index];
      if (!context.Wants(series, index) || point.PieLabelStyle == ChartPieLabelStyle.Disabled)
        return;

      text ??= context.Chart!.FormatLabel(series, index, value / total);
      if (text.Length == 0)
        return;
      if (point.PieLabelStyle == ChartPieLabelStyle.Inside) {
        context.AddLabel(series, index, text, middle, new(middle.X - 1, middle.Y - 1, 2, 2));
        return;
      }

      var edge = OnCircle(from, radius, middleAngle);
      // In front of a lying pie its side takes room as well.
      var below = context.Scene is null ? 0 : Math.Max(0, -Math.Cos(middleAngle * Math.PI / 180)) * height * stretch;
      var elbow = OnCircle(from, radius + radial + below, middleAngle);
      var right = Math.Sin(middleAngle * Math.PI / 180) >= 0;
      var end = new Point(elbow.X + (right ? 1 : -1) * (int)Math.Round(level), elbow.Y);
      var size = Chart.Turned(context.MeasureText(text, point.Look?.Font ?? geometry.LabelFont), point.LabelAngle);
      var gap = context.Scale(2);
      geometry.AddLabel(text, new(right ? end.X + gap : end.X - gap - size.Width, end.Y - size.Height / 2, size.Width, size.Height), index);
      geometry.AddSegment(edge, elbow);
      geometry.AddSegment(elbow, end);
    }
  }

  /// <summary>Moves labels beside the pie apart, up and down along their side, with the line that leads to each.</summary>
  private static void Separate(ChartRenderContext context, ChartSeries series, double stretch) {
    var geometry = series.Geometry;
    var bounds = context.Bounds;
    for (var side = 0; side < 2; ++side) {
      var labels = Enumerable.Range(0, geometry.LabelCount).Where(i => IsBeside(i, side)).OrderBy(i => geometry.LabelBounds[i].Y).ToArray();
      var limit = bounds.Top;
      foreach (var label in labels) {
        var more = More(label);
        Move(label, Math.Max(geometry.LabelBounds[label].Y, limit + more));
        limit = geometry.LabelBounds[label].Bottom + more;
      }

      // Back up from the bottom, when they ran out of it.
      limit = bounds.Bottom;
      for (var i = labels.Length - 1; i >= 0; --i) {
        var more = More(labels[i]);
        Move(labels[i], Math.Min(geometry.LabelBounds[labels[i]].Y, limit - more - geometry.LabelBounds[labels[i]].Height));
        limit = geometry.LabelBounds[labels[i]].Y - more;
      }
    }

    // Texts stay as high as they are where the slices are seen from the side.
    int More(int label) => (int)(geometry.LabelBounds[label].Height * (stretch - 1) / 2);

    bool IsBeside(int label, int side) => series.Points.Items[geometry.LabelPoints[label]].PieLabelStyle == ChartPieLabelStyle.Outside
      && geometry.LabelBounds[label].X + geometry.LabelBounds[label].Width / 2 >= bounds.X + bounds.Width / 2 == (side == 0);

    void Move(int label, int y) {
      ref var box = ref geometry.LabelBounds[label];
      var moved = y - box.Y;
      if (moved == 0)
        return;

      // Its lines are the ones that end beside the box.
      var middle = box.Y + box.Height / 2;
      for (var s = 2; s < geometry.SegmentCount; s += 4) {
        var end = geometry.Segments[s + 1];
        if (end.Y != middle || end.X > box.Right + context.Scale(3) || end.X < box.Left - context.Scale(3))
          continue;

        geometry.Segments[s - 1].Y += moved;
        geometry.Segments[s].Y += moved;
        geometry.Segments[s + 1].Y += moved;
        break;
      }

      box.Y = y;
    }
  }

  /// <summary>A point on a circle, <paramref name="degrees"/> clockwise from the top.</summary>
  private static Point OnCircle(Point center, double radius, double degrees) {
    var radians = (degrees - 90) * Math.PI / 180;
    return new(center.X + (int)Math.Round(radius * Math.Cos(radians)), center.Y + (int)Math.Round(radius * Math.Sin(radians)));
  }

  /// <inheritdoc/>
  public override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    if (context.Series.Count == 0)
      return;

    var chart = context.Chart!;
    var series = context.Series[0];
    var geometry = series.Geometry;
    var separator = chart.BackColor;
    if (series.ShadowOffset != 0 && context.Scene is null)
      for (var r = 0; r < geometry.FillRunCount; ++r)
        PointPainter.Shadow(graphics, context, geometry.FillRun(r), series, true);
    for (var r = 0; r < geometry.FillRunCount; ++r) {
      var polygon = geometry.FillRun(r);
      var pointIndex = geometry.MarkerPoints[r];
      var color = geometry.Colors[r];
      if (chart.IsHovered(series, pointIndex))
        color = Lighten(color, 0.25f);

      var point = series.Points.Items[pointIndex];
      PointPainter.Polygon(graphics, polygon, color, series, point);
      var border = point.BorderColor;
      if (border.IsEmpty) {
        if (context.Scene is null)
          graphics.DrawPolygon(separator, polygon);
      } else if (point.BorderWidth > 0)
        graphics.DrawPolygon(border, polygon, context.Scale(point.BorderWidth), Chart.ToDash(point.BorderDashStyle));
      Shade(graphics, geometry, r, polygon, 4 + series.Points.Count * 2, series.OptionsOrDefault.PieDrawingStyle);
      if (chart.IsSelected(point))
        graphics.DrawPolygon(context.Theme.SelectionBackground, polygon, 2);
    }

    var ink = series.OptionsOrDefault.PieLineColor is { IsEmpty: false } own ? own : context.Theme.ControlText;
    for (var i = 0; i < geometry.SegmentCount; i += 2)
      graphics.DrawLine(ink, geometry.Segments[i].X, geometry.Segments[i].Y, geometry.Segments[i + 1].X, geometry.Segments[i + 1].Y);
  }

  /// <summary>
  /// Shades a slice over its fill, after DataVisualization's DrawPieGradientEffects (THIRD-PARTY-NOTICE.DataVisualization.txt):
  /// a soft edge darkens the outer fifth of the radius, a concave one runs from dark at the top to light at the bottom.
  /// </summary>
  private static void Shade(IGraphics g, SeriesGeometry geometry, int slice, ReadOnlySpan<Point> polygon, int centers, ChartPieDrawingStyle style) {
    if (style == ChartPieDrawingStyle.Default || polygon.Length < 3)
      return;

    var values = geometry.Values;
    double x = values[centers + slice * 2], y = values[centers + 1 + slice * 2], radius = values[2], inner = values[3];
    ReadOnlySpan<int> lengths = [polygon.Length];
    if (style == ChartPieDrawingStyle.SoftEdge) {
      const int side = 96;
      Span<int> tile = stackalloc int[side * side];
      var hole = inner / radius;
      var soft = hole > 0 ? (1 - hole) / 4 : 0.2;
      for (var row = 0; row < side; ++row)
        for (var column = 0; column < side; ++column) {
          double dx = (column + 0.5) / side * 2 - 1, dy = (row + 0.5) / side * 2 - 1;
          var reach = Math.Sqrt(dx * dx + dy * dy);
          var dark = Math.Max((reach - (1 - soft)) / soft, hole > 0 ? (hole + soft - reach) / soft : 0);
          tile[row * side + column] = Color.FromArgb((int)(100 * Math.Clamp(dark, 0, 1)), 0, 0, 0).ToArgb();
        }

      var scale = (float)(2 * radius / side);
      g.FillPath(new PixelPattern(tile, side, side, new(scale, 0, 0, scale, (float)(x - radius), (float)(y - radius))), polygon, lengths);
      return;
    }

    const int steps = 256;
    Span<int> ramp = stackalloc int[steps];
    for (var i = 0; i < steps; ++i)
      ramp[i] = (i < steps / 2 ? Color.FromArgb(100 - 200 * i / steps, 0, 0, 0) : Color.FromArgb(280 * (i - steps / 2) / steps, 255, 255, 255)).ToArgb();

    // The shaded part ends a tenth of the radius before the edge.
    var shaded = ArrayPool<Point>.Shared.Rent(polygon.Length);
    for (var i = 0; i < polygon.Length; ++i) {
      double dx = polygon[i].X - x, dy = polygon[i].Y - y;
      var share = Math.Sqrt(dx * dx + dy * dy) > (radius + inner) / 2 ? 0.9 : 1;
      shaded[i] = new((int)Math.Round(x + dx * share), (int)Math.Round(y + dy * share));
    }

    var end = radius * 0.9;
    g.FillPath(new PixelPattern(ramp, steps, 1, new(0, (float)(2 * end / steps), (float)(2 * end), 0, (float)(x - end), (float)(y - end))), shaded.AsSpan(0, polygon.Length), lengths);
    ArrayPool<Point>.Shared.Return(shaded);
  }

  /// <inheritdoc/>
  public override ChartHitTestResult? HitTest(ChartRenderContext context, Point location) {
    ArgumentNullException.ThrowIfNull(context);
    if (context.Series.Count == 0)
      return null;

    var series = context.Series[0];
    var geometry = series.Geometry;
    if (geometry.MarkerCount == 0)
      return null;

    var values = geometry.Values;
    var centers = 4 + series.Points.Count * 2;
    for (var i = 0; i < geometry.MarkerCount; ++i) {
      // Each slice around its own centre: one pulled out does not lie on the pie's.
      double dx = location.X - values[centers + i * 2], dy = location.Y - values[centers + 1 + i * 2];
      var distance = Math.Sqrt(dx * dx + dy * dy);
      if (distance > values[2] || distance < values[3])
        continue;

      var angle = (Math.Atan2(dy, dx) * 180 / Math.PI + 90 + 360) % 360;
      if ((angle - values[4 + i * 2] + 360) % 360 >= values[5 + i * 2])
        continue;

      var pointIndex = geometry.MarkerPoints[i];
      return new() {
        ElementType = ChartHitTestElement.DataPoint,
        Series = series,
        SeriesIndex = context.Chart!.IndexOf(series),
        PointIndex = pointIndex,
        DataPoint = series.Points[pointIndex],
        ChartArea = context.Area,
      };
    }

    return null;
  }
}
