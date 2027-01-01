#if !(NETCOREAPP3_0_OR_GREATER || NETSTANDARD2_1_OR_GREATER)
namespace System.Globalization;

/// <summary>The part of <c>System.Globalization.ISOWeek</c> the toolkit uses, for frameworks before it.</summary>
internal static class ISOWeek {
  /// <summary>The ISO 8601 week <paramref name="date"/> lies in. A week belongs to the year of its Thursday, so counting that day needs no exception around New Year.</summary>
  public static int GetWeekOfYear(DateTime date)
    => CultureInfo.InvariantCulture.Calendar.GetWeekOfYear(date.AddDays(3 - ((int)date.DayOfWeek + 6) % 7), CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);
}
#endif
