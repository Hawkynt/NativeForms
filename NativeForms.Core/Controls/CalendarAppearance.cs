using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// The rarely set colours and font of a <see cref="CalendarCore"/> page, allocated on the first explicit
/// set so a calendar painted in the theme pays one null reference. <see cref="Color.Empty"/> and a
/// <see langword="null"/> font mean "the theme's".
/// </summary>
internal sealed class CalendarAppearance {
  /// <summary>The day-number text colour.</summary>
  public Color ForeColor;

  /// <summary>The page background.</summary>
  public Color MonthBackground;

  /// <summary>The background of the title row.</summary>
  public Color TitleBackColor;

  /// <summary>The title text and paging arrows.</summary>
  public Color TitleForeColor;

  /// <summary>The leading and trailing days of the neighbouring months.</summary>
  public Color TrailingForeColor;

  /// <summary>The font of the title, the header, the days and the today row.</summary>
  public Font? Font;
}

/// <summary>
/// The bolded days of a <see cref="CalendarCore"/> page, allocated on the first bolded day so a plain
/// calendar pays one null reference. A <see langword="null"/> list holds no day.
/// </summary>
internal sealed class CalendarBoldedDates {
  /// <summary>Days painted bold, by their date.</summary>
  public List<DateTime>? Dates;

  /// <summary>Days painted bold every year, by month and day.</summary>
  public List<DateTime>? Annually;

  /// <summary>Days painted bold every month, by day.</summary>
  public List<DateTime>? Monthly;
}
