using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Events on a line of dates (<see cref="ChartType.Timeline"/>): a dot each, and a card with the title, the date and the
/// description above and below in turn, further out where two would overlap. Where no room is left the dot stays.
/// </summary>
public sealed class TimelineRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static TimelineRenderer Timeline { get; } = new();

  private TimelineRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Timeline;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  protected override LegendSymbolType LegendSymbol => LegendSymbolType.Circle;

  /// <summary>The date and the description.</summary>
  public override string? DescribeValues(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    var point = series.Points[index];
    if (!DateScale.IsDate(point.XValue))
      return null;

    var date = DateTime.FromOADate(point.XValue).ToString("d", CultureInfo.CurrentCulture);
    return point is TimelineEvent { Description: { Length: > 0 } description } ? $"{date}\n{description}" : date;
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var events = new List<(double Date, int Series, int Point)>();
    for (var s = 0; s < context.Series.Count; ++s)
      for (var i = 0; i < context.Series[s].Points.Count; ++i)
        if (context.Series[s].Points.Items[i] is var point && IsShown(point) && DateScale.IsDate(point.XValue))
          events.Add((point.XValue, s, i));
    if (events.Count == 0)
      return;

    events.Sort();
    var font = context.Chart!.Font;
    var ink = context.Theme.ControlText;
    var quiet = Mix(context.Chart.BackColor, ink, context.Theme.IsHighContrast ? 1 : 0.65);
    var options = context.Series[0].OptionsOrDefault;
    var stroke = options.LineColor.IsEmpty ? quiet : options.LineColor;
    var bounds = context.PlotArea = context.Bounds;
    int line = context.MeasureText("0", font).Height, pad = context.Scale(5), radius = context.Scale(5);
    // With all events above it the line stands as low as its dates allow.
    var sides = options.AlternateSides ? 2 : 1;
    var axis = sides == 2 ? bounds.Y + bounds.Height / 2 : bounds.Bottom - radius - line - pad;
    var side = Math.Min(context.Scale(30), bounds.Width / 8);
    var scale = new DateScale(events[0].Date, events[^1].Date, bounds.X + side, bounds.Width - side * 2);
    shapes.Line(-1, -1, new(bounds.Left, axis), new(bounds.Right - 1, axis), stroke, context.Scale(2));
    // Lanes of cards on both sides, the nearest first; each remembers where its last card ends.
    var lines = 2;
    foreach (var (_, s, i) in events)
      if (context.Series[s].Points.Items[i] is TimelineEvent { Description.Length: > 0 })
        lines = 3;
    var height = line * lines + pad * 2;
    var room = sides == 2 ? bounds.Height / 2 - radius - line - pad : axis - bounds.Y - radius - pad * 2;
    var lanes = Math.Max(0, (room + pad) / (height + pad));
    var ends = new int[lanes * sides];
    Array.Fill(ends, int.MinValue);
    var cards = new (Rectangle Box, int Lane)[events.Count];
    for (var e = 0; e < events.Count; ++e) {
      var point = context.Series[events[e].Series].Points.Items[events[e].Point];
      var wide = Math.Max(context.MeasureText(NameOf(context, context.Series[events[e].Series], events[e].Point), font).Width,
        Math.Max(context.MeasureText(DateText(point), font).Width, point is TimelineEvent { Description: { Length: > 0 } text } ? context.MeasureText(text, font).Width : 0));
      wide = Math.Min(wide + pad * 2, Math.Min(context.Scale(160), bounds.Width));
      var left = Math.Clamp(scale.At(events[e].Date) - wide / 2, bounds.Left, bounds.Right - wide);
      for (var k = 0; k < ends.Length; ++k) {
        var lane = sides == 2 ? k / 2 * 2 + (k + e) % 2 : k;
        if (ends[lane] > left)
          continue;

        var above = sides == 1 || lane % 2 == 0;
        var away = lane / sides * (height + pad);
        cards[e] = (new(left, above ? axis - radius - pad * 2 - away - height : axis + radius + line + pad + away, wide, height), lane);
        ends[lane] = left + wide + pad;
        break;
      }
    }

    // Round dates below the line, except where a card hangs through the text.
    foreach (var (x, text) in scale.Marks(context, font)) {
      var width = context.MeasureText(text, font).Width;
      shapes.Line(-1, -1, new(x, axis), new(x, axis + radius), stroke);
      var crossed = false;
      for (var e = 0; e < events.Count && !crossed; ++e)
        crossed = cards[e].Box.Y > axis && Math.Abs(scale.At(events[e].Date) - x) <= width / 2 + 1;
      if (!crossed && x - width / 2 >= bounds.Left && x + width / 2 <= bounds.Right)
        shapes.Text(text, font, quiet, new(x - width / 2, axis + radius + 1, width, line));
    }

    for (var e = 0; e < events.Count; ++e)
      if (cards[e].Box is { IsEmpty: false } box) {
        var x = scale.At(events[e].Date);
        shapes.Line(events[e].Series, -1, new(x, axis), new(x, box.Y < axis ? box.Bottom : box.Top), stroke);
      }

    for (var e = 0; e < events.Count; ++e) {
      var (_, s, i) = events[e];
      var series = context.Series[s];
      var color = this.ColorOf(series, i);
      if (cards[e].Box is { IsEmpty: false } box) {
        var point = series.Points.Items[i];
        shapes.Rounded(s, i, box, context.Scale(4), Mix(context.Chart.BackColor, color, 0.12), color);
        var text = new Rectangle(box.X + 2, box.Y + pad, box.Width - 4, line);
        shapes.Text(NameOf(context, series, i), font, ink, text);
        shapes.Text(DateText(point), font, quiet, text with { Y = text.Y + line });
        if (point is TimelineEvent { Description: { Length: > 0 } description })
          shapes.Text(description, font, ink, text with { Y = text.Y + line * 2 });
      }

      shapes.Circle(s, i, new(scale.At(events[e].Date), axis), radius, color, context.Chart.BackColor, 2);
    }

    static string DateText(ChartPoint point) => DateTime.FromOADate(point.XValue).ToString("d", CultureInfo.CurrentCulture);
  }
}
