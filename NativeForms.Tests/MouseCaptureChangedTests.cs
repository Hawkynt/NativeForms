using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.MouseCaptureChanged"/> (#441): a press captures the mouse until its release, and the
/// control hears when the capture goes — released, handed to an operating-system drag, or taken away.
/// </summary>
[TestFixture]
internal sealed class MouseCaptureChangedTests {
  private sealed class Surface : OwnerDrawnControl;

  private static (Surface Control, HeadlessCanvasPeer Canvas, List<string> Events) Create() {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var control = new Surface { Bounds = new(0, 0, 50, 50) };
    form.Controls.Add(control);
    form.RealizeWindow(new HeadlessBackend());
    ((HeadlessPeer)control.Peer!).ScreenOrigin = Point.Empty;
    var events = new List<string>();
    control.MouseUp += (_, _) => events.Add("up");
    control.MouseClick += (_, _) => events.Add("click");
    control.MouseCaptureChanged += (sender, _) => {
      Assert.That(sender, Is.SameAs(control));
      events.Add("capture");
    };
    return (control, (HeadlessCanvasPeer)control.Peer!, events);
  }

  [Test]
  public void Given_APress_When_ItIsReleased_Then_TheCaptureChangesAfterMouseUp() {
    var (_, canvas, events) = Create();

    canvas.RaiseMouseDown(10, 10);
    canvas.RaiseMouseUp(10, 10);

    Assert.That(events, Is.EqualTo(new[] { "click", "up", "capture" }));
  }

  [Test]
  public void Given_NoPress_When_AReleaseArrives_Then_NothingChanges() {
    var (_, canvas, events) = Create();

    canvas.RaiseMouseUp(10, 10);

    Assert.That(events, Is.EqualTo(new[] { "up" }));
  }

  [Test]
  public void Given_APress_When_ThePlatformTakesTheMouse_Then_TheCaptureChanges_AndTheReleaseIsNoClick() {
    var (_, canvas, events) = Create();

    canvas.RaiseMouseDown(10, 10);
    canvas.RaiseCaptureLost();
    canvas.RaiseCaptureLost(); // a second loss of a capture already gone is nothing
    canvas.RaiseMouseUp(10, 10);

    Assert.That(events, Is.EqualTo(new[] { "capture", "up" }));
  }

  [Test]
  public void Given_ACaptureLostWithoutAPress_Then_NothingIsRaised() {
    var (_, canvas, events) = Create();

    canvas.RaiseCaptureLost();

    Assert.That(events, Is.Empty);
  }

  [Test]
  public void Given_ADisabledControl_When_ThePressItTookIsReleased_Then_TheCaptureStillChanges() {
    var (control, canvas, events) = Create();

    canvas.RaiseMouseDown(10, 10);
    control.Enabled = false;
    canvas.RaiseMouseUp(10, 10);

    Assert.That(events, Is.EqualTo(new[] { "capture" }), "no MouseUp on a disabled control, but the capture it held is gone");
  }

  [Test]
  public void Given_AnInProcessDrag_When_ItIsDropped_Then_TheReleaseEndsTheCapture() {
    var (control, canvas, events) = Create();

    canvas.RaiseMouseDown(10, 10);
    control.DoDragDrop("payload", DragDropEffects.Copy);
    canvas.RaiseMouseMove(20, 10);
    canvas.RaiseMouseUp(20, 10);

    Assert.That(events, Is.EqualTo(new[] { "capture" }));
  }

  [Test]
  public void Given_ADragHandedToThePlatform_Then_TheCaptureChanges() {
    var (control, canvas, events) = Create();
    var file = Path.Combine(TestContext.CurrentContext.WorkDirectory, "nf-capture-" + Guid.NewGuid().ToString("N"));
    File.WriteAllText(file, "x");
    try {
      canvas.NativeFileDrag = (_, _, _) => true;

      canvas.RaiseMouseDown(10, 10);
      control.DoDragDrop(new[] { file }, DragDropEffects.Copy);
      canvas.RaiseMouseMove(400, 10);

      Assert.That(events, Is.EqualTo(new[] { "capture" }));
    } finally {
      File.Delete(file);
    }
  }
}
