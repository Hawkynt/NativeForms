using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>System.Drawing.SystemFonts</c> read from the NativeForms theme: the application's
/// <see cref="Application.Theme"/> when one is set, otherwise the desktop's. The theme carries one user interface
/// font, the one every control draws with, so each role is that font, as the desktops NativeForms runs on use one
/// font for captions, menus, message boxes and icon titles.
/// </summary>
public static class SystemFonts {
  private static Font Theme => (Application.Theme ?? Application.SystemTheme).DefaultFont;

  /// <summary>The font of window captions: the theme's font.</summary>
  public static Font CaptionFont => Theme;

  /// <summary>The font of small (tool window) captions: the theme's font.</summary>
  public static Font SmallCaptionFont => Theme;

  /// <summary>The font of menus: the theme's font.</summary>
  public static Font MenuFont => Theme;

  /// <summary>The font of status bars: the theme's font.</summary>
  public static Font StatusFont => Theme;

  /// <summary>The font of message boxes: the theme's font.</summary>
  public static Font MessageBoxFont => Theme;

  /// <summary>The font of icon titles: the theme's font.</summary>
  public static Font IconTitleFont => Theme;

  /// <summary>The font of dialogs and controls: the theme's font.</summary>
  public static Font DefaultFont => Theme;

  /// <summary>The font of dialogs: the theme's font.</summary>
  public static Font DialogFont => Theme;

  /// <summary>The font of the property named <paramref name="systemFontName"/> (<c>"MenuFont"</c>, …), or <see langword="null"/> for any other name, as in GDI+.</summary>
  public static Font? GetFontByName(string systemFontName) => systemFontName switch {
    "CaptionFont" or "SmallCaptionFont" or "MenuFont" or "StatusFont" or "MessageBoxFont" or "IconTitleFont" or "DefaultFont" or "DialogFont" => Theme,
    _ => null,
  };
}
