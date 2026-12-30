using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="NativeWindow"/> (#1030): a control's messages seen from outside it, before the control.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class NativeWindowTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private sealed class Watcher(string name, List<string> log) : NativeWindow {
    public int Swallow = -1;

    protected override void WndProc(ref Message m) {
      log.Add($"{name} 0x{m.Msg:x}");
      if (m.Msg != this.Swallow)
        base.WndProc(ref m);
    }

    protected override void OnHandleChange() => log.Add($"{name} {(this.Handle == 0 ? "released" : "assigned")}");
  }

  private sealed class Probe(List<string> log) : OwnerDrawnControl {
    protected override void OnMouseDown(MouseEventArgs e) => log.Add("control down");
  }

  private static (Form Form, Probe Probe, HeadlessCanvasPeer Canvas, List<string> Log) Realize() {
    List<string> log = [];
    var probe = new Probe(log) { Bounds = new(0, 0, 100, 80) };
    var form = new Form();
    form.Controls.Add(probe);
    form.RealizeWindow(new HeadlessBackend());
    return (form, probe, (HeadlessCanvasPeer)probe.Peer!, log);
  }

  [Test]
  public void Given_AnAssignedHandle_When_TheControlGetsInput_Then_TheWindowSeesItFirstAndTheBasePassesItOn() {
    var (_, probe, canvas, log) = Realize();
    var window = new Watcher("window", log);

    window.AssignHandle(probe.Handle);
    canvas.RaiseMouseDown(5, 5);

    Assert.That(log, Is.EqualTo(new[] { "window assigned", "window 0x201", "control down" }));
    Assert.That((window.Handle, NativeWindow.FromHandle(probe.Handle)), Is.EqualTo((probe.Handle, (NativeWindow?)window)));
    window.ReleaseHandle();
  }

  [Test]
  public void Given_AWindowThatKeepsAMessage_Then_TheControlDoesNotGetIt() {
    var (_, probe, canvas, log) = Realize();
    var window = new Watcher("window", log) { Swallow = InputMessages.WM_LBUTTONDOWN };
    window.AssignHandle(probe.Handle);

    canvas.RaiseMouseDown(5, 5);

    Assert.That(log, Has.No.Member("control down"));
    window.ReleaseHandle();
  }

  [Test]
  public void Given_TwoWindows_Then_TheLastAssignedIsFirst_AndReleasingEitherLeavesTheOther() {
    var (_, probe, canvas, log) = Realize();
    var first = new Watcher("first", log);
    var second = new Watcher("second", log);
    first.AssignHandle(probe.Handle);
    second.AssignHandle(probe.Handle);
    log.Clear();

    canvas.RaiseMouseDown(5, 5);
    Assert.That(log, Is.EqualTo(new[] { "second 0x201", "first 0x201", "control down" }));

    first.ReleaseHandle();
    log.Clear();
    canvas.RaiseMouseDown(5, 5);
    Assert.That(log, Is.EqualTo(new[] { "second 0x201", "control down" }));

    second.ReleaseHandle();
    log.Clear();
    canvas.RaiseMouseDown(5, 5);
    Assert.That(log, Is.EqualTo(new[] { "control down" }));
    Assert.That(NativeWindow.FromHandle(probe.Handle), Is.Null);
  }

  [Test]
  public void Given_AWindowMessageOfAForm_Then_TheWindowSeesItAndTheFormsDefaultStillRuns() {
    var (form, _, _, log) = Realize();
    var window = new Watcher("window", log);
    window.AssignHandle(form.Handle);
    var m = Message.Create(form.Handle, 0x0215, 0, 0);

    var ran = Control.OfferWindowMessage(form, ref m, null);

    Assert.That(ran, Is.True);
    Assert.That(log, Is.EqualTo(new[] { "window assigned", "window 0x215" }));
    window.ReleaseHandle();
  }

  [Test]
  public void Given_AWatchedControl_When_ItGivesUpItsHandle_Then_TheWindowReleasesIt() {
    var (_, probe, _, log) = Realize();
    var handle = probe.Handle;
    var window = new Watcher("window", log);
    window.AssignHandle(handle);

    probe.Dispose();

    Assert.That((window.Handle, NativeWindow.FromHandle(handle)), Is.EqualTo(((nint)0, (NativeWindow?)null)));
    Assert.That(log, Is.EqualTo(new[] { "window assigned", "window released" }));
  }

  [Test]
  public void Given_AWindowWithAHandle_When_AssignedAnother_Then_ItThrows_AndWithoutOneReleasingDoesNothing() {
    var (_, probe, _, log) = Realize();
    var window = new Watcher("window", log);
    window.ReleaseHandle();
    window.AssignHandle(0);
    Assert.That(log, Is.Empty);

    window.AssignHandle(probe.Handle);

    Assert.Throws<InvalidOperationException>(() => window.AssignHandle(probe.Handle));
    window.ReleaseHandle();
  }
}
