using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#1195: a button with a <see cref="Button.RepeatInterval"/> clicks when it is pressed and goes on while it is held.</summary>
[TestFixture]
internal sealed class ButtonRepeatTests {
  private static (Form form, Button button, HeadlessBackend backend, HeadlessCanvasPeer canvas, Func<int> clicks) Shown(int delay = 500, int interval = 50) {
    var button = new Button { Text = "&More", Bounds = new(10, 10, 100, 28), RepeatDelay = delay, RepeatInterval = interval };
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    form.Controls.Add(button);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    var clicks = 0;
    button.Click += (_, _) => ++clicks;
    return (form, button, backend, (HeadlessCanvasPeer)button.Peer!, () => clicks);
  }

  private static HeadlessTimerPeer? Running(HeadlessBackend backend) => backend.Timers.SingleOrDefault(t => t.IsRunning);

  [Test]
  public void Given_ARepeat_When_TheButtonIsHeld_Then_ItClicksAtThePressAndAtEveryTickAndNotAtTheRelease() {
    var (_, _, backend, canvas, clicks) = Shown();

    canvas.RaiseMouseDown(50, 14);
    Assert.That(clicks(), Is.EqualTo(1), "at the press");
    var timer = Running(backend)!;
    timer.FireTick(); // 500 ms
    timer.FireTick(); // 550 ms
    timer.FireTick(); // 600 ms
    Assert.That(clicks(), Is.EqualTo(4), "three more in 600 ms");
    canvas.RaiseMouseUp(50, 14);

    Assert.Multiple(() => {
      Assert.That(clicks(), Is.EqualTo(4), "the release is no click");
      Assert.That(timer.StartedIntervals, Is.EqualTo(new[] { 500, 50 }));
      Assert.That(timer.IsRunning, Is.False);
    });
  }

  [Test]
  public void Given_AnOwnDelayAndInterval_When_Held_Then_TheTimerFollowsThem() {
    var (_, _, backend, canvas, _) = Shown(delay: 200, interval: 20);

    canvas.RaiseMouseDown(50, 14);
    var timer = Running(backend)!;
    timer.FireTick();
    timer.FireTick();

    Assert.That(timer.StartedIntervals, Is.EqualTo(new[] { 200, 20 }));
  }

  [Test]
  public void Given_NoDelay_When_Held_Then_TheRepeatStartsAtOnce() {
    var (_, _, backend, canvas, _) = Shown(delay: 0, interval: 20);

    canvas.RaiseMouseDown(50, 14);

    Assert.That(Running(backend)!.StartedIntervals, Is.EqualTo(new[] { 1 }));
  }

  [Test]
  public void Given_AHeldButton_When_ThePointerLeavesAndComesBack_Then_TheRepeatRestsMeanwhile() {
    var (_, _, backend, canvas, clicks) = Shown();
    canvas.RaiseMouseDown(50, 14);

    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 150, 14, 0));
    Assert.That(Running(backend), Is.Null, "outside");
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 50, 14, 0));
    Assert.That(Running(backend), Is.Not.Null, "back inside");
    canvas.RaiseMouseLeave();
    Assert.That(Running(backend), Is.Null, "left");
    canvas.RaiseMouseUp(150, 14);
    canvas.RaiseMouseMove(new MouseEventArgs(MouseButtons.Left, 50, 14, 0));

    Assert.Multiple(() => {
      Assert.That(Running(backend), Is.Null, "released outside");
      Assert.That(clicks(), Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_AHeldButton_When_SomethingTakesTheMouse_Then_TheRepeatEnds() {
    var (_, _, backend, canvas, _) = Shown();
    canvas.RaiseMouseDown(50, 14);

    canvas.RaiseCaptureLost();

    Assert.That(Running(backend), Is.Null);
  }

  [TestCase("disabled")]
  [TestCase("hidden")]
  [TestCase("no repeat")]
  [TestCase("removed")]
  public void Given_AHandlerThatEndsTheButton_When_Held_Then_NoFurtherClickComes(string how) {
    var (form, button, backend, canvas, clicks) = Shown();
    button.Click += (_, _) => {
      if (clicks() != 2)
        return;

      switch (how) {
        case "disabled": button.Enabled = false; break;
        case "hidden": button.Visible = false; break;
        case "no repeat": button.RepeatInterval = 0; break;
        default: form.Controls.Remove(button); break;
      }
    };

    canvas.RaiseMouseDown(50, 14);
    var timer = Running(backend)!;
    timer.FireTick();
    if (timer.IsRunning)
      timer.FireTick();

    Assert.Multiple(() => {
      Assert.That(clicks(), Is.EqualTo(2));
      Assert.That(Running(backend), Is.Null);
    });
  }

  [TestCase(1)]
  [TestCase(2)]
  public void Given_AHandlerThatOpensADialog_When_Held_Then_TheRepeatEnds(int atClick) {
    var (_, button, backend, canvas, clicks) = Shown();
    HeadlessTimerPeer? timer = null;
    button.Click += (_, _) => {
      if (clicks() != atClick)
        return;

      var dialog = new Form();
      dialog.Shown += (_, _) => {
        timer?.FireTick(); // the dialog's loop runs the timers too
        dialog.Close();
      };
      dialog.ShowDialog(null, backend);
    };

    canvas.RaiseMouseDown(50, 14);
    timer = Running(backend);
    if (atClick == 2)
      timer!.FireTick();

    Assert.Multiple(() => {
      Assert.That(clicks(), Is.EqualTo(atClick));
      Assert.That(Running(backend), Is.Null, "the release went to the dialog");
    });
  }

  [Test]
  public void Given_ARepeat_When_SpaceIsHeld_Then_ItClicksAtThePressAndAtEveryTick() {
    var (_, _, backend, canvas, clicks) = Shown();
    canvas.RaiseGotFocus();

    canvas.RaiseKeyDown(Keys.Space);
    canvas.RaiseKeyDown(Keys.Space); // the keyboard's own repeat
    Assert.That(clicks(), Is.EqualTo(1));
    Running(backend)!.FireTick();
    canvas.RaiseKeyUp(Keys.Space);

    Assert.Multiple(() => {
      Assert.That(clicks(), Is.EqualTo(2));
      Assert.That(Running(backend), Is.Null);
    });
  }

  [Test]
  public void Given_SpaceHeld_When_TheFocusGoes_Then_TheRepeatEnds() {
    var (_, _, backend, canvas, _) = Shown();
    canvas.RaiseGotFocus();
    canvas.RaiseKeyDown(Keys.Space);

    canvas.RaiseLostFocus();

    Assert.That(Running(backend), Is.Null);
  }

  [Test]
  public void Given_AnInvalidField_When_TheButtonIsHeld_Then_ItNeitherClicksNorRepeats() {
    var field = new TextBox { Bounds = new(10, 60, 100, 24) };
    var (form, button, backend, canvas, clicks) = Shown();
    form.Controls.Add(field);
    field.Validating += (_, e) => e.Cancel = true;
    field.Focus();
    ((HeadlessPeer)field.Peer!).RaiseGotFocus();

    canvas.RaiseGotFocus(); // the press moves the focus first
    canvas.RaiseMouseDown(50, 14);

    Assert.Multiple(() => {
      Assert.That(clicks(), Is.Zero);
      Assert.That(Running(backend), Is.Null);
    });
  }

  [Test]
  public void Given_AButton_When_TheRepeatIsSetAndCleared_Then_ItMovesBetweenThePaintedFaceAndTheWidget() {
    var button = new Button { Text = "More", Bounds = new(10, 10, 100, 28), UseNativeWidget = true };
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    form.Controls.Add(button);
    Application.Run(form, new HeadlessBackend());
    Assert.That(button.IsNativeWidget, Is.True);

    button.RepeatInterval = 50;
    Assert.That(button.IsNativeWidget, Is.False, "no platform button repeats");
    button.RepeatInterval = 0;

    Assert.That(button.IsNativeWidget, Is.True);
  }

  [Test]
  public void Given_AFreshButton_Then_ItDoesNotRepeat() {
    var button = new Button();

    Assert.Multiple(() => {
      Assert.That(button.RepeatInterval, Is.Zero);
      Assert.That(button.RepeatDelay, Is.EqualTo(500));
      Assert.That(() => button.RepeatInterval = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => button.RepeatDelay = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }
}
