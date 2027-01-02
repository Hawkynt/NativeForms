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

/// <summary>The parts of a year a <see cref="ChartType.Seasonal"/> chart compares.</summary>
public enum SeasonalPeriod {
  /// <summary>The twelve months.</summary>
  Monthly,

  /// <summary>The four quarters.</summary>
  Quarterly,

  /// <summary>The weeks by ISO 8601, 1 to 53.</summary>
  Weekly,

  /// <summary>The days, 1 to 366.</summary>
  Daily,
}

/// <summary>
/// What only some chart types know: <see cref="ChartSeries.Options"/>. Created when first asked for, so a
/// series of a plain type carries none.
/// </summary>
public sealed partial class ChartSeriesOptions : ChartElement {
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

  /// <summary>How many symbols a row of a waffle, unit chart, icon array or pictogram holds; 0 (the default) takes 10, for units what fits.</summary>
  public int Columns {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  /// <summary>What one symbol of a unit, parliament or pictogram chart stands for; 0 (the default) takes the smallest round number that keeps the symbols countable.</summary>
  public double UnitValue {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? Math.Max(0, value) : 0);
  }

  /// <summary>How many times a horizon chart folds its rows, 1 to 8.</summary>
  public int Bands {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 1, 8));
  } = 3;

  /// <summary>The colour of the negative side: a horizon's or heatmap's values below zero; <see cref="Color.Empty"/> takes the palette's second colour.</summary>
  public Color LowColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Where the quadrants of a quadrant chart meet on the X axis; <see cref="double.NaN"/> is its middle.</summary>
  public double CenterX {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>Where the quadrants of a quadrant chart meet on the Y axis; <see cref="double.NaN"/> is its middle.</summary>
  public double CenterY {
    get => field;
    set => this.Set(ref field, value);
  } = double.NaN;

  /// <summary>The names of a quadrant chart's quadrants: top right, top left, bottom left, bottom right; <see langword="null"/> numbers them I to IV.</summary>
  public string[]? QuadrantNames {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How many steps a contour chart divides its values into, 2 to 32.</summary>
  public int Levels {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 2, 32));
  } = 8;

  /// <summary>What part of the year a seasonal chart puts over each other.</summary>
  public SeasonalPeriod Period {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How often a spiral goes around, 0.25 to 100 times.</summary>
  public double Turns {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 3 : Math.Clamp(value, 0.25, 100));
  } = 3;

  /// <summary>Whether a Gantt chart marks today with a line, when it lies within its dates.</summary>
  public bool ShowToday {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>The height of a Renko brick or a point-and-figure box in price; 0 takes a round twentieth of the price range.</summary>
  public double BoxSize {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? Math.Max(0, value) : 0);
  }

  /// <summary>How far the price must turn to turn the chart: percent for Kagi (0 takes 4), boxes for point and figure (0 takes 3).</summary>
  public double ReversalAmount {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? Math.Max(0, value) : 0);
  }

  /// <summary>How many lines a price has to break to turn a <see cref="ChartType.ThreeLineBreak"/> chart, 3 by default.</summary>
  public int LinesInBreak {
    get => field;
    set => this.Set(ref field, Math.Max(1, value));
  } = 3;

  /// <summary>Which of a point's values, from 0, is the price of a chart without time; -1 (the default) takes the closing one, the fourth, or the only one.</summary>
  public int UsedYValue {
    get => field;
    set => this.Set(ref field, Math.Max(-1, value));
  } = -1;

  /// <summary>The size in points of a word cloud's smallest word.</summary>
  public double MinFontSize {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 10 : Math.Clamp(value, 4, 200));
  } = 10;

  /// <summary>The size in points of a word cloud's largest word; smaller when the words do not fit.</summary>
  public double MaxFontSize {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 60 : Math.Clamp(value, 4, 200));
  } = 60;

  /// <summary>The colour of what goes up in price charts and waterfalls; <see cref="Color.Empty"/> takes <see cref="Renderers.FinancialRenderer.RisingColor"/>.</summary>
  public Color RisingColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of what goes down in price charts and waterfalls; <see cref="Color.Empty"/> takes <see cref="Renderers.FinancialRenderer.FallingColor"/>.</summary>
  public Color FallingColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>
  /// The width of a funnel's neck as a share of the plot, 0 to 1: the stages narrow towards it whatever comes next.
  /// <see cref="double.NaN"/> (the default) has no neck, each stage narrows to the next.
  /// </summary>
  public double NeckWidth {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? value : Math.Clamp(value, 0, 1));
  } = double.NaN;

  /// <summary>The height of a funnel's neck as a share of the plot, 0 to 1; only with a <see cref="NeckWidth"/>.</summary>
  public double NeckHeight {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1));
  }

  /// <summary>Where the scale of a gauge begins, in degrees clockwise from the top.</summary>
  public double StartAngle {
    get => field;
    set => this.Set(ref field, double.IsFinite(value) ? value : -135);
  } = -135;

  /// <summary>How far the scale of a gauge goes round, 10 to 360 degrees.</summary>
  public double SweepAngle {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 270 : Math.Clamp(value, 10, 360));
  } = 270;

  /// <summary>The thickness of a gauge's scale as a share of its radius, 0.02 to 0.9.</summary>
  public double ArcThickness {
    get => field;
    set => this.Set(ref field, double.IsNaN(value) ? 0.2 : Math.Clamp(value, 0.02, 0.9));
  } = 0.2;

  /// <summary>The gap between the cells of a heatmap or treemap; -1 (the default) takes the type's own.</summary>
  public int CellGap {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, -1, 100));
  } = -1;

  /// <summary>How many symbols an icon array shares out, 1 to 10,000.</summary>
  public int SymbolCount {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 1, 10_000));
  } = 100;

  /// <summary>The colour of what is done of a Gantt chart's tasks; <see cref="Color.Empty"/> takes the task's.</summary>
  public Color CompletedColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour of what is left of a Gantt chart's tasks; <see cref="Color.Empty"/> takes a light shade of the task's.</summary>
  public Color RemainingColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether arrows lead from the tasks of a Gantt chart to those that wait for them.</summary>
  public bool ShowDependencies {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>The colour of a timeline's line and of what leads from it to the events; <see cref="Color.Empty"/> takes a shade of the text's.</summary>
  public Color LineColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether the events of a timeline stand above and below the line in turn, or all above.</summary>
  public bool AlternateSides {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>How a treemap divides its area.</summary>
  public TreemapLayout TreemapLayout {
    get => field;
    set => this.Set(ref field, value);
  }
}
