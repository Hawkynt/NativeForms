using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;
using V = Hawkynt.NativeForms.WinForms.Drawing.VisualStyles;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #763: WinForms' control renderers (<c>ButtonRenderer</c>, <c>CheckBoxRenderer</c>, … <c>TrackBarRenderer</c>) in
/// the compatibility package draw each part through the toolkit's theme parts, with the caption in the theme's text
/// colour, so owner-draw code ported from WinForms looks native on every backend.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsControlRendererTests {
  private static readonly Rectangle _Bounds = new(2, 3, 60, 24);

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static ITheme Theme => Application.SystemTheme;

  private static Font Font => Theme.DefaultFont;

  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface() {
    var recorder = new RecordingGraphics { AcceptsThemeParts = true };
    return (recorder, new G.Graphics(recorder));
  }

  private static string[] Draw(Action<G.Graphics> paint) {
    var (recorder, g) = Surface();
    paint(g);
    return [.. recorder.Operations];
  }

  [Test]
  public void Each_renderer_draws_its_WinForms_part_as_the_theme_part() {
    Assert.Multiple(() => {
      Assert.That(Draw(g => G.ButtonRenderer.DrawButton(g, _Bounds, V.PushButtonState.Default)), Is.EqualTo(new[] { "part PushButton Default 2,3,60,24" }));
      Assert.That(Draw(g => G.CheckBoxRenderer.DrawCheckBox(g, new Point(2, 3), V.CheckBoxState.MixedHot)),
        Is.EqualTo(new[] { $"part CheckBox Hot, Mixed 2,3,{Theme.CheckBoxSize},{Theme.CheckBoxSize}" }));
      Assert.That(Draw(g => G.RadioButtonRenderer.DrawRadioButton(g, new Point(2, 3), V.RadioButtonState.CheckedDisabled)),
        Is.EqualTo(new[] { $"part RadioButton Disabled, Checked 2,3,{Theme.CheckBoxSize},{Theme.CheckBoxSize}" }));
      Assert.That(Draw(g => G.GroupBoxRenderer.DrawGroupBox(g, _Bounds, V.GroupBoxState.Disabled)), Is.EqualTo(new[] { "part GroupBox Disabled 2,3,60,24" }));
      Assert.That(Draw(g => G.TextBoxRenderer.DrawTextBox(g, _Bounds, V.TextBoxState.Readonly)), Is.EqualTo(new[] { "part TextField ReadOnly 2,3,60,24" }));
      Assert.That(Draw(g => G.ComboBoxRenderer.DrawTextBox(g, _Bounds, V.ComboBoxState.Focused)), Is.EqualTo(new[] { "part TextField Focused 2,3,60,24" }));
      Assert.That(Draw(g => G.ComboBoxRenderer.DrawDropDownButton(g, _Bounds, V.ComboBoxState.Pressed)), Is.EqualTo(new[] { "part ComboDropDownButton Pressed 2,3,60,24" }));
      Assert.That(Draw(g => G.ProgressBarRenderer.DrawVerticalBar(g, _Bounds)), Is.EqualTo(new[] { "part ProgressTrackVertical Normal 2,3,60,24" }));
      Assert.That(Draw(g => G.ProgressBarRenderer.DrawHorizontalChunks(g, _Bounds)), Is.EqualTo(new[] { "part ProgressFill Normal 2,3,60,24" }));
      Assert.That(Draw(g => G.ScrollBarRenderer.DrawArrowButton(g, _Bounds, V.ScrollBarArrowButtonState.LeftPressed)),
        Is.EqualTo(new[] { "part ScrollBarArrowLeft Pressed 2,3,60,24" }));
      Assert.That(Draw(g => G.ScrollBarRenderer.DrawUpperVerticalTrack(g, _Bounds, V.ScrollBarState.Hot)), Is.EqualTo(new[] { "part ScrollBarTrackVertical Hot 2,3,60,24" }));
      Assert.That(Draw(g => G.ScrollBarRenderer.DrawVerticalThumbGrip(g, _Bounds, V.ScrollBarState.Normal)), Is.EqualTo(new[] { "part ScrollBarGripperVertical Normal 2,3,60,24" }));
      Assert.That(Draw(g => G.ScrollBarRenderer.DrawSizeBox(g, _Bounds, V.ScrollBarSizeBoxState.RightAlign)), Is.EqualTo(new[] { "part ScrollBarSizeBox Normal 2,3,60,24" }));
      Assert.That(Draw(g => G.TabRenderer.DrawTabItem(g, _Bounds, V.TabItemState.Selected)), Is.EqualTo(new[] { "part TabItem Checked 2,3,60,24" }));
      Assert.That(Draw(g => G.TabRenderer.DrawTabPage(g, _Bounds)), Is.EqualTo(new[] { "part TabPane Normal 2,3,60,24" }));
      Assert.That(Draw(g => G.TrackBarRenderer.DrawHorizontalTrack(g, _Bounds)), Is.EqualTo(new[] { "part TrackBarTrackHorizontal Normal 2,3,60,24" }));
      Assert.That(Draw(g => G.TrackBarRenderer.DrawBottomPointingThumb(g, _Bounds, V.TrackBarThumbState.Disabled)), Is.EqualTo(new[] { "part TrackBarThumbDown Disabled 2,3,60,24" }));
      Assert.That(Draw(g => G.TrackBarRenderer.DrawLeftPointingThumb(g, _Bounds, V.TrackBarThumbState.Hot)), Is.EqualTo(new[] { "part TrackBarThumbLeft Hot 2,3,60,24" }));
    });
  }

  [Test]
  public void A_button_caption_is_centred_in_the_text_colour_and_greyed_when_disabled() {
    var normal = Draw(g => G.ButtonRenderer.DrawButton(g, _Bounds, "OK", Font, false, V.PushButtonState.Normal));
    var disabled = Draw(g => G.ButtonRenderer.DrawButton(g, _Bounds, "OK", Font, false, V.PushButtonState.Disabled));

    Assert.Multiple(() => {
      Assert.That(normal, Has.Length.EqualTo(2));
      Assert.That(normal[1], Does.StartWith("text \"OK\" " + Hex(Theme.ControlText)));
      Assert.That(disabled[1], Does.StartWith("text \"OK\" " + Hex(Theme.DisabledText)));
    });
  }

  [Test]
  public void A_focused_button_draws_the_focus_cue_after_its_caption() {
    var plain = Draw(g => G.ButtonRenderer.DrawButton(g, _Bounds, "OK", Font, false, V.PushButtonState.Normal));
    var focused = Draw(g => G.ButtonRenderer.DrawButton(g, _Bounds, "OK", Font, true, V.PushButtonState.Normal));

    Assert.That(focused, Has.Length.GreaterThan(plain.Length));
    Assert.That(focused[..plain.Length], Is.EqualTo(plain));
  }

  [Test]
  public void A_check_box_caption_goes_into_its_text_bounds() {
    var ops = Draw(g => G.CheckBoxRenderer.DrawCheckBox(g, new Point(2, 3), new Rectangle(20, 3, 80, 16), "Check", Font, false, V.CheckBoxState.UncheckedDisabled));

    Assert.Multiple(() => {
      Assert.That(ops[0], Does.StartWith("part CheckBox Disabled 2,3,"));
      Assert.That(ops[1], Does.StartWith("text \"Check\" " + Hex(Theme.DisabledText)));
    });
  }

  [Test]
  public void The_glyph_and_thumb_sizes_are_the_themes() {
    var (_, g) = Surface();

    Assert.Multiple(() => {
      Assert.That(G.CheckBoxRenderer.GetGlyphSize(g, V.CheckBoxState.CheckedNormal), Is.EqualTo(new Size(Theme.CheckBoxSize, Theme.CheckBoxSize)));
      Assert.That(G.RadioButtonRenderer.GetGlyphSize(g, V.RadioButtonState.CheckedNormal), Is.EqualTo(new Size(Theme.CheckBoxSize, Theme.CheckBoxSize)));
      Assert.That(G.ScrollBarRenderer.GetSizeBoxSize(g, V.ScrollBarState.Normal), Is.EqualTo(new Size(Theme.ScrollBarSize, Theme.ScrollBarSize)));
      Assert.That(G.ScrollBarRenderer.GetThumbGripSize(g, V.ScrollBarState.Normal), Is.EqualTo(new Size(8, 8)));
      Assert.That(G.TrackBarRenderer.GetTopPointingThumbSize(g, V.TrackBarThumbState.Normal), Is.EqualTo(new Size(11, 21)));
      Assert.That(G.TrackBarRenderer.GetRightPointingThumbSize(g, V.TrackBarThumbState.Normal), Is.EqualTo(new Size(21, 11)));
      Assert.That(G.ProgressBarRenderer.ChunkThickness, Is.EqualTo(8));
      Assert.That(G.ProgressBarRenderer.ChunkSpaceThickness, Is.EqualTo(2));
      Assert.That(G.TextBoxRenderer.IsSupported && G.ComboBoxRenderer.IsSupported && G.ScrollBarRenderer.IsSupported
        && G.TabRenderer.IsSupported && G.TrackBarRenderer.IsSupported && G.ProgressBarRenderer.IsSupported, Is.True);
    });
  }

  [Test]
  public void A_group_box_frame_is_clipped_around_its_caption() {
    var ops = Draw(g => G.GroupBoxRenderer.DrawGroupBox(g, new Rectangle(0, 0, 120, 60), "Group", Font, V.GroupBoxState.Normal));

    Assert.Multiple(() => {
      Assert.That(ops.Count(o => o.StartsWith("part GroupBox Normal", StringComparison.Ordinal)), Is.EqualTo(3), string.Join("\n", ops));
      Assert.That(ops.Count(o => o.StartsWith("clip ", StringComparison.Ordinal)), Is.EqualTo(3), string.Join("\n", ops));
      Assert.That(ops[0], Does.StartWith("clip 0,"));
      Assert.That(ops[^1], Does.StartWith("text \"Group\" " + Hex(Theme.ControlText)));
      Assert.That(ops[^1], Does.Contain("@8,0"));
    });
  }

  [Test]
  public void A_group_box_caption_takes_the_colour_it_is_given() {
    var ops = Draw(g => G.GroupBoxRenderer.DrawGroupBox(g, new Rectangle(0, 0, 120, 60), "Group", Font, Color.Red, V.GroupBoxState.Normal));

    Assert.That(ops[^1], Does.StartWith("text \"Group\" " + Hex(Color.Red)));
  }

  [Test]
  public void The_ticks_spread_evenly_from_the_first_edge_to_the_last() {
    var ops = Draw(g => G.TrackBarRenderer.DrawHorizontalTicks(g, new Rectangle(0, 0, 102, 4), 3, V.EdgeStyle.Sunken));
    var none = Draw(g => G.TrackBarRenderer.DrawHorizontalTicks(g, new Rectangle(0, 0, 102, 4), 0, V.EdgeStyle.Sunken));

    Assert.Multiple(() => {
      Assert.That(none, Is.Empty);
      Assert.That(ops, Has.Some.Contains(" 0,0,1,4"));
      Assert.That(ops, Has.Some.Contains(" 50,0,1,4"));
      Assert.That(ops, Has.Some.Contains(" 100,0,1,4"));
    });
  }

  [Test]
  public void Painting_the_parts_allocates_nothing() {
    var g = new G.Graphics(new NullGraphics());
    G.ButtonRenderer.DrawButton(g, _Bounds, V.PushButtonState.Hot);

    var bytes = AllocationMeter.Measure(() => {
      G.ButtonRenderer.DrawButton(g, _Bounds, V.PushButtonState.Hot);
      G.CheckBoxRenderer.DrawCheckBox(g, Point.Empty, V.CheckBoxState.CheckedHot);
      G.TextBoxRenderer.DrawTextBox(g, _Bounds, V.TextBoxState.Normal);
      G.ScrollBarRenderer.DrawArrowButton(g, _Bounds, V.ScrollBarArrowButtonState.DownHot);
      G.TabRenderer.DrawTabItem(g, _Bounds, V.TabItemState.Hot);
      G.TrackBarRenderer.DrawHorizontalTicks(g, _Bounds, 4, V.EdgeStyle.Etched);
      G.ProgressBarRenderer.DrawHorizontalChunks(g, _Bounds);
    }, 10);

    Assert.That(bytes, Is.Zero);
  }
}
