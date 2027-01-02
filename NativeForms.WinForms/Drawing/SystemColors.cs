using Hawkynt.NativeForms.Drawing;
using Color = System.Drawing.Color;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// WinForms' <c>System.Drawing.SystemColors</c> read from the NativeForms theme: the application's
/// <see cref="Application.Theme"/> when one is set, otherwise the desktop's. A colour the theme has no role
/// for is <c>System.Drawing.SystemColors</c>' own.
/// </summary>
public static class SystemColors {
  /// <summary>The theme, unless the alternative colours are asked for.</summary>
  private static ITheme? Theme =>
#if NET9_0_OR_GREATER
    UseAlternativeColorSet ? null :
#endif
    Application.Theme ?? Application.SystemTheme;

#if NET9_0_OR_GREATER
#pragma warning disable SYSLIB5002 // The switch is .NET's own and marked as experimental there.
  /// <summary>
  /// Whether every colour is that of .NET's dark set instead of the theme's or the system's, as WinForms'
  /// <c>SystemColors.UseAlternativeColorSet</c>, which this sets as well.
  /// </summary>
  public static bool UseAlternativeColorSet {
    get => System.Drawing.SystemColors.UseAlternativeColorSet;
    set => System.Drawing.SystemColors.UseAlternativeColorSet = value;
  }
#pragma warning restore SYSLIB5002
#endif

  /// <summary>Active border: the theme's <see cref="ITheme.Border"/>.</summary>
  public static Color ActiveBorder => Theme?.Border ?? System.Drawing.SystemColors.ActiveBorder;

  /// <summary>Active caption: <c>System.Drawing.SystemColors.ActiveCaption</c>.</summary>
  public static Color ActiveCaption => System.Drawing.SystemColors.ActiveCaption;

  /// <summary>Active caption text: <c>System.Drawing.SystemColors.ActiveCaptionText</c>.</summary>
  public static Color ActiveCaptionText => System.Drawing.SystemColors.ActiveCaptionText;

  /// <summary>App workspace: the theme's <see cref="ITheme.WindowBackground"/>.</summary>
  public static Color AppWorkspace => Theme?.WindowBackground ?? System.Drawing.SystemColors.AppWorkspace;

  /// <summary>Control: the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public static Color Control => Theme?.ControlBackground ?? System.Drawing.SystemColors.Control;

  /// <summary>Control dark: the theme's <see cref="ITheme.Border"/>.</summary>
  public static Color ControlDark => Theme?.Border ?? System.Drawing.SystemColors.ControlDark;

  /// <summary>Control dark dark: <c>System.Drawing.SystemColors.ControlDarkDark</c>.</summary>
  public static Color ControlDarkDark => System.Drawing.SystemColors.ControlDarkDark;

  /// <summary>Control light: <c>System.Drawing.SystemColors.ControlLight</c>.</summary>
  public static Color ControlLight => System.Drawing.SystemColors.ControlLight;

  /// <summary>Control light light: <c>System.Drawing.SystemColors.ControlLightLight</c>.</summary>
  public static Color ControlLightLight => System.Drawing.SystemColors.ControlLightLight;

  /// <summary>Control text: the theme's <see cref="ITheme.ControlText"/>.</summary>
  public static Color ControlText => Theme?.ControlText ?? System.Drawing.SystemColors.ControlText;

  /// <summary>Desktop: <c>System.Drawing.SystemColors.Desktop</c>.</summary>
  public static Color Desktop => System.Drawing.SystemColors.Desktop;

  /// <summary>Gray text: the theme's <see cref="ITheme.DisabledText"/>.</summary>
  public static Color GrayText => Theme?.DisabledText ?? System.Drawing.SystemColors.GrayText;

  /// <summary>Highlight: the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public static Color Highlight => Theme?.SelectionBackground ?? System.Drawing.SystemColors.Highlight;

  /// <summary>Highlight text: the theme's <see cref="ITheme.SelectionText"/>.</summary>
  public static Color HighlightText => Theme?.SelectionText ?? System.Drawing.SystemColors.HighlightText;

  /// <summary>Hot track: the theme's <see cref="ITheme.Accent"/>.</summary>
  public static Color HotTrack => Theme?.Accent ?? System.Drawing.SystemColors.HotTrack;

  /// <summary>Inactive border: the theme's <see cref="ITheme.Border"/>.</summary>
  public static Color InactiveBorder => Theme?.Border ?? System.Drawing.SystemColors.InactiveBorder;

  /// <summary>Inactive caption: <c>System.Drawing.SystemColors.InactiveCaption</c>.</summary>
  public static Color InactiveCaption => System.Drawing.SystemColors.InactiveCaption;

  /// <summary>Inactive caption text: <c>System.Drawing.SystemColors.InactiveCaptionText</c>.</summary>
  public static Color InactiveCaptionText => System.Drawing.SystemColors.InactiveCaptionText;

  /// <summary>Info: <c>System.Drawing.SystemColors.Info</c>.</summary>
  public static Color Info => System.Drawing.SystemColors.Info;

  /// <summary>Info text: <c>System.Drawing.SystemColors.InfoText</c>.</summary>
  public static Color InfoText => System.Drawing.SystemColors.InfoText;

  /// <summary>Menu: the theme's <see cref="ITheme.FieldBackground"/>.</summary>
  public static Color Menu => Theme?.FieldBackground ?? System.Drawing.SystemColors.Menu;

  /// <summary>Menu text: the theme's <see cref="ITheme.ControlText"/>.</summary>
  public static Color MenuText => Theme?.ControlText ?? System.Drawing.SystemColors.MenuText;

  /// <summary>Scroll bar: <c>System.Drawing.SystemColors.ScrollBar</c>.</summary>
  public static Color ScrollBar => System.Drawing.SystemColors.ScrollBar;

  /// <summary>Window: the theme's <see cref="ITheme.FieldBackground"/>.</summary>
  public static Color Window => Theme?.FieldBackground ?? System.Drawing.SystemColors.Window;

  /// <summary>Window frame: the theme's <see cref="ITheme.Border"/>.</summary>
  public static Color WindowFrame => Theme?.Border ?? System.Drawing.SystemColors.WindowFrame;

  /// <summary>Window text: the theme's <see cref="ITheme.ControlText"/>.</summary>
  public static Color WindowText => Theme?.ControlText ?? System.Drawing.SystemColors.WindowText;

  /// <summary>Button face: the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public static Color ButtonFace => Theme?.ControlBackground ?? System.Drawing.SystemColors.ButtonFace;

  /// <summary>Button highlight: <c>System.Drawing.SystemColors.ButtonHighlight</c>.</summary>
  public static Color ButtonHighlight => System.Drawing.SystemColors.ButtonHighlight;

  /// <summary>Button shadow: the theme's <see cref="ITheme.Border"/>.</summary>
  public static Color ButtonShadow => Theme?.Border ?? System.Drawing.SystemColors.ButtonShadow;

  /// <summary>Gradient active caption: <c>System.Drawing.SystemColors.GradientActiveCaption</c>.</summary>
  public static Color GradientActiveCaption => System.Drawing.SystemColors.GradientActiveCaption;

  /// <summary>Gradient inactive caption: <c>System.Drawing.SystemColors.GradientInactiveCaption</c>.</summary>
  public static Color GradientInactiveCaption => System.Drawing.SystemColors.GradientInactiveCaption;

  /// <summary>Menu bar: the theme's <see cref="ITheme.ControlBackground"/>.</summary>
  public static Color MenuBar => Theme?.ControlBackground ?? System.Drawing.SystemColors.MenuBar;

  /// <summary>Menu highlight: the theme's <see cref="ITheme.SelectionBackground"/>.</summary>
  public static Color MenuHighlight => Theme?.SelectionBackground ?? System.Drawing.SystemColors.MenuHighlight;
}
