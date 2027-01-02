using System.Globalization;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>A stretch of dates laid over pixels, with marks at round days, weeks, months or years.</summary>
internal readonly struct DateScale {
  /// <summary>The OLE automation dates <see cref="DateTime.FromOADate"/> takes.</summary>
  private const double _First = -657434, _Last = 2958465;

  private readonly double _min, _max;
  private readonly int _left, _width;

  public DateScale(double min, double max, int left, int width) => (_min, _max, _left, _width) = (min, max > min ? max : min + 1, left, Math.Max(1, width));

  public static bool IsDate(double value) => value is >= _First and < _Last;

  public int At(double date) => _left + (int)Math.Round((date - _min) / (_max - _min) * _width);

  public bool Contains(double date) => date >= _min && date <= _max;

  /// <summary>The marks and their texts, as close as the texts fit beside each other.</summary>
  public List<(int X, string Text)> Marks(ChartRenderContext context, Font font) {
    var culture = CultureInfo.CurrentCulture;
    var pixels = _width / (_max - _min);
    var gap = context.Scale(10);
    var marks = new List<(int, string)>();
    ReadOnlySpan<double> hours = [1 / 24.0, 3 / 24.0, 6 / 24.0, 12 / 24.0];
    foreach (var step in hours)
      if (step * pixels >= context.MeasureText("00:00 AM", font).Width + gap) {
        for (var at = Math.Ceiling(_min / step - 1e-6) * step; at <= _max + 1e-6; at += step)
          marks.Add((this.At(at), DateTime.FromOADate(Math.Clamp(at, _First, _Last)).ToString("t", culture)));
        return marks;
      }

    foreach (var step in (ReadOnlySpan<int>)[1, 2, 7, 14])
      if (step * pixels >= context.MeasureText("30 MMM", font).Width + gap) {
        // Weeks start where the culture starts them; day 1 of the OLE calendar is a Sunday.
        var first = step < 7 ? Math.Ceiling(_min) : Math.Ceiling((_min - 1 - (int)culture.DateTimeFormat.FirstDayOfWeek) / 7) * 7 + 1 + (int)culture.DateTimeFormat.FirstDayOfWeek;
        for (var at = first; at <= _max; at += step)
          marks.Add((this.At(at), DateTime.FromOADate(at).ToString("d MMM", culture)));
        return marks;
      }

    var start = DateTime.FromOADate(_min);
    foreach (var step in (ReadOnlySpan<int>)[1, 3, 6, 12, 24, 60, 120, 240, 600, 1200, 6000])
      // Only the first mark and January carry the year, so two marks need the halves of a long and a short text.
      if (step >= 6000 || step * 30.4 * pixels >= (step < 12 ? (context.MeasureText("MMM 0000", font).Width + context.MeasureText("MMM", font).Width) / 2 : context.MeasureText("0000", font).Width) + gap) {
        var months = (start.Year * 12 + start.Month - 1 + step - 1) / step * step;
        if (start.Day > 1 && months == start.Year * 12 + start.Month - 1)
          months += step;
        for (; months / 12 is > 0 and < 9999; months += step) {
          var date = new DateTime(months / 12, months % 12 + 1, 1);
          if (date.ToOADate() > _max)
            break;
          marks.Add((this.At(date.ToOADate()), date.ToString(step >= 12 ? "yyyy" : date.Month == 1 || marks.Count == 0 ? "MMM yyyy" : "MMM", culture)));
        }

        return marks;
      }

    return marks;
  }
}
