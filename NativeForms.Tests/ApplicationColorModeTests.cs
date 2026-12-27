using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// WinForms' color mode and default font on <see cref="Application"/> (#769): <c>SetColorMode</c> picks the light or
/// dark look over the desktop's, <c>SystemColorMode</c> and <c>IsDarkModeEnabled</c> report it, <c>SetDefaultFont</c>
/// changes the font every control starts with.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ApplicationColorModeTests {
  [TearDown]
  public void Reset() {
    Application.ResetColorMode();
    Application.Theme = null;
    Application.ResetDefaultFont();
  }

  /// <summary>Runs an empty form on a backend with the given desktop theme and reports the theme the application took.</summary>
  private static (ITheme? Theme, bool DarkEnabled, SystemColorMode System) RunOn(ITheme desktop, Action? inside = null) {
    var backend = new HeadlessBackend { Theme = desktop };
    (ITheme? Theme, bool DarkEnabled, SystemColorMode System) seen = default;
    var form = new Form();
    backend.RunAction = () => {
      inside?.Invoke();
      seen = (Application.Theme, Application.IsDarkModeEnabled, Application.SystemColorMode);
      form.Close();
    };
    Application.Run(form, backend);
    return seen;
  }

  [Test]
  public void The_mode_is_Classic_until_set() => Assert.Multiple(() => {
    Assert.That(Application.ColorMode, Is.EqualTo(SystemColorMode.Classic));
    Assert.That((int)SystemColorMode.Classic, Is.EqualTo(0));
    Assert.That((int)SystemColorMode.System, Is.EqualTo(1));
    Assert.That((int)SystemColorMode.Dark, Is.EqualTo(2));
  });

  [Test]
  public void An_undefined_mode_throws()
    => Assert.That(() => Application.SetColorMode((SystemColorMode)7), Throws.TypeOf<ArgumentOutOfRangeException>());

  [Test]
  public void Dark_on_a_light_desktop_paints_with_the_dark_theme() {
    Application.SetColorMode(SystemColorMode.Dark);
    var (theme, dark, system) = RunOn(DefaultTheme.Instance);

    Assert.Multiple(() => {
      Assert.That(Application.ColorMode, Is.EqualTo(SystemColorMode.Dark));
      Assert.That(theme, Is.SameAs(DarkTheme.Instance));
      Assert.That(dark, Is.True);
      Assert.That(system, Is.EqualTo(SystemColorMode.Classic));
    });
  }

  [Test]
  public void Dark_on_a_dark_desktop_keeps_the_desktops_own_look() {
    Application.SetColorMode(SystemColorMode.Dark);
    var (theme, dark, system) = RunOn(DarkTheme.Instance);

    Assert.Multiple(() => {
      Assert.That(theme, Is.Null);
      Assert.That(dark, Is.True);
      Assert.That(system, Is.EqualTo(SystemColorMode.Dark));
    });
  }

  [Test]
  public void Classic_on_a_dark_desktop_paints_with_the_light_theme() {
    Application.SetColorMode(SystemColorMode.Classic);
    var (theme, dark, _) = RunOn(DarkTheme.Instance);

    Assert.Multiple(() => {
      Assert.That(theme, Is.SameAs(DefaultTheme.Instance));
      Assert.That(dark, Is.False);
    });
  }

  [Test]
  public void Classic_on_a_light_desktop_keeps_the_desktops_own_look() {
    Application.SetColorMode(SystemColorMode.Classic);
    var (theme, _, _) = RunOn(DefaultTheme.Instance);

    Assert.That(theme, Is.Null);
  }

  [Test]
  public void System_follows_the_desktop() {
    Application.SetColorMode(SystemColorMode.Dark);
    Application.SetColorMode(SystemColorMode.System);
    var (theme, dark, _) = RunOn(DarkTheme.Instance);

    Assert.Multiple(() => {
      Assert.That(Application.IsFollowingSystemTheme, Is.False);
      Assert.That(theme, Is.Null);
      Assert.That(dark, Is.True, "a dark desktop under System");
    });
  }

  [Test]
  public void A_high_contrast_desktop_wins_over_Dark() {
    Application.SetColorMode(SystemColorMode.Dark);
    var (theme, dark, _) = RunOn(HighContrastTheme.Instance);

    Assert.Multiple(() => {
      Assert.That(theme, Is.Null);
      Assert.That(dark, Is.False);
    });
  }

  [Test]
  public void Setting_the_mode_while_running_switches_the_theme() {
    var (theme, dark, _) = RunOn(DefaultTheme.Instance, () => Application.SetColorMode(SystemColorMode.Dark));

    Assert.Multiple(() => {
      Assert.That(theme, Is.SameAs(DarkTheme.Instance));
      Assert.That(dark, Is.True);
    });
  }

  [Test]
  public void SetDefaultFont_is_the_font_every_control_starts_with() {
    // Forms an earlier test left open on a headless loop would count as open windows.
    foreach (var open in Application.OpenForms.ToArray())
      open.Close();
    Assume.That(Application.OpenForms, Is.Empty);

    var font = new Font("Serif", 13f);
    Application.SetDefaultFont(font);

    Assert.Multiple(() => {
      Assert.That(Control.DefaultFont, Is.EqualTo(font));
      Assert.That(new Button().Font, Is.EqualTo(font));
      Assert.That(new Button { Font = new Font("Mono", 9f) }.Font, Is.EqualTo(new Font("Mono", 9f)), "a font of its own still wins");
    });
  }

  [Test]
  public void SetDefaultFont_throws_once_a_window_is_open() {
    var backend = new HeadlessBackend();
    Exception? thrown = null;
    var form = new Form();
    backend.RunAction = () => {
      thrown = Assert.Catch(() => Application.SetDefaultFont(new Font("Serif", 13f)));
      form.Close();
    };
    Application.Run(form, backend);

    Assert.That(thrown, Is.TypeOf<InvalidOperationException>());
  }
}
