using System.Drawing;
using System.Text;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
#if !NETFRAMEWORK // .NET Framework gets these aliases globally (build/NetFrameworkAliases.cs)
using Font = Hawkynt.NativeForms.Drawing.Font;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Theme resources (<c>*.nftheme</c>): a base plus stated differences, read and written without
/// reflection, validated, and switched at run time by following the desktop's light/dark setting.
/// </summary>
[TestFixture]
internal sealed class ThemeResourceTests {
  [TearDown]
  public void Reset() {
    Application.StopFollowingSystemTheme();
    Application.Theme = null;
  }

  private static Stream Utf8(string text) => new MemoryStream(Encoding.UTF8.GetBytes(text));

  [Test]
  public void Explicit_application_theme_controls_the_native_appearance_until_cleared_or_following_the_desktop() {
    var backend = new HeadlessBackend();
    Application.Theme = DarkTheme.Instance;
    backend.RunAction = () => {
      Assert.That(backend.DarkAppearance, Is.True);
      Application.Theme = DefaultTheme.Instance;
      Assert.That(backend.DarkAppearance, Is.False);
      Application.Theme = null;
      Assert.That(backend.DarkAppearance, Is.Null);
      Application.Theme = DarkTheme.Instance;
      Application.FollowSystemTheme(DefaultTheme.Instance, DarkTheme.Instance);
      Assert.That(backend.DarkAppearance, Is.Null, "Following must not pin the current system appearance.");
      backend.FireThemeChanged();
      Assert.That(backend.DarkAppearance, Is.Null);
      Application.Theme = DarkTheme.Instance;
      Assert.That(backend.DarkAppearance, Is.True);
    };
    Application.Run(new Form(), backend);
    Assert.That(backend.DarkAppearance, Is.Null, "Release the override when the application loop exits.");
  }

  private static readonly Func<ITheme, object>[] _entries = [
    t => t.WindowBackground, t => t.ControlBackground, t => t.ControlText, t => t.DisabledText,
    t => t.FieldBackground, t => t.Accent, t => t.SelectionBackground, t => t.SelectionText, t => t.Border,
    t => t.GridLine, t => t.HeaderBackground, t => t.HeaderText, t => t.IsHighContrast, t => t.DefaultFont,
    t => t.RowHeight, t => t.ScrollBarSize, t => t.DoubleClickTime, t => t.ButtonCornerRadius, t => t.CheckBoxSize,
  ];

  [TestCase("light")]
  [TestCase("dark")]
  [TestCase("highContrast")]
  public void A_theme_stating_only_the_accent_equals_its_base_everywhere_else(string basedOn) {
    var theme = ThemeResource.Load(Utf8($$"""{ "format": "nftheme", "version": 1, "basedOn": "{{basedOn}}", "colors": { "accent": "#FF8800" } }"""));
    var basis = ThemeResource.BaseTheme(ThemeResource.Parse($$"""{ "version": 1, "basedOn": "{{basedOn}}" }""").BasedOn);

    Assert.Multiple(() => {
      Assert.That(theme.Accent.ToArgb(), Is.EqualTo(unchecked((int)0xFFFF8800)));
      for (var i = 0; i < _entries.Length; ++i)
        if (i != 5)
          Assert.That(_entries[i](theme), Is.EqualTo(_entries[i](basis)), $"entry {i}");
    });
  }

  [Test]
  public void A_system_based_theme_starts_from_the_desktop_theme() {
    var desktop = new StubTheme { WindowBackground = Color.FromArgb(255, 1, 2, 3) };

    var theme = ThemeResource.Load(Utf8("""{ "version": 1, "colors": { "border": "#112233" } }"""), desktop);

    Assert.Multiple(() => {
      Assert.That(theme.WindowBackground, Is.EqualTo(desktop.WindowBackground));
      Assert.That(theme.Border.ToArgb(), Is.EqualTo(unchecked((int)0xFF112233)));
    });
  }

  [Test]
  public void Fonts_and_metrics_are_read() {
    var theme = ThemeResource.Load(Utf8("""
        // a comment, and trailing commas, are fine
        {
          "format": "nftheme", "version": 1, "basedOn": "light",
          "fonts": { "default": { "family": "Inter", "size": 10.5, "style": "bold italic" } },
          "metrics": { "rowHeight": 28, "scrollBarSize": 12, "buttonCornerRadius": 6, "checkBoxSize": 16, "doubleClickTime": 400, },
        }
        """));

    Assert.Multiple(() => {
      Assert.That(theme.DefaultFont, Is.EqualTo(new Font("Inter", 10.5f, FontStyle.Bold | FontStyle.Italic)));
      Assert.That(theme.RowHeight, Is.EqualTo(28));
      Assert.That(theme.ScrollBarSize, Is.EqualTo(12));
      Assert.That(theme.ButtonCornerRadius, Is.EqualTo(6));
      Assert.That(theme.CheckBoxSize, Is.EqualTo(16));
      Assert.That(theme.DoubleClickTime, Is.EqualTo(400));
    });
  }

  [TestCase("""{ "version": 1, "colors": { "accent": "#FF880080" } }""", "opaque")]
  [TestCase("""{ "version": 1, "colors": { "acent": "#FF8800" } }""", "acent")]
  [TestCase("""{ "version": 1, "colors": { "accent": "orange" } }""", "#RRGGBB")]
  [TestCase("""{ "version": 2 }""", "version 2")]
  [TestCase("""{ "format": "css", "version": 1 }""", "format")]
  [TestCase("""{ "basedOn": "light" }""", "no version")]
  [TestCase("""{ "version": 1, "basedOn": "sepia" }""", "sepia")]
  [TestCase("""{ "version": 1, "metrics": { "rowHeight": 0 } }""", "rowHeight")]
  [TestCase("""{ "version": 1, "colors": { "accent": "#FF8800" """, "")]
  public void Invalid_documents_are_refused_with_a_reason(string json, string reason) {
    var error = Assert.Throws<FormatException>(() => ThemeResource.Parse(json));

    Assert.That(error!.Message, Does.Contain(reason));
  }

  [Test]
  public void Translucent_colours_are_refused_in_code_too()
      => Assert.Throws<ArgumentException>(() => new ThemeResource { Accent = Color.FromArgb(128, 255, 0, 0) });

  [Test]
  public void Save_writes_only_the_differences_and_reads_back_equal() {
    var original = new ThemeResource {
      Name = "Harbour",
      BasedOn = ThemeBase.Dark,
      Accent = Color.FromArgb(255, 0x0A, 0x84, 0xFF),
      DefaultFont = new Font("Inter", 9.5f, FontStyle.Bold),
      RowHeight = 24,
    };

    var json = original.ToJson();
    var copy = ThemeResource.Parse(json);

    Assert.Multiple(() => {
      Assert.That(json, Does.Contain("\"accent\": \"#0A84FF\"").And.Not.Contain("controlText"));
      Assert.That(copy.Name, Is.EqualTo("Harbour"));
      Assert.That(copy.BasedOn, Is.EqualTo(ThemeBase.Dark));
      Assert.That(copy.Accent, Is.EqualTo(original.Accent));
      Assert.That(copy.DefaultFont, Is.EqualTo(original.DefaultFont));
      Assert.That(copy.RowHeight, Is.EqualTo(24));
      Assert.That(copy.ScrollBarSize, Is.Null);
    });
  }

  [Test]
  public void FromTheme_states_only_what_differs_from_the_base() {
    var theme = new StubTheme { Accent = Color.FromArgb(255, 9, 9, 9) };

    var resource = ThemeResource.FromTheme(theme, ThemeBase.Light);

    Assert.Multiple(() => {
      Assert.That(resource.Accent, Is.EqualTo(Color.FromArgb(255, 9, 9, 9)));
      Assert.That(resource.ControlText, Is.Null);
      Assert.That(resource.DefaultFont, Is.Null);
    });
  }

  private static (HeadlessBackend Backend, Label Painted) RunWithFollow(ITheme desktop, ThemeResource light, ThemeResource dark) {
    Application.FollowSystemTheme(light, dark);
    var backend = new HeadlessBackend { Theme = desktop };
    var form = new Form();
    var label = new Label { Text = "x" };
    form.Controls.Add(label);
    Application.Run(form, backend);
    return (backend, label);
  }

  private static readonly ThemeResource _light = ThemeResource.Parse("""{ "version": 1, "basedOn": "light", "colors": { "accent": "#111111" } }""");
  private static readonly ThemeResource _dark = ThemeResource.Parse("""{ "version": 1, "basedOn": "dark", "colors": { "accent": "#EEEEEE" } }""");

  [Test]
  public void Following_the_desktop_applies_the_dark_resource_when_the_desktop_switches_to_dark() {
    var (backend, _) = RunWithFollow(DefaultTheme.Instance, _light, _dark);
    Assert.That(Application.Theme!.Accent.ToArgb(), Is.EqualTo(unchecked((int)0xFF111111)), "light desktop, light resource");
    var changes = 0;
    Application.ThemeChanged += Count;
    void Count(object? s, EventArgs e) => ++changes;

    try {
      backend.Theme = DarkTheme.Instance;
      backend.FireThemeChanged();
    } finally {
      Application.ThemeChanged -= Count;
    }

    Assert.Multiple(() => {
      Assert.That(Application.Theme!.Accent.ToArgb(), Is.EqualTo(unchecked((int)0xFFEEEEEE)), "dark resource");
      Assert.That(Application.Theme.WindowBackground, Is.EqualTo(DarkTheme.Instance.WindowBackground));
      Assert.That(changes, Is.EqualTo(1), "announced once, so realized controls repaint without a restart");
      Assert.That(Application.IsFollowingSystemTheme);
    });
  }

  [Test]
  public void A_high_contrast_desktop_always_wins() {
    var (backend, _) = RunWithFollow(DefaultTheme.Instance, _light, _dark);

    backend.Theme = new StubTheme { IsHighContrast = true };
    backend.FireThemeChanged();

    Assert.That(Application.Theme, Is.Null, "the desktop's own high-contrast theme paints");
  }

  [Test]
  public void Assigning_a_theme_stops_following() {
    var (backend, _) = RunWithFollow(DefaultTheme.Instance, _light, _dark);
    var mine = new StubTheme();

    Application.Theme = mine;
    backend.Theme = DarkTheme.Instance;
    backend.FireThemeChanged();

    Assert.Multiple(() => {
      Assert.That(Application.IsFollowingSystemTheme, Is.False);
      Assert.That(Application.Theme, Is.SameAs(mine));
    });
  }

  [Test]
  public void A_realized_control_adopts_the_followed_theme() {
    var (backend, label) = RunWithFollow(DefaultTheme.Instance, _light, _dark);

    backend.Theme = DarkTheme.Instance;
    backend.FireThemeChanged();

    Assert.That(Application.ThemeFor(backend).Accent.ToArgb(), Is.EqualTo(unchecked((int)0xFFEEEEEE)));
  }

  [Test]
  public void The_dark_check_reads_the_window_background() {
    Assert.Multiple(() => {
      Assert.That(Application.IsDark(DarkTheme.Instance.WindowBackground));
      Assert.That(Application.IsDark(DefaultTheme.Instance.WindowBackground), Is.False);
    });
  }

  [TestCase("harbour-light.nftheme", ThemeBase.Light)]
  [TestCase("harbour-dark.nftheme", ThemeBase.Dark)]
  public void The_demo_theme_resources_are_valid(string file, ThemeBase basedOn) {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;
    Assume.That(root, Is.Not.Null, "run from the source tree");

    using var stream = File.OpenRead(Path.Combine(root!.FullName, "NativeForms.Demo", "Themes", file));
    var resource = ThemeResource.Read(stream);

    Assert.That(resource.BasedOn, Is.EqualTo(basedOn));
  }
}
