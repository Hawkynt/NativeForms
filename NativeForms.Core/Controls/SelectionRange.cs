namespace Hawkynt.NativeForms;

/// <summary>A range of whole days, the shape of <see cref="MonthCalendar.SelectionRange"/>, matching
/// <c>System.Windows.Forms.SelectionRange</c>. A snapshot: changing it changes no calendar until it is
/// assigned back. Two ranges are equal when they cover the same days.</summary>
public sealed partial class SelectionRange : IEquatable<SelectionRange> {
  /// <summary>Creates an empty range.</summary>
  public SelectionRange() { }

  /// <summary>Creates the range between two days, whichever order they come in; the time of day is dropped.</summary>
  public SelectionRange(DateTime lower, DateTime upper) {
    if (upper < lower)
      (lower, upper) = (upper, lower);

    this.Start = lower;
    this.End = upper;
  }

  /// <summary>Creates a copy of <paramref name="range"/>.</summary>
  public SelectionRange(SelectionRange range) {
    ArgumentNullException.ThrowIfNull(range);
    this.Start = range.Start;
    this.End = range.End;
  }

  /// <summary>The first day of the range.</summary>
  public DateTime Start {
    get => field;
    set => field = value.Date;
  }

  /// <summary>The last day of the range.</summary>
  public DateTime End {
    get => field;
    set => field = value.Date;
  }

  /// <inheritdoc/>
  public bool Equals(SelectionRange? other) => other is not null && other.Start == this.Start && other.End == this.End;

  /// <inheritdoc/>
  public override bool Equals(object? obj) => this.Equals(obj as SelectionRange);

  /// <inheritdoc/>
  public override int GetHashCode() => HashCode.Combine(this.Start, this.End);

  /// <inheritdoc/>
  public override string ToString() => $"SelectionRange: Start: {this.Start:yyyy-MM-dd}, End: {this.End:yyyy-MM-dd}";
}
