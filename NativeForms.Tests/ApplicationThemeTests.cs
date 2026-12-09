using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Application.Theme"/>: an application-supplied theme replaces the backend's for every
/// owner-drawn control, travels the same change path a desktop theme change does, and steps aside
/// again when cleared (#121).
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ApplicationThemeTests {
  private static readonly Color _lime = Color.FromArgb(0xFF, 0x00, 0xFF, 0x00);
  private static readonly Color _red = Color.FromArgb(0xFF, 0xFF, 0x00, 0x00);

  [TearDown]
  public void Restore() => Application.Theme = null;

  /// <summary>Realizes a checked check box (its box border paints in the accent) on a fresh form.</summary>
  private static (CheckBox Check, HeadlessCanvasPeer Canvas, HeadlessBackend Backend) Realize() {
    var check = new CheckBox { Text = "Follow", Bounds = new(0, 0, 120, 20), Checked = true, UseNativeWidget = false };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(check);
    Application.Run(form, backend);
    return (check, backend.Created.OfType<HeadlessCanvasPeer>().Single(), backend);
  }

  private static bool PaintsAccent(HeadlessCanvasPeer canvas, Color accent) {
    var prefix = $"rect #{accent.A:X2}{accent.R:X2}{accent.G:X2}{accent.B:X2}";
    return canvas.RaisePaint().Operations.Exists(o => o.StartsWith(prefix));
  }

  [Test]
  public void Default_is_null_so_the_backend_theme_applies() {
    // Given no application theme
    Assert.That(Application.Theme, Is.Null);

    // When a control realizes on a backend with its own accent
    var check = new CheckBox { Checked = true, Bounds = new(0, 0, 120, 20), UseNativeWidget = false };
    var backend = new HeadlessBackend { Theme = new StubTheme { Accent = _red } };
    var form = new Form();
    form.Controls.Add(check);
    Application.Run(form, backend);

    // Then it paints with the backend's theme, unchanged behaviour
    Assert.That(PaintsAccent(backend.Created.OfType<HeadlessCanvasPeer>().Single(), _red), Is.True);
  }

  [Test]
  public void Setting_a_custom_theme_repaints_with_its_colours_and_raises_ThemeChanged_once() {
    // Given a realized owner-drawn control
    var (_, canvas, _) = Realize();
    var raised = 0;
    void Count(object? sender, EventArgs e) => ++raised;
    Application.ThemeChanged += Count;
    var before = canvas.InvalidateCount;

    try {
      // When the application supplies its own theme
      Application.Theme = new StubTheme { Accent = _lime };
    } finally {
      Application.ThemeChanged -= Count;
    }

    // Then the next paint uses its colours, a repaint was requested and the event fired once
    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(canvas.InvalidateCount, Is.GreaterThan(before));
      Assert.That(PaintsAccent(canvas, _lime), Is.True, "the application accent must be painted");
    });
  }

  [Test]
  public void A_theme_set_before_realization_applies_from_the_first_paint() {
    Application.Theme = new StubTheme { Accent = _lime };

    var (_, canvas, _) = Realize();

    Assert.That(PaintsAccent(canvas, _lime), Is.True);
  }

  [Test]
  public void Clearing_the_custom_theme_returns_to_the_backend_theme() {
    // Given a custom theme on a realized control
    var (_, canvas, backend) = Realize();
    backend.Theme = new StubTheme { Accent = _red };
    Application.Theme = new StubTheme { Accent = _lime };

    // When it is set back to null
    Application.Theme = null;

    // Then the backend's theme applies again
    Assert.Multiple(() => {
      Assert.That(PaintsAccent(canvas, _red), Is.True, "the backend accent must be back");
      Assert.That(PaintsAccent(canvas, _lime), Is.False);
    });
  }

  [Test]
  public void Reassigning_the_same_instance_re_announces_its_new_values() {
    // Given an application theme the app mutates in place
    var (_, canvas, _) = Realize();
    var theme = new StubTheme { Accent = _lime };
    Application.Theme = theme;
    theme.Accent = _red;
    var before = canvas.InvalidateCount;

    // When the same instance is assigned again
    Application.Theme = theme;

    // Then controls repaint with the fresh values, without touching the backend
    Assert.Multiple(() => {
      Assert.That(canvas.InvalidateCount, Is.GreaterThan(before));
      Assert.That(PaintsAccent(canvas, _red), Is.True);
    });
  }

  [Test]
  public void A_desktop_theme_change_keeps_the_application_theme() {
    var (_, canvas, backend) = Realize();
    Application.Theme = new StubTheme { Accent = _lime };
    backend.Theme = new StubTheme { Accent = _red };

    backend.FireThemeChanged();

    Assert.That(PaintsAccent(canvas, _lime), Is.True, "the application theme outranks the desktop's");
  }

  [Test]
  public void Unrealized_controls_stop_listening_to_application_theme_changes() {
    // Given a form shown modally and closed again (realizes, then unrealizes the tree)
    var check = new CheckBox { Bounds = new(0, 0, 120, 20), UseNativeWidget = false };
    var backend = new HeadlessBackend { ModalAction = static window => window.Close() };
    var form = new Form();
    form.Controls.Add(check);
    form.ShowDialog(null, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    var after = canvas.InvalidateCount;

    // When the application theme changes
    Application.Theme = new StubTheme { Accent = _lime };

    // Then the dead canvas is not asked to repaint
    Assert.That(canvas.InvalidateCount, Is.EqualTo(after));
  }
}
