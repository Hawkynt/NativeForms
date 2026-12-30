using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

/// <summary>
/// WinForms' <c>System.Windows.Forms.VisualStyles.VisualStyleInformation</c>: what the running style is. Every
/// backend draws in its platform's own style, so styles are always supported and on; the colours come from the
/// theme, and the descriptive texts of a Windows <c>.msstyles</c> file have no counterpart and are empty.
/// </summary>
public static class VisualStyleInformation {
  private static ITheme Theme => Application.Theme ?? Application.SystemTheme;

  /// <summary>Always <see langword="true"/>: every backend draws in a visual style.</summary>
  public static bool IsSupportedByOS => true;

  /// <summary>Always <see langword="true"/>: the toolkit never draws the unstyled classic look of its own accord.</summary>
  public static bool IsEnabledByUser => true;

  /// <summary>The name of the platform's style: the name of the first registered backend that runs here, else empty.</summary>
  public static string DisplayName {
    get {
      foreach (var backend in BackendRegistry.Registered)
        if (backend.IsSupported)
          return backend.Name;
      return string.Empty;
    }
  }

  /// <summary>WinForms' default scheme name, <c>NormalColor</c>.</summary>
  public static string ColorScheme => "NormalColor";

  /// <summary>WinForms' default size name, <c>NormalSize</c>.</summary>
  public static string Size => "NormalSize";

  /// <summary>Empty: the platform's style has no author entry.</summary>
  public static string Author => string.Empty;

  /// <summary>Empty: the platform's style has no company entry.</summary>
  public static string Company => string.Empty;

  /// <summary>Empty: the platform's style has no copyright entry.</summary>
  public static string Copyright => string.Empty;

  /// <summary>Empty: the platform's style has no description entry.</summary>
  public static string Description => string.Empty;

  /// <summary>Empty: the platform's style has no web address entry.</summary>
  public static string Url => string.Empty;

  /// <summary>Empty: the platform's style has no version entry.</summary>
  public static string Version => string.Empty;

  /// <summary>Every backend draws in 32-bit colour.</summary>
  public static int MinimumColorDepth => 32;

  /// <summary>Always <see langword="true"/>: menus are drawn flat, in the control colour.</summary>
  public static bool SupportsFlatMenus => true;

  /// <summary>The colour of a hot control's highlight: the theme's selection colour.</summary>
  public static Color ControlHighlightHot => Theme.SelectionBackground;

  /// <summary>The colour of a text field's border: the theme's border colour.</summary>
  public static Color TextControlBorder => Theme.Border;
}
