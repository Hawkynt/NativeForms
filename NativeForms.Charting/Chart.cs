using System.Drawing;
using Hawkynt.NativeForms.Backends;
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

  /// <summary>What the last layout pass drew: <see cref="_series"/>, or what the <see cref="Companion"/> has for the chart's type.</summary>
  private ChartSeriesCollection? _drawn;
  private ChartAreaCollection? _areas;
  private ChartLegendCollection? _legends;
  private ChartTitleCollection? _titles;

  /// <summary>The fonts and colours of the headings; a chart that sets none has none of it.</summary>
  private sealed class HeadingLook {
    public Color TitleColor, SubtitleColor;
    public Font? TitleFont, SubtitleFont;
  }

  private HeadingLook? _headings;

  /// <summary>Creates an empty chart.</summary>
  public Chart() => this.Size = new(320, 240);

  /// <summary>What a package on top of the chart keeps with it.</summary>
  internal IChartCompanion? Companion { get; set; }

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

  /// <summary>The font of <see cref="Title"/>; <see langword="null"/> takes the chart's, larger and bold.</summary>
  public Font? TitleFont {
    get => _headings?.TitleFont;
    set {
      if (this.TitleFont == value)
        return;

      (_headings ??= new()).TitleFont = value;
      this.ModelChanged();
    }
  }

  /// <summary>The colour of <see cref="Title"/>; <see cref="Color.Empty"/> takes the theme's text colour.</summary>
  public Color TitleColor {
    get => _headings?.TitleColor ?? default;
    set {
      if (this.TitleColor == value)
        return;

      (_headings ??= new()).TitleColor = value;
      this.Invalidate();
    }
  }

  /// <summary>The font of <see cref="Subtitle"/>; <see langword="null"/> takes the chart's.</summary>
  public Font? SubtitleFont {
    get => _headings?.SubtitleFont;
    set {
      if (this.SubtitleFont == value)
        return;

      (_headings ??= new()).SubtitleFont = value;
      this.ModelChanged();
    }
  }

  /// <summary>The colour of <see cref="Subtitle"/>; <see cref="Color.Empty"/> takes the theme's muted text colour.</summary>
  public Color SubtitleColor {
    get => _headings?.SubtitleColor ?? default;
    set {
      if (this.SubtitleColor == value)
        return;

      (_headings ??= new()).SubtitleColor = value;
      this.Invalidate();
    }
  }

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

  /// <summary>
  /// Whether columns, bars and boxes stand at their X values, numbers or dates, as in DataVisualization, instead of one
  /// slot each: gaps between the values show, and the axis' <c>Interval</c> counts in values. Points without X
  /// values and logarithmic axes keep their slots.
  /// </summary>
  public bool BarsAtXValues {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  }

  /// <summary>
  /// Whether the steps of an interval start at the minimum given to a value axis, as in DataVisualization (3, 8, 13 from a
  /// minimum of 3 in steps of 5), instead of at zero (5, 10, 15).
  /// </summary>
  public bool StepsFromMinimum {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  }

  /// <summary>
  /// Whether an area without a point to show, as when all its series are hidden, keeps its axes. Without them their grid,
  /// strip lines, labels and titles are gone too, as in DataVisualization; background, border, titles, legends and
  /// annotations stay, and so does an axis that is <see cref="ChartAxisEnabled.True"/>.
  /// </summary>
  public bool ShowEmptyAxes {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.ModelChanged();
    }
  } = true;

  /// <summary>Whether the labels of <see cref="ShowDataLabels"/> show a point's <see cref="ChartPoint.AxisLabel"/> instead of its value, where it has one.</summary>
  public bool DataLabelsShowNames {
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

  /// <summary>How the surface runs from its back colour to <see cref="BackSecondaryColor"/>.</summary>
  public ChartGradientStyle BackGradientStyle {
    get => _look?.Surface?.Gradient ?? default;
    set {
      if (this.BackGradientStyle == value)
        return;

      (_look ??= new()).OwnSurface.Gradient = value;
      this.Invalidate();
    }
  }

  /// <summary>The far colour of the gradient, or the ground of <see cref="BackHatchStyle"/>; <see cref="Color.Empty"/> takes white.</summary>
  public Color BackSecondaryColor {
    get => _look?.Surface?.Secondary ?? default;
    set {
      if (this.BackSecondaryColor == value)
        return;

      (_look ??= new()).OwnSurface.Secondary = value;
      this.Invalidate();
    }
  }

  /// <summary>The pattern of the surface, in its back colour over <see cref="BackSecondaryColor"/>; it takes the place of a gradient.</summary>
  public ChartHatchStyle BackHatchStyle {
    get => _look?.Surface?.Hatch ?? default;
    set {
      if (this.BackHatchStyle == value)
        return;

      (_look ??= new()).OwnSurface.Hatch = value;
      this.Invalidate();
    }
  }

  /// <summary>The image over the surface: a name in <see cref="Images"/> or the path of a file; empty (the default) shows none, as does a file that cannot be read.</summary>
  public string BackImage {
    get => _look?.Surface?.Image?.Name ?? string.Empty;
    set {
      if (this.BackImage == (value ??= string.Empty))
        return;

      (_look ??= new()).OwnSurface.OwnImage.Name = value;
      this.Invalidate();
    }
  }

  /// <summary>The colour of the image that lets the surface through; <see cref="Color.Empty"/> (the default) for none.</summary>
  public Color BackImageTransparentColor {
    get => _look?.Surface?.Image?.Transparent ?? default;
    set {
      if (this.BackImageTransparentColor == value)
        return;

      (_look ??= new()).OwnSurface.OwnImage.Transparent = value;
      this.Invalidate();
    }
  }

  /// <summary>How the image fills the surface; repeated unless set.</summary>
  public ChartImageWrapMode BackImageWrapMode {
    get => _look?.Surface?.Image?.Wrap ?? default;
    set {
      if (this.BackImageWrapMode == value)
        return;

      (_look ??= new()).OwnSurface.OwnImage.Wrap = value;
      this.Invalidate();
    }
  }

  /// <summary>Where an unscaled image lies.</summary>
  public ChartImageAlignmentStyle BackImageAlignment {
    get => _look?.Surface?.Image?.Alignment ?? default;
    set {
      if (this.BackImageAlignment == value)
        return;

      (_look ??= new()).OwnSurface.OwnImage.Alignment = value;
      this.Invalidate();
    }
  }

  /// <summary>The images the elements show by name.</summary>
  [DesignerBrowsable(false)]
  public NamedImageCollection Images => (_look ??= new()).Images ??= new(this);

  internal NamedImageCollection? OwnImages => _look?.Images;

  /// <summary>What images are made with, or <see langword="null"/> before an application runs.</summary>
  internal IPlatformBackend? ImageBackend => this.Backend ?? Application.Current ?? BackendRegistry.TryResolve();

  /// <summary>An image by its name or path, ready to be drawn; <see langword="null"/> when there is none.</summary>
  internal ChartPicture? Picture(string? name, Color transparent, bool shadow = false)
    => string.IsNullOrEmpty(name) ? null : ((_look ??= new()).Pictures ??= new()).Find(this, name, transparent, shadow);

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

  /// <summary>The background beyond its colour, the skin and the images, or <see langword="null"/> while the chart has none of them.</summary>
  private Look? _look;

  private sealed class Look {
    public ChartSurfaceStyle? Surface;
    public NamedImageCollection? Images;
    public ChartPictures? Pictures;
    public ChartBorderSkin? Skin;

    public ChartSurfaceStyle OwnSurface => this.Surface ??= new();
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
    if (_drawn is null)
      return;

    foreach (var series in _drawn.Items)
      if (series.Renderer is ShapeRenderer { GivesPointsColors: true } or Renderers.PieRenderer || series.Palette != ChartColorPalette.Custom) {
        for (var i = 0; i < series.Points.Count; ++i)
          if (series.Points[i].Color.IsEmpty)
            series.Points[i].Color = Renderers.PieRenderer.SliceColor(series, i);
      } else if (series.Color.IsEmpty)
        series.Color = series.EffectiveColor;
  }

  /// <summary>Lays the chart out now if the data, size or theme changed since the last pass.</summary>
  public void UpdateLayout() => this.EnsureLayout(null);

  /// <summary>The <paramref name="index"/>th colour of the palette in effect.</summary>
  public Color PaletteColor(int index) => this.PaletteColor(this.ColorPalette, index);

  internal Color PaletteColor(ChartColorPalette palette, int index) {
    index = Math.Max(0, index);
    if (palette == ChartColorPalette.Custom && this.CustomColors is { Length: > 0 } custom)
      return custom[index % custom.Length];

    if (ChartPalettes.Table(palette) is { } table)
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
    _look?.Pictures?.Clear();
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

  /// <summary>The renderer of a series: the companion's for the whole chart, or the one registered for the series' type.</summary>
  internal ChartRenderer RendererOf(ChartType type) => this.Companion?.Renderer ?? ChartRenderers.Get(type);

  /// <summary>The index of a drawn series among those drawn, or -1.</summary>
  internal int IndexOf(ChartSeries series) => _drawn?.IndexOf(series) ?? -1;

  /// <summary>Whether the series' points are placed by index.</summary>
  internal bool IsIndexed(ChartSeries series) => series.Indexed;
}
