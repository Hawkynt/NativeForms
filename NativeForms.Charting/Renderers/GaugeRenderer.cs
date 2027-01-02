using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// One value on a round scale: a <see cref="ChartType.Gauge"/> with a needle over three quarters of a circle, a
/// <see cref="ChartType.CircularGauge"/> as a full ring around its number. The scale is the value axis' range, 0 to 100
/// unless set; the value axis' strip lines are the zones. Every point gets a dial of its own.
/// </summary>
public sealed class GaugeRenderer : ShapeRenderer {
  /// <summary>The dial with a needle.</summary>
  public static GaugeRenderer Gauge { get; } = new(ChartType.Gauge);

  /// <summary>The ring.</summary>
  public static GaugeRenderer CircularGauge { get; } = new(ChartType.CircularGauge);

  private GaugeRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    var points = series.Points.Items;
    var dials = 0;
    var most = 0d;
    foreach (var point in points)
      if (IsShown(point)) {
        ++dials;
        most = Math.Max(most, point.Y);
      }

    if (dials == 0)
      return;

    var axis = context.YAxis;
    var min = axis.AutoMinimum ? 0 : axis.Minimum;
    var max = !axis.AutoMaximum ? axis.Maximum : most <= 100 ? 100 : ChartAxis.CalculateNiceBounds(0, most).Max;
    if (max <= min)
      max = min + 1;

    // As many columns as make the dials largest.
    var bounds = context.Bounds;
    var columns = 1;
    for (var i = 2; i <= dials; ++i)
      if (Side(i) > Side(columns))
        columns = i;
    var rows = (dials + columns - 1) / columns;
    context.PlotArea = bounds;
    var at = 0;
    for (var i = 0; i < points.Count; ++i) {
      if (!IsShown(points[i]))
        continue;

      int row = at / columns, column = at % columns;
      ++at;
      var cell = new Rectangle(bounds.X + bounds.Width * column / columns, bounds.Y + bounds.Height * row / rows, bounds.Width / columns, bounds.Height / rows);
      if (this.ChartType == ChartType.Gauge)
        this.Dial(context, shapes, series, i, cell, min, max);
      else
        this.Ring(context, shapes, series, i, cell, min, max);
    }

    double Side(int count) => Math.Min((double)bounds.Width / count, (double)bounds.Height / ((dials + count - 1) / count));
  }

  private void Dial(ChartRenderContext context, ChartShapes shapes, ChartSeries series, int index, Rectangle cell, double min, double max) {
    var options = series.OptionsOrDefault;
    double start = options.StartAngle, sweep = options.SweepAngle;
    var font = context.Chart!.Font;
    // How many radii the arc reaches to each side, with the number under the middle: 1.72 down in all for the usual dial.
    double up = Reach(0), right = Reach(90), down = Math.Max(0.72, Reach(180)), left = Reach(270);
    var line = context.MeasureText("0", font).Height;
    var radius = (int)Math.Min((cell.Width - context.Scale(4) * 2) / (left + right), (cell.Height - line - context.Scale(4)) / (up + down));
    if (radius < 4)
      return;

    var center = new Point(cell.X + cell.Width / 2 + (int)(radius * (left - right) / 2), cell.Y + (int)(cell.Height - line - radius * (up + down)) / 2 + (int)(radius * up));
    var inner = radius * (1 - options.ArcThickness);
    var value = series.Points.Items[index].Y;
    var turn = sweep * Math.Clamp((value - min) / (max - min), 0, 1);
    var color = this.ColorOf(series, index);
    var zones = context.YAxis.Strips;
    shapes.Sector(0, index, center, inner, radius, start, sweep, Surface(context, 0.12));
    if (zones is { Count: > 0 })
      this.Zones(context, shapes, zones, center, inner, radius, start, sweep, min, max);
    else
      shapes.Sector(0, index, center, inner, radius, start, turn, color);

    // Middle: the needle and its hub; under it the number, then the name.
    var ink = context.Theme.ControlText;
    var direction = start + turn;
    shapes.Vertex(ChartShapes.OnCircle(center, radius * 0.9, direction));
    shapes.Vertex(ChartShapes.OnCircle(center, Math.Max(2, radius * 0.045), direction + 90));
    shapes.Vertex(ChartShapes.OnCircle(center, radius * 0.12, direction + 180));
    shapes.Vertex(ChartShapes.OnCircle(center, Math.Max(2, radius * 0.045), direction - 90));
    shapes.EndPolygon(0, index, ink, Surface(context, 0));
    shapes.Circle(0, index, center, Math.Max(3, (int)(radius * 0.08)), ink);

    var number = new Font(font.Family, (float)Math.Clamp(radius * 0.2 * 0.75, font.SizeInPoints, 48), FontStyle.Bold);
    var text = context.Chart.FormatLabel(series, index, (value - min) / (max - min));
    var size = context.MeasureText(text, number);
    var top = center.Y + (int)(radius * 0.3);
    shapes.Text(text, number, LabelInk(context, series), new(center.X - radius / 2, top, radius, size.Height));
    if (series.Points.Items[index].ShownAxisLabel is { Length: > 0 } name)
      shapes.Text(name, font, context.Theme.ControlText, new(center.X - radius / 2, top + size.Height, radius, line));

    // The ends of the scale under the ends of the arc.
    foreach (var (end, degrees) in ((double, double)[])[(min, start), (max, start + sweep)]) {
      var tip = ChartShapes.OnCircle(center, (inner + radius) / 2, degrees);
      var label = context.YAxis.FormatValue(end);
      var width = context.MeasureText(label, font).Width;
      var y = tip.Y + (int)(radius * 0.08);
      if (y + line <= cell.Bottom + context.Scale(2))
        shapes.Text(label, font, context.Theme.DisabledText, new(tip.X - width / 2, y, width, line));
    }

    // Text and hub need half a radius where the arc does not go.
    double Reach(double direction) {
      var from = ((direction - start) % 360 + 360) % 360;
      if (from <= sweep)
        return 1;

      double first = Math.Cos((direction - start) * Math.PI / 180), last = Math.Cos((direction - start - sweep) * Math.PI / 180);
      return Math.Max(0.5, Math.Max(first, last));
    }
  }

  private void Ring(ChartRenderContext context, ChartShapes shapes, ChartSeries series, int index, Rectangle cell, double min, double max) {
    var font = context.Chart!.Font;
    var radius = Math.Min(cell.Width, cell.Height) / 2 - context.Scale(4);
    if (radius < 4)
      return;

    var center = new Point(cell.X + cell.Width / 2, cell.Y + cell.Height / 2);
    var inner = radius * 0.82;
    var value = series.Points.Items[index].Y;
    var share = (value - min) / (max - min);
    shapes.Sector(0, index, center, inner, radius, 0, 360, Surface(context, 0.12));
    var color = this.ColorOf(series, index);
    if (context.YAxis.Strips is { Count: > 0 } zones) {
      // The zone the value is in colours the ring.
      foreach (var zone in zones.Items)
        if (zone.Interval <= 0 && !zone.BackColor.IsEmpty && value >= zone.IntervalOffset && value <= zone.IntervalOffset + zone.StripWidth)
          color = zone.BackColor;
      this.Zones(context, shapes, zones, center, inner - context.Scale(6), inner - context.Scale(2), 0, 360, min, max);
    }

    shapes.Sector(0, index, center, inner, radius, 0, 360 * Math.Clamp(share, 0, 1), color);
    shapes.Circle(0, index, center, (int)inner - context.Scale(7), Color.Empty);

    var number = new Font(font.Family, (float)Math.Clamp(radius * 0.38 * 0.75, font.SizeInPoints, 64), FontStyle.Bold);
    var text = context.Chart.FormatLabel(series, index, share);
    var size = context.MeasureText(text, number);
    var line = context.MeasureText("0", font).Height;
    var name = series.Points.Items[index].ShownAxisLabel;
    var height = size.Height + (string.IsNullOrEmpty(name) ? 0 : line);
    var room = (int)(inner * 1.7);
    shapes.Text(text, number, LabelInk(context, series), new(center.X - room / 2, center.Y - height / 2, room, size.Height));
    if (!string.IsNullOrEmpty(name))
      shapes.Text(name, font, context.Theme.ControlText, new(center.X - room / 2, center.Y - height / 2 + size.Height, room, line));
  }

  private void Zones(ChartRenderContext context, ChartShapes shapes, ChartStripLineCollection zones, Point center, double inner, double outer, double start, double sweep, double min, double max) {
    foreach (var zone in zones.Items) {
      double from = Math.Max(min, zone.IntervalOffset), to = Math.Min(max, zone.IntervalOffset + zone.StripWidth);
      if (zone.Interval > 0 || to < from)
        continue;

      var begin = start + sweep * (from - min) / (max - min);
      if (zone.StripWidth <= 0)
        shapes.Line(-1, -1, ChartShapes.OnCircle(center, inner, begin), ChartShapes.OnCircle(center, outer, begin), zone.BorderColor.IsEmpty ? context.Theme.ControlText : zone.BorderColor, context.Scale(Math.Max(2, zone.BorderWidth)));
      else
        shapes.Sector(-1, -1, center, inner, outer, begin, sweep * (to - from) / (max - min), zone.BackColor.IsEmpty ? Surface(context, 0.3) : zone.BackColor, context.Chart!.BackColor);
    }
  }
}
