using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>The light or dark look <see cref="Application.SetColorMode"/> asks for, as <c>System.Windows.Forms.SystemColorMode</c>.</summary>
public enum SystemColorMode {
  /// <summary>The light look: the desktop's own while it is light, the toolkit's light theme while it is dark.</summary>
  Classic = 0,

  /// <summary>The desktop's own look, light or dark, switched with it.</summary>
  System = 1,

  /// <summary>The dark look: the desktop's own while it is dark, the toolkit's dark theme while it is light.</summary>
  Dark = 2,
}

// WinForms' color mode and default font (#769), over the toolkit's own theming: SetColorMode makes Theme follow
// the desktop with one side pinned, SetDefaultFont the font every control without one of its own starts with.
public static partial class Application {
  private static SystemColorMode? _colorMode;
  private static Font? _defaultFont;

  /// <summary>The mode <see cref="SetColorMode"/> set; <see cref="SystemColorMode.Classic"/> until it is called.</summary>
  public static SystemColorMode ColorMode => _colorMode ?? SystemColorMode.Classic;

  /// <summary>Whether the desktop runs a dark theme: <see cref="SystemColorMode.Dark"/>, else <see cref="SystemColorMode.Classic"/>.</summary>
  /// <remarks>Read from <see cref="SystemTheme"/>'s window background, which every backend queries from the platform.</remarks>
  public static SystemColorMode SystemColorMode => IsDark(SystemTheme.WindowBackground) ? SystemColorMode.Dark : SystemColorMode.Classic;

  /// <summary>
  /// Whether the application paints dark: <see cref="ColorMode"/> is <see cref="SystemColorMode.Dark"/>, or
  /// <see cref="SystemColorMode.System"/> on a dark desktop; never while the desktop runs high contrast.
  /// </summary>
  public static bool IsDarkModeEnabled
    => !SystemTheme.IsHighContrast && (ColorMode == SystemColorMode.Dark || (ColorMode == SystemColorMode.System && SystemColorMode == SystemColorMode.Dark));

  /// <summary>
  /// Chooses the application's light or dark look, before <see cref="Run(Form)"/> or while it runs, as WinForms'
  /// <c>Application.SetColorMode</c>: <see cref="SystemColorMode.System"/> sets <see cref="Theme"/> to
  /// <see langword="null"/>, the desktop's own look; <see cref="SystemColorMode.Classic"/> and
  /// <see cref="SystemColorMode.Dark"/> follow the desktop (<see cref="IsFollowingSystemTheme"/>) with the desktop's
  /// own theme on their side and <see cref="DefaultTheme"/> or <see cref="DarkTheme"/> on the other. A high-contrast
  /// desktop always wins. Assigning <see cref="Theme"/> afterwards takes over; <see cref="ColorMode"/> keeps the mode.
  /// </summary>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="systemColorMode"/> is not a defined mode.</exception>
  public static void SetColorMode(SystemColorMode systemColorMode) {
    switch (systemColorMode) {
      case SystemColorMode.Classic:
        FollowSystemTheme(static _ => null, static _ => DefaultTheme.Instance);
        break;
      case SystemColorMode.System:
        Theme = null;
        break;
      case SystemColorMode.Dark:
        FollowSystemTheme(static _ => DarkTheme.Instance, static _ => null);
        break;
      default:
        throw new ArgumentOutOfRangeException(nameof(systemColorMode), systemColorMode, null);
    }

    _colorMode = systemColorMode;
  }

  /// <summary>Test seam: forgets <see cref="SetColorMode"/> and stops following the desktop.</summary>
  internal static void ResetColorMode() {
    _colorMode = null;
    StopFollowingSystemTheme();
  }

  /// <summary>The font <see cref="SetDefaultFont"/> set, or <see langword="null"/> for the theme's.</summary>
  internal static Font? DefaultFontOverride => _defaultFont;

  /// <summary>
  /// Sets the font every control without one of its own (or a parent's) starts with, in place of the theme's, as
  /// WinForms' <c>Application.SetDefaultFont</c>; <see cref="Control.DefaultFont"/> answers it. Call it before the
  /// first form opens.
  /// </summary>
  /// <exception cref="InvalidOperationException">A form is already open.</exception>
  public static void SetDefaultFont(Font font) {
    if (OpenForms.Count > 0)
      throw new InvalidOperationException($"{nameof(SetDefaultFont)} must be called before the first IWin32Window object is created in the application.");

    _defaultFont = font;
  }

  /// <summary>Test seam: back to the theme's font.</summary>
  internal static void ResetDefaultFont() => _defaultFont = null;
}
