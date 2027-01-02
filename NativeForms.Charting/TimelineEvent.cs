namespace Hawkynt.NativeForms.Charting;

/// <summary>An event of a <see cref="ChartType.Timeline"/>: a date (the point's X value), a title (its axis label) and what there is to say about it.</summary>
public class TimelineEvent : ChartPoint {
  /// <summary>An event.</summary>
  public TimelineEvent(DateTime date, string title, string? description = null) : base(date.ToOADate(), 0) {
    this.AxisLabel = title;
    this.Description = description;
  }

  /// <summary>When it happened.</summary>
  public DateTime Date {
    get => DateTime.FromOADate(this.XValue);
    set => this.XValue = value.ToOADate();
  }

  /// <summary>A line under the title and date.</summary>
  public string? Description {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }
}
