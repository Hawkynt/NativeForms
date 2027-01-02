using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>WndProc</c> on owner-drawn controls (#578): the control's own input as window messages, before its own
/// handling, which <c>base.WndProc</c> runs; an override that does not call it swallows the input.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WndProcTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  /// <summary>Records the messages and the handling, and keeps from the base the messages <see cref="Swallow"/> names.</summary>
  private sealed class Probe : OwnerDrawnControl {
    public readonly List<string> Log = [];
    public readonly List<Message> Messages = [];
    public int Swallow = -1;

    protected override bool Focusable => true;

    protected override void WndProc(ref Message m) {
      this.Messages.Add(m);
      this.Log.Add($"wndproc 0x{m.Msg:x}");
      if (m.Msg == this.Swallow)
        return;

      base.WndProc(ref m);
      this.Log.Add($"after 0x{m.Msg:x}");
    }

    protected override void OnMouseDown(MouseEventArgs e) => this.Log.Add($"down {e.Button} {e.X},{e.Y}");

    protected override void OnMouseUp(MouseEventArgs e) => this.Log.Add($"up {e.Button}");

    protected override void OnMouseMove(MouseEventArgs e) => this.Log.Add("move");

    protected override void OnMouseWheel(MouseEventArgs e) => this.Log.Add($"wheel {e.Delta}");

    protected override void OnKeyDown(KeyEventArgs e) => this.Log.Add($"key {e.KeyCode}");

    protected override void OnKeyUp(KeyEventArgs e) => this.Log.Add($"keyup {e.KeyCode}");

    protected override void OnKeyPress(KeyPressEventArgs e) => this.Log.Add($"char {e.KeyChar}");
  }

  private static (Probe Probe, HeadlessCanvasPeer Canvas) Realize() {
    var probe = new Probe { Bounds = new(10, 10, 100, 80) };
    var form = new Form();
    form.Controls.Add(probe);
    form.RealizeWindow(new HeadlessBackend());
    probe.Log.Clear();
    return (probe, (HeadlessCanvasPeer)probe.Peer!);
  }

  [Test]
  public void A_press_is_WM_LBUTTONDOWN_and_the_base_runs_the_control_handling_inside_the_call() {
    var (probe, canvas) = Realize();

    canvas.RaiseMouseDown(16, 20, MouseButtons.Left, KeyModifiers.Shift);

    Assert.That(probe.Messages, Is.EqualTo(new[] {
      Message.Create(probe.Handle, InputMessages.WM_LBUTTONDOWN, InputMessages.MK_LBUTTON | InputMessages.MK_SHIFT, (20 << 16) | 16),
    }));
    Assert.That(probe.Log, Is.EqualTo(new[] { "wndproc 0x201", "down Left 16,20", "after 0x201" }));
  }

  [Test]
  public void An_override_that_does_not_call_the_base_swallows_the_press() {
    var (probe, canvas) = Realize();
    probe.Swallow = InputMessages.WM_LBUTTONDOWN;
    var clicked = 0;
    probe.MouseDown += (_, _) => ++clicked;

    canvas.RaiseMouseDown(5, 5);

    Assert.That(probe.Log, Is.EqualTo(new[] { "wndproc 0x201" }));
    Assert.That(clicked, Is.Zero);
  }

  [TestCase(MouseButtons.Right, InputMessages.WM_RBUTTONDOWN, InputMessages.WM_RBUTTONUP)]
  [TestCase(MouseButtons.Middle, InputMessages.WM_MBUTTONDOWN, InputMessages.WM_MBUTTONUP)]
  [TestCase(MouseButtons.XButton1, InputMessages.WM_XBUTTONDOWN, InputMessages.WM_XBUTTONUP)]
  public void Each_button_has_its_down_and_up_message(MouseButtons button, int down, int up) {
    var (probe, canvas) = Realize();

    canvas.RaiseMouseDown(1, 2, button);
    canvas.RaiseMouseUp(1, 2, button);

    Assert.That(probe.Messages.Select(m => m.Msg), Is.EqualTo(new[] { down, up }));
    Assert.That(probe.Log, Has.Some.EqualTo($"up {button}"));
  }

  [Test]
  public void A_second_click_the_platform_reports_is_WM_LBUTTONDBLCLK() {
    var (probe, canvas) = Realize();

    canvas.RaiseMouseDownEcho(3, 4, clicks: 2);

    Assert.That(probe.Messages.Single().Msg, Is.EqualTo(InputMessages.WM_LBUTTONDBLCLK));
  }

  [Test]
  public void A_swallowed_release_keeps_MouseUp_and_Click_from_the_control() {
    var (probe, canvas) = Realize();
    var clicks = 0;
    probe.Click += (_, _) => ++clicks;
    probe.Swallow = InputMessages.WM_LBUTTONUP;

    canvas.RaiseMouseDown(5, 5);
    canvas.RaiseMouseUp(5, 5);

    Assert.That(probe.Log, Has.None.StartsWith("up "));
    Assert.That(clicks, Is.Zero);
  }

  [Test]
  public void A_move_and_a_wheel_turn_are_WM_MOUSEMOVE_and_WM_MOUSEWHEEL() {
    var (probe, canvas) = Realize();

    canvas.RaiseMouseMove(7, 8);
    canvas.RaiseMouseWheel(-120, 7, 8);

    Assert.That(probe.Messages.Select(m => m.Msg), Is.EqualTo(new[] { InputMessages.WM_MOUSEMOVE, InputMessages.WM_MOUSEWHEEL }));
    Assert.That(probe.Messages[0].LParam, Is.EqualTo((nint)((8 << 16) | 7)));
    Assert.That((int)(probe.Messages[1].WParam >> 16) & 0xFFFF, Is.EqualTo(unchecked((ushort)-120)));
    Assert.That(probe.Log, Has.Member("move").And.Member("wheel -120"));
  }

  [Test]
  public void Keys_are_WM_KEYDOWN_WM_CHAR_and_WM_KEYUP_and_reach_the_control() {
    var (probe, canvas) = Realize();

    canvas.RaiseKeyDown(Keys.A);
    canvas.RaiseKeyPress('a');
    canvas.RaiseKeyUp(Keys.A);

    Assert.That(probe.Messages, Is.EqualTo(new[] {
      Message.Create(probe.Handle, InputMessages.WM_KEYDOWN, (nint)Keys.A, 1),
      Message.Create(probe.Handle, InputMessages.WM_CHAR, 'a', 1),
      Message.Create(probe.Handle, InputMessages.WM_KEYUP, (nint)Keys.A, unchecked((nint)0xC0000001L)),
    }));
    Assert.That(probe.Log, Has.Member("key A").And.Member("char a").And.Member("keyup A"));
  }

  [Test]
  public void With_Alt_held_the_keys_are_the_system_key_messages() {
    var (probe, canvas) = Realize();

    canvas.RaiseKeyDown(Keys.F5, KeyModifiers.Alt);

    Assert.That(probe.Messages.Single().Msg, Is.EqualTo(InputMessages.WM_SYSKEYDOWN));
  }

  [Test]
  public void A_swallowed_WM_KEYDOWN_keeps_the_key_from_KeyDown() {
    var (probe, canvas) = Realize();
    var raised = 0;
    probe.KeyDown += (_, _) => ++raised;
    probe.Swallow = InputMessages.WM_KEYDOWN;

    canvas.RaiseKeyDown(Keys.B);

    Assert.That(raised, Is.Zero);
    Assert.That(probe.Log, Has.None.StartsWith("key "));
  }

  [Test]
  public void A_swallowed_WM_CHAR_keeps_the_character_from_KeyPress() {
    var (probe, canvas) = Realize();
    probe.Swallow = InputMessages.WM_CHAR;

    canvas.RaiseKeyPress('z');

    Assert.That(probe.Log, Has.None.StartsWith("char "));
  }

  [Test]
  public void A_disabled_control_gets_no_messages() {
    var (probe, canvas) = Realize();
    probe.Enabled = false;

    canvas.RaiseMouseDown(1, 1);
    canvas.RaiseKeyDown(Keys.A);

    Assert.That(probe.Messages, Is.Empty);
  }

  [Test]
  public void Calling_the_base_twice_handles_the_input_once() {
    var twice = new TwiceProbe { Bounds = new(0, 0, 50, 50) };
    var form = new Form();
    form.Controls.Add(twice);
    form.RealizeWindow(new HeadlessBackend());

    ((HeadlessCanvasPeer)twice.Peer!).RaiseMouseDown(1, 1);

    Assert.That(twice.Downs, Is.EqualTo(1));
  }

  private sealed class TwiceProbe : OwnerDrawnControl {
    public int Downs;

    protected override void WndProc(ref Message m) {
      base.WndProc(ref m);
      base.WndProc(ref m);
    }

    protected override void OnMouseDown(MouseEventArgs e) => ++this.Downs;
  }

  /// <summary>Takes its characters where Windows Forms hands a control its key messages, as FastColoredTextBox does.</summary>
  private sealed class KeyMessages : OwnerDrawnControl {
    public readonly List<int> Seen = [];
    public readonly List<char> Pressed = [];
    public bool CallsBase = true;
    protected override bool Focusable => true;

    protected override bool ProcessKeyMessage(ref Message m) {
      this.Seen.Add(m.Msg);
      return !this.CallsBase || base.ProcessKeyMessage(ref m);
    }

    protected override void OnKeyPress(KeyPressEventArgs e) => this.Pressed.Add(e.KeyChar);
  }

  [Test]
  public void ProcessKeyMessage_sees_the_key_messages_and_its_base_raises_the_events() {
    var control = new KeyMessages { Size = new(50, 20) };
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, new HeadlessBackend());
    var canvas = (HeadlessCanvasPeer)control.Peer!;

    canvas.RaiseKeyDown(Keys.A);
    canvas.RaiseKeyPress('a');
    canvas.RaiseMouseDown(1, 1);

    Assert.Multiple(() => {
      Assert.That(control.Seen, Is.EqualTo(new[] { 0x0100, 0x0102 }), "WM_KEYDOWN and WM_CHAR, no mouse message");
      Assert.That(control.Pressed, Is.EqualTo("a"));
    });
  }

  [Test]
  public void ProcessKeyMessage_that_returns_true_without_its_base_takes_the_key() {
    var control = new KeyMessages { Size = new(50, 20), CallsBase = false };
    var form = new Form();
    form.Controls.Add(control);
    Application.Run(form, new HeadlessBackend());

    ((HeadlessCanvasPeer)control.Peer!).RaiseKeyPress('a');

    Assert.Multiple(() => {
      Assert.That(control.Seen, Is.EqualTo(new[] { 0x0102 }));
      Assert.That(control.Pressed, Is.Empty);
    });
  }
}
