using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <content>The look of one point, where it differs from its series.</content>
public partial class ChartPoint {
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

  /// <summary>Whether the legend lists the point, where it lists points (pies); unset, as every value here, the series'.</summary>
  public bool IsVisibleInLegend {
    get => _look?.InLegend ?? (this.Parent as ChartSeries)?.IsVisibleInLegend ?? true;
    set {
      if (_look?.InLegend != value)
        this.Change(ref this.OwnLook.InLegend, value);
    }
  }

  /// <summary>The tip of the point's item in the legend.</summary>
  public string LegendToolTip {
    get => _look?.LegendToolTip ?? (this.Parent as ChartSeries)?.LegendToolTip ?? string.Empty;
    set {
      if (_look?.LegendToolTip != value)
        this.Change(ref this.OwnLook.LegendToolTip, value);
    }
  }

  /// <summary>The tip of the point's value label.</summary>
  public string LabelToolTip {
    get => _look?.LabelToolTip ?? (this.Parent as ChartSeries)?.LabelToolTip ?? string.Empty;
    set {
      if (_look?.LabelToolTip != value)
        this.OwnLook.LabelToolTip = value;
    }
  }

  /// <summary>The line around the point's shape; unset, as every value here, the series'.</summary>
  public Color BorderColor {
    get => _look?.BorderColor ?? (this.Parent as ChartSeries)?.BorderColor ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.BorderColor, value))
        this.Repaint(ref this.OwnLook.BorderColor, value);
    }
  }

  /// <summary>The width of the line around the point's shape.</summary>
  public int BorderWidth {
    get => _look?.BorderWidth ?? (this.Parent as ChartSeries)?.LineWidth ?? 1;
    set {
      if (!EqualityComparer<int?>.Default.Equals(_look?.BorderWidth, value = Math.Max(0, value)))
        this.Repaint(ref this.OwnLook.BorderWidth, value);
    }
  }

  /// <summary>How the line around the point's shape is broken.</summary>
  public ChartLineStyle BorderDashStyle {
    get => _look?.BorderDash ?? (this.Parent as ChartSeries)?.LineStyle ?? default;
    set {
      if (!EqualityComparer<ChartLineStyle?>.Default.Equals(_look?.BorderDash, value))
        this.Repaint(ref this.OwnLook.BorderDash, value);
    }
  }

  /// <summary>How the point's shape runs from its colour to <see cref="BackSecondaryColor"/>.</summary>
  public ChartGradientStyle BackGradientStyle {
    get => _look?.Gradient ?? (this.Parent as ChartSeries)?.BackGradientStyle ?? default;
    set {
      if (!EqualityComparer<ChartGradientStyle?>.Default.Equals(_look?.Gradient, value))
        this.Repaint(ref this.OwnLook.Gradient, value);
    }
  }

  /// <summary>The far colour of the gradient, or the ground of <see cref="BackHatchStyle"/>.</summary>
  public Color BackSecondaryColor {
    get => _look?.Secondary ?? (this.Parent as ChartSeries)?.BackSecondaryColor ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.Secondary, value))
        this.Repaint(ref this.OwnLook.Secondary, value);
    }
  }

  /// <summary>The pattern of the point's shape.</summary>
  public ChartHatchStyle BackHatchStyle {
    get => _look?.Hatch ?? (this.Parent as ChartSeries)?.BackHatchStyle ?? default;
    set {
      if (!EqualityComparer<ChartHatchStyle?>.Default.Equals(_look?.Hatch, value))
        this.Repaint(ref this.OwnLook.Hatch, value);
    }
  }

  /// <summary>The marker's size in pixels at 96 dpi.</summary>
  public int MarkerSize {
    get => _look?.MarkerSize ?? (this.Parent as ChartSeries)?.MarkerSize ?? 6;
    set {
      if (!EqualityComparer<int?>.Default.Equals(_look?.MarkerSize, value = Math.Max(1, value)))
        this.Repaint(ref this.OwnLook.MarkerSize, value);
    }
  }

  /// <summary>The marker's colour; <see cref="Color.Empty"/> takes the point's.</summary>
  public Color MarkerColor {
    get => _look?.MarkerColor ?? (this.Parent as ChartSeries)?.MarkerColor ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.MarkerColor, value))
        this.Repaint(ref this.OwnLook.MarkerColor, value);
    }
  }

  /// <summary>The image over bars, areas and slices: a name in <see cref="Chart.Images"/> or the path of a file; empty shows none.</summary>
  public string BackImage {
    get => _look?.Image?.Name ?? (this.Parent as ChartSeries)?.BackImage ?? string.Empty;
    set {
      if (!EqualityComparer<string?>.Default.Equals(_look?.Image?.Name, value = string.IsNullOrEmpty(value) ? null! : value))
        this.Repaint(ref this.OwnLook.OwnImage.Name, value);
    }
  }

  /// <summary>The colour of the image that lets the fill through; <see cref="Color.Empty"/> for none.</summary>
  public Color BackImageTransparentColor {
    get => _look?.Image?.Transparent ?? (this.Parent as ChartSeries)?.BackImageTransparentColor ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.Image?.Transparent, value))
        this.Repaint(ref this.OwnLook.OwnImage.Transparent, value);
    }
  }

  /// <summary>How the image fills the shape; repeated unless set.</summary>
  public ChartImageWrapMode BackImageWrapMode {
    get => _look?.Image?.Wrap ?? (this.Parent as ChartSeries)?.BackImageWrapMode ?? default;
    set {
      if (!EqualityComparer<ChartImageWrapMode?>.Default.Equals(_look?.Image?.Wrap, value))
        this.Repaint(ref this.OwnLook.OwnImage.Wrap, value);
    }
  }

  /// <summary>Where an unscaled image lies.</summary>
  public ChartImageAlignmentStyle BackImageAlignment {
    get => _look?.Image?.Alignment ?? (this.Parent as ChartSeries)?.BackImageAlignment ?? default;
    set {
      if (!EqualityComparer<ChartImageAlignmentStyle?>.Default.Equals(_look?.Image?.Alignment, value))
        this.Repaint(ref this.OwnLook.OwnImage.Alignment, value);
    }
  }

  /// <summary>The image that stands for the markers, in its own size (a bubble's in that of the bubble): a name in <see cref="Chart.Images"/> or the path of a file.</summary>
  public string MarkerImage {
    get => _look?.MarkerImage ?? (this.Parent as ChartSeries)?.MarkerImage ?? string.Empty;
    set {
      if (!EqualityComparer<string?>.Default.Equals(_look?.MarkerImage, value = string.IsNullOrEmpty(value) ? null! : value))
        this.Repaint(ref this.OwnLook.MarkerImage, value);
    }
  }

  /// <summary>The colour of the marker's image that is left out; <see cref="Color.Empty"/> for none.</summary>
  public Color MarkerImageTransparentColor {
    get => _look?.MarkerImageTransparent ?? (this.Parent as ChartSeries)?.MarkerImageTransparentColor ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.MarkerImageTransparent, value))
        this.Repaint(ref this.OwnLook.MarkerImageTransparent, value);
    }
  }

  internal bool HasBackImage => (_look?.Image ?? (this.Parent as ChartSeries)?.Look?.Image) is not null;

  /// <summary>The line around the marker.</summary>
  public Color MarkerBorderColor {
    get => _look?.MarkerBorderColor ?? (this.Parent as ChartSeries)?.MarkerBorderColor ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.MarkerBorderColor, value))
        this.Repaint(ref this.OwnLook.MarkerBorderColor, value);
    }
  }

  /// <summary>The width of the line around the marker.</summary>
  public int MarkerBorderWidth {
    get => _look?.MarkerBorderWidth ?? (this.Parent as ChartSeries)?.MarkerBorderWidth ?? 1;
    set {
      if (!EqualityComparer<int?>.Default.Equals(_look?.MarkerBorderWidth, value = Math.Max(0, value)))
        this.Repaint(ref this.OwnLook.MarkerBorderWidth, value);
    }
  }

  /// <summary>The format of the point's value label.</summary>
  public string? LabelFormat {
    get => _look?.LabelFormat ?? (this.Parent as ChartSeries)?.LabelFormat;
    set {
      if (!EqualityComparer<string?>.Default.Equals(_look?.LabelFormat, value))
        this.Change(ref this.OwnLook.LabelFormat, value);
    }
  }

  /// <summary>The colour of the point's label.</summary>
  public Color LabelForeColor {
    get => _look?.LabelForeColor ?? (this.Parent as ChartSeries)?.LabelForeColor ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.LabelForeColor, value))
        this.Repaint(ref this.OwnLook.LabelForeColor, value);
    }
  }

  /// <summary>The font of the point's label; <see langword="null"/> takes the chart's.</summary>
  public Font? Font {
    get => _look?.Font ?? (this.Parent as ChartSeries)?.Font;
    set {
      if (!EqualityComparer<Font?>.Default.Equals(_look?.Font, value))
        this.Change(ref this.OwnLook.Font, value);
    }
  }

  /// <summary>How far the point's label is turned in degrees, clockwise.</summary>
  public int LabelAngle {
    get => _look?.LabelAngle ?? (this.Parent as ChartSeries)?.LabelAngle ?? 0;
    set {
      if (!EqualityComparer<int?>.Default.Equals(_look?.LabelAngle, value = Math.Clamp(value, -90, 90)))
        this.Change(ref this.OwnLook.LabelAngle, value);
    }
  }

  /// <summary>The ground of the point's label.</summary>
  public Color LabelBackColor {
    get => _look?.LabelBackColor ?? (this.Parent as ChartSeries)?.LabelBackColor ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.LabelBackColor, value))
        this.Repaint(ref this.OwnLook.LabelBackColor, value);
    }
  }

  /// <summary>The frame around the point's label.</summary>
  public Color LabelBorderColor {
    get => _look?.LabelBorderColor ?? (this.Parent as ChartSeries)?.LabelBorderColor ?? default;
    set {
      if (!EqualityComparer<Color?>.Default.Equals(_look?.LabelBorderColor, value))
        this.Repaint(ref this.OwnLook.LabelBorderColor, value);
    }
  }

  /// <summary>The width of the frame around the point's label.</summary>
  public int LabelBorderWidth {
    get => _look?.LabelBorderWidth ?? (this.Parent as ChartSeries)?.LabelBorderWidth ?? 1;
    set {
      if (!EqualityComparer<int?>.Default.Equals(_look?.LabelBorderWidth, value = Math.Max(0, value)))
        this.Repaint(ref this.OwnLook.LabelBorderWidth, value);
    }
  }

  /// <summary>How the frame around the point's label is broken.</summary>
  public ChartLineStyle LabelBorderDashStyle {
    get => _look?.LabelBorderDash ?? (this.Parent as ChartSeries)?.LabelBorderDashStyle ?? default;
    set {
      if (!EqualityComparer<ChartLineStyle?>.Default.Equals(_look?.LabelBorderDash, value))
        this.Repaint(ref this.OwnLook.LabelBorderDash, value);
    }
  }

  /// <summary>How the point's bar is shaded.</summary>
  public ChartBarDrawingStyle DrawingStyle {
    get => _look?.Drawing ?? (this.Parent as ChartSeries)?.OptionsOrDefault.DrawingStyle ?? default;
    set {
      if (!EqualityComparer<ChartBarDrawingStyle?>.Default.Equals(_look?.Drawing, value))
        this.Repaint(ref this.OwnLook.Drawing, value);
    }
  }

  /// <summary>Where the point's label stands.</summary>
  public ChartLabelPlacement LabelPlacement {
    get => _look?.LabelPlacement ?? (this.Parent as ChartSeries)?.OptionsOrDefault.LabelPlacement ?? default;
    set {
      if (!EqualityComparer<ChartLabelPlacement?>.Default.Equals(_look?.LabelPlacement, value))
        this.Change(ref this.OwnLook.LabelPlacement, value);
    }
  }

  /// <summary>Where the label of the point's slice stands.</summary>
  public ChartPieLabelStyle PieLabelStyle {
    get => _look?.PieLabels ?? (this.Parent as ChartSeries)?.OptionsOrDefault.PieLabelStyle ?? default;
    set {
      if (!EqualityComparer<ChartPieLabelStyle?>.Default.Equals(_look?.PieLabels, value))
        this.Change(ref this.OwnLook.PieLabels, value);
    }
  }

  /// <summary>Whether the point's slice is pulled out of the pie.</summary>
  public bool Exploded {
    get => _look?.Exploded ?? (this.Parent as ChartSeries)?.OptionsOrDefault.Exploded ?? default;
    set {
      if (!EqualityComparer<bool?>.Default.Equals(_look?.Exploded, value))
        this.Change(ref this.OwnLook.Exploded, value);
    }
  }

  /// <summary>
  /// A setting by the name DataVisualization gives it (<c>"PointWidth"</c>), as text; empty when not set. A point knows <c>DrawingStyle</c>, <c>LabelStyle</c>, <c>PieLabelStyle</c> and <c>Exploded</c>.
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
    ChartCustomProperties.Apply(this.OwnLook, name, value ?? string.Empty);
    this.Changed();
  }

  /// <summary>Takes a setting of <see cref="this[string]"/> back.</summary>
  public void DeleteCustomProperty(string name) {
    if (_look?.Custom?.Remove(name) != true)
      return;

    ChartCustomProperties.Apply(this.OwnLook, name, string.Empty);
    this.Changed();
  }
}
