namespace Hawkynt.NativeForms;

/// <summary>Asks whether a feature is present, as WinForms' <c>IFeatureSupport</c>.</summary>
public interface IFeatureSupport {
  /// <summary>Whether <paramref name="feature"/> is present in any version.</summary>
  bool IsPresent(object feature);

  /// <summary>Whether <paramref name="feature"/> is present in <paramref name="minimumVersion"/> or later.</summary>
  bool IsPresent(object feature, Version minimumVersion);

  /// <summary>The version of <paramref name="feature"/> present, or <see langword="null"/> when it is not.</summary>
  Version? GetVersionPresent(object feature);
}

/// <summary>
/// Asks whether a feature is present, as WinForms' <c>FeatureSupport</c>: a derived class answers
/// <see cref="GetVersionPresent(object)"/> for the feature objects it publishes (<see cref="OSFeature"/>).
/// </summary>
public abstract partial class FeatureSupport : IFeatureSupport {
  /// <summary>Creates the feature query.</summary>
  protected FeatureSupport() { }

  /// <summary>
  /// Whether the feature <paramref name="featureConstName"/> of the class <paramref name="featureClassName"/> is present.
  /// WinForms finds the class by reflection; NativeForms knows the one it ships, <see cref="OSFeature"/> (by its WinForms
  /// or NativeForms name, assembly-qualified or not), and answers <see langword="false"/> for any other.
  /// </summary>
  public static bool IsPresent(string featureClassName, string featureConstName) => GetVersionPresent(featureClassName, featureConstName) is not null;

  /// <summary>Whether that feature is present in <paramref name="minimumVersion"/> or later.</summary>
  public static bool IsPresent(string featureClassName, string featureConstName, Version minimumVersion)
      => GetVersionPresent(featureClassName, featureConstName) is { } present && present.CompareTo(minimumVersion) >= 0;

  /// <summary>The version of that feature present, or <see langword="null"/> (see <see cref="IsPresent(string, string)"/>).</summary>
  public static Version? GetVersionPresent(string featureClassName, string featureConstName) {
    ArgumentNullException.ThrowIfNull(featureClassName);
    ArgumentNullException.ThrowIfNull(featureConstName);
    var name = featureClassName.Split(',')[0].Trim();
    if (name is not ("System.Windows.Forms.OSFeature" or "Hawkynt.NativeForms.OSFeature" or "OSFeature"))
      return null;

    var feature = featureConstName switch {
      nameof(OSFeature.LayeredWindows) => OSFeature.LayeredWindows,
      nameof(OSFeature.Themes) => OSFeature.Themes,
      _ => null,
    };
    return feature is null ? null : OSFeature.Feature.GetVersionPresent(feature);
  }

  /// <summary>Whether <paramref name="feature"/> is present in any version.</summary>
  public virtual bool IsPresent(object feature) => this.GetVersionPresent(feature) is not null;

  /// <summary>Whether <paramref name="feature"/> is present in <paramref name="minimumVersion"/> or later.</summary>
  public virtual bool IsPresent(object feature, Version minimumVersion)
      => this.GetVersionPresent(feature) is { } present && present.CompareTo(minimumVersion) >= 0;

  /// <summary>The version of <paramref name="feature"/> present, or <see langword="null"/> when it is not.</summary>
  public abstract Version? GetVersionPresent(object feature);
}

/// <summary>
/// The platform features WinForms code asks about, as WinForms' <c>OSFeature</c>: <see cref="LayeredWindows"/> (a form's
/// <see cref="Form.Opacity"/>, which every backend honours) and <see cref="Themes"/> (present while
/// <see cref="Application.RenderWithVisualStyles"/>), each version 0.0.0.0 when present as in WinForms.
/// </summary>
public partial class OSFeature : FeatureSupport {
  /// <summary>Translucent top-level windows.</summary>
  public static readonly object LayeredWindows = new();

  /// <summary>Themed controls.</summary>
  public static readonly object Themes = new();

  /// <summary>The shared instance.</summary>
  public static OSFeature Feature { get; } = new();

  /// <summary>Creates the feature query; use <see cref="Feature"/>.</summary>
  protected OSFeature() { }

  /// <inheritdoc/>
  public override Version? GetVersionPresent(object feature)
      => ReferenceEquals(feature, LayeredWindows) || ReferenceEquals(feature, Themes) && Application.RenderWithVisualStyles ? new Version(0, 0, 0, 0) : null;

  /// <summary>Whether the running backend reports the system setting <paramref name="enumVal"/> rather than leaving it to the toolkit's default.</summary>
  public static bool IsPresent(SystemParameter enumVal) => SystemInformation.Reports(enumVal switch {
    SystemParameter.DropShadow => SystemMetric.DropShadow,
    SystemParameter.FlatMenu => SystemMetric.FlatMenu,
    SystemParameter.FontSmoothingContrastMetric => SystemMetric.FontSmoothingContrast,
    SystemParameter.FontSmoothingTypeMetric => SystemMetric.FontSmoothingType,
    SystemParameter.MenuFadeEnabled => SystemMetric.MenuFade,
    SystemParameter.SelectionFade => SystemMetric.SelectionFade,
    SystemParameter.ToolTipAnimationMetric => SystemMetric.ToolTipAnimation,
    SystemParameter.UIEffects => SystemMetric.UIEffects,
    SystemParameter.CaretWidthMetric => SystemMetric.CaretWidth,
    SystemParameter.VerticalFocusThicknessMetric => SystemMetric.FocusBorderHeight,
    SystemParameter.HorizontalFocusThicknessMetric => SystemMetric.FocusBorderWidth,
    _ => (SystemMetric)(-1),
  });
}
