using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <content>The look of the points beyond their colour.</content>
public partial class ChartSeries {
  private ChartLook? _look;

  /// <summary>The settings below, or <see langword="null"/> while none is used.</summary>
  internal ChartLook? Look => _look;

  internal ChartLook OwnLook => _look ??= new();

  private void Change<T>(ref T storage, T value) {
    storage = value;
    this.Changed();
  }

  private void Repaint<T>(ref T storage, T value) {
    storage = value;
    this.Repaint();
  }

  /// <summary>The data label of every point without one of its own (<see cref="ChartPoint.Label"/>), with the same keywords.</summary>
  public string? Label {
    get => _look?.Label;
    set {
      if (this.Label != value)
        this.Change(ref this.OwnLook.Label, value);
    }
  }

  /// <summary>The axis label of every point without one of its own (<see cref="ChartPoint.AxisLabel"/>).</summary>
  public string? AxisLabel {
    get => _look?.AxisLabel;
    set {
      if (this.AxisLabel != value)
        this.Change(ref this.OwnLook.AxisLabel, value);
    }
  }

  /// <summary>How bars, areas and slices run from the colour to <see cref="BackSecondaryColor"/>.</summary>
  public ChartGradientStyle BackGradientStyle {
    get => _look?.Gradient ?? default;
    set {
      if (!EqualityComparer<ChartGradientStyle>.Default.Equals(this.BackGradientStyle, value))
        this.Repaint(ref this.OwnLook.Gradient, value);
    }
  }

  /// <summary>The far colour of the gradient, or the ground of <see cref="BackHatchStyle"/>; <see cref="Color.Empty"/> takes white.</summary>
  public Color BackSecondaryColor {
    get => _look?.Secondary ?? default;
    set {
      if (!EqualityComparer<Color>.Default.Equals(this.BackSecondaryColor, value))
        this.Repaint(ref this.OwnLook.Secondary, value);
    }
  }

  /// <summary>The pattern of bars, areas and slices, in the colour over the secondary one; it takes the place of a gradient.</summary>
  public ChartHatchStyle BackHatchStyle {
    get => _look?.Hatch ?? default;
    set {
      if (!EqualityComparer<ChartHatchStyle>.Default.Equals(this.BackHatchStyle, value))
        this.Repaint(ref this.OwnLook.Hatch, value);
    }
  }

  /// <summary>The colour of the shadow; half transparent black unless set.</summary>
  public Color ShadowColor {
    get => _look?.ShadowColor ?? ChartSurfaceStyle.DefaultShadow;
    set {
      if (!EqualityComparer<Color>.Default.Equals(this.ShadowColor, value))
        this.Repaint(ref this.OwnLook.ShadowColor, value);
    }
  }

  /// <summary>How far the points' shadow falls to the right and down in pixels at 96 dpi; 0 (the default) draws none.</summary>
  public int ShadowOffset {
    get => _look?.ShadowOffset ?? 0;
    set {
      if (!EqualityComparer<int>.Default.Equals(this.ShadowOffset, value))
        this.Repaint(ref this.OwnLook.ShadowOffset, value);
    }
  }

  /// <summary>The line around the markers; <see cref="Color.Empty"/> takes the background's colour.</summary>
  public Color MarkerBorderColor {
    get => _look?.MarkerBorderColor ?? default;
    set {
      if (!EqualityComparer<Color>.Default.Equals(this.MarkerBorderColor, value))
        this.Repaint(ref this.OwnLook.MarkerBorderColor, value);
    }
  }

  /// <summary>The width of the line around the markers in pixels at 96 dpi.</summary>
  public int MarkerBorderWidth {
    get => _look?.MarkerBorderWidth ?? 1;
    set {
      if (!EqualityComparer<int>.Default.Equals(this.MarkerBorderWidth, value = Math.Max(0, value)))
        this.Repaint(ref this.OwnLook.MarkerBorderWidth, value);
    }
  }

  /// <summary>The image over bars, areas and slices: a name in <see cref="Chart.Images"/> or the path of a file; empty shows none.</summary>
  public string BackImage {
    get => _look?.Image?.Name ?? string.Empty;
    set {
      if (!EqualityComparer<string?>.Default.Equals(_look?.Image?.Name, value = string.IsNullOrEmpty(value) ? null! : value))
        this.Repaint(ref this.OwnLook.OwnImage.Name, value);
    }
  }

  /// <summary>The colour of the image that lets the fill through; <see cref="Color.Empty"/> for none.</summary>
  public Color BackImageTransparentColor {
    get => _look?.Image?.Transparent ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.Image?.Transparent, value))
        this.Repaint(ref this.OwnLook.OwnImage.Transparent, value);
    }
  }

  /// <summary>How the image fills the shape; repeated unless set.</summary>
  public ChartImageWrapMode BackImageWrapMode {
    get => _look?.Image?.Wrap ?? default;
    set {
      if (!EqualityComparer<ChartImageWrapMode?>.Default.Equals(_look?.Image?.Wrap, value))
        this.Repaint(ref this.OwnLook.OwnImage.Wrap, value);
    }
  }

  /// <summary>Where an unscaled image lies.</summary>
  public ChartImageAlignmentStyle BackImageAlignment {
    get => _look?.Image?.Alignment ?? default;
    set {
      if (!EqualityComparer<ChartImageAlignmentStyle?>.Default.Equals(_look?.Image?.Alignment, value))
        this.Repaint(ref this.OwnLook.OwnImage.Alignment, value);
    }
  }

  /// <summary>The image that stands for the markers, in its own size (a bubble's in that of the bubble): a name in <see cref="Chart.Images"/> or the path of a file.</summary>
  public string MarkerImage {
    get => _look?.MarkerImage ?? string.Empty;
    set {
      if (!EqualityComparer<string?>.Default.Equals(_look?.MarkerImage, value = string.IsNullOrEmpty(value) ? null! : value))
        this.Repaint(ref this.OwnLook.MarkerImage, value);
    }
  }

  /// <summary>The colour of the marker's image that is left out; <see cref="Color.Empty"/> for none.</summary>
  public Color MarkerImageTransparentColor {
    get => _look?.MarkerImageTransparent ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.MarkerImageTransparent, value))
        this.Repaint(ref this.OwnLook.MarkerImageTransparent, value);
    }
  }

  /// <summary>
  /// How a line runs over the empty points of the series: with a <see cref="ChartPoint.Color"/> it is drawn from the
  /// point before a gap to the one after it, with a <see cref="ChartPoint.MarkerStyle"/> the points show. Neither is set at first,
  /// so a gap stays one.
  /// </summary>
  [DesignerBrowsable(false)]
  public ChartPoint EmptyPointStyle => (this.OwnLook.Empty ??= new(this)).Style;

  /// <summary>How value labels make room for each other; they do unless it is switched off.</summary>
  [DesignerBrowsable(false)]
  public ChartSmartLabelStyle SmartLabelStyle => this.OwnLook.SmartLabels ??= new() { Parent = this };

  internal ChartSmartLabelStyle SmartLabelsOrDefault => _look?.SmartLabels ?? ChartSmartLabelStyle.Default;

  /// <summary>
  /// The palette the points without a <see cref="ChartPoint.Color"/> take their colours from, one after another;
  /// <see cref="ChartColorPalette.Custom"/> (the default) leaves them the colour of the series, or in a pie the chart's palette.
  /// </summary>
  public ChartColorPalette Palette {
    get => _look?.Palette ?? ChartColorPalette.Custom;
    set {
      if (this.Palette != value)
        this.Change(ref this.OwnLook.Palette, value);
    }
  }

  /// <summary>The colour of a point: its own, that of <see cref="Palette"/>, or the series'.</summary>
  internal Color ColorOf(int index) {
    var own = this.Points.Items[index].Color;
    return !own.IsEmpty ? own : _look is { Palette: not ChartColorPalette.Custom and var palette } && this.Chart is { } chart ? chart.PaletteColor(palette, index) : this.EffectiveColor;
  }

  /// <summary>The tip of the series' item in the legend, with the keywords of <see cref="Label"/>.</summary>
  public string LegendToolTip {
    get => _look?.LegendToolTip ?? string.Empty;
    set {
      if (this.LegendToolTip != (value ??= string.Empty))
        this.Change(ref this.OwnLook.LegendToolTip, value);
    }
  }

  /// <summary>The tip of the value labels, with the keywords of <see cref="Label"/>; empty takes that of the point.</summary>
  public string LabelToolTip {
    get => _look?.LabelToolTip ?? string.Empty;
    set {
      if (this.LabelToolTip != (value ??= string.Empty))
        this.OwnLook.LabelToolTip = value;
    }
  }

  /// <summary>Every how many points one has a marker.</summary>
  public int MarkerStep {
    get => _look?.MarkerStep ?? 1;
    set {
      if (!EqualityComparer<int>.Default.Equals(this.MarkerStep, value = Math.Max(1, value)))
        this.Repaint(ref this.OwnLook.MarkerStep, value);
    }
  }

  /// <summary>How far value labels are turned in degrees, clockwise.</summary>
  public int LabelAngle {
    get => _look?.LabelAngle ?? 0;
    set {
      if (!EqualityComparer<int>.Default.Equals(this.LabelAngle, value = Math.Clamp(value, -90, 90)))
        this.Change(ref this.OwnLook.LabelAngle, value);
    }
  }

  /// <summary>The ground of value labels; <see cref="Color.Empty"/> (the default) has none.</summary>
  public Color LabelBackColor {
    get => _look?.LabelBackColor ?? default;
    set {
      if (!EqualityComparer<Color>.Default.Equals(this.LabelBackColor, value))
        this.Repaint(ref this.OwnLook.LabelBackColor, value);
    }
  }

  /// <summary>The frame around value labels; <see cref="Color.Empty"/> (the default) has none.</summary>
  public Color LabelBorderColor {
    get => _look?.LabelBorderColor ?? default;
    set {
      if (!EqualityComparer<Color>.Default.Equals(this.LabelBorderColor, value))
        this.Repaint(ref this.OwnLook.LabelBorderColor, value);
    }
  }

  /// <summary>The width of the frame around value labels.</summary>
  public int LabelBorderWidth {
    get => _look?.LabelBorderWidth ?? 1;
    set {
      if (!EqualityComparer<int>.Default.Equals(this.LabelBorderWidth, value = Math.Max(0, value)))
        this.Repaint(ref this.OwnLook.LabelBorderWidth, value);
    }
  }

  /// <summary>How the frame around value labels is broken.</summary>
  public ChartLineStyle LabelBorderDashStyle {
    get => _look?.LabelBorderDash ?? default;
    set {
      if (!EqualityComparer<ChartLineStyle>.Default.Equals(this.LabelBorderDashStyle, value))
        this.Repaint(ref this.OwnLook.LabelBorderDash, value);
    }
  }

  /// <summary>
  /// A setting by the name DataVisualization gives it (<c>"PointWidth"</c>), as text; empty when not set. The known ones are the typed <see cref="Options"/>.
  /// Names the charts do not know are only kept.
  /// </summary>
  public string this[string name] {
    get => _look?.Custom?[name] ?? string.Empty;
    set => this.SetCustomProperty(name, value);
  }

  /// <summary>All settings of <see cref="this[string]"/> as <c>Name=Value</c>, separated by commas.</summary>
  public string CustomProperties {
    get => _look?.Custom?.ToString() ?? string.Empty;
    set {
      foreach (var (name, _) in ChartCustomProperties.Parse(this.CustomProperties))
        this.DeleteCustomProperty(name);
      foreach (var (name, text) in ChartCustomProperties.Parse(value))
        this.SetCustomProperty(name, text);
    }
  }

  /// <summary>Whether a setting of <see cref="this[string]"/> is set.</summary>
  public bool IsCustomPropertySet(string name) => _look?.Custom?.Contains(name) == true;

  /// <summary>The setting of <see cref="this[string]"/>.</summary>
  public string GetCustomProperty(string name) => this[name];

  /// <summary>Sets a setting of <see cref="this[string]"/>.</summary>
  public void SetCustomProperty(string name, string? value) {
    ArgumentException.ThrowIfNullOrEmpty(name);
    (this.OwnLook.Custom ??= new()).Set(name, value ?? string.Empty);
    ChartCustomProperties.Apply(this.Options, name, value ?? string.Empty);
    this.Changed();
  }

  /// <summary>Takes a setting of <see cref="this[string]"/> back.</summary>
  public void DeleteCustomProperty(string name) {
    if (_look?.Custom?.Remove(name) != true)
      return;

    ChartCustomProperties.Apply(this.Options, name, string.Empty);
    this.Changed();
  }
}
