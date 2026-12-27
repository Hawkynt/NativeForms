using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;
using V = Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #763: WinForms' <c>VisualStyleRenderer</c> and <c>VisualStyleElement</c> in the compatibility package draw each
/// element through the toolkit's theme parts and colours, so owner-draw code ported from WinForms looks native.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsVisualStyleRendererTests {
  private static readonly Rectangle _Bounds = new(2, 3, 60, 24);

  [TearDown]
  public void Restore() => Application.Theme = null;

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ITheme Theme => Application.SystemTheme;

  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface(bool parts = true) {
    var recorder = new RecordingGraphics { AcceptsThemeParts = parts };
    return (recorder, new G.Graphics(recorder));
  }

  [Test]
  public void The_catalogue_keeps_the_WinForms_class_part_and_state_of_each_element() {
    Assert.Multiple(() => {
      Assert.That(Element(V.VisualStyleElement.Button.PushButton.Default), Is.EqualTo(("BUTTON", 1, 5)));
      Assert.That(Element(V.VisualStyleElement.Window.Caption.Active), Is.EqualTo(("WINDOW", 1, 1)));
      Assert.That(Element(V.VisualStyleElement.TrackBar.ThumbRight.Disabled), Is.EqualTo(("TRACKBAR", 8, 5)));
      Assert.That(Element(V.VisualStyleElement.Status.Bar.Normal), Is.EqualTo(("STATUS", 0, 0)));
      Assert.That(V.VisualStyleElement.Button.CheckBox.MixedHot, Is.SameAs(V.VisualStyleElement.Button.CheckBox.MixedHot));
    });

    static (string, int, int) Element(V.VisualStyleElement e) => (e.ClassName, e.Part, e.State);
  }

  [TestCase("BUTTON", 1, 5, "part PushButton Default")]
  [TestCase("BUTTON", 3, 10, "part CheckBox Hot, Mixed")]
  [TestCase("BUTTON", 2, 8, "part RadioButton Disabled, Checked")]
  [TestCase("button", 4, 2, "part GroupBox Disabled")]
  [TestCase("EDIT", 1, 6, "part TextField ReadOnly")]
  [TestCase("SCROLLBAR", 1, 7, "part ScrollBarArrowDown Pressed")]
  [TestCase("SCROLLBAR", 10, 1, "part ScrollBarSizeBox Normal")]
  [TestCase("TRACKBAR", 5, 4, "part TrackBarThumbUp Focused")]
  [TestCase("TAB", 1, 3, "part TabItem Checked")]
  [TestCase("TAB", 9, 0, "part TabPane Normal")]
  [TestCase("PROGRESS", 4, 0, "part ProgressFillVertical Normal")]
  [TestCase("TREEVIEW", 2, 2, "part TreeGlyphExpanded Normal")]
  [TestCase("HEADER", 1, 3, "part HeaderItem Pressed")]
  [TestCase("COMBOBOX", 1, 2, "part ComboDropDownButton Hot")]
  [TestCase("SPIN", 2, 1, "part SpinDown Normal")]
  [TestCase("WINDOW", 18, 2, "part PushButton Hot")]
  public void Given_a_part_renderer_an_element_of_a_common_control_class_is_drawn_as_its_theme_part(string cls, int part, int state, string expected) {
    var (recorder, g) = Surface();

    new V.VisualStyleRenderer(cls, part, state).DrawBackground(g, _Bounds);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { $"{expected} 2,3,60,24" }));
  }

  [Test]
  public void Without_a_part_renderer_the_push_button_is_the_themes_face() {
    var (recorder, g) = Surface(parts: false);

    new V.VisualStyleRenderer(V.VisualStyleElement.Button.PushButton.Normal).DrawBackground(g, _Bounds);

    Assert.That(recorder.Operations, Has.Some.Contains(Hex(Theme.ControlBackground)));
  }

  [Test]
  public void The_task_dialogs_panels_are_the_page_and_the_footer_under_a_line() {
    var (recorder, g) = Surface();

    new V.VisualStyleRenderer(V.VisualStyleElement.CreateElement("TASKDIALOG", 1, 0)).DrawBackground(g, _Bounds);
    new V.VisualStyleRenderer(V.VisualStyleElement.CreateElement("TASKDIALOG", 8, 0)).DrawBackground(g, _Bounds);

    Assert.That(recorder.Operations, Is.EqualTo(new[] {
      $"fill {Hex(Theme.WindowBackground)} 2,3,60,24",
      $"fill {Hex(Theme.ControlBackground)} 2,3,60,24",
      $"line {Hex(Theme.Border)} 2,3-61,3",
    }));
  }

  [Test]
  public void An_active_caption_is_the_accent_and_an_inactive_one_the_control_colour() {
    var (recorder, g) = Surface();

    new V.VisualStyleRenderer(V.VisualStyleElement.Window.Caption.Active).DrawBackground(g, _Bounds);
    new V.VisualStyleRenderer(V.VisualStyleElement.Window.Caption.Inactive).DrawBackground(g, _Bounds);

    Assert.That(recorder.Operations, Is.EqualTo(new[] { $"fill {Hex(Theme.Accent)} 2,3,60,24", $"fill {Hex(Theme.ControlBackground)} 2,3,60,24" }));
  }

  [Test]
  public void A_text_style_has_no_background() {
    var (recorder, g) = Surface();

    new V.VisualStyleRenderer(V.VisualStyleElement.CreateElement("TEXTSTYLE", 1, 0)).DrawBackground(g, _Bounds);

    Assert.That(recorder.Operations, Is.Empty);
  }

  [Test]
  public void Drawing_inside_a_clip_rectangle_clips_to_it_and_one_that_misses_draws_nothing() {
    var (recorder, g) = Surface();
    var renderer = new V.VisualStyleRenderer(V.VisualStyleElement.Button.GroupBox.Normal);

    renderer.DrawBackground(g, _Bounds, new Rectangle(100, 100, 5, 5));
    Assert.That(recorder.Operations, Is.Empty);

    renderer.DrawBackground(g, _Bounds, new Rectangle(0, 0, 10, 10));
    Assert.That(recorder.Operations, Is.EqualTo(new[] { "clip 0,0,10,10", "part GroupBox Normal 2,3,60,24", "unclip" }));
  }

  [Test]
  public void An_unknown_class_is_not_defined_and_cannot_be_drawn() {
    var element = V.VisualStyleElement.CreateElement("NOSUCHCLASS", 1, 1);

    Assert.Multiple(() => {
      Assert.That(V.VisualStyleRenderer.IsElementDefined(element), Is.False);
      Assert.That(V.VisualStyleRenderer.IsElementDefined(V.VisualStyleElement.ToolTip.Standard.Normal), Is.True);
      Assert.That(V.VisualStyleRenderer.IsSupported, Is.True);
      Assert.That(() => new V.VisualStyleRenderer(element), Throws.ArgumentException);
    });
  }

  [Test]
  public void SetParameters_switches_the_element() {
    var (recorder, g) = Surface();
    var renderer = new V.VisualStyleRenderer(V.VisualStyleElement.Button.PushButton.Normal);

    renderer.SetParameters(V.VisualStyleElement.Tab.Pane.Normal);
    renderer.DrawBackground(g, _Bounds);

    Assert.Multiple(() => {
      Assert.That((renderer.Class, renderer.Part, renderer.State), Is.EqualTo(("TAB", 9, 0)));
      Assert.That(recorder.Operations, Is.EqualTo(new[] { "part TabPane Normal 2,3,60,24" }));
    });
  }

  [Test]
  public void The_main_instruction_is_larger_and_in_the_accent_and_body_text_in_the_theme_font() {
    var (recorder, g) = Surface();
    var font = Theme.DefaultFont;

    new V.VisualStyleRenderer(V.VisualStyleElement.CreateElement("TEXTSTYLE", 1, 0)).DrawText(g, _Bounds, "Main", false, G.TextFormatFlags.Default);
    new V.VisualStyleRenderer(V.VisualStyleElement.CreateElement("TEXTSTYLE", 4, 0)).DrawText(g, _Bounds, "Body", true, G.TextFormatFlags.Default);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Is.EqualTo(new[] { $"text \"Main\" {Hex(Theme.Accent)} TopLeft @2,3", $"text \"Body\" {Hex(Theme.DisabledText)} TopLeft @2,3" }));
      Assert.That(recorder.TextDraws[0].Font.SizeInPoints, Is.GreaterThan(font.SizeInPoints));
      Assert.That(recorder.TextDraws[1].Font, Is.EqualTo(font));
    });
  }

  [Test]
  public void The_text_extent_starts_at_the_bounds_and_wraps_to_their_width() {
    var (_, g) = Surface();
    var renderer = new V.VisualStyleRenderer(V.VisualStyleElement.CreateElement("TEXTSTYLE", 4, 0));
    var text = "one two three four five six seven eight nine ten";

    var line = renderer.GetTextExtent(g, text, G.TextFormatFlags.Default);
    var wrapped = renderer.GetTextExtent(g, new Rectangle(5, 7, line.Width / 3, int.MaxValue), text, G.TextFormatFlags.WordBreak);

    Assert.Multiple(() => {
      Assert.That(line.Location, Is.EqualTo(Point.Empty));
      Assert.That(wrapped.Location, Is.EqualTo(new Point(5, 7)));
      Assert.That(wrapped.Height, Is.GreaterThan(line.Height));
      Assert.That(wrapped.Width, Is.LessThanOrEqualTo(line.Width / 3));
    });
  }

  [Test]
  public void Sizes_margins_and_colours_come_from_the_theme() {
    var (_, g) = Surface();
    var check = new V.VisualStyleRenderer(V.VisualStyleElement.Button.CheckBox.CheckedNormal);
    var edit = new V.VisualStyleRenderer(V.VisualStyleElement.TextBox.TextEdit.Normal);

    Assert.Multiple(() => {
      Assert.That(check.GetPartSize(g, V.ThemeSizeType.True), Is.EqualTo(new Size(Theme.CheckBoxSize, Theme.CheckBoxSize)));
      Assert.That(edit.GetPartSize(g, _Bounds, V.ThemeSizeType.Draw), Is.EqualTo(_Bounds.Size));
      Assert.That(check.IsBackgroundPartiallyTransparent(), Is.True);
      Assert.That(edit.IsBackgroundPartiallyTransparent(), Is.False);
      Assert.That(edit.GetColor(V.ColorProperty.FillColor), Is.EqualTo(Theme.FieldBackground));
      Assert.That(edit.GetColor(V.ColorProperty.BorderColor), Is.EqualTo(Theme.Border));
      Assert.That(edit.GetBackgroundContentRectangle(g, _Bounds), Is.EqualTo(Rectangle.Inflate(_Bounds, -1, -1)));
      Assert.That(edit.GetBackgroundExtent(g, Rectangle.Inflate(_Bounds, -1, -1)), Is.EqualTo(_Bounds));
      Assert.That(edit.GetMargins(g, V.MarginProperty.ContentMargins), Is.EqualTo(new Padding(1, 1, 1, 1)));
      Assert.That(edit.HitTestBackground(g, _Bounds, new Point(10, 10), V.HitTestOptions.BackgroundSegment), Is.EqualTo(V.HitTestCode.Client));
      Assert.That(edit.HitTestBackground(g, _Bounds, new Point(0, 0), V.HitTestOptions.BackgroundSegment), Is.EqualTo(V.HitTestCode.Nowhere));
      Assert.That(edit.GetFont(g, V.FontProperty.TextFont), Is.EqualTo(Theme.DefaultFont));
      Assert.That(edit.GetTextMetrics(g).Height, Is.GreaterThan(0));
      Assert.That(V.VisualStyleInformation.TextControlBorder, Is.EqualTo(Theme.Border));
      Assert.That(V.VisualStyleInformation.IsSupportedByOS && V.VisualStyleInformation.IsEnabledByUser, Is.True);
    });
  }

  [Test]
  public void A_raised_edge_on_every_side_takes_two_pixels_off_each() {
    var (recorder, g) = Surface();
    var renderer = new V.VisualStyleRenderer(V.VisualStyleElement.Button.PushButton.Normal);

    var inside = renderer.DrawEdge(g, _Bounds, V.Edges.Left | V.Edges.Top | V.Edges.Right | V.Edges.Bottom, V.EdgeStyle.Raised, V.EdgeEffects.None);

    Assert.Multiple(() => {
      Assert.That(inside, Is.EqualTo(Rectangle.Inflate(_Bounds, -2, -2)));
      Assert.That(recorder.Operations, Has.Count.EqualTo(8));
    });
  }

  [Test]
  public void Given_an_application_theme_the_element_is_painted_from_it() {
    Application.Theme = DarkTheme.Instance;
    var (recorder, g) = Surface();

    new V.VisualStyleRenderer(V.VisualStyleElement.TextBox.TextEdit.Normal).DrawBackground(g, _Bounds);

    Assert.That(recorder.Operations[0], Is.EqualTo($"fill {Hex(DarkTheme.Instance.FieldBackground)} 2,3,60,24"));
  }

  [Test]
  public void Drawing_an_element_again_allocates_nothing() {
    var g = new G.Graphics(new NullGraphics());
    var renderer = new V.VisualStyleRenderer(V.VisualStyleElement.TrackBar.ThumbBottom.Hot);
    var clip = new Rectangle(0, 0, 30, 30);

    var bytes = AllocationMeter.Measure(() => {
      renderer.DrawBackground(g, _Bounds);
      renderer.DrawBackground(g, _Bounds, clip);
    }, 20);

    Assert.That(bytes, Is.Zero);
  }
}
