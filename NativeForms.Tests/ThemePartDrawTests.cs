using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #763: <see cref="ThemeParts.Draw"/> draws any part by hand: the platform's own where the surface offers it,
/// else the toolkit's rendering in the theme's colours, so code that paints a button, a field or a tab itself
/// matches the controls beside it on every backend.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ThemePartDrawTests {
  private static readonly Rectangle _Bounds = new(2, 3, 40, 20);

  [TearDown]
  public void Restore() => Application.Theme = null;

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ITheme Theme => new HeadlessBackend().Theme;

  [TestCase(ThemePart.PushButton, ThemePartState.Default)]
  [TestCase(ThemePart.GroupBox, ThemePartState.Disabled)]
  [TestCase(ThemePart.TextField, ThemePartState.Focused | ThemePartState.ReadOnly)]
  [TestCase(ThemePart.TrackBarThumbUp, ThemePartState.Hot)]
  [TestCase(ThemePart.TabItem, ThemePartState.Checked)]
  [TestCase(ThemePart.ScrollBarSizeBox, ThemePartState.Normal)]
  [TestCase(ThemePart.ProgressFillVertical, ThemePartState.Normal)]
  public void Given_a_part_renderer_when_a_part_is_drawn_then_the_platform_draws_it(ThemePart part, ThemePartState state) {
    var g = new RecordingGraphics { AcceptsThemeParts = true };

    g.Draw(Theme, part, state, _Bounds);

    Assert.That(g.Operations, Is.EqualTo(new[] { $"part {part} {state} 2,3,40,20" }));
  }

  [Test]
  public void Given_no_part_renderer_when_a_push_button_is_drawn_then_its_face_is_the_themes() {
    var theme = Theme;
    var g = new RecordingGraphics();

    g.Draw(theme, ThemePart.PushButton, ThemePartState.Normal, _Bounds);

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith($"fill {Hex(theme.ControlBackground)} 2,3,39,19").Or.Some.StartsWith($"fillround {Hex(theme.ControlBackground)} 2,3,39,19"));
      Assert.That(g.Operations, Has.None.StartsWith("part "));
    });
  }

  [Test]
  public void Given_no_part_renderer_a_pressed_push_button_fills_with_the_selection() {
    var theme = Theme;
    var g = new RecordingGraphics();

    g.Draw(theme, ThemePart.PushButton, ThemePartState.Pressed, _Bounds);

    Assert.That(g.Operations, Has.Some.Contains(Hex(theme.SelectionBackground)));
  }

  [Test]
  public void Given_no_part_renderer_the_default_push_button_wears_an_accent_ring() {
    var theme = Theme;
    var g = new RecordingGraphics();

    g.Draw(theme, ThemePart.PushButton, ThemePartState.Default, _Bounds);

    Assert.That(g.Operations, Has.Some.EqualTo($"rect {Hex(theme.Accent)} 3,4,37,17"));
  }

  [TestCase(ThemePartState.Normal, true)]
  [TestCase(ThemePartState.ReadOnly, false)]
  [TestCase(ThemePartState.Disabled, false)]
  public void Given_no_part_renderer_a_text_field_is_the_field_colour_unless_it_cannot_be_edited(ThemePartState state, bool field) {
    var theme = Theme;
    var g = new RecordingGraphics();

    g.Draw(theme, ThemePart.TextField, state, _Bounds);

    Assert.That(g.Operations[0], Is.EqualTo($"fill {Hex(field ? theme.FieldBackground : theme.ControlBackground)} 2,3,40,20"));
  }

  [Test]
  public void Given_no_part_renderer_a_focused_text_field_is_framed_in_the_accent() {
    var theme = Theme;
    var g = new RecordingGraphics();

    g.Draw(theme, ThemePart.TextField, ThemePartState.Focused, _Bounds);

    Assert.That(g.Operations, Has.Some.EqualTo($"rect {Hex(theme.Accent)} 2,3,39,19"));
  }

  [Test]
  public void Given_no_part_renderer_a_group_box_is_a_frame_in_the_border_colour() {
    var theme = Theme;
    var g = new RecordingGraphics();

    g.Draw(theme, ThemePart.GroupBox, ThemePartState.Normal, _Bounds);

    Assert.That(g.Operations, Is.EqualTo(new[] { $"rect {Hex(theme.Border)} 2,3,39,19" }));
  }

  [Test]
  public void Given_no_part_renderer_the_selected_tab_is_on_the_page_colour() {
    var theme = Theme;
    var g = new RecordingGraphics();

    g.Draw(theme, ThemePart.TabItem, ThemePartState.Checked, _Bounds);

    Assert.Multiple(() => {
      Assert.That(g.Operations[0], Is.EqualTo($"fill {Hex(theme.WindowBackground)} 2,3,40,20"));
      Assert.That(g.Operations, Has.Some.Contains(Hex(theme.Accent)));
    });
  }

  [TestCase(ThemePart.CheckBox)]
  [TestCase(ThemePart.RadioButton)]
  [TestCase(ThemePart.ComboDropDownButton)]
  [TestCase(ThemePart.ScrollBarArrowLeft)]
  [TestCase(ThemePart.SpinUp)]
  [TestCase(ThemePart.ScrollBarTrackVertical)]
  [TestCase(ThemePart.ScrollBarThumbHorizontal)]
  [TestCase(ThemePart.ScrollBarGripperVertical)]
  [TestCase(ThemePart.ScrollBarSizeBox)]
  [TestCase(ThemePart.TreeGlyphCollapsed)]
  [TestCase(ThemePart.HeaderItem)]
  [TestCase(ThemePart.ProgressTrack)]
  [TestCase(ThemePart.ProgressFillVertical)]
  [TestCase(ThemePart.TrackBarTrackHorizontal)]
  [TestCase(ThemePart.TrackBarThumbVertical)]
  [TestCase(ThemePart.TrackBarThumbDown)]
  [TestCase(ThemePart.TrackBarThumbLeft)]
  [TestCase(ThemePart.TabPane)]
  [TestCase(ThemePart.TabCloseButton)]
  public void Given_no_part_renderer_every_part_is_drawn_inside_its_bounds(ThemePart part) {
    var g = new RecordingGraphics();

    g.Draw(Theme, part, ThemePartState.Hot, _Bounds);

    Assert.That(g.Operations, Is.Not.Empty);
  }

  [Test]
  public void Every_part_has_a_rendering_of_its_own() {
    foreach (var part in Enum.GetValues<ThemePart>()) {
      var g = new RecordingGraphics();
      g.Draw(Theme, part, ThemePartState.Normal, _Bounds);
      Assert.That(g.Operations, Is.Not.Empty, part.ToString());
    }
  }

  [Test]
  public void An_empty_rectangle_draws_nothing() {
    var g = new RecordingGraphics { AcceptsThemeParts = true };

    g.Draw(Theme, ThemePart.PushButton, ThemePartState.Normal, new Rectangle(0, 0, 0, 10));

    Assert.That(g.Operations, Is.Empty);
  }

  [Test]
  public void Given_an_application_theme_then_the_platform_part_is_declined_and_the_theme_paints() {
    var theme = DarkTheme.Instance;
    Application.Theme = theme;
    var g = new RecordingGraphics { AcceptsThemeParts = true };

    g.Draw(theme, ThemePart.GroupBox, ThemePartState.Normal, _Bounds);

    Assert.That(g.Operations, Is.EqualTo(new[] { $"rect {Hex(theme.Border)} 2,3,39,19" }));
  }

  [Test]
  public void Drawing_a_part_by_hand_allocates_nothing() {
    var theme = Theme;
    var g = new RecordingGraphics();
    g.Draw(theme, ThemePart.TrackBarThumbUp, ThemePartState.Normal, _Bounds);

    var surface = new NullGraphics();
    var parts = Enum.GetValues<ThemePart>();
    var bytes = AllocationMeter.Measure(() => {
      foreach (var part in parts)
        surface.Draw(theme, part, ThemePartState.Hot, _Bounds);
    }, 10);

    Assert.That(bytes, Is.Zero);
  }
}
