using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s <c>ImageAnimator</c> from the compatibility package, over the toolkit's time-derived frames.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsImageAnimatorTests {
  /// <summary>Two 1x1 frames of <paramref name="delay"/> ms each, played once so the last frame stays.</summary>
  private static AnimatedImage TwoFrames(int delay) => new(new DecodedImage(1, 1, [new([unchecked((int)0xFFFF0000)], delay), new([unchecked((int)0xFF0000FF)], delay)], loopCount: 1));

  private static void RunLoop(HeadlessBackend backend, Action inLoop) {
    backend.RunAction = () => { inLoop(); Application.ExitThread(); };
    Application.Run(new Form(), backend);
  }

  [Test]
  public void Given_AnAnimatedImage_Then_ItCanAnimateAndAStillOneCannot() {
    Assert.Multiple(() => {
      Assert.That(G.ImageAnimator.CanAnimate(TwoFrames(100)), Is.True);
      Assert.That(G.ImageAnimator.CanAnimate(new HeadlessImage(4, 4)), Is.False);
      Assert.That(G.ImageAnimator.CanAnimate(null), Is.False);
    });
  }

  [Test]
  public void Given_AnimateOnAnAnimatedImage_When_ItsFrameAdvances_Then_TheHandlerHearsItOnceWithTheImage() {
    var backend = new HeadlessBackend();
    var image = TwoFrames(200);
    var heard = new List<object?>();
    var ticksBefore = -1;
    void OnFrame(object? sender, EventArgs e) => heard.Add(sender);
    RunLoop(backend, () => {
      G.ImageAnimator.Animate(image, OnFrame);
      var timer = backend.Timers.Single(t => t.IsRunning);
      timer.FireTick();
      ticksBefore = heard.Count;
      Thread.Sleep(300);
      timer.FireTick();
      timer.FireTick();
      G.ImageAnimator.StopAnimate(image, OnFrame);
    });

    Assert.Multiple(() => {
      Assert.That(ticksBefore, Is.Zero, "the first frame is still showing");
      Assert.That(heard, Is.EqualTo(new object?[] { image }), "one change, raised with the image as sender");
      Assert.That(image.FrameIndex, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_StopAnimate_Then_TheHandlerIsNoLongerCalledAndTheTimerStops() {
    var backend = new HeadlessBackend();
    var image = TwoFrames(200);
    var heard = 0;
    void OnFrame(object? sender, EventArgs e) => ++heard;
    HeadlessTimerPeer? timer = null;
    RunLoop(backend, () => {
      G.ImageAnimator.Animate(image, OnFrame);
      timer = backend.Timers.Single(t => t.IsRunning);
      G.ImageAnimator.StopAnimate(image, OnFrame);
      Thread.Sleep(300);
      timer.FireTick();
    });

    Assert.Multiple(() => {
      Assert.That(heard, Is.Zero);
      Assert.That(timer!.IsRunning, Is.False, "no image left to animate");
    });
  }

  [Test]
  public void Given_AStillImage_When_Animated_Then_NothingTicks() {
    var backend = new HeadlessBackend();
    RunLoop(backend, () => {
      G.ImageAnimator.Animate(new HeadlessImage(2, 2), (_, _) => Assert.Fail("a still image never changes frame"));
      G.ImageAnimator.UpdateFrames();
    });

    Assert.That(backend.Timers.Where(t => t.IsRunning), Is.Empty);
  }
}
