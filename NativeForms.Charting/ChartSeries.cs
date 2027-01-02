using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// A named sequence of <see cref="ChartPoint"/>s drawn as one <see cref="ChartType"/> in one
/// <see cref="ChartArea"/>, listed in one <see cref="ChartLegend"/>.
/// </summary>
public partial class ChartSeries : ChartNamedElement {
  /// <summary>An unnamed series.</summary>
  public ChartSeries() => this.Points = new(this);

  /// <summary>A series named <paramref name="name"/>.</summary>
  public ChartSeries(string name) : this() => this.Name = name;

  /// <summary>The points.</summary>
  public ChartPointCollection Points { get; }

  /// <summary>How the series is drawn; <see langword="null"/> takes <see cref="Chart.ChartType"/>.</summary>
  public ChartType? ChartType {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The series' colour; <see cref="Color.Empty"/> takes the next palette colour (<see cref="Chart.ColorPalette"/>).</summary>
  public Color Color {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The outline of bars, slices and bubbles; <see cref="Color.Empty"/> draws a darker shade of the fill.</summary>
  public Color BorderColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The width of the line in pixels at 96 dpi.</summary>
  public int LineWidth {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 2;

  /// <summary>
  /// What the X values are; dates get an axis of dates. Automatic (the default) becomes <see cref="ChartValueType.DateTime"/>
  /// with the first date or time added.
  /// </summary>
  public ChartValueType XValueType {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>
  /// How many values a point has at least, 1 to 32: one that is added with fewer gets zeros, which code may then set
  /// (<c>series.Points[0].YValues[1] = low</c>).
  /// </summary>
  public int YValuesPerPoint {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
      ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 32);
      if (field == value)
        return;

      field = value;
      foreach (var point in this.Points.Items)
        point.Widen(value);
      this.Changed();
    }
  } = 1;

  /// <summary>What the values are, as <see cref="XValueType"/>.</summary>
  public ChartValueType YValueType {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The dash pattern of the line.</summary>
  public ChartLineStyle LineStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether line, area and scatter points show <see cref="MarkerStyle"/>.</summary>
  public bool ShowMarkers {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>The marker at each point; <see cref="ChartMarkerStyle.None"/> hides them (a scatter series then draws circles).</summary>
  public ChartMarkerStyle MarkerStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = ChartMarkerStyle.Circle;

  /// <summary>The marker's size in pixels at 96 dpi.</summary>
  public int MarkerSize {
    get => field;
    set {
      value = Math.Max(1, value);
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = 6;

  /// <summary>The marker's colour; <see cref="Color.Empty"/> takes the point's or the series' colour.</summary>
  public Color MarkerColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether the series is drawn (and listed in the legend).</summary>
  public bool Visible {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>The category axis the series runs along: <see cref="ChartArea.XAxis"/>, or <see cref="ChartArea.X2Axis"/> with a range of its own.</summary>
  public ChartAxisType XAxisType {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The value axis the series is plotted against.</summary>
  public ChartAxisType YAxisType {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The name of the <see cref="ChartArea"/> the series is drawn in; empty or unknown is the first.</summary>
  public string ChartArea {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = string.Empty;

  /// <summary>The name of the <see cref="ChartLegend"/> the series is listed in; empty or unknown is the first.</summary>
  public string Legend {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = string.Empty;

  /// <summary>The series' text in the legend; its <see cref="ChartNamedElement.Name"/> by default.</summary>
  public string? LegendText {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Whether the series (or, for a pie, its points) is listed in the legend.</summary>
  public bool IsVisibleInLegend {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = true;

  /// <summary>Whether every point's value is drawn as a label (see also <see cref="Chart.ShowDataLabels"/>).</summary>
  public bool IsValueShownAsLabel {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The format of value labels (<c>N1</c>, <c>C0</c>, <c>P0</c>); the general format by default.</summary>
  public string? LabelFormat {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The colour of value labels; <see cref="Color.Empty"/> takes the theme's text colour.</summary>
  public Color LabelForeColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The font of value labels; <see langword="null"/> takes the chart's.</summary>
  public Font? Font {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The hover tip of the series' points that have none of their own; "series: value" by default.</summary>
  public string? ToolTip { get; set; }

  /// <summary>Whether points are placed by their index rather than their X value, evenly spaced.</summary>
  public bool IsXValueIndexed {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Sorts the points by <c>X</c>, <c>Y</c>, <c>Y2</c> and so on or <c>AxisLabel</c>.</summary>
  public void Sort(ChartPointSortOrder pointSortOrder, string sortBy = "Y") => this.Sort(new ChartPointComparer(this, pointSortOrder, sortBy));

  /// <summary>Sorts the points by a comparison; equal ones keep their order.</summary>
  public void Sort(IComparer<ChartPoint> comparer) => ChartDataManipulator.Sort(comparer, [this]);

  /// <summary>What only some chart types know: the hole of a donut, the layout of a treemap.</summary>
  public ChartSeriesOptions Options => _options ??= new() { Parent = this };

  /// <summary>The options without creating them.</summary>
  internal ChartSeriesOptions OptionsOrDefault => _options ?? ChartSeriesOptions.Default;

  private ChartSeriesOptions? _options;

  /// <summary>Adds a point at <paramref name="x"/> with the value <paramref name="y"/>.</summary>
  public void AddPoint(double x, double y, string? label = null) => this.Points.Add(new ChartPoint(x, y, label));

  /// <summary>Adds several points.</summary>
  public void AddPoints(IEnumerable<(double X, double Y)> points) {
    ArgumentNullException.ThrowIfNull(points);
    this.Points.AddRange(points.Select(static p => new ChartPoint(p.X, p.Y)));
  }

  /// <summary>Removes every point.</summary>
  public void Clear() => this.Points.Clear();

  /// <summary>The colour the series is drawn in after the palette was applied.</summary>
  public Color EffectiveColor { get; internal set; }

  /// <summary>The renderer the series was laid out by in the last layout pass.</summary>
  internal ChartRenderer? Renderer { get; set; }

  /// <summary>The geometry the last layout pass computed; painting only reads it. For renderers.</summary>
  public SeriesGeometry Geometry { get; } = new();

  /// <summary>Whether the last layout pass placed the points by index (every X 0, as after AddY, or <see cref="IsXValueIndexed"/>).</summary>
  internal bool Indexed { get; set; }

  /// <summary>The series' own type, or the chart's.</summary>
  internal ChartType EffectiveType(Chart chart) => this.ChartType ?? chart.ChartType;

  /// <summary>Whether points show markers.</summary>
  public bool HasMarkers => this.ShowMarkers && this.MarkerStyle != ChartMarkerStyle.None;

  /// <summary>The dash pattern for the graphics layer.</summary>
  internal DashStyle Dash => this.LineStyle switch {
    ChartLineStyle.Dash => DashStyle.Dash,
    ChartLineStyle.Dot => DashStyle.Dot,
    ChartLineStyle.DashDot => DashStyle.DashDot,
    ChartLineStyle.DashDotDot => DashStyle.DashDotDot,
    _ => DashStyle.Solid,
  };
}

/// <summary>The series of a chart.</summary>
public class ChartSeriesCollection : ChartNamedElementCollection<ChartSeries> {
  internal ChartSeriesCollection(Chart owner) : base(owner, static () => new ChartSeries()) { }
}
