using System.Drawing;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #442: what <see cref="Button"/>, <see cref="CheckBox"/> and <see cref="RadioButton"/> share through
/// <see cref="ButtonBase"/> — caption alignment and ellipsis, image lists, the flat colours, commands — and the
/// check controls' toggle appearance, manual checking and glyph alignment.
/// </summary>
[TestFixture]
internal sealed class ButtonBaseTests {
  private static HeadlessCanvasPeer Realize(Control control, out HeadlessBackend backend) {
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private static void Realize(HeadlessBackend backend, params Control[] controls) {
    var form = new Form();
    form.Controls.AddRange(controls);
    Application.Run(form, backend);
  }

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  // --- Appearance = Button -------------------------------------------------------------------------

  [Test]
  public void Given_ACheckBoxDrawnAsAButton_When_Clicked_Then_ItTogglesAndPaintsPressedWhileChecked() {
    var box = new CheckBox { Text = "Bold", Bounds = new(0, 0, 80, 28), Appearance = Appearance.Button };
    var canvas = Realize(box, out _);
    var pressed = Hex(box.Theme.SelectionBackground);
    var atRest = canvas.RaisePaint().Operations;

    canvas.RaiseMouseDown(40, 14);
    canvas.RaiseMouseUp(40, 14);
    var whileChecked = canvas.RaisePaint().Operations;
    canvas.RaiseMouseDown(40, 14);
    canvas.RaiseMouseUp(40, 14);

    Assert.Multiple(() => {
      Assert.That(box.IsNativeWidget, Is.False, "no platform check box looks like a toggle button");
      Assert.That(atRest, Has.None.Contains(pressed), "unchecked, the face is at rest");
      Assert.That(whileChecked, Has.Some.Contains(pressed).And.Contains("0,0,80,28"), "checked, the whole face is pressed");
      Assert.That(whileChecked, Has.None.EndsWith(",14,14"), "and there is no check glyph");
      Assert.That(whileChecked, Has.Some.StartsWith($"text \"Bold\" {Hex(box.Theme.SelectionText)}"), "the caption reads on the selection fill");
      Assert.That(atRest, Has.Some.StartsWith($"text \"Bold\" {Hex(box.ForeColor)}"));
      Assert.That(box.Checked, Is.False, "the second click toggled it back");
    });
  }

  [Test]
  public void Given_ARadioButtonDrawnAsAButton_When_Clicked_Then_ItIsCheckedAndPaintsPressed() {
    var radio = new RadioButton { Text = "Left", Bounds = new(0, 0, 80, 28), Appearance = Appearance.Button };
    var canvas = Realize(radio, out _);

    canvas.RaiseMouseDown(40, 14);
    canvas.RaiseMouseUp(40, 14);

    Assert.Multiple(() => {
      Assert.That(radio.Checked, Is.True);
      Assert.That(canvas.RaisePaint().Operations, Has.Some.Contains(Hex(radio.Theme.SelectionBackground)).And.Contains("0,0,80,28"));
    });
  }

  [Test]
  public void Given_AnAppearanceChange_Then_AppearanceChangedIsRaisedOnceAndTheControlComesBackNative() {
    var backend = new HeadlessBackend { OfferNativeCheckBox = true };
    var box = new CheckBox { Text = "Bold" };
    Realize(backend, box);
    var raised = 0;
    box.AppearanceChanged += (_, _) => ++raised;
    Assume.That(box.IsNativeWidget, Is.True);

    box.Appearance = Appearance.Button;
    var painted = !box.IsNativeWidget;
    box.Appearance = Appearance.Button;
    box.Appearance = Appearance.Normal;

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(2));
      Assert.That(painted, Is.True);
      Assert.That(box.IsNativeWidget, Is.True);
      Assert.That(() => box.Appearance = (Appearance)7, Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  // --- AutoCheck -----------------------------------------------------------------------------------

  [Test]
  public void Given_AutoCheckOff_When_ACheckBoxIsClicked_Then_CheckedStaysAndClickFires() {
    var box = new CheckBox { Text = "Go", Bounds = new(0, 0, 80, 24), AutoCheck = false };
    var clicks = 0;
    box.Click += (_, _) => ++clicks;
    var canvas = Realize(box, out _);

    canvas.RaiseMouseUp(10, 12);
    box.PerformClick();

    Assert.Multiple(() => {
      Assert.That(box.Checked, Is.False);
      Assert.That(clicks, Is.EqualTo(2));
      Assert.That(box.IsNativeWidget, Is.False, "the platform check boxes check themselves on a click");
    });
  }

  [Test]
  public void Given_AutoCheckOff_When_ARadioButtonIsClicked_Then_CheckedStaysAndClickFires() {
    var radio = new RadioButton { Text = "Go", AutoCheck = false };
    var clicks = 0;
    radio.Click += (_, _) => ++clicks;

    radio.PerformClick();

    Assert.Multiple(() => {
      Assert.That(radio.Checked, Is.False);
      Assert.That(clicks, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_AManualRadioInAGroup_Then_TheAutomaticOnesLeaveItAlone() {
    var manual = new RadioButton { AutoCheck = false, Checked = true };
    var automatic = new RadioButton();
    var panel = new Panel();
    panel.Controls.AddRange(manual, automatic);

    automatic.Checked = true;

    Assert.That(manual.Checked, Is.True, "as in WinForms, only automatic siblings are unchecked");
  }

  // --- Command -------------------------------------------------------------------------------------

  [Test]
  public void Given_ACommandWhoseCanExecuteTurnsFalse_Then_EveryButtonKindDisables() {
    var allowed = true;
    var command = new RelayCommand(static () => { }, () => allowed);
    ButtonBase[] buttons = [new Button { Command = command }, new CheckBox { Command = command }, new RadioButton { Command = command }];
    var guardChanges = 0;
    foreach (var button in buttons)
      button.CommandCanExecuteChanged += (_, _) => ++guardChanges;

    allowed = false;
    command.RaiseCanExecuteChanged();

    Assert.Multiple(() => {
      Assert.That(buttons.Select(static b => b.Enabled), Is.All.False);
      Assert.That(guardChanges, Is.EqualTo(3));
    });
  }

  [Test]
  public void Given_ACommandOnACheckBox_When_Clicked_Then_ItTogglesFirstAndExecutesWithTheParameter() {
    bool? seen = null;
    object? received = null;
    var box = new CheckBox();
    box.Command = new RelayCommand<string>(p => (received, seen) = (p, box.Checked));
    box.CommandParameter = "payload";

    box.PerformClick();

    Assert.Multiple(() => {
      Assert.That(received, Is.EqualTo("payload"));
      Assert.That(seen, Is.True, "the command sees the new state, as in WinForms");
    });
  }

  [Test]
  public void Given_CommandAndParameterChanges_Then_TheirEventsFireOncePerChange() {
    var radio = new RadioButton();
    var (commands, parameters) = (0, 0);
    radio.CommandChanged += (_, _) => ++commands;
    radio.CommandParameterChanged += (_, _) => ++parameters;
    var command = new RelayCommand(static () => { });

    radio.Command = command;
    radio.Command = command;
    radio.CommandParameter = 1;
    radio.CommandParameter = 1;
    radio.Command = null;

    Assert.Multiple(() => {
      Assert.That(commands, Is.EqualTo(2));
      Assert.That(parameters, Is.EqualTo(1));
    });
  }

  // --- Alignment -----------------------------------------------------------------------------------

  [Test]
  public void Given_TextAlignBottomRightAndImageAlignTopLeft_Then_TextAndImageArePlacedAccordingly() {
    var button = new Button {
      Text = "Go", Bounds = new(0, 0, 120, 60), Image = new HeadlessImage(16, 16),
      TextAlign = ContentAlignment.BottomRight, ImageAlign = ContentAlignment.TopLeft, TextImageRelation = TextImageRelation.Overlay,
    };
    var canvas = Realize(button, out _);
    var client = button.DisplayRectangle;

    var operations = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(operations, Has.Some.StartsWith($"image 16x16 @{client.X},{client.Y},16,16"));
      Assert.That(operations, Has.Some.Matches($"^text \"Go\" .* BottomRight @{client.X},{client.Y}$"));
    });
  }

  [Test]
  public void Given_ACheckBoxWithImageAndTextAligned_Then_TheyAreAnchoredInTheCaptionArea() {
    var box = new CheckBox {
      Text = "Go", Bounds = new(0, 0, 200, 40), Image = new HeadlessImage(16, 16),
      TextAlign = ContentAlignment.BottomRight, ImageAlign = ContentAlignment.TopLeft, TextImageRelation = TextImageRelation.Overlay,
    };
    var canvas = Realize(box, out _);

    var operations = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(operations, Has.Some.StartsWith("image 16x16 @20,0,16,16"), "past the 14px glyph and 6px gap, at the top");
      Assert.That(operations, Has.Some.Matches("^text \"Go\" .* BottomRight @20,0$"));
    });
  }

  [Test]
  public void Given_AnAlignedCaption_Then_TheControlIsPaintedAndComesBackNativeWhenReset() {
    var backend = new HeadlessBackend { OfferNativeCheckBox = true, OfferNativeRadioButton = true };
    var button = new Button { Text = "Go" };
    var box = new CheckBox { Text = "Go" };
    var radio = new RadioButton { Text = "Go" };
    Realize(backend, button, box, radio);
    Assume.That(button.IsNativeWidget && box.IsNativeWidget && radio.IsNativeWidget, Is.True);

    button.TextAlign = ContentAlignment.MiddleLeft;
    box.TextAlign = ContentAlignment.MiddleCenter;
    radio.TextAlign = ContentAlignment.TopLeft;
    var painted = !button.IsNativeWidget && !box.IsNativeWidget && !radio.IsNativeWidget;
    button.TextAlign = ContentAlignment.MiddleCenter;
    box.TextAlign = ContentAlignment.MiddleLeft;
    radio.TextAlign = ContentAlignment.MiddleLeft;

    Assert.Multiple(() => {
      Assert.That(painted, Is.True);
      Assert.That(button.IsNativeWidget && box.IsNativeWidget && radio.IsNativeWidget, Is.True, "the defaults are where the widgets put it");
    });
  }

  [TestCase(ContentAlignment.MiddleRight, " 186,13,14,14")]
  [TestCase(ContentAlignment.TopCenter, " 93,0,14,14")]
  public void Given_ACheckAlign_Then_TheGlyphMovesThere(ContentAlignment align, string glyph) {
    var box = new CheckBox { Text = "Go", Bounds = new(0, 0, 200, 40), CheckAlign = align };
    var canvas = Realize(box, out _);

    var operations = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(box.IsNativeWidget, Is.False);
      Assert.That(operations, Has.Some.StartsWith("rect ").And.EndsWith(glyph));
    });
  }

  [Test]
  public void Given_AutoEllipsis_Then_AnOverlongCaptionEndsInAnEllipsis() {
    var button = new Button { Text = "A rather long caption", Bounds = new(0, 0, 60, 24), AutoEllipsis = true };
    var canvas = Realize(button, out _);

    var operations = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(button.IsNativeWidget, Is.False, "no platform button ellipsises");
      Assert.That(operations, Has.Some.Matches("^text \".*…\""));
    });
  }

  // --- Image lists ---------------------------------------------------------------------------------

  [Test]
  public void Given_AnImageListEntry_Then_EveryButtonKindPaintsIt() {
    using var images = new ImageList(8);
    images.Add(new int[64]);
    images.Add("home", new int[64]);
    var box = new CheckBox { Text = "Go", Bounds = new(0, 0, 120, 24), ImageList = images, ImageKey = "home" };
    var canvas = Realize(box, out _);

    Assert.Multiple(() => {
      Assert.That(box.IsNativeWidget, Is.False, "an image keeps a check box painted, wherever it comes from");
      Assert.That(canvas.RaisePaint().Operations, Has.Some.StartsWith("image 8x8"));
    });
  }

  [Test]
  public void Given_ImageIndexAndImageKey_Then_SettingOneClearsTheOther() {
    var button = new Button { ImageKey = "home" };

    button.ImageIndex = 2;
    var keyAfterIndex = button.ImageKey;
    button.ImageKey = "away";

    Assert.Multiple(() => {
      Assert.That(keyAfterIndex, Is.Null);
      Assert.That(button.ImageIndex, Is.EqualTo(-1));
      Assert.That(button.ImageKey, Is.EqualTo("away"));
      Assert.That(() => button.ImageIndex = -2, Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_AButtonWithAListImageAndNoCaption_Then_TheWidgetGetsTheImage() {
    using var images = new ImageList(8);
    images.Add(new int[64]);
    var button = new Button { ImageList = images, ImageIndex = 0 };
    var backend = new HeadlessBackend();
    Realize(backend, button);

    Assert.Multiple(() => {
      Assert.That(button.IsNativeWidget, Is.True, "an image alone stays on the widget");
      Assert.That(backend.Created.OfType<HeadlessButtonPeer>().Single().Image, Is.Not.Null);
    });
  }

  // --- An own back colour (#1197) ------------------------------------------------------------------

  [TestCase(FlatStyle.Standard)]
  [TestCase(FlatStyle.Flat)]
  [TestCase(FlatStyle.Popup)]
  public void Given_AnOwnBackColor_Then_TheFaceHasItAndHoverAndPressDiffer(FlatStyle style) {
    var button = new Button { Text = "Go", Bounds = new(0, 0, 100, 28), FlatStyle = style, UseNativeWidget = false, BackColor = Color.FromArgb(200, 0, 0), ForeColor = Color.White };
    var canvas = Realize(button, out _);

    var rest = canvas.RaisePaint().Operations;
    canvas.RaiseMouseMove(50, 14);
    var hovered = canvas.RaisePaint().Operations;
    canvas.RaiseMouseDown(50, 14);
    var pressed = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(rest, Has.Some.Contains("#FFC80000").And.Contains("0,0,100,28"));
      Assert.That(hovered, Has.Some.Contains("#FFCD1919").And.Contains("0,0,100,28"));
      Assert.That(pressed, Has.Some.Contains("#FFD33333").And.Contains("0,0,100,28"));
      Assert.That(pressed, Has.Some.StartsWith("text").And.Contains("#FFFFFFFF"), "the caption keeps its colour");
    });
  }

  [Test]
  public void Given_AnOwnBackColor_Then_TheButtonIsPaintedUntilItIsCleared() {
    var backend = new HeadlessBackend();
    var button = new Button { Text = "Go", Bounds = new(0, 0, 100, 28) };
    Realize(backend, button);
    Assert.That(button.IsNativeWidget, Is.True);

    button.BackColor = Color.Red;
    Assert.That(button.IsNativeWidget, Is.False);
    button.ResetBackColor();
    Assert.That(button.IsNativeWidget, Is.True);
    button.Parent!.BackColor = Color.Red;
    Assert.That(button.IsNativeWidget, Is.True, "a colour of the parent is not the button's");
  }

  [Test]
  public void Given_ABackColorOfTheParent_Then_TheFaceKeepsTheThemes() {
    var button = new Button { Text = "Go", Bounds = new(0, 0, 100, 28), UseNativeWidget = false };
    var canvas = Realize(button, out var backend);
    button.Parent!.BackColor = Color.Red;

    Assert.That(canvas.RaisePaint().Operations, Has.Some.Contains(Hex(backend.Theme.ControlBackground)).And.Contains("0,0,100,28"));
  }

  [Test]
  public void Given_ATransparentBackColor_Then_TheParentShows() {
    var button = new Button { Text = "Go", Bounds = new(0, 0, 100, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.Transparent };
    var canvas = Realize(button, out var backend);
    button.Parent!.BackColor = Color.Red;

    var fills = canvas.RaisePaint().Operations.Where(static o => o.StartsWith("fill", StringComparison.Ordinal) && o.Contains("0,0,100,28", StringComparison.Ordinal));
    Assert.That(fills, Has.All.Contains("#FFFF0000").And.Not.Empty, backend.Theme.ToString());
  }

  [Test]
  public void Given_AnOwnBackColorAndFlatColors_Then_TheFlatOnesWin() {
    var button = new Button { Text = "Go", Bounds = new(0, 0, 100, 28), FlatStyle = FlatStyle.Flat, BackColor = Color.Red, FlatMouseOverBackColor = Color.Lime };
    var canvas = Realize(button, out _);
    canvas.RaiseMouseMove(50, 14);

    Assert.That(canvas.RaisePaint().Operations, Has.Some.Contains("#FF00FF00").And.Contains("0,0,100,28"));
  }

  [Test]
  public void Given_ACheckedToggleWithAnOwnBackColor_Then_ItsFaceIsThatColourPressed() {
    var box = new CheckBox { Bounds = new(0, 0, 80, 28), Appearance = Appearance.Button, BackColor = Color.FromArgb(200, 0, 0), ForeColor = Color.White, Checked = true };
    var canvas = Realize(box, out _);

    Assert.That(canvas.RaisePaint().Operations, Has.Some.Contains("#FFD33333").And.Contains("0,0,80,28"));
  }

  [Test]
  public void Given_ADisabledButtonWithAnOwnBackColor_Then_TheFaceKeepsItAndTheCaptionIsTheDisabledText() {
    var button = new Button { Text = "Go", Bounds = new(0, 0, 100, 28), BackColor = Color.FromArgb(200, 0, 0), ForeColor = Color.White, Enabled = false };
    var canvas = Realize(button, out var backend);
    canvas.RaiseMouseMove(50, 14);

    var operations = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(operations, Has.Some.Contains("#FFC80000").And.Contains("0,0,100,28"), "the colour at rest, whatever the pointer does");
      Assert.That(operations, Has.Some.StartsWith("text").And.Contains(Hex(backend.Theme.DisabledText)));
    });
  }

  [Test]
  public void Given_ASystemButtonWithAnOwnBackColor_Then_ThePlatformDrawsIt() {
    var backend = new HeadlessBackend();
    var button = new Button { Text = "Go", Bounds = new(0, 0, 100, 28), FlatStyle = FlatStyle.System, BackColor = Color.Red };
    Realize(backend, button);
    Assert.That(button.IsNativeWidget, Is.True);

    button.FlatStyle = FlatStyle.Standard;
    Assert.That(button.IsNativeWidget, Is.False);
  }

  [Test]
  public void Given_ASystemToggleWithAnOwnBackColor_Then_TheFaceKeepsTheThemes() {
    var box = new CheckBox { Bounds = new(0, 0, 80, 28), Appearance = Appearance.Button, FlatStyle = FlatStyle.System, BackColor = Color.Red };
    var canvas = Realize(box, out var backend);

    var operations = canvas.RaisePaint().Operations;
    Assert.That(operations, Has.Some.Contains(Hex(backend.Theme.ControlBackground)).And.Contains("0,0,80,28"));
    Assert.That(operations.Where(static o => o.Contains("0,0,80,28", StringComparison.Ordinal)), Has.None.Contains("#FFFF0000"));
  }

  // --- Flat colours --------------------------------------------------------------------------------

  [Test]
  public void Given_AFlatBorderColor_Then_AFlatFaceWearsItAtTheBorderSize() {
    var button = new Button { Text = "Go", Bounds = new(0, 0, 100, 28), FlatStyle = FlatStyle.Flat, FlatBorderColor = Color.Red, FlatBorderSize = 2 };
    var canvas = Realize(button, out _);

    Assert.That(canvas.RaisePaint().Operations, Has.Some.EqualTo("rect #FFFF0000 0,0,100,28"));
  }

  [Test]
  public void Given_FlatMouseColors_Then_HoverAndPressFillTheFace() {
    var button = new Button {
      Text = "Go", Bounds = new(0, 0, 100, 28), FlatStyle = FlatStyle.Flat,
      FlatMouseOverBackColor = Color.Lime, FlatMouseDownBackColor = Color.Blue,
    };
    var canvas = Realize(button, out _);

    canvas.RaiseMouseMove(50, 14);
    var hovered = canvas.RaisePaint().Operations;
    canvas.RaiseMouseDown(50, 14);
    var pressed = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(hovered, Has.Some.Contains("#FF00FF00").And.Contains("0,0,100,28"));
      Assert.That(pressed, Has.Some.Contains("#FF0000FF").And.Contains("0,0,100,28"));
    });
  }

  [Test]
  public void Given_AFlatToggle_Then_TheCheckedColorFillsItWhileChecked() {
    var box = new CheckBox { Bounds = new(0, 0, 80, 28), Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat, FlatCheckedBackColor = Color.Orange, Checked = true };
    var canvas = Realize(box, out _);

    Assert.That(canvas.RaisePaint().Operations, Has.Some.Contains(Hex(Color.Orange)).And.Contains("0,0,80,28"));
  }

  [Test]
  public void Given_AStandardFace_Then_TheFlatColorsAreIgnored() {
    var button = new Button { Text = "Go", Bounds = new(0, 0, 100, 28), UseNativeWidget = false, FlatMouseOverBackColor = Color.Lime };
    var canvas = Realize(button, out _);

    canvas.RaiseMouseMove(50, 14);

    Assert.That(canvas.RaisePaint().Operations, Has.None.Contains("#FF00FF00"));
  }

  [Test]
  public void Given_AFlatCheckBox_Then_ItIsPaintedWithAFlatGlyphInTheFlatColors() {
    var backend = new HeadlessBackend { OfferNativeCheckBox = true };
    var box = new CheckBox { Text = "Go", Bounds = new(0, 0, 120, 24), FlatStyle = FlatStyle.Flat, FlatBorderColor = Color.Red };
    Realize(backend, box);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();

    var operations = canvas.RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(box.IsNativeWidget, Is.False, "no platform check box is flat");
      Assert.That(operations, Has.Some.StartsWith("rect #FFFF0000 0,5,14,14"));
    });
  }

  [Test]
  public void Given_ANegativeFlatBorderSize_Then_ItIsRejected()
    => Assert.That(() => new RadioButton().FlatBorderSize = -1, Throws.TypeOf<ArgumentOutOfRangeException>());

  [Test]
  public void Given_ButtonsAtTheirDefaults_Then_NoLazyPartIsAllocated() {
    var button = new Button();
    var bytes = Measure(() => {
      button.Command = null;
      button.TextAlign = ContentAlignment.MiddleCenter;
      button.FlatStyle = FlatStyle.Standard;
      button.FlatBorderColor = Color.Empty;
      _ = button.ImageList;
      _ = button.FlatMouseOverBackColor;
    });

    Assert.That(bytes, Is.Zero);
  }

  private static long Measure(Action action) => AllocationMeter.Measure(action, 1, warmups: 1);
}
