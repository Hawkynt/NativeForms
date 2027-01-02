using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ToolTip.UseFading"/>: a toolkit tip fades in over <see cref="ToolTip.FadeMilliseconds"/>
/// on the shared <see cref="FrameClock"/> — and appears at once when the user asked for reduced motion.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ToolTipFadeTests {
  private TimeSpan _now;
  private Func<TimeSpan> _previousNow = null!;
  private ToolTip? _toolTip;

  [SetUp]
  public void FakeTime() {
    _now = TimeSpan.FromSeconds(10);
    _previousNow = FrameClock.Now;
    FrameClock.Now = () => _now;
  }

  [TearDown]
  public void Restore() {
    _toolTip?.Dispose(); // leaves the frame clock
    FrameClock.Now = _previousNow;
  }

  private HeadlessPopupPeer ShowTip(HeadlessBackend backend, bool useFading = true) {
    var panel = new Panel { Bounds = new(10, 10, 200, 150) };
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    _toolTip = new ToolTip { UseFading = useFading };
    _toolTip.SetToolTip(panel, "hint");

    canvas.RaiseMouseMove(20, 30);
    backend.Timers[0].FireTick();

    // The frame clock's timer is armed by the next loop start, as an app's would be by its running loop.
    Application.Run(new Form(), backend);
    return backend.Created.OfType<HeadlessPopupPeer>().Single();
  }

  private static HeadlessTimerPeer FrameTimer(HeadlessBackend backend)
      => backend.Timers.Single(t => t.StartedIntervals.Contains(FrameClock.FrameIntervalMilliseconds));

  [Test]
  public void A_fading_tip_starts_transparent_and_reaches_full_opacity_after_the_fade_time() {
    var backend = new HeadlessBackend { ClientAreaAnimation = true };
    var popup = this.ShowTip(backend);
    var frames = FrameTimer(backend);

    _now += TimeSpan.FromMilliseconds(ToolTip.FadeMilliseconds / 2.0);
    frames.FireTick();
    var half = popup.OpacityCalls[^1];
    _now += TimeSpan.FromMilliseconds(ToolTip.FadeMilliseconds);
    frames.FireTick();

    Assert.Multiple(() => {
      Assert.That(popup.OpacityCalls[0], Is.Zero, "shown transparent");
      Assert.That(half, Is.EqualTo(0.5).Within(0.01));
      Assert.That(popup.OpacityCalls[^1], Is.EqualTo(1), "clamped at opaque");
      Assert.That(FrameClock.IsRunning, Is.False, "the fade leaves the clock once done");
    });
  }

  [Test]
  public void With_reduced_motion_the_tip_appears_at_once() {
    var backend = new HeadlessBackend { ClientAreaAnimation = false };

    var popup = this.ShowTip(backend);

    Assert.Multiple(() => {
      Assert.That(popup.OpacityCalls, Is.EqualTo(new[] { 1.0 }));
      Assert.That(FrameClock.IsRunning, Is.False);
    });
  }

  [Test]
  public void Without_fading_the_tip_appears_at_once() {
    var backend = new HeadlessBackend { ClientAreaAnimation = true };

    var popup = this.ShowTip(backend, useFading: false);

    Assert.Multiple(() => {
      Assert.That(popup.OpacityCalls, Is.EqualTo(new[] { 1.0 }));
      Assert.That(FrameClock.IsRunning, Is.False);
    });
  }

  [Test]
  public void Hiding_a_tip_mid_fade_leaves_the_frame_clock() {
    var backend = new HeadlessBackend { ClientAreaAnimation = true };
    this.ShowTip(backend);
    Assume.That(FrameClock.IsRunning, Is.True);

    _toolTip!.Hide();

    Assert.That(FrameClock.IsRunning, Is.False);
  }
}
