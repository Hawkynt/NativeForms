namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A point of a grid of values, for heatmaps, matrices and contours: its row and column (counted from 0) and its
/// value. The column's name is its <see cref="ChartPoint.AxisLabel"/>.
/// </summary>
public class ChartCell : ChartPoint {
  /// <summary>The value at a row and column.</summary>
  public ChartCell(int row, int column, double value) : base(column, value) => this.Row = row;

  /// <summary>The row, from 0 at the top.</summary>
  public int Row {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The column, from 0 at the left; the point's X value.</summary>
  public int Column {
    get => (int)Math.Clamp(this.XValue, int.MinValue, int.MaxValue);
    set => this.XValue = value;
  }

  /// <summary>The name of the row, given by any of its cells.</summary>
  public string? RowLabel {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }
}
