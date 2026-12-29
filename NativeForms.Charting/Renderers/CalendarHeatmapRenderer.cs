using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// A cell per day (<see cref="ChartType.CalendarHeatmap"/>): a column per week that begins with the culture's first day,
/// the stronger the colour the higher the value; more than a year is drawn year under year.
/// </summary>
public sealed class CalendarHeatmapRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static CalendarHeatmapRenderer CalendarHeatmap { get; } = new();

  private const int _MaxYears = 50;

  private CalendarHeatmapRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.CalendarHeatmap;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>No legend: the key explains the colour.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <summary>The date with the value: the point's X text is a number unless the axis is one of dates.</summary>
  public override string? DescribeValues(ChartSeries series, int index) {
    ArgumentNullException.ThrowIfNull(series);
    var point = series.Points[index];
    return DateScale.IsDate(point.XValue) && series.Chart?.AreaOf(series).XAxis.ScaleType != ChartScaleType.DateTime && string.IsNullOrEmpty(point.AxisLabel)
      ? $"{DateTime.FromOADate(point.XValue).ToString("d", CultureInfo.CurrentCulture)}: {Chart.FormatNumber(point.Y, series.LabelFormat)}" : null;
  }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    if (HeatScale.Over(context) is not { } scale)
      return;

    int first = int.MaxValue, last = int.MinValue;
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (IsShown(point) && DateScale.IsDate(point.XValue)) {
          first = Math.Min(first, (int)Math.Floor(point.XValue));
          last = Math.Max(last, (int)Math.Floor(point.XValue));
        }

    if (first > last)
      return;

    var format = CultureInfo.CurrentCulture.DateTimeFormat;
    var font = context.Chart!.Font;
    var ink = context.Theme.ControlText;
    var line = context.MeasureText("0", font).Height;
    var plot = MatrixLayout.Frame(context, shapes, 1, 1, null, null, scale.At, ValueText(context.Series[0], scale.Min), ValueText(context.Series[0], scale.Max));
    int firstYear = DateTime.FromOADate(first).Year, lastYear = DateTime.FromOADate(last).Year;
    var byYear = last - first > 371;
    if (byYear)
      firstYear = Math.Max(firstYear, lastYear - _MaxYears + 1);
    var blocks = byYear ? lastYear - firstYear + 1 : 1;

    var names = 0;
    for (var day = 0; day < 7; ++day)
      names = Math.Max(names, context.MeasureText(format.AbbreviatedDayNames[day], font).Width);
    var gap = context.Scale(4);
    names += gap;
    int weeks = byYear ? 54 : (last - WeekStart(first) + 7) / 7, height = plot.Height / blocks;
    var cell = Math.Max(1, Math.Min((plot.Width - names) / weeks, (height - line - gap) / 7));
    for (var block = 0; block < blocks; ++block) {
      int from = byYear ? (int)new DateTime(firstYear + block, 1, 1).ToOADate() : first, to = byYear ? (int)new DateTime(firstYear + block, 12, 31).ToOADate() : last;
      int start = WeekStart(from), left = plot.X + names + (byYear ? 0 : Math.Max(0, (plot.Width - names - cell * weeks) / 2)), top = plot.Y + block * height + Math.Max(0, (height - line - gap - cell * 7) / 2) + line;
      for (var day = 0; day < 7; ++day)
        if (cell >= line - 2 || day % 2 == 1 && cell * 2 >= line - 2)
          shapes.Text(format.AbbreviatedDayNames[((int)format.FirstDayOfWeek + day) % 7], font, ink, new(left - names, top + day * cell + (cell - line) / 2, names - gap, line), Drawing.ContentAlignment.MiddleRight);

      // A month's name over the week its first day is in.
      var end = int.MinValue;
      var month = DateTime.FromOADate(from);
      for (month = month.Day == 1 ? month : new DateTime(month.Year, month.Month, 1).AddMonths(1); month.ToOADate() <= to; month = month.AddMonths(1)) {
        var text = byYear && month.Month == 1 ? month.Year.ToString(CultureInfo.CurrentCulture) : format.GetAbbreviatedMonthName(month.Month);
        int x = left + ((int)month.ToOADate() - start) / 7 * cell, width = context.MeasureText(text, font).Width;
        if (x >= end && x + width <= plot.Right)
          shapes.Text(text, font, ink, new(x, top - line, width, line));
        end = Math.Max(end, x + width + gap);
      }

      if (cell > 2)
        for (var day = from; day <= to; ++day)
          shapes.Rectangle(-1, -1, Cell(day), Surface(context, 0.05));
      for (var s = 0; s < context.Series.Count; ++s)
        for (var i = 0; i < context.Series[s].Points.Count; ++i) {
          var series = context.Series[s];
          var point = series.Points.Items[i];
          if (!IsShown(point) || !DateScale.IsDate(point.XValue) || Math.Floor(point.XValue) < from || Math.Floor(point.XValue) > to)
            continue;

          var fill = point.Color.IsEmpty ? scale.Of(point.Y) : point.Color;
          var box = Cell((int)Math.Floor(point.XValue));
          shapes.Rectangle(s, i, box, fill);
          LabelInside(context, series, i, box, fill);
        }

      Rectangle Cell(int day) => new(left + (day - start) / 7 * cell, top + (day - start) % 7 * cell, Math.Max(1, cell - 1), Math.Max(1, cell - 1));
    }

    // The first day of the week a day is in; day 1 of the OLE calendar is a Sunday.
    int WeekStart(int day) {
      var weekday = ((day - 1 - (int)format.FirstDayOfWeek) % 7 + 7) % 7;
      return day - weekday;
    }
  }
}
