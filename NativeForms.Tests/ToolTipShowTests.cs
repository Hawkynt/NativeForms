using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The tip shown from code (#769): <c>Show(text, window[, point | x, y][, duration])</c>, <c>Hide(window)</c>,
/// <c>RemoveAll</c>, <c>StopTimer</c> and <c>CanExtend</c>, as WinForms has them.
/// </summary>
[TestFixture]
internal sealed class ToolTipShowTests {
  private static (Panel Panel, HeadlessCanvasPeer Canvas, HeadlessBackend Backend, Form Form) Create(bool active = true) {
    var panel = new Panel { Bounds = new(10, 10, 200, 150) };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(panel);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    canvas.ScreenOrigin = new(50, 60);
    if (active)
      backend.Created.OfType<HeadlessWindowPeer>().Single().FireActivated();
    return (panel, canvas, backend, form);
  }

  [TearDown]
  public void Deactivate() {
    if (Form.ActiveForm is { } form)
      form.Close();
  }

  private static HeadlessPopupPeer Popup(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().Single();

  [Test]
  public void Show_at_a_point_puts_the_tip_there_relative_to_the_window_and_keeps_it() {
    using var tip = new ToolTip();
    var (panel, _, backend, _) = Create();

    tip.Show("Line 12", panel, new Point(5, 7));

    var popup = Popup(backend);
    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.ShowCalls.Single().Location, Is.EqualTo(new Point(55, 67)));
      Assert.That(tip.Active, Is.True);
      Assert.That(backend.Timers.Where(t => t.IsRunning), Is.Empty, "without a duration the tip stays until hidden");
    });
  }

  [Test]
  public void Show_at_x_and_y_for_a_duration_hides_after_it() {
    using var tip = new ToolTip();
    var (panel, _, backend, _) = Create();

    tip.Show("Saved", panel, 3, 4, 1500);

    var popup = Popup(backend);
    var timer = backend.Timers.Single(t => t.IsRunning);
    Assert.Multiple(() => {
      Assert.That(popup.ShowCalls.Single().Location, Is.EqualTo(new Point(53, 64)));
      Assert.That(timer.StartedIntervals.Last(), Is.EqualTo(1500));
    });

    timer.FireTick();
    Assert.That(popup.IsShown, Is.False);
  }

  [Test]
  public void Show_without_a_point_puts_the_tip_under_the_pointer_when_it_is_over_the_window() {
    using var tip = new ToolTip();
    var (panel, _, backend, _) = Create();
    backend.CursorPosition = new(100, 100);

    tip.Show("here", panel);
    var first = Popup(backend).ShowCalls.Last().Location;
    backend.CursorPosition = new(0, 0);
    tip.Show("centre", panel, 800);

    Assert.Multiple(() => {
      Assert.That(first, Is.EqualTo(new Point(100, 100 + panel.LogicalToDevice(ToolTip.CursorOffset))));
      Assert.That(Popup(backend).ShowCalls.Last().Location, Is.EqualTo(new Point(50 + 100, 60 + 75)), "off the window: its centre");
      Assert.That(backend.Timers.Single(t => t.IsRunning).StartedIntervals.Last(), Is.EqualTo(800));
    });
  }

  [Test]
  public void Show_does_nothing_while_the_window_is_not_active() {
    using var tip = new ToolTip();
    var (panel, _, backend, _) = Create(active: false);

    tip.Show("ignored", panel, new Point(1, 1));

    Assert.That(backend.Created.OfType<HeadlessPopupPeer>(), Is.Empty);
  }

  [Test]
  public void A_negative_duration_is_refused() {
    using var tip = new ToolTip();
    var (panel, _, _, _) = Create();

    Assert.Throws<ArgumentOutOfRangeException>(() => tip.Show("x", panel, -1));
  }

  [Test]
  public void Hide_of_the_window_takes_its_tip_down_and_another_windows_leaves_it() {
    using var tip = new ToolTip();
    var (panel, _, backend, form) = Create();
    tip.Show("Line 12", panel, new Point(5, 7));

    tip.Hide(form);
    Assert.That(Popup(backend).IsShown, Is.True, "the form is not the window the tip was shown for");

    tip.Hide(panel);
    Assert.That(Popup(backend).IsShown, Is.False);
  }

  [Test]
  public void StopTimer_keeps_a_timed_tip_up() {
    using var tip = new ToolTip();
    var (panel, _, backend, _) = Create();
    tip.Show("Saved", panel, new Point(0, 0), 1000);

    tip.StopTimer();

    Assert.Multiple(() => {
      Assert.That(backend.Timers.Where(t => t.IsRunning), Is.Empty);
      Assert.That(Popup(backend).IsShown, Is.True);
    });
  }

  [Test]
  public void RemoveAll_forgets_every_registered_tip() {
    using var tip = new ToolTip();
    var (panel, canvas, backend, _) = Create();
    tip.SetToolTip(panel, "hint");

    tip.RemoveAll();
    canvas.RaiseMouseMove(20, 30);

    Assert.Multiple(() => {
      Assert.That(tip.GetToolTip(panel), Is.Empty);
      Assert.That(backend.Timers.Where(t => t.IsRunning), Is.Empty, "no hover delay is armed any more");
    });
  }

  [Test]
  public void CanExtend_every_control() {
    using var tip = new ToolTip();

    Assert.Multiple(() => {
      Assert.That(tip.CanExtend(new Button()), Is.True);
      Assert.That(tip.CanExtend("text"), Is.False);
    });
  }
}
