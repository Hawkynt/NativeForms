using System.Drawing;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#201: the designer's themes, the switcher, the persisted settings and the form preview.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class DesignerThemeTests {
  private sealed class Prompts : IDesignerPrompts {
    public SaveChoice AskSaveChanges(string documentName) => SaveChoice.Cancel;
    public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) => false;
    public string? AskOpenFile() => null;
    public NewFormRequest? AskNewForm(string folder, string namespaceName) => null;
    public string? AskSaveAsFile(string current) => null;
    public void ShowError(string message) { }
  }

  [TearDown]
  public void Restore() {
    Application.StopFollowingSystemTheme();
    Application.Theme = null;
  }

  private static DesignerWindow Window(DesignerSettings? settings = null, string? path = null, ITheme? desktop = null)
    => new(new Prompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false, settings, path, desktop is null ? null : () => desktop);

  /// <summary>The nearest theme override up the parent chain, as the control paints with it.</summary>
  private static ITheme? Inherited(Control control) {
    for (Control? c = control; c is not null; c = c.Parent)
      if (c.ThemeOverride is { } theme)
        return theme;

    return null;
  }

  private static IEnumerable<ToolStripMenuItem> Items(ToolStripMenuItem menu) => menu.DropDownItems.OfType<ToolStripMenuItem>();

  #region Acceptance

  [Test]
  public void Given_DarkSelected_Then_TheApplicationThemeIsTheDesignersDarkOneWithoutARestart() {
    var window = Window();
    var changed = 0;
    void Count(object? sender, EventArgs e) => ++changed;
    Application.ThemeChanged += Count;
    try {
      window.SetTheme(DesignerThemeChoice.Dark);
    } finally {
      Application.ThemeChanged -= Count;
    }

    Assert.Multiple(() => {
      Assert.That(Application.Theme, Is.InstanceOf<DesignerTheme>().With.Property(nameof(DesignerTheme.IsDark)).True);
      Assert.That(Application.IsFollowingSystemTheme, Is.False);
      Assert.That(changed, Is.GreaterThanOrEqualTo(1), "realized controls repaint on ThemeChanged");
      Assert.That(Items(window.ThemeMenu).Single(i => i.Checked).Text, Is.EqualTo("&Dark"));
    });
  }

  [Test]
  public void Given_AHighContrastDesktop_Then_TheDesignerUsesTheDesktopThemeAndItsOwnThemesAreOff() {
    var window = Window(new DesignerSettings { Theme = DesignerThemeChoice.Dark }, desktop: HighContrastTheme.Instance);
    window.SetTheme(DesignerThemeChoice.Dark);

    Assert.Multiple(() => {
      Assert.That(Application.Theme, Is.Null, "the desktop's high-contrast theme paints");
      Assert.That(window.ThemeMenu.Enabled, Is.False);
      Assert.That(window.AccentMenu.Enabled, Is.False);
      Assert.That(window.ThemeMenu.ToolTipText, Does.Contain("High contrast"));
      Assert.That(window.PreviewMenu.Enabled, Is.True, "the form can still be previewed");
    });
  }

  [Test]
  public void Given_ThePreviewToggleOnDark_Then_OnlyTheDesignSurfaceChanges() {
    using var scratch = new ScratchFolder();
    var window = Window();
    Assert.That(window.Open(scratch.MainForm()), Is.True);
    window.SetTheme(DesignerThemeChoice.Light);
    var chrome = Application.Theme;

    window.SetFormPreview(DesignerThemeChoice.Dark);

    var view = window.SurfaceView!;
    Assert.Multiple(() => {
      Assert.That(view.FormTheme, Is.SameAs(DarkTheme.Instance));
      Assert.That(window.Surface!.Scene.Root.ThemeOverride, Is.SameAs(DarkTheme.Instance), "the form inherits the preview");
      Assert.That(Inherited(window.Surface.Scene.Find("okButton")!), Is.SameAs(DarkTheme.Instance));
      Assert.That(Application.Theme, Is.SameAs(chrome), "the chrome keeps its theme");
      Assert.That(Inherited(window.Toolbox), Is.Null);
      Assert.That(Inherited(view), Is.Null, "the surface's own background stays chrome");
    });

    window.SetFormPreview(DesignerThemeChoice.System);
    Assert.That(window.Surface!.Scene.Root.ThemeOverride, Is.SameAs(DefaultTheme.Instance), "System previews in the desktop's theme");
  }

  #endregion

  [Test]
  public void Given_SystemSelected_Then_TheThemeFollowsTheDesktopWithTheDesignersPair() {
    var window = Window();
    window.SetTheme(DesignerThemeChoice.System);

    Assert.Multiple(() => {
      Assert.That(Application.IsFollowingSystemTheme, Is.True);
      Assert.That(Application.Theme, Is.InstanceOf<DesignerTheme>().With.Property(nameof(DesignerTheme.IsDark)).False, "a light desktop");
    });
  }

  [Test]
  public void Given_AChosenAccent_Then_TheThemeUsesItAndTheMenuChecksIt() {
    var window = Window();
    var (name, color) = DesignerAppearance.Accents[2];
    window.SetTheme(DesignerThemeChoice.Light);
    window.SetAccent(color);

    Assert.Multiple(() => {
      Assert.That(Application.Theme!.Accent.ToArgb(), Is.EqualTo(color.ToArgb()));
      Assert.That(Items(window.AccentMenu).Single(i => i.Checked).Text, Is.EqualTo(name));
    });

    window.SetAccent(null);
    Assert.Multiple(() => {
      Assert.That(Application.Theme!.Accent.ToArgb(), Is.EqualTo(DefaultTheme.Instance.Accent.ToArgb()), "the desktop's accent");
      Assert.That(Items(window.AccentMenu).Single(i => i.Checked).Text, Is.EqualTo("&System"));
    });
  }

  [Test]
  public void Given_AChangedSetting_Then_ItIsSavedAndANewWindowStartsWithIt() {
    using var scratch = new ScratchFolder();
    var path = scratch.File("settings/settings.json");
    var window = Window(DesignerSettings.Load(path), path);
    window.SetTheme(DesignerThemeChoice.Dark);
    window.SetAccent(DesignerAppearance.Accents[0].Color);
    window.SetFormPreview(DesignerThemeChoice.Light);

    var reloaded = DesignerSettings.Load(path);
    Assert.Multiple(() => {
      Assert.That(reloaded.Theme, Is.EqualTo(DesignerThemeChoice.Dark));
      Assert.That(reloaded.Accent?.ToArgb(), Is.EqualTo(DesignerAppearance.Accents[0].Color.ToArgb()));
      Assert.That(reloaded.FormPreview, Is.EqualTo(DesignerThemeChoice.Light));
      Assert.That(Items(Window(reloaded).ThemeMenu).Single(i => i.Checked).Text, Is.EqualTo("&Dark"));
    });
  }

  [TestCase(null)]
  [TestCase("")]
  [TestCase("not json")]
  [TestCase("[1, 2]")]
  [TestCase("""{ "theme": "purple", "accent": "#12", "formPreview": 3 }""")]
  public void Given_AMissingOrBadSettingsFile_Then_TheDefaultsApply(string? text) {
    using var scratch = new ScratchFolder();
    var path = scratch.File("settings.json");
    if (text is not null)
      File.WriteAllText(path, text);

    var settings = DesignerSettings.Load(path);
    Assert.Multiple(() => {
      Assert.That(settings.Theme, Is.EqualTo(DesignerThemeChoice.System));
      Assert.That(settings.Accent, Is.Null);
      Assert.That(settings.FormPreview, Is.EqualTo(DesignerThemeChoice.System));
    });
  }

  [Test]
  public void Given_TheSettingsVariable_Then_TheDefaultPathFollowsIt() {
    var old = Environment.GetEnvironmentVariable(DesignerSettings.PathVariable);
    try {
      Environment.SetEnvironmentVariable(DesignerSettings.PathVariable, "/somewhere/settings.json");
      Assert.That(DesignerSettings.DefaultPath, Is.EqualTo("/somewhere/settings.json"));
      Environment.SetEnvironmentVariable(DesignerSettings.PathVariable, null);
      Assert.That(DesignerSettings.DefaultPath, Does.EndWith(Path.Combine("NativeForms", "Designer", "settings.json")));
    } finally {
      Environment.SetEnvironmentVariable(DesignerSettings.PathVariable, old);
    }
  }

  [Test]
  public void Given_TheDesignersThemes_Then_TheyTakeTheDesktopsMetricsAndAreRounded() {
    var desktop = HighContrastTheme.Instance;
    var light = DesignerTheme.Light(desktop);
    var dark = DesignerTheme.Dark(desktop);
    Assert.Multiple(() => {
      foreach (ITheme theme in (ITheme[])[light, dark]) {
        Assert.That((theme.DefaultFont.Family, theme.DefaultFont.SizeInPoints), Is.EqualTo((desktop.DefaultFont.Family, desktop.DefaultFont.SizeInPoints)));
        Assert.That(theme.RowHeight, Is.EqualTo(desktop.RowHeight));
        Assert.That(theme.ScrollBarSize, Is.EqualTo(desktop.ScrollBarSize));
        Assert.That(theme.DoubleClickTime, Is.EqualTo(desktop.DoubleClickTime));
        Assert.That(theme.ButtonCornerRadius, Is.GreaterThan(0));
        Assert.That(theme.IsHighContrast, Is.False);
      }
    });
  }

  [Test]
  public void Given_EveryAccentOnEitherTheme_Then_TextAndSelectionStayReadable() {
    Color?[] accents = [null, .. DesignerAppearance.Accents.Select(a => (Color?)a.Color)];
    Assert.Multiple(() => {
      foreach (var accent in accents)
        foreach (var theme in (DesignerTheme[])[DesignerTheme.Light(DefaultTheme.Instance, accent), DesignerTheme.Dark(DarkTheme.Instance, accent)]) {
          var label = $"{(theme.IsDark ? "dark" : "light")} {accent}";
          Assert.That(DesignerTheme.Contrast(theme.ControlText, theme.WindowBackground), Is.GreaterThanOrEqualTo(4.5), label);
          Assert.That(DesignerTheme.Contrast(theme.ControlText, theme.FieldBackground), Is.GreaterThanOrEqualTo(4.5), label);
          Assert.That(DesignerTheme.Contrast(theme.SelectionText, theme.SelectionBackground), Is.GreaterThanOrEqualTo(4.5), label + " selection");
          Assert.That(DesignerTheme.Contrast(theme.DisabledText, theme.WindowBackground), Is.GreaterThanOrEqualTo(3), label + " disabled");
        }
    });
  }

  [TestCase("#0067C0", 0x0067C0)]
  [TestCase("#0067c0", 0x0067C0)]
  [TestCase("0067C0", null)]
  [TestCase("#GG0000", null)]
  public void Given_AnAccentText_Then_ItParsesAsRgb(string text, int? rgb)
    => Assert.That(DesignerSettings.ParseColor(text)?.ToArgb() & 0xFFFFFF, Is.EqualTo(rgb));
}
