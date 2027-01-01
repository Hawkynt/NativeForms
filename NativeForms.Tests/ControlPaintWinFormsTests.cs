using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #770: the <c>ControlPaint</c> members WinForms code paints with beyond shades and faces: the disabled image, the
/// designer adornments, the combo, scroll, caption and menu glyphs and the 3-state check box. Expected pixels follow
/// dotnet/winforms' <c>ControlPaint</c>.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ControlPaintWinFormsTests {
  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface(bool themeParts = false) {
    var recorder = new RecordingGraphics { AcceptsThemeParts = themeParts };
    return (recorder, new G.Graphics(recorder));
  }

  private static int Channel(int argb) => argb & 0xFF;

  [Test]
  public void Given_AnImage_When_DrawnDisabled_Then_ItIsGreyedAndLightenedByWinFormsMatrix() {
    var (recorder, g) = Surface();
    var image = new HeadlessImage(3, 1, [Color.White.ToArgb(), Color.Black.ToArgb(), Color.FromArgb(128, 255, 0, 0).ToArgb()]);

    G.ControlPaint.DrawImageDisabled(g, image, 4, 5, Color.Gray);

    var drawn = ((HeadlessImage)recorder.DrawnImages.Single()).Pixels!;
    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Has.Some.StartsWith("image 3x1 @4,5,3,1"));
      Assert.That(Channel(drawn[0]), Is.InRange(224, 228), "white: 0.5063 of itself plus 0.38");
      Assert.That(Channel(drawn[1]), Is.InRange(95, 99), "black becomes the 0.38 grey");
      Assert.That(drawn[1] >> 16 & 0xFF, Is.EqualTo(Channel(drawn[1])), "grey: equal channels");
      Assert.That(Channel(drawn[2]), Is.InRange(149, 153), "red: 0.2125 of it plus 0.38");
      Assert.That((uint)drawn[2] >> 24, Is.InRange(127u, 129u), "alpha is kept");
    });
  }

  [Test]
  public void Given_GrabHandles_Then_PrimaryIsBlackOnWhiteSecondaryWhiteOnBlackDisabledControlColoured() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawGrabHandle(g, new Rectangle(0, 0, 7, 7), primary: true, enabled: true);
    G.ControlPaint.DrawGrabHandle(g, new Rectangle(0, 0, 7, 7), primary: false, enabled: true);
    G.ControlPaint.DrawGrabHandle(g, new Rectangle(0, 0, 7, 7), primary: true, enabled: false);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations[0], Is.EqualTo("fill #FFFFFFFF 1,1,6,6"));
      Assert.That(recorder.Operations.Skip(1).Take(4), Has.All.StartWith("line #FF000000"));
      Assert.That(recorder.Operations[1], Is.EqualTo("line #FF000000 0,0-6,0"), "the outline includes the right edge, as DrawRectangle(w - 1)");
      Assert.That(recorder.Operations[5], Is.EqualTo("fill #FF000000 1,1,6,6"));
      Assert.That(recorder.Operations.Skip(6).Take(4), Has.All.StartWith("line #FFFFFFFF"));
      Assert.That(recorder.Operations[10], Is.EqualTo($"fill #{G.SystemColors.Control.ToArgb():X8} 1,1,6,6"));
    });
  }

  [Test]
  public void Given_ALockedFrame_Then_TwoOuterRingsAndAnInnerOneInOppositeColours() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawLockedFrame(g, new Rectangle(0, 0, 10, 10), primary: true);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Has.Count.EqualTo(12));
      Assert.That(recorder.Operations.Take(8), Has.All.StartWith("line #FFFFFFFF"));
      Assert.That(recorder.Operations.Skip(8), Has.All.StartWith("line #FF000000"));
      Assert.That(recorder.Operations[8], Is.EqualTo("line #FF000000 2,2-7,2"));
    });
  }

  [Test]
  public void Given_AContainerGrabHandle_Then_AWhiteBoxWithAFourWayCrossInBlack() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawContainerGrabHandle(g, new Rectangle(0, 0, 16, 16));

    Assert.Multiple(() => {
      Assert.That(recorder.Operations[0], Is.EqualTo("fill #FFFFFFFF 1,1,14,14"));
      Assert.That(recorder.Operations.Skip(1), Has.All.StartWith("line #FF000000"));
      Assert.That(recorder.Operations, Does.Contain("line #FF000000 8,0-8,14"), "vertical bar");
      Assert.That(recorder.Operations, Does.Contain("line #FF000000 0,8-14,8"), "horizontal bar");
      Assert.That(recorder.Operations, Has.Count.EqualTo(15));
    });
  }

  [Test]
  public void Given_AGrid_Then_DotsLieOnMultiplesOfTheSpacingInBlackOnLightWhiteOnDark() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawGrid(g, new Rectangle(3, 0, 10, 5), new Size(4, 4), Color.White);
    var light = recorder.Operations.ToArray();
    recorder.Operations.Clear();
    G.ControlPaint.DrawGrid(g, new Rectangle(0, 0, 1, 1), new Size(4, 4), Color.Black);

    Assert.Multiple(() => {
      Assert.That(light, Is.EqualTo(new[] {
        "fill #FF000000 4,0,1,1", "fill #FF000000 8,0,1,1", "fill #FF000000 12,0,1,1",
        "fill #FF000000 4,4,1,1", "fill #FF000000 8,4,1,1", "fill #FF000000 12,4,1,1",
      }));
      Assert.That(recorder.Operations, Is.EqualTo(new[] { "fill #FFFFFFFF 0,0,1,1" }));
      Assert.That(() => G.ControlPaint.DrawGrid(g, Rectangle.Empty, new Size(0, 4), Color.White), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_ASelectionFrame_Then_OnlyTheRingIsHatchedDiagonalWhenActiveCheckeredOtherwise() {
    var (recorder, g) = Surface();
    var outside = new Rectangle(0, 0, 8, 8);
    var inside = new Rectangle(2, 2, 4, 4);

    G.ControlPaint.DrawSelectionFrame(g, active: true, outside, inside, Color.White);
    var active = recorder.Operations.ToArray();
    recorder.Operations.Clear();
    G.ControlPaint.DrawSelectionFrame(g, active: false, outside, inside, Color.White);

    var ink = $"#{G.SystemColors.ControlDark.ToArgb():X8}";
    Assert.Multiple(() => {
      Assert.That(active, Does.Contain($"fill {ink} 0,0,1,1").And.Contain($"fill {ink} 3,1,1,1").And.Contain($"fill {ink} 7,1,1,1"));
      Assert.That(active, Does.Not.Contain($"fill {ink} 2,2,1,1"), "the inside is left alone");
      Assert.That(active, Does.Not.Contain($"fill {ink} 1,0,1,1"));
      Assert.That(recorder.Operations, Does.Contain($"fill {ink} 0,0,1,1").And.Contain($"fill {ink} 2,1,1,1").And.Contain($"fill {ink} 4,0,1,1"));
      Assert.That(recorder.Operations, Does.Not.Contain($"fill {ink} 1,0,1,1").And.Not.Contain($"fill {ink} 2,0,1,1"));
    });
  }

  [Test]
  public void Given_ContrastControlDark_Then_ItIsTheControlDarkColourWithoutHighContrast() {
    var expected = SystemInformation.HighContrast ? G.SystemColors.WindowFrame : G.SystemColors.ControlDark;

    Assert.That(G.ControlPaint.ContrastControlDark, Is.EqualTo(expected));
  }

  [Test]
  public void Given_ASurfaceWithThemeParts_Then_ComboScrollAndMixedCheckBoxUseThem() {
    var (recorder, g) = Surface(themeParts: true);

    G.ControlPaint.DrawComboButton(g, new Rectangle(0, 0, 16, 20), G.ButtonState.Pushed);
    G.ControlPaint.DrawScrollButton(g, 0, 0, 16, 16, G.ScrollButton.Left, G.ButtonState.Inactive);
    G.ControlPaint.DrawMixedCheckBox(g, new Rectangle(0, 0, 13, 13), G.ButtonState.Checked);

    Assert.That(recorder.Operations, Is.EqualTo(new[] {
      "part ComboDropDownButton Pressed 0,0,16,20",
      "part ScrollBarArrowLeft Disabled 0,0,16,16",
      "part CheckBox Checked, Mixed 0,0,13,13",
    }));
  }

  [Test]
  public void Given_NoThemeParts_When_DrawingAScrollButton_Then_AButtonFaceWithAnArrowPointingThatWay() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawScrollButton(g, new Rectangle(0, 0, 16, 16), G.ScrollButton.Down, G.ButtonState.Normal);

    var ink = $"#{(Application.Theme ?? Application.SystemTheme).ControlText.ToArgb():X8}";
    var arrow = recorder.Operations.Where(o => o.StartsWith($"line {ink}", StringComparison.Ordinal)).ToArray();
    Assert.Multiple(() => {
      Assert.That(recorder.Operations[0], Does.StartWith("fill "), "the face");
      Assert.That(arrow, Is.EqualTo(new[] { $"line {ink} 5,6-11,6", $"line {ink} 6,7-10,7", $"line {ink} 7,8-9,8", $"line {ink} 8,9-8,9" }),
        "rows shrinking downwards: it points down");
      Assert.That(() => G.ControlPaint.DrawScrollButton(g, Rectangle.Empty, (G.ScrollButton)9, G.ButtonState.Normal), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_CaptionButtons_Then_EachDrawsItsGlyphOnAButtonFace() {
    var (recorder, g) = Surface();
    var ink = $"#{(Application.Theme ?? Application.SystemTheme).ControlText.ToArgb():X8}";

    G.ControlPaint.DrawCaptionButton(g, new Rectangle(0, 0, 16, 16), G.CaptionButton.Close, G.ButtonState.Normal);
    var close = recorder.Operations.ToArray();
    recorder.Operations.Clear();
    G.ControlPaint.DrawCaptionButton(g, 0, 0, 16, 16, G.CaptionButton.Minimize, G.ButtonState.Normal);

    Assert.Multiple(() => {
      Assert.That(close, Does.Contain($"line {ink} 4,4-11,11").And.Contain($"line {ink} 4,11-11,4"), "the X");
      Assert.That(recorder.Operations, Does.Contain($"fill {ink} 4,10,8,2"), "the bar along the bottom");
      Assert.That(() => G.ControlPaint.DrawCaptionButton(g, Rectangle.Empty, (G.CaptionButton)7, G.ButtonState.Normal), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_MenuGlyphs_Then_TheyAreBlackOnWhiteUnlessColoured() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawMenuGlyph(g, new Rectangle(0, 0, 12, 12), G.MenuGlyph.Bullet);
    var bullet = recorder.Operations.ToArray();
    recorder.Operations.Clear();
    G.ControlPaint.DrawMenuGlyph(g, 0, 0, 12, 12, G.MenuGlyph.Checkmark, Color.Red, Color.Blue);

    Assert.Multiple(() => {
      Assert.That(bullet, Is.EqualTo(new[] { "fill #FFFFFFFF 0,0,12,12", "fillellipse #FF000000 4,4,4,4" }));
      Assert.That(recorder.Operations[0], Is.EqualTo("fill #FF0000FF 0,0,12,12"));
      Assert.That(recorder.Operations.Skip(1).ToArray(), Has.Length.EqualTo(2).And.All.StartWith("line #FFFF0000"));
    });
  }

  [Test]
  public void Given_AVisualStyleBorder_Then_ItIsTheThemeBorderOutline() {
    var (recorder, g) = Surface();

    G.ControlPaint.DrawVisualStyleBorder(g, new Rectangle(0, 0, 10, 10));

    Assert.That(recorder.Operations, Has.All.Contain($"#{(Application.Theme ?? Application.SystemTheme).Border.ToArgb():X8}"));
  }
}
