using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>Control.Capture</c>, the mouse a press on an owner-drawn control holds until its release.</summary>
[TestFixture]
internal sealed class ControlCaptureTests {
  private static (Panel Panel, HeadlessCanvasPeer Canvas) Shown() {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var panel = new Panel { Bounds = new(0, 0, 100, 100) };
    form.Controls.Add(panel);
    Application.Run(form, backend);
    return (panel, backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, panel.Peer)));
  }

  [Test]
  public void Given_A_press_When_it_is_in_flight_Then_the_control_has_the_capture_until_the_release() {
    var (panel, canvas) = Shown();
    bool? during = null;
    panel.MouseDown += (_, _) => during = panel.Capture;

    canvas.RaiseMouseDown(10, 10);
    canvas.RaiseMouseUp(10, 10);

    Assert.Multiple(() => {
      Assert.That(during, Is.True);
      Assert.That(panel.Capture, Is.False);
    });
  }

  [Test]
  public void Given_A_press_When_Capture_is_set_false_Then_the_capture_ends_with_MouseCaptureChanged_and_the_release_is_no_click() {
    var (panel, canvas) = Shown();
    var changes = 0;
    var clicks = 0;
    panel.MouseCaptureChanged += (_, _) => ++changes;
    panel.Click += (_, _) => ++clicks;
    panel.MouseDown += (_, _) => panel.Capture = false;

    canvas.RaiseMouseDown(10, 10);
    var after = panel.Capture;
    canvas.RaiseMouseUp(10, 10);

    Assert.Multiple(() => {
      Assert.That(after, Is.False);
      Assert.That(changes, Is.EqualTo(1));
      Assert.That(canvas.CaptureReleases, Is.EqualTo(1));
      Assert.That(clicks, Is.Zero);
    });
  }

  [Test]
  public void Given_No_press_When_Capture_is_set_Then_nothing_changes() {
    var (panel, canvas) = Shown();

    panel.Capture = true;
    var asked = panel.Capture;
    panel.Capture = false;

    Assert.Multiple(() => {
      Assert.That(asked, Is.False, "the toolkit takes no capture without a press");
      Assert.That(canvas.CaptureReleases, Is.Zero);
    });
  }

  [Test]
  public void An_unrealized_or_native_control_has_no_capture() {
    Assert.Multiple(() => {
      Assert.That(new Panel().Capture, Is.False);
      Assert.That(new TextBox().Capture, Is.False);
    });
  }
}
