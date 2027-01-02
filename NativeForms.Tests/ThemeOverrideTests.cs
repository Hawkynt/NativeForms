using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.ThemeOverride"/>: a theme for one subtree, in place of the application's and the
/// desktop's (#201), so a designer can preview a form in dark while its own chrome stays light.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ThemeOverrideTests {
  private static readonly Color _lime = Color.FromArgb(0xFF, 0x00, 0xFF, 0x00);
  private static readonly Color _red = Color.FromArgb(0xFF, 0xFF, 0x00, 0x00);
  private static readonly Color _blue = Color.FromArgb(0xFF, 0x00, 0x00, 0xFF);
  private static readonly Color _field = Color.FromArgb(0xFF, 0x1F, 0x1F, 0x1F);
  private static readonly Color _text = Color.FromArgb(0xFF, 0xF0, 0xF0, 0xF0);

  [TearDown]
  public void Restore() => Application.Theme = null;

  private static CheckBox Check(int width = 120) => new() { Text = "x", Bounds = new(0, 0, width, 20), Checked = true, UseNativeWidget = false };

  /// <summary>Realizes a form holding <paramref name="panel"/> with one check box inside, and one check box outside it.</summary>
  private static (HeadlessCanvasPeer Inside, HeadlessCanvasPeer Outside, HeadlessBackend Backend) Realize(Panel panel, ITheme? backendTheme = null) {
    var inside = Check(InsideWidth);
    var outside = Check(OutsideWidth);
    panel.Bounds = new(0, 40, 200, 100);
    panel.Controls.Add(inside);
    var backend = new HeadlessBackend();
    if (backendTheme is not null)
      backend.Theme = backendTheme;

    var form = new Form();
    form.Controls.Add(outside);
    form.Controls.Add(panel);
    Application.Run(form, backend);
    return (CanvasOf(backend, InsideWidth), CanvasOf(backend, OutsideWidth), backend);
  }

  private const int InsideWidth = 110;
  private const int OutsideWidth = 120;

  /// <summary>The latest canvas of the given width: the check boxes are told apart by their widths.</summary>
  private static HeadlessCanvasPeer CanvasOf(HeadlessBackend backend, int width)
    => backend.Created.OfType<HeadlessCanvasPeer>().Last(c => c.Bounds.Width == width && !c.Disposed);

  private static bool PaintsAccent(HeadlessCanvasPeer canvas, Color accent)
    => canvas.RaisePaint().Operations.Exists(o => o.StartsWith($"rect #{accent.A:X2}{accent.R:X2}{accent.G:X2}{accent.B:X2}"));

  [Test]
  public void Given_An_override_set_before_realization_Then_only_its_subtree_paints_with_it() {
    var (inside, outside, _) = Realize(new Panel { ThemeOverride = new StubTheme { Accent = _lime } }, new StubTheme { Accent = _red });

    Assert.Multiple(() => {
      Assert.That(PaintsAccent(inside, _lime), Is.True, "inside the override");
      Assert.That(PaintsAccent(outside, _red), Is.True, "outside keeps the desktop theme");
    });
  }

  [Test]
  public void Given_A_realized_subtree_When_the_override_is_set_and_cleared_Then_it_repaints_each_time() {
    var panel = new Panel();
    var (inside, outside, _) = Realize(panel, new StubTheme { Accent = _red });
    var before = inside.InvalidateCount;

    panel.ThemeOverride = new StubTheme { Accent = _lime };
    Assert.Multiple(() => {
      Assert.That(inside.InvalidateCount, Is.GreaterThan(before));
      Assert.That(PaintsAccent(inside, _lime), Is.True);
      Assert.That(PaintsAccent(outside, _red), Is.True);
    });

    panel.ThemeOverride = null;
    Assert.That(PaintsAccent(inside, _red), Is.True, "back to the ambient theme");
  }

  [Test]
  public void Given_An_application_theme_Then_the_override_still_wins_inside_and_the_application_theme_outside() {
    Application.Theme = new StubTheme { Accent = _blue };
    var (inside, outside, _) = Realize(new Panel { ThemeOverride = new StubTheme { Accent = _lime } });

    Assert.Multiple(() => {
      Assert.That(PaintsAccent(inside, _lime), Is.True);
      Assert.That(PaintsAccent(outside, _blue), Is.True);
    });
  }

  [Test]
  public void Given_Nested_overrides_Then_the_nearest_one_applies() {
    var inner = new Panel { ThemeOverride = new StubTheme { Accent = _lime }, Bounds = new(0, 0, 150, 60) };
    var outer = new Panel { ThemeOverride = new StubTheme { Accent = _blue } };
    outer.Controls.Add(inner);
    var check = Check();
    inner.Controls.Add(check);

    Assert.Multiple(() => {
      Assert.That(check.InheritedThemeOverride, Is.SameAs(inner.ThemeOverride));
      Assert.That(outer.InheritedThemeOverride, Is.SameAs(outer.ThemeOverride));
      Assert.That(new Panel().InheritedThemeOverride, Is.Null);
    });
  }

  [Test]
  public void Given_An_override_Then_unset_colours_resolve_against_it() {
    var panel = new Panel { ThemeOverride = new StubTheme { ControlText = _text, ControlBackground = _field } };
    var label = new Label();
    panel.Controls.Add(label);

    Assert.Multiple(() => {
      Assert.That(label.ForeColor, Is.EqualTo(_text));
      Assert.That(label.BackColor, Is.EqualTo(_field));
    });
  }

  [Test]
  public void Given_An_override_Then_native_widgets_inside_take_its_colours() {
    var panel = new Panel { ThemeOverride = new StubTheme { FieldBackground = _field, ControlText = _text }, Bounds = new(0, 0, 200, 100) };
    panel.Controls.Add(new TextBox());
    var form = new Form();
    form.Controls.Add(panel);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);

    var peer = backend.Created.OfType<HeadlessTextBoxPeer>().Single();
    Assert.Multiple(() => {
      Assert.That(peer.BackColor, Is.EqualTo(_field));
      Assert.That(peer.ForeColor, Is.EqualTo(_text));
    });
  }

  [Test]
  public void Given_A_realized_control_When_it_moves_under_an_override_Then_it_adopts_it() {
    var panel = new Panel { ThemeOverride = new StubTheme { Accent = _lime } };
    var outsideCheck = Check(OutsideWidth);
    var insideCheck = Check(InsideWidth);
    panel.Bounds = new(0, 40, 200, 100);
    panel.Controls.Add(insideCheck);
    var form = new Form();
    form.Controls.Add(outsideCheck);
    form.Controls.Add(panel);
    var backend = new HeadlessBackend { Theme = new StubTheme { Accent = _red } };
    Application.Run(form, backend);
    Assert.That(PaintsAccent(CanvasOf(backend, OutsideWidth), _red), Is.True);

    form.Controls.Remove(outsideCheck);
    panel.Controls.Add(outsideCheck);

    Assert.That(PaintsAccent(CanvasOf(backend, OutsideWidth), _lime), Is.True);
  }

  [Test]
  public void Given_No_loop_Then_the_system_theme_is_the_default_one()
    => Assert.That(Application.SystemTheme, Is.SameAs(DefaultTheme.Instance));

  [Test]
  public void Given_A_running_loop_Then_the_system_theme_is_the_backends_even_with_an_application_theme() {
    var desktop = new StubTheme { Accent = _red };
    var backend = new HeadlessBackend { Theme = desktop };
    ITheme? seen = null;
    var raised = 0;
    void Count(object? sender, EventArgs e) => ++raised;
    Application.SystemThemeChanged += Count;
    try {
      backend.RunAction = () => {
        Application.Theme = new StubTheme { Accent = _lime };
        seen = Application.SystemTheme;
        backend.FireThemeChanged();
      };
      Application.Run(new Form(), backend);
      backend.FireThemeChanged();
    } finally {
      Application.SystemThemeChanged -= Count;
    }

    Assert.Multiple(() => {
      Assert.That(seen, Is.SameAs(desktop));
      Assert.That(raised, Is.EqualTo(1), "raised while the loop runs, not after it ended");
    });
  }
}
