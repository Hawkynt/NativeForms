using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A row per task with a bar from its start to its end (<see cref="ChartType.Gantt"/>), filled as far as it is done;
/// milestones are diamonds, arrows lead from the end of a task to those that wait for it, a dashed line is today.
/// </summary>
public sealed class GanttRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static GanttRenderer Gantt { get; } = new();

  private GanttRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.Gantt;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>Start, end and progress.</summary>
  public override string? DescribeValues(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    var point = series.Points[index];
    if (!DateScale.IsDate(point.XValue) || !DateScale.IsDate(point.Y))
      return null;

    var culture = CultureInfo.CurrentCulture;
    var end = DateTime.FromOADate(point.Y).ToString("d", culture);
    return point is not GanttTask task ? $"{DateTime.FromOADate(point.XValue).ToString("d", culture)} – {end}"
      : task.IsMilestone ? end
      : $"{task.Start.ToString("d", culture)} – {end}, {(task.Progress / 100).ToString("P0", culture)}";
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var tasks = new List<(int Series, int Point)>();
    double min = double.PositiveInfinity, max = double.NegativeInfinity;
    var font = context.Chart!.Font;
    var names = 0;
    for (var s = 0; s < context.Series.Count; ++s)
      for (var i = 0; i < context.Series[s].Points.Count; ++i) {
        var point = context.Series[s].Points.Items[i];
        if (!IsShown(point) || !DateScale.IsDate(point.XValue) || !DateScale.IsDate(point.Y))
          continue;

        tasks.Add((s, i));
        min = Math.Min(min, Math.Min(point.XValue, point.Y));
        max = Math.Max(max, Math.Max(point.XValue, point.Y));
        names = Math.Max(names, context.MeasureText(NameOf(context, context.Series[s], i), font).Width);
      }

    if (tasks.Count == 0)
      return;

    var bounds = context.Bounds;
    var ink = context.Theme.ControlText;
    int line = context.MeasureText("0", font).Height, gap = context.Scale(6);
    names = Math.Min(names, bounds.Width / 3);
    var plot = context.PlotArea = Rectangle.FromLTRB(bounds.Left + names + gap, bounds.Top, Math.Max(bounds.Left + names + gap + 1, bounds.Right - gap), Math.Max(bounds.Top + 1, bounds.Bottom - line - gap));
    var scale = new DateScale(min, max, plot.X + gap, plot.Width - gap * 2);
    foreach (var (x, text) in scale.Marks(context, font)) {
      var width = context.MeasureText(text, font).Width;
      shapes.Line(-1, -1, new(x, plot.Top), new(x, plot.Bottom), context.Theme.GridLine);
      shapes.Text(text, font, ink, new(Math.Clamp(x - width / 2, bounds.Left, Math.Max(bounds.Left, bounds.Right - width)), plot.Bottom + gap / 2, width, line));
    }

    // As many rows as a line of text needs; a short list does not stretch into slabs.
    var pitch = Math.Min(plot.Height / (double)tasks.Count, line * 2.2);
    var bars = new Rectangle[tasks.Count];
    var rows = new Dictionary<string, int>();
    var named = int.MinValue;
    for (var row = 0; row < tasks.Count; ++row) {
      var series = context.Series[tasks[row].Series];
      var point = series.Points.Items[tasks[row].Point];
      int top = plot.Y + (int)Math.Round(row * pitch), height = Math.Max(1, (int)(pitch * 0.64)), y = top + (int)((pitch - height) / 2);
      int from = scale.At(Math.Min(point.XValue, point.Y)), to = scale.At(Math.Max(point.XValue, point.Y));
      bars[row] = point is GanttTask { IsMilestone: true } ? new(to - height / 2, y, height, height) : new(from, y, Math.Max(2, to - from), height);
      if (point is GanttTask { Id.Length: > 0 } task)
        rows.TryAdd(task.Id, row);
      if (y + height / 2 - line / 2 < named)
        continue;

      shapes.Text(NameOf(context, series, tasks[row].Point), font, ink, new(bounds.Left, y + height / 2 - line / 2, names, line), Drawing.ContentAlignment.MiddleRight);
      named = y + height / 2 + line / 2 - 1;
    }

    // Arrows under the bars: down from the end of what comes first, to the start of what waits for it.
    var quiet = Mix(context.Chart.BackColor, ink, context.Theme.IsHighContrast ? 1 : 0.55);
    var head = context.Scale(4);
    for (var row = 0; row < tasks.Count; ++row)
      if (context.Series[tasks[row].Series] is var owner && owner.OptionsOrDefault.ShowDependencies && owner.Points.Items[tasks[row].Point] is GanttTask waiting)
        foreach (var id in waiting.Dependencies)
          if (id is not null && rows.TryGetValue(id, out var first) && first != row)
            Arrow(shapes, bars[first], bars[row], head, quiet);

    for (var row = 0; row < tasks.Count; ++row) {
      var (s, i) = tasks[row];
      var series = context.Series[s];
      var point = series.Points.Items[i];
      var color = this.ColorOf(series, i);
      var box = bars[row];
      if (point is GanttTask { IsMilestone: true }) {
        shapes.Marker(s, i, new(box.X + box.Width / 2, box.Y + box.Height / 2), ChartMarkerStyle.Diamond, box.Height, ink, context.Chart.BackColor);
        continue;
      }

      var progress = point is GanttTask task ? task.Progress / 100 : 1;
      var options = series.OptionsOrDefault;
      var done = options.CompletedColor.IsEmpty ? color : options.CompletedColor;
      var left = options.RemainingColor.IsEmpty ? Mix(context.Chart.BackColor, color, 0.4) : options.RemainingColor;
      shapes.Rectangle(s, i, box, progress >= 1 ? done : left, series.BorderColor.IsEmpty ? color : series.BorderColor);
      if (progress is > 0 and < 1)
        shapes.Rectangle(s, i, box with { Width = (int)Math.Round(box.Width * progress) }, done);
      if (WantsLabel(context, series, point) && point is GanttTask)
        TextInside(context, point.ShownLabel is null ? progress.ToString("P0", CultureInfo.CurrentCulture) : context.Chart.FormatLabel(series, i, progress), series.Geometry.LabelFont, progress >= 0.5 ? done : left, box, series.LabelForeColor);
    }

    var today = DateTime.Today.ToOADate();
    if (context.Series[0].OptionsOrDefault.ShowToday && scale.Contains(today))
      shapes.Line(-1, -1, new(scale.At(today), plot.Top), new(scale.At(today), plot.Bottom), context.Theme.SelectionBackground, context.Scale(2), Drawing.DashStyle.Dash);
  }

  private static void Arrow(ChartShapes shapes, Rectangle from, Rectangle to, int head, Color color) {
    var down = to.Y > from.Y;
    int startX = from.Right, startY = from.Y + from.Height / 2, endY = down ? to.Top - 1 : to.Bottom + 1;
    var tip = new Point(Math.Max(to.X + Math.Min(head + 1, to.Width / 2), startX + (to.X >= startX ? head : 0)), endY);
    if (tip.X > to.Right)
      tip.X = to.X + to.Width / 2;
    if (tip.X >= startX) {
      // Out of the end and straight down to the start.
      shapes.Vertex(new(startX, startY));
      shapes.Vertex(new(tip.X, startY));
    } else {
      // The next one starts before this ends: around through the gap between the rows.
      var gap = down ? from.Bottom + Math.Max(1, (to.Top - from.Bottom) / 3) : from.Top - Math.Max(1, (from.Top - to.Bottom) / 3);
      shapes.Vertex(new(startX, startY));
      shapes.Vertex(new(startX + head, startY));
      shapes.Vertex(new(startX + head, gap));
      shapes.Vertex(new(tip.X, gap));
    }

    shapes.Vertex(tip);
    shapes.EndLine(-1, -1, color);
    var back = down ? -head : head;
    shapes.Vertex(tip);
    shapes.Vertex(new(tip.X - head * 3 / 4, tip.Y + back));
    shapes.Vertex(new(tip.X + head * 3 / 4, tip.Y + back));
    shapes.EndPolygon(-1, -1, color);
  }
}
