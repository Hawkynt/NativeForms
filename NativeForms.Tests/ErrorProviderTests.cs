using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#347: the error provider — an icon beside a control that fails validation, its message as a tip.</summary>
[TestFixture]
internal sealed class ErrorProviderTests {
  private static readonly Color _Red = GlyphRenderer.Warning;

  /// <summary>A shown form holding a text box at (10, 10) sized 100×20.</summary>
  private static TextBox CreateField(out Form form, out HeadlessBackend backend) {
    var field = new TextBox { Bounds = new(10, 10, 100, 20) };
    form = new Form { ClientSize = new(400, 300) };
    form.Controls.Add(field);
    backend = new HeadlessBackend();
    Application.Run(form, backend);
    return field;
  }

  private static ErrorProviderIcon? IconOf(Control control)
      => control.Parent?.Controls.OfType<ErrorProviderIcon>().SingleOrDefault(i => ReferenceEquals(i.Target, control));

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  private static bool PaintsGlyph(ErrorProviderIcon icon)
      => CanvasOf(icon).RaisePaint().Operations.Exists(o => o.StartsWith($"fillellipse #{_Red.ToArgb():X8}", StringComparison.Ordinal));

  // --- Given SetError(textBox, "Required") ------------------------------------------------------

  [Test]
  public void Given_AnError_Then_AnIconAppearsRightOfTheControl() {
    var field = CreateField(out _, out _);
    using var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };

    errors.SetError(field, "Required");

    var icon = IconOf(field);
    Assert.That(icon, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(errors.GetError(field), Is.EqualTo("Required"));
      Assert.That(icon!.Bounds, Is.EqualTo(new Rectangle(110, 12, 16, 16)), "MiddleRight, no padding: right edge, centred");
      Assert.That(CanvasOf(icon).Bounds, Is.EqualTo(icon.Bounds), "realized with the form that is already shown");
      Assert.That(CanvasOf(icon).Visible, Is.True);
      Assert.That(PaintsGlyph(icon), Is.True, "the standard icon: a red disc");
    });
  }

  [Test]
  public void Given_AnError_When_TheIconIsHovered_Then_TheMessageShowsAsATip() {
    var field = CreateField(out _, out var backend);
    using var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
    errors.SetError(field, "Required");
    var canvas = CanvasOf(IconOf(field)!);

    canvas.RaiseMouseMove(4, 4);
    backend.Timers.Single(t => t.StartedIntervals.Contains(500)).FireTick();

    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.RaisePaint().DrewText("Required"), Is.True);
    });
  }

  [Test]
  public void Given_AnError_When_ItIsClearedWithAnEmptyMessage_Then_TheIconDisappears() {
    var field = CreateField(out var form, out _);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");

    errors.SetError(field, "");

    Assert.Multiple(() => {
      Assert.That(IconOf(field), Is.Null);
      Assert.That(form.Controls.OfType<ErrorProviderIcon>(), Is.Empty);
      Assert.That(errors.GetError(field), Is.Empty);
    });
  }

  [Test]
  public void Given_ANullMessage_Then_ItClearsLikeAnEmptyOne() {
    var field = CreateField(out _, out _);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");

    errors.SetError(field, null);

    Assert.That(IconOf(field), Is.Null);
  }

  [Test]
  public void Given_AControlWithoutAnError_Then_GetErrorIsEmptyAndNoIconExists() {
    var field = CreateField(out var form, out _);
    using var errors = new ErrorProvider();

    errors.SetError(field, "");

    Assert.Multiple(() => {
      Assert.That(errors.GetError(field), Is.Empty);
      Assert.That(form.Controls.OfType<ErrorProviderIcon>(), Is.Empty);
    });
  }

  [Test]
  public void Given_ANullControl_Then_TheCallsThrow() {
    using var errors = new ErrorProvider();
    Assert.Multiple(() => {
      Assert.That(() => errors.SetError(null!, "x"), Throws.ArgumentNullException);
      Assert.That(() => errors.GetError(null!), Throws.ArgumentNullException);
      Assert.That(() => errors.SetIconAlignment(null!, ErrorIconAlignment.TopLeft), Throws.ArgumentNullException);
      Assert.That(() => errors.SetIconPadding(null!, 1), Throws.ArgumentNullException);
    });
  }

  [Test]
  public void Given_AnErrorOnAnUnshownForm_Then_TheIconRealizesWithTheForm() {
    var field = new TextBox { Bounds = new(10, 10, 100, 20) };
    var form = new Form { ClientSize = new(400, 300) };
    form.Controls.Add(field);
    using var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };
    errors.SetError(field, "Required");
    Assert.That(IconOf(field)!.Peer, Is.Null, "nothing native before the form is shown");

    Application.Run(form, new HeadlessBackend());

    Assert.That(CanvasOf(IconOf(field)!).Bounds, Is.EqualTo(new Rectangle(110, 12, 16, 16)));
  }

  // --- Placement ---------------------------------------------------------------------------------

  [TestCase(ErrorIconAlignment.TopLeft, 0, 4, 10, TestName = "TopLeft: left of the control, top edges level")]
  [TestCase(ErrorIconAlignment.TopRight, 0, 120, 10)]
  [TestCase(ErrorIconAlignment.MiddleLeft, 0, 4, 12)]
  [TestCase(ErrorIconAlignment.MiddleRight, 0, 120, 12)]
  [TestCase(ErrorIconAlignment.BottomLeft, 0, 4, 14)]
  [TestCase(ErrorIconAlignment.BottomRight, 0, 120, 14)]
  [TestCase(ErrorIconAlignment.MiddleRight, 5, 125, 12, TestName = "padding moves a right icon further right")]
  [TestCase(ErrorIconAlignment.MiddleLeft, 5, 0, 12, TestName = "a left icon never leaves the parent")]
  public void Given_AnAlignmentAndPadding_Then_TheIconSitsThere(ErrorIconAlignment alignment, int padding, int x, int y) {
    var field = new TextBox { Bounds = new(20, 10, 100, 20) };
    var form = new Form { ClientSize = new(400, 300) };
    form.Controls.Add(field);
    Application.Run(form, new HeadlessBackend());
    using var errors = new ErrorProvider();
    errors.SetIconAlignment(field, alignment);
    errors.SetIconPadding(field, padding);

    errors.SetError(field, "Required");

    Assert.Multiple(() => {
      Assert.That(IconOf(field)!.Bounds, Is.EqualTo(new Rectangle(x, y, 16, 16)));
      Assert.That(errors.GetIconAlignment(field), Is.EqualTo(alignment));
      Assert.That(errors.GetIconPadding(field), Is.EqualTo(padding));
    });
  }

  [Test]
  public void Given_AShownIcon_When_TheAlignmentChanges_Then_ItMoves() {
    var field = CreateField(out _, out _);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");

    errors.SetIconAlignment(field, ErrorIconAlignment.TopRight);
    errors.SetIconPadding(field, 2);

    Assert.That(IconOf(field)!.Bounds, Is.EqualTo(new Rectangle(112, 10, 16, 16)));
  }

  [Test]
  public void Given_RightToLeft_Then_TheAlignmentIsMirrored() {
    var field = CreateField(out _, out _);
    using var errors = new ErrorProvider();
    var changes = 0;
    errors.RightToLeftChanged += (_, _) => ++changes;
    errors.SetError(field, "Required");

    errors.RightToLeft = true;
    var mirroredDefault = IconOf(field)!.Bounds;
    errors.SetIconAlignment(field, ErrorIconAlignment.TopLeft);
    var mirroredLeft = IconOf(field)!.Bounds;
    errors.RightToLeft = true;

    Assert.Multiple(() => {
      Assert.That(mirroredDefault, Is.EqualTo(new Rectangle(0, 12, 16, 16)), "MiddleRight reads as MiddleLeft");
      Assert.That(mirroredLeft, Is.EqualTo(new Rectangle(110, 10, 16, 16)), "TopLeft reads as TopRight");
      Assert.That(errors.GetIconAlignment(field), Is.EqualTo(ErrorIconAlignment.TopLeft), "the stored alignment stays as set");
      Assert.That(changes, Is.EqualTo(1), "raised once per change");
    });

    errors.RightToLeft = false;
    Assert.That(IconOf(field)!.Bounds, Is.EqualTo(new Rectangle(0, 10, 16, 16)), "back to the left");
  }

  [Test]
  public void Given_AControlNeverMarked_Then_ItHasTheDefaults() {
    using var errors = new ErrorProvider();
    var field = new TextBox();
    Assert.Multiple(() => {
      Assert.That(errors.GetIconAlignment(field), Is.EqualTo(ErrorIconAlignment.MiddleRight));
      Assert.That(errors.GetIconPadding(field), Is.Zero);
      Assert.That(errors.BlinkRate, Is.EqualTo(250));
      Assert.That(errors.BlinkStyle, Is.EqualTo(ErrorBlinkStyle.BlinkIfDifferentError));
      Assert.That(errors.Icon, Is.Null);
    });
  }

  [Test]
  public void Given_ACustomIcon_Then_ItIsDrawnAtItsOwnSize() {
    var field = CreateField(out _, out _);
    using var image = new HeadlessImage(20, 12);
    using var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink, Icon = image };

    errors.SetError(field, "Required");

    var icon = IconOf(field)!;
    var g = CanvasOf(icon).RaisePaint();
    Assert.Multiple(() => {
      Assert.That(icon.Bounds, Is.EqualTo(new Rectangle(110, 14, 20, 12)));
      Assert.That(g.DrawnImages, Is.EqualTo(new[] { image }));
    });
  }

  [Test]
  public void Given_AShownIcon_When_TheIconChanges_Then_ItResizesAndRepaints() {
    var field = CreateField(out _, out _);
    using var image = new HeadlessImage(24, 24);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");

    errors.Icon = image;

    Assert.That(IconOf(field)!.Bounds, Is.EqualTo(new Rectangle(110, 8, 24, 24)));
  }

  // --- Following the control ---------------------------------------------------------------------

  [Test]
  public void Given_AnIcon_When_TheControlMovesOrResizes_Then_TheIconFollows() {
    var field = CreateField(out _, out _);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");

    field.Location = new(50, 40);
    Assert.That(IconOf(field)!.Bounds, Is.EqualTo(new Rectangle(150, 42, 16, 16)));

    field.Size = new(60, 30);
    Assert.That(IconOf(field)!.Bounds, Is.EqualTo(new Rectangle(110, 47, 16, 16)));
  }

  [Test]
  public void Given_AnIcon_When_TheControlIsHiddenAndShown_Then_TheIconFollows() {
    var field = CreateField(out _, out _);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");
    var icon = IconOf(field)!;

    field.Visible = false;
    Assert.Multiple(() => {
      Assert.That(icon.Visible, Is.False);
      Assert.That(CanvasOf(icon).Visible, Is.False);
    });

    field.Visible = true;
    Assert.That(CanvasOf(icon).Visible, Is.True);
  }

  [Test]
  public void Given_AnErrorOnAHiddenControl_Then_TheIconStartsHidden() {
    var field = CreateField(out _, out _);
    field.Visible = false;
    using var errors = new ErrorProvider();

    errors.SetError(field, "Required");

    Assert.That(IconOf(field)!.Visible, Is.False);
  }

  [Test]
  public void Given_AnIcon_When_TheControlMovesToAnotherParent_Then_TheIconGoesWithIt() {
    var field = CreateField(out var form, out _);
    var panel = new Panel { Bounds = new(0, 100, 300, 100) };
    form.Controls.Add(panel);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");

    form.Controls.Remove(field);
    Assert.That(form.Controls.OfType<ErrorProviderIcon>(), Is.Empty, "leaves with its control");

    panel.Controls.Add(field);
    Assert.Multiple(() => {
      Assert.That(IconOf(field)!.Parent, Is.SameAs(panel));
      Assert.That(CanvasOf(IconOf(field)!).Bounds, Is.EqualTo(new Rectangle(110, 12, 16, 16)));
    });
  }

  [Test]
  public void Given_AnIcon_When_TheParentIsCleared_Then_NothingIsLeftBehind() {
    var field = CreateField(out var form, out _);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");

    form.Controls.Clear();
    form.Controls.Add(field);

    Assert.That(form.Controls.OfType<ErrorProviderIcon>().Count(), Is.EqualTo(1), "back once, not twice");
  }

  [Test]
  public void Given_AnErrorOnAnOrphan_Then_TheIconAppearsOnceItHasAParent() {
    var field = new TextBox { Bounds = new(10, 10, 100, 20) };
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");
    var form = new Form();

    form.Controls.Add(field);

    Assert.That(IconOf(field), Is.Not.Null);
  }

  [Test]
  public void Given_AnErrorInAFlowLayoutPanel_Then_TheIconTakesNoSlot() {
    var first = new TextBox { Size = new(100, 20) };
    var second = new TextBox { Size = new(100, 20) };
    var flow = new FlowLayoutPanel { Bounds = new(0, 0, 400, 100) };
    flow.Controls.AddRange(first, second);
    var form = new Form();
    form.Controls.Add(flow);
    Application.Run(form, new HeadlessBackend());
    var before = second.Bounds;
    using var errors = new ErrorProvider();

    errors.SetError(first, "Required");
    flow.PerformLayout();

    Assert.Multiple(() => {
      Assert.That(second.Bounds, Is.EqualTo(before));
      Assert.That(IconOf(first)!.Bounds.Location, Is.EqualTo(new Point(first.Bounds.Right, first.Bounds.Top + 2)));
    });
  }

  [Test]
  public void Given_AnErrorInATableLayoutPanel_Then_TheIconTakesNoCell() {
    var first = new TextBox();
    var second = new TextBox();
    var table = new TableLayoutPanel { Bounds = new(0, 0, 400, 100), ColumnCount = 2, RowCount = 1 };
    table.Controls.Add(first);
    table.Controls.Add(second);
    var form = new Form();
    form.Controls.Add(table);
    Application.Run(form, new HeadlessBackend());
    var before = second.Bounds;
    using var errors = new ErrorProvider();

    errors.SetError(first, "Required");
    table.PerformLayout();

    Assert.Multiple(() => {
      Assert.That(second.Bounds, Is.EqualTo(before));
      Assert.That(IconOf(first)!.Bounds.Left, Is.EqualTo(first.Bounds.Right));
    });
  }

  [Test]
  public void Given_AnIcon_Then_TabSkipsIt() {
    var field = CreateField(out _, out _);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");

    Assert.That(IconOf(field)!.TabStop, Is.False);
  }

  // --- Blinking ----------------------------------------------------------------------------------

  [Test]
  public void Given_ANewError_Then_TheIconBlinksFiveTimesAndStaysLit() {
    var field = CreateField(out _, out var backend);
    using var errors = new ErrorProvider();

    errors.SetError(field, "Required");

    var icon = IconOf(field)!;
    var timer = backend.Timers.Single();
    Assert.That(timer.StartedIntervals, Is.EqualTo(new[] { 250 }));

    var lit = new List<bool>();
    for (var i = 0; i < 10; ++i) {
      timer.FireTick();
      lit.Add(PaintsGlyph(icon));
    }

    Assert.Multiple(() => {
      Assert.That(lit, Is.EqualTo(new[] { false, true, false, true, false, true, false, true, false, true }));
      Assert.That(timer.IsRunning, Is.False, "the blink ends lit");
    });
  }

  [Test]
  public void Given_BlinkIfDifferentError_When_TheSameMessageIsSetAgain_Then_ItDoesNotBlink() {
    var field = CreateField(out _, out var backend);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");
    var timer = backend.Timers.Single();
    for (var i = 0; i < 10; ++i)
      timer.FireTick();

    errors.SetError(field, "Required");
    Assert.That(timer.IsRunning, Is.False, "same message");

    errors.SetError(field, "Too long");
    Assert.That(timer.IsRunning, Is.True, "a different message");
  }

  [Test]
  public void Given_AlwaysBlink_Then_TheIconKeepsBlinking() {
    var field = CreateField(out _, out var backend);
    using var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.AlwaysBlink };
    errors.SetError(field, "Required");
    var icon = IconOf(field)!;
    var timer = backend.Timers.Single();

    for (var i = 0; i < 40; ++i)
      timer.FireTick();

    Assert.That(timer.IsRunning, Is.True);
    timer.FireTick();
    var first = PaintsGlyph(icon);
    timer.FireTick();
    Assert.That(PaintsGlyph(icon), Is.Not.EqualTo(first));
  }

  [Test]
  public void Given_NeverBlink_Then_NoTimerRunsAndTheIconIsLit() {
    var field = CreateField(out _, out var backend);
    using var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.NeverBlink };

    errors.SetError(field, "Required");

    Assert.Multiple(() => {
      Assert.That(backend.Timers.Where(t => t.IsRunning), Is.Empty);
      Assert.That(PaintsGlyph(IconOf(field)!), Is.True);
    });
  }

  [Test]
  public void Given_ABlinkingIcon_When_NeverBlinkIsChosen_Then_ItStopsLit() {
    var field = CreateField(out _, out var backend);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");
    var timer = backend.Timers.Single();
    timer.FireTick();

    errors.BlinkStyle = ErrorBlinkStyle.NeverBlink;

    Assert.Multiple(() => {
      Assert.That(timer.IsRunning, Is.False);
      Assert.That(PaintsGlyph(IconOf(field)!), Is.True);
    });
  }

  [Test]
  public void Given_ABlinkRate_Then_ItPacesTheBlinkAndZeroTurnsBlinkingOff() {
    var field = CreateField(out _, out var backend);
    using var errors = new ErrorProvider { BlinkRate = 100 };
    errors.SetError(field, "Required");
    Assert.That(backend.Timers.Single().StartedIntervals, Is.EqualTo(new[] { 100 }));

    errors.BlinkRate = 0;

    Assert.Multiple(() => {
      Assert.That(errors.BlinkStyle, Is.EqualTo(ErrorBlinkStyle.NeverBlink));
      Assert.That(() => errors.BlinkRate = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
    errors.BlinkStyle = ErrorBlinkStyle.AlwaysBlink;
    Assert.That(errors.BlinkStyle, Is.EqualTo(ErrorBlinkStyle.NeverBlink), "no blinking at a rate of zero");
  }

  [Test]
  public void Given_AnErrorBeforeTheLoopRuns_Then_TheBlinkStartsWithTheForm() {
    var field = new TextBox { Bounds = new(10, 10, 100, 20) };
    var form = new Form();
    form.Controls.Add(field);
    using var errors = new ErrorProvider { BlinkStyle = ErrorBlinkStyle.AlwaysBlink };
    errors.SetError(field, "Required");
    var backend = new HeadlessBackend();

    Application.Run(form, backend);

    Assert.That(backend.Timers.Single().IsRunning, Is.True);
  }

  // --- Accessibility, Clear, Dispose -------------------------------------------------------------

  [Test]
  public void Given_AnError_Then_AssistiveTechnologyHearsItWithTheDescription() {
    var field = CreateField(out _, out _);
    var peer = (HeadlessPeer)field.Peer!;
    using var errors = new ErrorProvider();

    errors.SetError(field, "Required");
    Assert.Multiple(() => {
      Assert.That(peer.AccessibleDescription, Is.EqualTo("Required"));
      Assert.That(field.AccessibilityObject.Description, Is.EqualTo("Required"));
      Assert.That(field.AccessibleDescription, Is.Null, "the author's own description is not overwritten");
      Assert.That(IconOf(field)!.AccessibilityObject.Name, Is.EqualTo("Required"));
      Assert.That(IconOf(field)!.AccessibilityObject.Role, Is.EqualTo(AccessibleRole.Graphic));
    });

    field.AccessibleDescription = "Your e-mail address.";
    Assert.That(peer.AccessibleDescription, Is.EqualTo("Your e-mail address. Required"));

    errors.SetError(field, "");
    Assert.That(peer.AccessibleDescription, Is.EqualTo("Your e-mail address."));
  }

  [Test]
  public void Given_SeveralErrors_When_Cleared_Then_EveryIconAndSettingIsGone() {
    var field = CreateField(out var form, out _);
    var other = new TextBox { Bounds = new(10, 50, 100, 20) };
    form.Controls.Add(other);
    using var errors = new ErrorProvider();
    errors.SetError(field, "Required");
    errors.SetError(other, "Too short");
    errors.SetIconPadding(other, 4);

    errors.Clear();

    Assert.Multiple(() => {
      Assert.That(form.Controls.OfType<ErrorProviderIcon>(), Is.Empty);
      Assert.That(errors.GetError(field), Is.Empty);
      Assert.That(errors.GetIconPadding(other), Is.Zero);
      Assert.That(((HeadlessPeer)other.Peer!).AccessibleDescription, Is.Null);
    });

    field.Location = new(20, 20);
    Assert.That(form.Controls.OfType<ErrorProviderIcon>(), Is.Empty, "no longer following the control");
  }

  [Test]
  public void Given_AProvider_When_Disposed_Then_ItsIconsGoAndItsControlsAreReleased() {
    var field = CreateField(out var form, out var backend);
    var errors = new ErrorProvider();
    errors.SetError(field, "Required");

    errors.Dispose();
    form.Controls.Remove(field);
    form.Controls.Add(field);

    Assert.Multiple(() => {
      Assert.That(form.Controls.OfType<ErrorProviderIcon>(), Is.Empty);
      Assert.That(backend.Timers.Where(t => t.IsRunning), Is.Empty);
      Assert.That(((HeadlessPeer)field.Peer!).AccessibleDescription, Is.Null);
    });
  }

  [Test]
  public void Given_TwoProviders_Then_EachKeepsItsOwnIcon() {
    var field = CreateField(out var form, out _);
    using var errors = new ErrorProvider();
    using var warnings = new ErrorProvider();
    warnings.SetIconAlignment(field, ErrorIconAlignment.MiddleLeft);

    errors.SetError(field, "Required");
    warnings.SetError(field, "Unusual");
    errors.SetError(field, "");

    Assert.Multiple(() => {
      Assert.That(form.Controls.OfType<ErrorProviderIcon>().Count(), Is.EqualTo(1));
      Assert.That(warnings.GetError(field), Is.EqualTo("Unusual"));
    });
  }
}
