using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer;

/// <summary>
/// Puts <see cref="DesignerSettings"/> into effect: the chrome theme through <see cref="Application.Theme"/>
/// (switched at run time, no restart), and the form preview's theme for the design surface. On a
/// high-contrast desktop the designer always uses the desktop's own theme; its custom themes are off.
/// </summary>
/// <param name="settings">The settings to put into effect.</param>
/// <param name="desktop">Reads the desktop's theme; <see cref="Application.SystemTheme"/> by default.</param>
internal sealed class DesignerAppearance(DesignerSettings settings, Func<ITheme>? desktop = null) {
  private readonly Func<ITheme> _desktop = desktop ?? (static () => Application.SystemTheme);

  /// <summary>The accent colours the View menu offers besides the desktop's.</summary>
  public static IReadOnlyList<(string Name, Color Color)> Accents { get; } = [
    ("Blue", Color.FromArgb(0x00, 0x67, 0xC0)),
    ("Teal", Color.FromArgb(0x03, 0x83, 0x87)),
    ("Green", Color.FromArgb(0x10, 0x7C, 0x10)),
    ("Purple", Color.FromArgb(0x88, 0x17, 0x98)),
    ("Orange", Color.FromArgb(0xCA, 0x50, 0x10)),
    ("Red", Color.FromArgb(0xC4, 0x2B, 0x1C)),
  ];

  /// <summary>The settings put into effect.</summary>
  public DesignerSettings Settings { get; } = settings ?? throw new ArgumentNullException(nameof(settings));

  /// <summary>Whether the desktop runs high contrast, which turns the designer's own themes off.</summary>
  public bool IsHighContrast => _desktop().IsHighContrast;

  /// <summary>The desktop's theme, as the backend reports it now.</summary>
  public ITheme DesktopTheme => _desktop();

  /// <summary>Sets <see cref="Application.Theme"/> from the settings: following the desktop for System, else the chosen theme; the desktop's own on high contrast.</summary>
  public void Apply() {
    var desktop = _desktop();
    var accent = this.Settings.Accent;
    switch (this.Settings.Theme) {
      case DesignerThemeChoice.System:
        Application.FollowSystemTheme(DesignerTheme.Light(desktop, accent), DesignerTheme.Dark(desktop, accent));
        break;
      case var _ when desktop.IsHighContrast:
        Application.Theme = null;
        break;
      case DesignerThemeChoice.Light:
        Application.Theme = DesignerTheme.Light(desktop, accent);
        break;
      default:
        Application.Theme = DesignerTheme.Dark(desktop, accent);
        break;
    }
  }

  /// <summary>
  /// The theme the design surface shows the form in: for System the desktop's (the theme the app will run
  /// in, whatever the designer chrome uses), else the toolkit's own light or dark theme.
  /// </summary>
  public ITheme FormTheme => this.Settings.FormPreview switch {
    DesignerThemeChoice.Light => DefaultTheme.Instance,
    DesignerThemeChoice.Dark => DarkTheme.Instance,
    _ => _desktop(),
  };
}
