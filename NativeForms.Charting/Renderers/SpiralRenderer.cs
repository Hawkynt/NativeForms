using System.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The points of a series as pieces of a spiral from the middle outwards (<see cref="ChartType.Spiral"/>), the stronger
/// the colour the higher the value; with <see cref="ChartSeriesOptions.Turns"/> set to the number of years, the same
/// month of every year points the same way.
/// </summary>
public sealed class SpiralRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static SpiralRenderer Spiral { get; } = new();

  private SpiralRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Spiral;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <summary>No legend: the key explains the colour.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    if (HeatScale.Over(context) is not { } scale)
      return;

    var series = context.Series[0];
    var count = series.Points.Count;
    var turns = series.OptionsOrDefault.Turns;
    var font = context.Chart!.Font;
    var line = context.MeasureText("0", font).Height;
    var frame = MatrixLayout.Frame(context, shapes, 1, 1, null, null, scale.At, ValueText(series, scale.Min), ValueText(series, scale.Max));

    // Names around the last turn, when the points have some.
    var perTurn = count / turns;
    var widest = 0;
    for (var i = Math.Max(0, (int)(count - perTurn)); i < count; ++i)
      if (series.Points.Items[i].ShownAxisLabel is { Length: > 0 } label)
        widest = Math.Max(widest, context.MeasureText(label, font).Width);
    var margin = widest == 0 ? 2 : Math.Min(Math.Max(widest, line), Math.Min(frame.Width, frame.Height) / 5) + context.Scale(4);
    var outer = Math.Max(1.0, Math.Min(frame.Width, frame.Height) / 2.0 - margin);
    var center = new Point(frame.X + frame.Width / 2, frame.Y + frame.Height / 2);
    var inner = outer * 0.16;
    var pitch = (outer - inner) / (turns + 1);
    var thickness = pitch * 0.88;
    for (var i = 0; i < count; ++i) {
      double from = 360 * turns * i / count, to = 360 * turns * (i + 1) / count;
      var point = series.Points.Items[i];
      if (IsShown(point)) {
        var steps = Math.Max(1, (int)Math.Ceiling((to - from) / 4));
        for (var k = 0; k <= steps; ++k)
          shapes.Vertex(ChartShapes.OnCircle(center, Radius(from + (to - from) * k / steps) + thickness, from + (to - from) * k / steps));
        for (var k = steps; k >= 0; --k)
          shapes.Vertex(ChartShapes.OnCircle(center, Radius(from + (to - from) * k / steps), from + (to - from) * k / steps));
        shapes.EndPolygon(0, i, point.Color.IsEmpty ? scale.Of(point.Y) : point.Color, perTurn <= 60 ? context.Chart.BackColor : default);
      }

      if (widest == 0 || i < count - perTurn || point.ShownAxisLabel is not { Length: > 0 } name || perTurn > 24)
        continue;

      var size = context.MeasureText(name, font);
      var at = ChartShapes.OnCircle(center, outer + Math.Max(size.Width, size.Height) / 2.0 + context.Scale(2), (from + to) / 2);
      shapes.Text(name, font, context.Theme.ControlText, new(at.X - size.Width / 2, at.Y - size.Height / 2, size.Width, size.Height));
    }

    double Radius(double angle) => inner + pitch * angle / 360;
  }
}
