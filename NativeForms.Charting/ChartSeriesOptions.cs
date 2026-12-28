using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>How a <see cref="ChartType.Treemap"/> divides the area of a node among its children.</summary>
public enum TreemapLayout {
  /// <summary>Rows of rectangles kept as square as they get; the order follows the size.</summary>
  Squarify,

  /// <summary>Rows on top of each other.</summary>
  Slice,

  /// <summary>Columns side by side.</summary>
  Dice,

  /// <summary>Columns, rows inside them, columns inside those, by depth.</summary>
  SliceDice,

  /// <summary>Halves of about equal value, again and again.</summary>
  Binary,
}

/// <summary>
/// What only some chart types know: <see cref="ChartSeries.Options"/>. Created when first asked for, so a
/// series of a plain type carries none.
/// </summary>
public sealed class ChartSeriesOptions : ChartElement {
  internal static readonly ChartSeriesOptions Default = new();

  internal ChartSeriesOptions() { }

  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }

  /// <summary>The hole of the semi-circle donut and sunburst as a share of the radius, 0 to 0.9; <see cref="double.NaN"/> takes the type's own.</summary>
  public double HoleRatio {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? value : Math.Clamp(value, 0, 0.9));
  } = double.NaN;

  /// <summary>How many symbols a row of a waffle or unit chart holds; 0 (the default) takes 10 for a waffle and what fits for units.</summary>
  public int Columns {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  /// <summary>What one symbol of a unit or parliament chart stands for; 0 (the default) takes the smallest round number that keeps the symbols countable.</summary>
  public double UnitValue {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? Math.Max(0, value) : 0);
  }

  /// <summary>How many times a horizon chart folds its rows, 1 to 8.</summary>
  public int Bands {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 1, 8));
  } = 3;

  /// <summary>The colour of the negative side: a horizon's values below zero; <see cref="Color.Empty"/> takes the palette's second colour.</summary>
  public Color LowColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How a treemap divides its area.</summary>
  public TreemapLayout TreemapLayout {
    get => field;
    set => this.Set(ref field, value);
  }
}
