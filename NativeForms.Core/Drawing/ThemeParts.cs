using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// The one place that decides whether owner-drawn chrome is handed to the platform's visual style
/// (<see cref="IGraphics.DrawThemePart"/>) or painted from <see cref="ITheme"/>.
/// </summary>
/// <remarks>
/// A platform part is drawn in the desktop's style, whatever <see cref="Application.Theme"/> says, so
/// under an application theme of its own a light part would carry a caption in the application's
/// colours. While such a theme is set the parts are declined and every caller paints its toolkit
/// rendering from the theme. With no application theme, or with the backend's own theme instance
/// assigned, the platform keeps drawing them.
/// </remarks>
public static class ThemeParts {
  /// <summary>
  /// Whether platform parts are in use: no application theme is set, or the one set is the desktop's
  /// own (<see cref="Application.SystemTheme"/>).
  /// </summary>
  public static bool AreEnabled => Application.Theme is not { } theme || ReferenceEquals(theme, Application.SystemTheme);

  /// <summary>
  /// Draws <paramref name="part"/> through <see cref="IGraphics.DrawThemePart"/> while platform parts
  /// are in use (<see cref="AreEnabled"/>); returns <see langword="false"/> — draw your own from the
  /// theme — when they are not, or when the surface cannot.
  /// </summary>
  public static bool TryDrawThemePart(this IGraphics g, ThemePart part, ThemePartState state, Rectangle bounds)
      => AreEnabled && g.DrawThemePart(part, state, bounds);
}
