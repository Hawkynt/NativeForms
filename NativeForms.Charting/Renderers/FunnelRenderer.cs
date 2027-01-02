using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Stages on top of each other: a <see cref="ChartType.Funnel"/> is as wide as the values, each stage narrowing to the
/// next, a <see cref="ChartType.Pyramid"/> is a triangle cut into layers as high as the values. Names stand on the left.
/// In a 3-D area both are bodies with a round or a square base.
/// </summary>
public sealed class FunnelRenderer : ShapeRenderer {
  /// <summary>The funnel.</summary>
  public static FunnelRenderer Funnel { get; } = new(ChartType.Funnel);

  /// <summary>The pyramid.</summary>
  public static FunnelRenderer Pyramid { get; } = new(ChartType.Pyramid);

  private FunnelRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  protected override bool ColorsByPoint => true;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    var points = series.Points.Items;
    var font = context.Chart!.Font;
    double total = 0, most = 0;
    int stages = 0, names = 0;
    for (var i = 0; i < points.Count; ++i) {
      if (!IsShown(points[i]) || points[i].Y < 0)
        continue;

      ++stages;
      total += points[i].Y;
      most = Math.Max(most, points[i].Y);
      names = Math.Max(names, context.MeasureText(NameOf(context, series, i), font).Width);
    }

    if (total <= 0)
      return;

    if (series.OptionsOrDefault.StageLayout != ChartStageLayout.Narrowing) {
      this.LayoutStages(context, shapes, series);
      return;
    }

    var bounds = context.Bounds;
    names = Math.Min(names, bounds.Width / 3);
    var gap = context.Scale(2);
    var plot = new Rectangle(bounds.X + names + context.Scale(8), bounds.Y, Math.Max(1, bounds.Width - names - context.Scale(8) - 2), Math.Max(1, bounds.Height - 1));
    var solids = Solids(context, series, stages, ref plot, this.ChartType == ChartType.Pyramid);
    var solid = 0;
    context.PlotArea = plot;
    var isFunnel = this.ChartType == ChartType.Funnel;
    var middle = plot.X + plot.Width / 2;
    var used = 0d;
    for (var i = 0; i < points.Count; ++i) {
      if (!IsShown(points[i]) || points[i].Y < 0)
        continue;

      var share = isFunnel ? 1.0 / stages : points[i].Y / total;
      int top = plot.Y + (int)Math.Round(plot.Height * used), bottom = plot.Y + (int)Math.Round(plot.Height * (used + share));
      double wide = used, narrow = used + share;
      if (isFunnel) {
        wide = points[i].Y / most;
        narrow = Next(points, i) / most;
        if (series.OptionsOrDefault is { NeckWidth: >= 0 } options)
          (wide, narrow) = Neck(wide, used, used + share, options.NeckWidth, 1 - options.NeckHeight);
      }

      used += share;
      bottom = Math.Max(top + 1, used < 1 - 1e-9 ? bottom - gap : bottom);
      // The gap is cut out of the layer, so the slanted sides stay one line.
      if (!isFunnel)
        narrow = (bottom - plot.Y) / (double)plot.Height;
      int upper = (int)Math.Round(plot.Width * wide / 2), lower = (int)Math.Round(plot.Width * narrow / 2);
      var color = this.ColorOf(series, i);
      if (solids is not null)
        solids[solid++] = new(i, color, top, bottom, upper, lower);
      else {
        shapes.Vertex(new(middle - upper, top));
        shapes.Vertex(new(middle + upper, top));
        shapes.Vertex(new(middle + lower, bottom));
        shapes.Vertex(new(middle - lower, bottom));
        shapes.EndPolygon(0, i, color, series.BorderColor);
      }

      var line = context.MeasureText("0", font).Height;
      if (bottom - top >= line * 2 / 3)
        shapes.Text(NameOf(context, series, i), font, context.Theme.ControlText, new(bounds.X, (top + bottom - line) / 2, names, line), Drawing.ContentAlignment.MiddleRight);
      if (!WantsLabel(context, series, points[i]))
        continue;

      var text = context.Chart.FormatLabel(series, i, points[i].Y / (isFunnel ? most : total));
      var room = (upper + lower) / 2;
      if (TextInside(context, text, series.Geometry.LabelFont, color, new(middle - room, top, room * 2, bottom - top), series.LabelForeColor))
        continue;

      var size = context.MeasureText(text, series.Geometry.LabelFont);
      var beside = new Rectangle(middle + Math.Max(upper, lower) + context.Scale(4), (top + bottom - size.Height) / 2, size.Width, size.Height);
      if (beside.Right <= bounds.Right && bottom - top >= size.Height * 2 / 3)
        shapes.Text(text, series.Geometry.LabelFont, LabelInk(context, series), beside);
    }

    if (solids is not null)
      this.Build(shapes, series, solids, middle);
  }

  /// <summary>A stage of a funnel with depth: its ends, how far it reaches to each side there, and its neck, where it has a bend.</summary>
  private readonly record struct Solid(int Point, Color Color, double Top, double Bottom, double Upper, double Lower, double Neck = double.NaN, double Knee = double.NaN) {
    /// <summary>Where the slanted side is at a distance from the middle.</summary>
    public double SideAt(double way) {
      var (end, foot) = double.IsNaN(this.Neck) ? (this.Lower, this.Bottom) : (this.Neck, this.Knee);
      return Math.Abs(this.Upper - end) < 1e-9 ? foot : this.Top + (foot - this.Top) * Math.Clamp((this.Upper - way) / (this.Upper - end), 0, 1);
    }
  }

  private static double Rise(ChartSeriesOptions options) => Math.Sin(options.StageTilt * Math.PI / 180);

  /// <summary>Room for the stages in a 3-D area, whose plot leaves some for the ends of the funnel; <see langword="null"/> in a flat one.</summary>
  private static Solid[]? Solids(ChartRenderContext context, ChartSeries series, int stages, ref Rectangle plot, bool isPyramid) {
    if (context.Area!.Style3D is not { Enable3D: true })
      return null;

    var room = Math.Min(plot.Height / 4, (int)Math.Ceiling(plot.Width / 2.0 * Math.Abs(Rise(series.OptionsOrDefault))));
    plot = isPyramid ? plot with { Height = plot.Height - room } : plot with { Y = plot.Y + room, Height = plot.Height - 2 * room };
    return new Solid[stages];
  }

  /// <summary>
  /// Draws the stages as bodies with a round or a square base, tilted to show their upper or their lower end: after
  /// DrawFunnelCircularSegment and DrawFunnel3DSquareSegment of winforms-datavisualization (MIT, see
  /// THIRD-PARTY-NOTICE.DataVisualization.txt).
  /// </summary>
  private void Build(ChartShapes shapes, ChartSeries series, Solid[] solids, double middle) {
    var options = series.OptionsOrDefault;
    var rise = Rise(options);
    var isRound = options.StageBase == ChartStageBase.Round || options.StageBase == ChartStageBase.Auto && this.ChartType == ChartType.Funnel;
    // The lowest first when seen from above, the highest first from below.
    if (solids[0].Top < solids[^1].Top == rise >= 0)
      Array.Reverse(solids);
    for (var i = 0; i < solids.Length; ++i) {
      var solid = solids[i];
      if (isRound)
        Round(shapes, series, solid, middle, rise);
      else {
        Face(shapes, series, solid, middle, rise, -1);
        Face(shapes, series, solid, middle, rise, 1);
      }

      // An end shows where no other stage is upon it.
      var (end, half) = rise > 0 ? (solid.Top, solid.Upper) : (solid.Bottom, solid.Lower);
      if (rise == 0 || half <= 0 || i < solids.Length - 1 && solids[i + 1] is { Color.A: 255 } next && Math.Abs((rise > 0 ? next.Bottom : next.Top) - end) < 1)
        continue;

      var corners = isRound ? 60 : 4;
      for (var k = 0; k < corners; ++k) {
        var (sin, cos) = Math.SinCos(2 * Math.PI * k / corners);
        shapes.Vertex(At(middle + half * cos, end + half * rise * sin));
      }

      shapes.EndPolygon(0, solid.Point, Mix(solid.Color, Color.FromArgb(solid.Color.A, Color.Black), 0.4), series.BorderColor);
    }
  }

  private static Point At(double x, double y) => new((int)Math.Round(x), (int)Math.Round(y));

  /// <summary>One of the two sides of a stage with a square base, whose edge is in front.</summary>
  private static void Face(ChartShapes shapes, ChartSeries series, Solid solid, double middle, double rise, int side) {
    shapes.Vertex(At(middle + side * solid.Upper, solid.Top));
    shapes.Vertex(At(middle, solid.Top + solid.Upper * rise));
    shapes.Vertex(At(middle, solid.Bottom + solid.Lower * rise));
    shapes.Vertex(At(middle + side * solid.Lower, solid.Bottom));
    if (!double.IsNaN(solid.Neck))
      shapes.Vertex(At(middle + side * solid.Neck, solid.Knee));
    shapes.EndPolygon(0, solid.Point, Mix(solid.Color, Color.FromArgb(solid.Color.A, side < 0 ? Color.White : Color.Black), 0.3), series.BorderColor);
  }

  /// <summary>A stage with a round base: upright strips, light in the middle and dark at the sides.</summary>
  private static void Round(ChartShapes shapes, ChartSeries series, Solid solid, double middle, double rise) {
    var half = Math.Max(solid.Upper, solid.Lower);
    var inner = Math.Min(solid.Upper, solid.Lower);
    Color light = Mix(solid.Color, Color.FromArgb(solid.Color.A, Color.White), 0.3), dark = Mix(solid.Color, Color.FromArgb(solid.Color.A, Color.Black), 0.3);
    var step = Math.Max(1, half / 24);
    for (double x = -half, next; x < half; x = next) {
      next = Math.Min(half, x + step);
      if (x < -inner - 0.5 && next > -inner)
        next = -inner;
      else if (x < inner - 0.5 && next > inner)
        next = inner;
      if ((int)Math.Round(middle + next) == (int)Math.Round(middle + x))
        continue;

      shapes.Vertex(At(middle + x, Upper(x)));
      shapes.Vertex(At(middle + next, Upper(next)));
      shapes.Vertex(At(middle + next, Lower(next)));
      shapes.Vertex(At(middle + x, Lower(x)));
      shapes.EndPolygon(0, solid.Point, Mix(dark, light, 1 - Math.Abs(x + next) / 2 / half));
    }

    if (series.BorderColor.IsEmpty)
      return;

    for (var x = -half; x < half; x += step)
      shapes.Vertex(At(middle + x, Upper(x)));
    for (var x = half; x > -half; x -= step)
      shapes.Vertex(At(middle + x, x == half ? Upper(x) : Lower(x)));
    shapes.Vertex(At(middle - half, Upper(-half)));
    shapes.EndLine(0, solid.Point, series.BorderColor);

    double Upper(double x) => Math.Abs(x) is var way && way <= solid.Upper ? solid.Top + Bow(way, solid.Upper) : solid.SideAt(way);

    double Lower(double x) => Math.Max(Upper(x), Math.Abs(x) is var way && way <= solid.Lower ? solid.Bottom + Bow(way, solid.Lower) : solid.SideAt(way));

    double Bow(double way, double radius) => radius <= 0 ? 0 : radius * rise * Math.Sqrt(Math.Max(0, 1 - way * way / (radius * radius)));
  }

  /// <summary>
  /// The shares of the plot's width a stage begins and ends with above a neck: as wide as its value, less the further
  /// down it stands; from <paramref name="start"/> on the neck.
  /// </summary>
  private static (double Wide, double Narrow) Neck(double value, double from, double to, double neck, double start) {
    return (At(from), At(to));

    double At(double height) => height >= start - 1e-9 ? neck : value * (1 - height / start * (1 - neck));
  }

  /// <summary>
  /// The stages where a value is the height, or the width at the end, of one: after FunnelChart of winforms-datavisualization
  /// (MIT, see THIRD-PARTY-NOTICE.DataVisualization.txt).
  /// </summary>
  private void LayoutStages(ChartRenderContext context, ChartShapes shapes, ChartSeries series) {
    var options = series.OptionsOrDefault;
    var points = series.Points.Items;
    var isPyramid = this.ChartType == ChartType.Pyramid;
    var byWidth = !isPyramid && options.StageLayout == ChartStageLayout.Width;
    var shown = shapes.Order.Length < points.Count ? shapes.Order = new int[points.Count] : shapes.Order;
    var values = shapes.Values.Length < points.Count ? shapes.Values = new double[points.Count] : shapes.Values;
    var count = 0;
    double total = 0, most = 0, along = 0;
    for (var i = 0; i < points.Count; ++i)
      if (IsShown(points[i])) {
        shown[count++] = i;
        total += Math.Abs(points[i].Y);
      }

    double least = total * options.MinStageHeight / 100, surface = 0, whole = 0;
    for (var k = 0; k < count; ++k) {
      var value = Math.Abs(points[shown[k]].Y);
      surface += value;
      // A layer counts as much as the root of the share below its upper end.
      values[k] = Math.Max(least, isPyramid && options.WeighsBySurface ? value * Math.Sqrt(surface / total) : value);
      whole += values[k];
      most = Math.Max(most, values[k]);
      if (k > 0)
        along += Math.Abs(points[shown[k]].XValue);
    }

    var stages = byWidth ? count - 1 : count;
    if (stages < 1)
      return;

    var style = options.StageLabelStyle == ChartStageLabelStyle.Auto ? ChartStageLabelStyle.OutsideInColumn : options.StageLabelStyle;
    var beside = style is ChartStageLabelStyle.Outside or ChartStageLabelStyle.OutsideInColumn;
    var font = series.Geometry.LabelFont;
    int room = 0, space = context.Scale(12);
    if (beside)
      for (var k = 0; k < count; ++k)
        if (WantsLabel(context, series, points[shown[k]]))
          room = Math.Max(room, context.MeasureText(Text(k), font).Width + space);
    var bounds = context.Bounds;
    room = Math.Min(room, bounds.Width / 2);
    // Labels at the ends of stages reach half a line over the first and the last.
    var over = byWidth && room > 0 ? context.MeasureText("0", font).Height / 2 : 0;
    var plot = new Rectangle(bounds.X + (options.StageLabelsLeft ? room : 0), bounds.Y + over, Math.Max(1, bounds.Width - room - 2), Math.Max(1, bounds.Height - 1 - 2 * over));
    var solids = Solids(context, series, stages, ref plot, isPyramid);
    context.PlotArea = plot;
    var middle = plot.X + plot.Width / 2.0;
    var gap = stages < 2 || double.IsNaN(options.StageGap) ? 0 : Math.Min(plot.Height * options.StageGap / 100, plot.Height / (double)stages);
    var height = Math.Max(0, plot.Height - gap * (stages - 1));
    // The neck: 5 percent each way where none is given, never more than half.
    var neck = double.IsNaN(options.NeckWidth) ? 0.05 : Math.Min(options.NeckWidth, 0.5);
    var bend = 1 - (double.IsNaN(options.NeckWidth) ? 0.05 : Math.Min(options.NeckHeight, 0.5));
    double at = isPyramid ? plot.Height : 0;
    var last = Rectangle.Empty;
    for (var s = 0; s < stages; ++s) {
      var k = byWidth ? s + 1 : s;
      var index = shown[k];
      var share = !byWidth ? whole > 0 ? values[k] / whole : 0 : along > 0 && !context.Chart!.IsIndexed(series) ? Math.Abs(points[index].XValue) / along : 1.0 / stages;
      var part = Math.Max(height * share, Math.Min(2, gap / 2));
      var top = isPyramid ? at - part : at;
      var bottom = top + part;
      double upper, lower;
      if (byWidth)
        (upper, lower) = most > 0 ? (values[k - 1] / most, values[k] / most) : (0, 0);
      else
        (upper, lower) = (WidthAt(top), WidthAt(bottom));

      var color = this.ColorOf(series, index);
      int y0 = plot.Y + (int)Math.Round(top), y1 = Math.Max(y0 + 1, plot.Y + (int)Math.Round(bottom));
      var knee = plot.Height * bend;
      var bent = !isPyramid && !byWidth && top < knee - 0.5 && bottom > knee + 0.5;
      if (solids is not null) {
        var half = plot.Width / 2.0;
        solids[s] = new(index, color, y0, y1, upper * half, lower * half, bent ? neck * half : double.NaN, plot.Y + knee);
      } else {
        shapes.Vertex(Side(-upper, y0));
        shapes.Vertex(Side(upper, y0));
        if (bent)
          shapes.Vertex(Side(neck, plot.Y + (int)Math.Round(knee)));
        shapes.Vertex(Side(lower, y1));
        shapes.Vertex(Side(-lower, y1));
        if (bent)
          shapes.Vertex(Side(-neck, plot.Y + (int)Math.Round(knee)));
        shapes.EndPolygon(0, index, color, series.BorderColor);
      }

      if (byWidth) {
        Label(s, y0, y0, y1, upper);
        if (s == stages - 1)
          Label(k, y1, y0, y1, lower);
      } else
        Label(k, (y0 + y1) / 2, y0, y1, (upper + lower) / 2);
      at = isPyramid ? top - gap : bottom + gap;
    }

    if (solids is not null)
      this.Build(shapes, series, solids, middle);

    double WidthAt(double place) {
      var share = Math.Clamp(place / plot.Height, 0, 1);
      return isPyramid ? share : share >= bend ? neck : 1 - share / bend * (1 - neck);
    }

    Point Side(double width, int y) => new((int)Math.Round(middle + width * plot.Width / 2), y);

    string Text(int k) => context.Chart!.FormatLabel(series, shown[k], total > 0 ? Math.Abs(points[shown[k]].Y) / total : double.NaN);

    void Label(int k, int y, int top, int bottom, double width) {
      if (style == ChartStageLabelStyle.Disabled || !WantsLabel(context, series, points[shown[k]]))
        return;

      var text = Text(k);
      var size = context.MeasureText(text, font);
      int half = (int)Math.Round(width * plot.Width / 2), centre = (int)Math.Round(middle), step = isPyramid ? -1 : 1, pad = context.Scale(3);
      Rectangle box;
      if (beside) {
        var column = style == ChartStageLabelStyle.OutsideInColumn;
        var x = options.StageLabelsLeft
          ? (column ? plot.Left : centre - half) - space - size.Width
          : (column ? plot.Right : centre + half) + space;
        box = new(x, y - size.Height / 2, size.Width, size.Height);
      } else {
        var shift = options.StageLabelAlignment switch { ChartLabelPlacement.Top => -1, ChartLabelPlacement.Bottom => 1, _ => 0 };
        box = new(centre - size.Width / 2, y - size.Height / 2 + shift * (byWidth ? size.Height / 2 + pad : (bottom - top) / 2 - size.Height / 2 - pad), size.Width, size.Height);
      }

      // Below the one before, or above it where the stages go up.
      if (!last.IsEmpty && last.IntersectsWith(box))
        box.Y = step > 0 ? last.Bottom + 1 : last.Top - size.Height - 1;
      last = box;
      if (beside && style == ChartStageLabelStyle.OutsideInColumn) {
        var line = options.PieLineColor.IsEmpty ? context.Theme.ControlText : options.PieLineColor;
        var way = options.StageLabelsLeft ? -1 : 1;
        shapes.Line(0, -1, new(centre + way * (half + 2), y), new(options.StageLabelsLeft ? box.Right + pad : box.Left - pad, box.Y + size.Height / 2), line);
      }

      shapes.Text(text, font, beside ? LabelInk(context, series) : LabelInk(context, series, this.ColorOf(series, shown[k])), box);
    }
  }

  /// <summary>The value the stage after <paramref name="index"/> starts with; the last stage keeps its own.</summary>
  private static double Next(List<ChartPoint> points, int index) {
    for (var i = index + 1; i < points.Count; ++i)
      if (IsShown(points[i]) && points[i].Y >= 0)
        return points[i].Y;
    return points[index].Y;
  }
}
