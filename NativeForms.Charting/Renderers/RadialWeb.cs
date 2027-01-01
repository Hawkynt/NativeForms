using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>The web a radar and a polar chart lie on: spokes with their names around it, rings at round values.</summary>
internal readonly record struct RadialWeb(Point Center, int Radius, double Min, double Max, double Interval) {
  /// <summary>Lays the web out in the middle of the area and makes it the plot.</summary>
  /// <param name="context">The area.</param>
  /// <param name="shapes">Takes the spokes, rings and texts.</param>
  /// <param name="spokes">How many spokes there are.</param>
  /// <param name="name">The name of a spoke.</param>
  /// <param name="turn">Where the first spoke points, in degrees clockwise from the top.</param>
  /// <param name="round">Whether rings are round where no series says so.</param>
  public static RadialWeb Lay(ChartRenderContext context, ChartShapes shapes, int spokes, Func<int, string> name, double turn, bool round) {
    var chart = context.Chart!;
    bool? asked = null;
    var style = ChartCircularLabelsStyle.Auto;
    foreach (var series in context.Series) {
      asked ??= series.OptionsOrDefault.RoundWeb;
      if (style == ChartCircularLabelsStyle.Auto)
        style = series.OptionsOrDefault.CircularLabelsStyle;
    }

    if (style == ChartCircularLabelsStyle.Auto)
      style = spokes > 30 ? ChartCircularLabelsStyle.Radial : ChartCircularLabelsStyle.Horizontal;

    // The names stand around the web: it shrinks until the widest at the sides and the ones above and below fit.
    int side = 0, text = context.MeasureText("0", chart.Font).Height, gap = context.Scale(6);
    for (var i = 0; i < spokes; ++i)
      if (style == ChartCircularLabelsStyle.Radial || Math.Abs(Math.Sin(2 * Math.PI * i / spokes + turn * Math.PI / 180)) > 0.05)
        side = Math.Max(side, context.MeasureText(name(i), chart.Font).Width);
    var bounds = context.Bounds;
    side = style == ChartCircularLabelsStyle.Circular ? text : Math.Min(side, bounds.Width / 4);
    var above = style == ChartCircularLabelsStyle.Radial ? Math.Max(side, text) : text;
    var radius = Math.Max(1, Math.Min(bounds.Width / 2 - side - gap * 2, bounds.Height / 2 - above - gap));
    var center = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
    context.PlotArea = new(center.X - radius, center.Y - radius, radius * 2, radius * 2);

    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    ShapeRenderer.MeasureEvery(context, ref min, ref max);
    var scale = ShapeRenderer.ScaleOfRadius(context, min, max);

    var grid = context.Theme.GridLine;
    for (var i = 0; i < spokes; ++i) {
      var angle = 360.0 * i / spokes + turn;
      shapes.Line(-1, -1, center, ChartShapes.OnCircle(center, radius, angle), grid);
      var word = name(i);
      var size = context.MeasureText(word, chart.Font);
      if (style != ChartCircularLabelsStyle.Horizontal) {
        // Upright on the lower half too: a text is never on its head.
        var along = style == ChartCircularLabelsStyle.Radial;
        var tilt = (int)Math.Round(Math.IEEERemainder(along ? angle - 90 : angle, 180));
        var middle = ChartShapes.OnCircle(center, radius + gap + (along ? size.Width : size.Height) / 2.0, angle);
        var room = Chart.Turned(size, tilt);
        shapes.TurnedText(word, chart.Font, context.Theme.ControlText, new(middle.X - room.Width / 2, middle.Y - room.Height / 2, room.Width, room.Height), tilt);
        continue;
      }

      var at = ChartShapes.OnCircle(center, radius + gap, angle);
      var sin = Math.Sin(angle * Math.PI / 180);
      // Up to the edge: a slanting spoke ends before the web's widest point.
      var width = Math.Min(size.Width, Math.Abs(sin) < 0.05 ? side + bounds.Width / 2 : Math.Max(side, sin > 0 ? bounds.Right - at.X : at.X - bounds.Left));
      var x = Math.Abs(sin) < 0.05 ? at.X - width / 2 : sin > 0 ? at.X : at.X - width;
      var y = at.Y - (int)Math.Round(size.Height * (1 + Math.Cos(angle * Math.PI / 180)) / 2);
      shapes.Text(word, chart.Font, context.Theme.ControlText, new(x, y, width, size.Height));
    }

    for (var value = scale.Min + scale.Interval; value <= scale.Max + scale.Interval * 1e-9; value += scale.Interval) {
      var ring = (value - scale.Min) / (scale.Max - scale.Min) * radius;
      if (asked ?? round)
        shapes.Circle(-1, -1, center, (int)Math.Round(ring), default, grid);
      else {
        for (var i = 0; i < spokes; ++i)
          shapes.Vertex(ChartShapes.OnCircle(center, ring, 360.0 * i / spokes + turn));
        shapes.EndPolygon(-1, -1, default, grid);
      }
    }

    return new(center, radius, scale.Min, scale.Max, scale.Interval);
  }

  /// <summary>How far from the centre a value lies, in pixels; what is outside the scale stays at its end.</summary>
  public double Distance(double value) => Math.Clamp((value - this.Min) / (this.Max - this.Min), 0, 1) * this.Radius;

  /// <summary>Adds the values of the rings beside the first spoke, over everything else.</summary>
  public void NameRings(ChartRenderContext context, double turn) {
    var font = context.Chart!.Font;
    var last = 0;
    for (var value = this.Min + this.Interval; value <= this.Max + this.Interval * 1e-9; value += this.Interval) {
      var ring = (int)Math.Round((value - this.Min) / (this.Max - this.Min) * this.Radius);
      var text = context.YAxis.FormatValue(Math.Round(value, 10));
      var size = context.MeasureText(text, font);
      if (ring - last < size.Height)
        continue;

      last = ring;
      var at = ChartShapes.OnCircle(this.Center, ring, turn);
      context.Shapes.Text(text, font, ShapeRenderer.Mix(context.Chart.BackColor, context.Theme.ControlText, context.Theme.IsHighContrast ? 1 : 0.7), new(at.X + context.Scale(4), at.Y, size.Width, size.Height));
    }
  }
}
