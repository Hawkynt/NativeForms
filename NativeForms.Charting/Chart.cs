using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// An owner-drawn chart: series of points drawn as lines, areas, columns, bars, pies, scatters, bubbles
/// or candles, in one or more <see cref="ChartAreas"/> with their axes, keyed by <see cref="Legends"/> and
/// headed by <see cref="Titles"/>, in the colours of the theme.
/// </summary>
/// <remarks>
/// <para>
/// The model follows <c>System.Windows.Forms.DataVisualization.Charting.Chart</c> — <see cref="Series"/>
/// of <see cref="ChartPoint"/>s with <c>XValue</c>/<c>YValues</c>, <c>AddXY</c>, <c>DataBindXY</c>,
/// areas, legends and titles found by name — so code written against it reads the same. A chart
/// without areas or legends uses an implicit one of each, so the simplest chart is a series and its points.
/// </para>
/// <para>
/// Every chart type is drawn by a <see cref="ChartRenderer"/> looked up in <see cref="ChartRenderers"/>.
/// The chart lays out once per change of data, size or theme — axes, labels, legend and the geometry
/// of every series — and a repaint only draws what that pass stored, without allocating.
/// </para>
/// </remarks>
[DesignerCategory("Data and visualization")]
public partial class Chart : OwnerDrawnControl {
  private ChartSeriesCollection? _series;
  private ChartAreaCollection? _areas;
  private ChartLegendCollection? _legends;
  private ChartTitleCollection? _titles;

  /// <summary>Creates an empty chart.</summary>
  public Chart() => this.Size = new(320, 240);

  /// <summary>The series to draw.</summary>
  public ChartSeriesCollection Series => _series ??= new(this);

  /// <summary>The plot regions; empty uses one implicit area.</summary>
  public ChartAreaCollection ChartAreas => _areas ??= new(this);

  /// <summary>The legends; empty uses one implicit legend on the right while <see cref="ShowLegend"/> is on.</summary>
  public ChartLegendCollection Legends => _legends ??= new(this);

  /// <summary>The titles, besides <see cref="Title"/>.</summary>
  public ChartTitleCollection Titles => _titles ??= new(this);

  /// <summary>The type of every series that does not set its own <see cref="ChartSeries.ChartType"/>.</summary>
  public ChartType ChartType {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  } = ChartType.Line;

  /// <summary>A heading above the plot; empty shows none. More titles go into <see cref="Titles"/>.</summary>
  public string Title {
    get => field;
    set {
      value ??= string.Empty;
      if (string.Equals(field, value, StringComparison.Ordinal))
        return;

      field = value;
      this.ModelChanged();
    }
  } = string.Empty;

  /// <summary>A second, smaller line under <see cref="Title"/>; empty shows none.</summary>
  public string Subtitle {
    get => field;
    set {
      value ??= string.Empty;
      if (string.Equals(field, value, StringComparison.Ordinal))
        return;

      field = value;
      this.ModelChanged();
    }
  } = string.Empty;

  /// <summary>The colours series take in turn when they set none of their own.</summary>
  public ChartColorPalette ColorPalette {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  }

  /// <summary>The colours of <see cref="ChartColorPalette.Custom"/>.</summary>
  public Color[]? CustomColors {
    get => field;
    set {
      field = value;
      this.ModelChanged();
    }
  }

  /// <summary>Whether a legend shows while <see cref="Legends"/> is empty.</summary>
  public bool ShowLegend {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  } = true;

  /// <summary>Whether every point shows its value, as with <see cref="ChartSeries.IsValueShownAsLabel"/> on each series.</summary>
  public bool ShowDataLabels {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  }

  /// <summary>Where the labels of <see cref="ShowDataLabels"/> go.</summary>
  public ChartDataLabelPosition DataLabelPosition {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  } = ChartDataLabelPosition.Top;

  /// <summary>Whether hovering a point shows its tip.</summary>
  public bool EnableTooltips { get; set; } = true;

  /// <summary>Whether a click selects points (and which).</summary>
  public ChartSelectionMode SelectionMode {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      if (value == ChartSelectionMode.None)
        this.ClearSelection();
    }
  }

  /// <summary>Whether lines follow the pointer across the plot.</summary>
  public bool EnableCrosshair {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>The room around the chart's content, in pixels at 96 dpi.</summary>
  public int ChartPadding {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  } = 8;

  /// <summary>The colour of the frame around the whole chart; <see cref="Color.Empty"/> takes the theme's border colour.</summary>
  public Color BorderlineColor {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>The frame's width in pixels at 96 dpi; 0 (the default) draws none.</summary>
  public int BorderlineWidth {
    get => field;
    set {
      value = Math.Max(0, value);
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>The frame's dash pattern.</summary>
  public ChartLineStyle BorderlineDashStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Invalidate();
    }
  }

  /// <summary>How the background runs from the back colour to <see cref="BackSecondaryColor"/>.</summary>
  public ChartGradientStyle BackGradientStyle {
    get => _look?.Gradient ?? default;
    set {
      if (this.BackGradientStyle == value)
        return;

      (_look ??= new()).Gradient = value;
      this.Invalidate();
    }
  }

  /// <summary>The far colour of the background's gradient; <see cref="Color.Empty"/> takes white.</summary>
  public Color BackSecondaryColor {
    get => _look?.Secondary ?? default;
    set {
      if (this.BackSecondaryColor == value)
        return;

      (_look ??= new()).Secondary = value;
      this.Invalidate();
    }
  }

  /// <summary>The frame the chart stands in; its <see cref="ChartBorderSkin.SkinStyle"/> turns it on.</summary>
  [DesignerBrowsable(false)]
  public ChartBorderSkin BorderSkin {
    get => (_look ??= new()).Skin ??= new(this);
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (_look?.Skin == value)
        return;

      value.Parent = this;
      (_look ??= new()).Skin = value;
      this.ModelChanged();
    }
  }

  /// <summary>The background's gradient and the skin, or <see langword="null"/> while the chart has neither.</summary>
  private Look? _look;

  private sealed class Look {
    public ChartGradientStyle Gradient;
    public Color Secondary;
    public ChartBorderSkin? Skin;
  }

  /// <summary>The category axis of the first area.</summary>
  public ChartAxis XAxis => this.DefaultArea.XAxis;

  /// <summary>The second category axis of the first area, off until enabled.</summary>
  public ChartAxis X2Axis => this.DefaultArea.X2Axis;

  /// <summary>The value axis of the first area.</summary>
  public ChartAxis YAxis => this.DefaultArea.YAxis;

  /// <summary>The secondary value axis of the first area.</summary>
  public ChartAxis Y2Axis => this.DefaultArea.Y2Axis;

  /// <summary>The first area, or the implicit one while <see cref="ChartAreas"/> is empty.</summary>
  public ChartArea DefaultArea => _areas is { Count: > 0 } areas ? areas[0] : this.ImplicitArea;

  /// <summary>The first legend, or the implicit one while <see cref="Legends"/> is empty.</summary>
  public ChartLegend DefaultLegend => _legends is { Count: > 0 } legends ? legends[0] : this.ImplicitLegend;

  /// <inheritdoc/>
  private protected override Color FallbackBackColor => this.Theme.WindowBackground;

  /// <summary>Raised at the start of every layout pass, after the data changed and before anything is measured: the place to adjust labels, colours or ranges.</summary>
  public event EventHandler? Customize;

  /// <summary>
  /// Raised before the chart and each of its parts paints, with the surface it paints on: the chart, its titles, areas,
  /// series, legends and their cells, told apart by <see cref="ChartPaintEventArgs.ChartElement"/>.
  /// </summary>
  public event EventHandler<ChartPaintEventArgs>? PrePaint;

  /// <summary>Raised after each part of the chart painted and at last after the whole chart, to draw over it; see <see cref="PrePaint"/>.</summary>
  public event EventHandler<ChartPaintEventArgs>? PostPaint;

  /// <summary>Raised with every move of the pointer over the chart; the handler may change the tip of what it rests on.</summary>
  public event EventHandler<ChartToolTipEventArgs>? GetToolTipText;

  /// <summary>Adds a series of the chart's type with the given points; returns it.</summary>
  public ChartSeries AddSeries(string name, params (double X, double Y)[] points) {
    var series = new ChartSeries(name);
    foreach (var (x, y) in points)
      series.Points.Add(new ChartPoint(x, y));
    this.Series.Add(series);
    return series;
  }

  /// <summary>Removes every series, area, legend and title.</summary>
  public void Clear() {
    _series?.Clear();
    _areas?.Clear();
    _legends?.Clear();
    _titles?.Clear();
    _notes?.Items.Clear();
    this.ClearSelection();
  }

  /// <summary>Gives every series (and, in pies, every point) that sets no colour its palette colour, so the colours can be read.</summary>
  public void ApplyPaletteColors() {
    this.EnsureLayout(null);
    if (_series is null)
      return;

    foreach (var series in _series.Items)
      if (series.Color.IsEmpty)
        series.Color = series.EffectiveColor;
  }

  /// <summary>Lays the chart out now if the data, size or theme changed since the last pass.</summary>
  public void UpdateLayout() => this.EnsureLayout(null);

  /// <summary>The <paramref name="index"/>th colour of the palette in effect.</summary>
  public Color PaletteColor(int index) {
    index = Math.Max(0, index);
    if (this.ColorPalette == ChartColorPalette.Custom && this.CustomColors is { Length: > 0 } custom)
      return custom[index % custom.Length];

    if (ChartPalettes.Table(this.ColorPalette) is { } table)
      return table[index % table.Length];

    var colors = _themeColors ??= new Color[ChartPalettes.ThemeColors];
    if (!ReferenceEquals(_themeColorsOf, this.Theme)) {
      ChartPalettes.FillTheme(this.Theme, colors);
      _themeColorsOf = this.Theme;
    }

    return colors[index % colors.Length];
  }

  private Color[]? _themeColors;
  private ITheme? _themeColorsOf;
  private ChartArea? _implicitArea;
  private ChartLegend? _implicitLegend;

  private ChartArea ImplicitArea => _implicitArea ??= new ChartArea("ChartArea1") { Parent = this };

  private ChartLegend ImplicitLegend => _implicitLegend ??= new ChartLegend("Legend1") { Parent = this };

  /// <summary>The model changed in a way that moves geometry: lay out again before the next paint.</summary>
  internal void ModelChanged() {
    _layoutValid = false;
    if (!_inLayout)
      this.Invalidate();
  }

  /// <inheritdoc/>
  protected override void OnResize(EventArgs e) {
    base.OnResize(e);
    _layoutValid = false;
    this.Invalidate();
  }

  /// <inheritdoc/>
  private protected override void OnThemeChanged() {
    base.OnThemeChanged();
    _layoutValid = false;
  }

  /// <inheritdoc/>
  private protected override void OnAppearanceChanged() {
    _layoutValid = false;
    base.OnAppearanceChanged();
  }

  /// <inheritdoc/>
  private protected override void OnUnrealized() {
    base.OnUnrealized();
    this.DropAnimationTimer();
    _tip?.Dispose();
    _tip = null;
  }

  /// <summary>The area a series is drawn in: the one it names, else the first.</summary>
  internal ChartArea AreaOf(ChartSeries series) {
    if (_areas is not { Count: > 0 } areas)
      return this.ImplicitArea;

    return string.IsNullOrEmpty(series.ChartArea) ? areas[0] : areas.FindByName(series.ChartArea) ?? areas[0];
  }

  /// <summary>The legend a series is listed in: the one it names, else the first; <see langword="null"/> when there is none to show.</summary>
  internal ChartLegend? LegendOf(ChartSeries series) {
    if (_legends is not { Count: > 0 } legends)
      return this.ShowLegend ? this.ImplicitLegend : null;

    return string.IsNullOrEmpty(series.Legend) ? legends[0] : legends.FindByName(series.Legend) ?? legends[0];
  }

  /// <summary>Whether the series' points are placed by index.</summary>
  internal bool IsIndexed(ChartSeries series) => series.Indexed;
}
