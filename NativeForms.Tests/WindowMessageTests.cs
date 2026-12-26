using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>WndProc</c> and <c>DefWndProc</c> on forms and native controls (#578): a backend offers a realized control's
/// window messages, real ones on Win32 (<see cref="Control.OfferWindowMessage(Control, ref Message, IWindowMessageDefault?)"/> with the window's default) and the
/// synthesized input messages on GTK and Cocoa (<see cref="InputMessages"/>), and the override decides whether the
/// default runs.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WindowMessageTests {
  private Form? _form;

  [SetUp]
  public void SetUp() => BackendRegistry.Clear();

  [TearDown]
  public void TearDown() {
    _form?.Dispose();
    _form = null;
    BackendRegistry.Clear();
  }

  /// <summary>A native text box that logs its messages and keeps <see cref="Swallow"/> from the default.</summary>
  private sealed class LoggingBox : TextBox {
    public readonly List<string> Log = [];
    public int Swallow = -1;
    public int CallDefault = -1;
    public nint Answer;
    public Action? Nested;

    protected override void WndProc(ref Message m) {
      this.Log.Add($"wndproc 0x{m.Msg:x}");
      this.Nested?.Invoke();
      if (m.Msg == this.Swallow) {
        m.Result = this.Answer;
        return;
      }

      if (m.Msg == this.CallDefault) {
        this.DefWndProc(ref m);
        this.Log.Add($"def 0x{m.Msg:x} = {m.Result}");
        return;
      }

      base.WndProc(ref m);
      this.Log.Add($"after 0x{m.Msg:x} = {m.Result}");
    }
  }

  /// <summary>A form that logs the messages its own window gets.</summary>
  private sealed class LoggingForm : Form {
    public readonly List<int> Messages = [];

    protected override void WndProc(ref Message m) {
      this.Messages.Add(m.Msg);
      base.WndProc(ref m);
    }
  }

  /// <summary>A window's default, as a Win32 peer supplies it: the toolkit's handling plus the platform's, or the platform's alone.</summary>
  private sealed class Defaults : IWindowMessageDefault {
    public readonly List<string> Ran = [];

    public nint RunDefault(in Message m, bool platformOnly) {
      this.Ran.Add($"{(platformOnly ? "platform" : "full")} 0x{m.Msg:x} w{m.WParam}");
      return platformOnly ? 7 : 42;
    }
  }

  private (LoggingBox Box, LoggingForm Form) Realize() {
    var backend = new HeadlessBackend { SynthesizesWindowMessages = true };
    BackendRegistry.Register(backend);
    var form = new LoggingForm();
    var box = new LoggingBox { Bounds = new(0, 0, 80, 20) };
    form.Controls.Add(box);
    form.RealizeWindow(backend);
    _form = form;
    box.Log.Clear();
    form.Messages.Clear();
    return (box, form);
  }

  [Test]
  public void Given_a_real_message_When_the_override_calls_base_Then_the_full_default_runs_inside_the_call_and_answers() {
    var (box, _) = this.Realize();
    var defaults = new Defaults();
    var m = Message.Create(box.Handle, 0x000F, 0, 0);

    var ran = Control.OfferWindowMessage(ref m, defaults);

    Assert.That(ran, Is.True);
    Assert.That(defaults.Ran, Is.EqualTo(new[] { "full 0xf w0" }));
    Assert.That(box.Log, Is.EqualTo(new[] { "wndproc 0xf", "after 0xf = 42" }));
    Assert.That(m.Result, Is.EqualTo((nint)42));
  }

  [Test]
  public void Given_a_real_message_When_the_override_calls_DefWndProc_Then_only_the_platform_default_runs() {
    var (box, _) = this.Realize();
    box.CallDefault = 0x0084;
    var defaults = new Defaults();
    var m = Message.Create(box.Handle, 0x0084, 3, 0);

    var ran = Control.OfferWindowMessage(ref m, defaults);

    Assert.That(ran, Is.True);
    Assert.That(defaults.Ran, Is.EqualTo(new[] { "platform 0x84 w3" }));
    Assert.That(box.Log, Is.EqualTo(new[] { "wndproc 0x84", "def 0x84 = 7" }));
  }

  [Test]
  public void Given_a_real_message_When_the_override_neither_calls_base_nor_DefWndProc_Then_no_default_runs_and_its_answer_stands() {
    var (box, _) = this.Realize();
    box.Swallow = 0x0020;
    box.Answer = 1;
    var defaults = new Defaults();
    var m = Message.Create(box.Handle, 0x0020, 0, 0);

    var ran = Control.OfferWindowMessage(ref m, defaults);

    Assert.That(ran, Is.False, "swallowed");
    Assert.That(defaults.Ran, Is.Empty);
    Assert.That(m.Result, Is.EqualTo((nint)1));
  }

  [Test]
  public void Given_the_override_changes_wParam_Then_the_default_runs_on_the_changed_message() {
    var box = this.RealizeOne(new RewritingBox());
    var defaults = new Defaults();
    var m = Message.Create(box.Handle, 0x0102, 'a', 1);

    Control.OfferWindowMessage(ref m, defaults);

    Assert.That(defaults.Ran, Is.EqualTo(new[] { "full 0x102 w66" }), "the default sees 'B'");
  }

  private sealed class RewritingBox : TextBox {
    protected override void WndProc(ref Message m) {
      if (m.Msg == 0x0102)
        m.WParam = 'B';
      base.WndProc(ref m);
    }
  }

  private T RealizeOne<T>(T control) where T : Control {
    var backend = new HeadlessBackend { SynthesizesWindowMessages = true };
    BackendRegistry.Register(backend);
    var form = new Form();
    _form = form;
    control.Bounds = new(0, 0, 50, 50);
    form.Controls.Add(control);
    form.RealizeWindow(backend);
    return control;
  }

  [Test]
  public void Given_a_handle_no_realized_control_has_Then_the_message_is_not_offered() {
    this.Realize();
    var m = Message.Create(unchecked((nint)0x7FFF_0000), 0x000F, 0, 0);

    Assert.That(Control.OfferWindowMessage(ref m, new Defaults()), Is.Null);
  }

  [Test]
  public void Given_a_form_Then_it_gets_the_messages_of_its_own_window_only() {
    var (box, form) = this.Realize();
    var forForm = Message.Create(form.Handle, 0x0005, 0, 0);
    var forBox = Message.Create(box.Handle, 0x0005, 0, 0);

    Control.OfferWindowMessage(ref forForm, new Defaults());
    Control.OfferWindowMessage(ref forBox, new Defaults());

    Assert.That(form.Messages, Is.EqualTo(new[] { 0x0005 }));
  }

  [Test]
  public void Given_an_unrealized_control_Then_it_gets_no_messages_and_its_handle_is_forgotten() {
    var (box, form) = this.Realize();
    var handle = box.Handle;
    form.Controls.Remove(box);
    var m = Message.Create(handle, 0x000F, 0, 0);

    Assert.That(Control.OfferWindowMessage(ref m, new Defaults()), Is.Null);
  }

  [Test]
  public void Given_an_owner_drawn_control_Then_its_window_messages_are_not_offered_here() {
    var panel = this.RealizeOne(new Panel());
    var m = Message.Create(panel.Handle, 0x0201, 0, 0);

    Assert.That(Control.OfferWindowMessage(ref m, new Defaults()), Is.Null, "its canvas routes its own input");
  }

  [Test]
  public void Given_a_backend_that_hands_its_messages_over_itself_Then_no_handle_is_recorded() {
    var backend = new HeadlessBackend();
    BackendRegistry.Register(backend);
    var form = new LoggingForm();
    _form = form;
    form.RealizeWindow(backend);
    var m = Message.Create(form.Handle, 0x0005, 0, 0);

    Assert.That(Control.OfferWindowMessage(ref m, null), Is.Null);
    Assert.That(Control.OfferWindowMessage(form, ref m, null), Is.True, "the backend offers it to the form directly");
    Assert.That(form.Messages, Is.EqualTo(new[] { 0x0005 }));
  }

  // --- Synthesized input (GTK, Cocoa) ---------------------------------------------------------------

  [Test]
  public void Given_a_synthesized_key_When_the_override_calls_base_Then_the_platform_handles_the_event() {
    var (box, _) = this.Realize();

    var swallowed = InputMessages.KeyDown(box.Handle, Keys.A, KeyModifiers.None, 'a', repeat: false);

    Assert.That(swallowed, Is.False);
    Assert.That(box.Log, Is.EqualTo(new[] { "wndproc 0x100", "after 0x100 = 0", "wndproc 0x102", "after 0x102 = 0" }));
  }

  [Test]
  public void Given_a_synthesized_key_When_the_override_swallows_it_Then_the_event_is_dropped_and_no_character_follows() {
    var (box, _) = this.Realize();
    box.Swallow = InputMessages.WM_KEYDOWN;

    var swallowed = InputMessages.KeyDown(box.Handle, Keys.A, KeyModifiers.None, 'a', repeat: false);

    Assert.That(swallowed, Is.True);
    Assert.That(box.Log, Is.EqualTo(new[] { "wndproc 0x100" }));
  }

  [Test]
  public void Given_a_synthesized_message_When_the_override_calls_DefWndProc_Then_the_platform_handles_the_event() {
    var (box, _) = this.Realize();
    box.CallDefault = InputMessages.WM_LBUTTONDOWN;

    var swallowed = InputMessages.Mouse(box.Handle, InputMessages.WM_LBUTTONDOWN, MouseButtons.Left, KeyModifiers.None, new Point(3, 4));

    Assert.That(swallowed, Is.False);
    Assert.That(box.Log, Is.EqualTo(new[] { "wndproc 0x201", "def 0x201 = 0" }));
  }

  [Test]
  public void Given_a_filter_that_swallows_Then_the_WndProc_never_sees_the_message() {
    var (box, _) = this.Realize();
    var filter = new Swallowing();
    Application.AddMessageFilter(filter);
    try {
      var swallowed = InputMessages.Wheel(box.Handle, 120, horizontal: false, MouseButtons.None, KeyModifiers.None, new Point(1, 1));

      Assert.That(swallowed, Is.True);
      Assert.That(box.Log, Is.Empty, "the filters come first");
    } finally {
      Application.RemoveMessageFilter(filter);
    }
  }

  private sealed class Swallowing : IMessageFilter {
    public bool PreFilterMessage(ref Message m) => true;
  }

  [Test]
  public void Given_a_message_nobody_offered_When_an_override_calls_base_or_DefWndProc_Then_nothing_happens() {
    var box = this.RealizeOne(new DirectBox());
    var m = Message.Create(box.Handle, 0x000F, 0, 0);

    Assert.DoesNotThrow(() => box.CallBoth(ref m));
    Assert.That(m.Result, Is.EqualTo((nint)0));
  }

  [Test]
  public void Given_a_nested_offer_Then_the_outer_message_keeps_its_default() {
    var (box, form) = this.Realize();
    var inner = new Defaults();
    var outer = new Defaults();
    box.Nested = () => {
      var m2 = Message.Create(form.Handle, 0x0006, 0, 0);
      Control.OfferWindowMessage(form, ref m2, inner);
    };
    var m = Message.Create(box.Handle, 0x0007, 0, 0);

    Control.OfferWindowMessage(ref m, outer);

    Assert.That(inner.Ran, Is.EqualTo(new[] { "full 0x6 w0" }));
    Assert.That(outer.Ran, Is.EqualTo(new[] { "full 0x7 w0" }));
  }

  private sealed class DirectBox : TextBox {
    public void CallBoth(ref Message m) {
      this.WndProc(ref m);
      this.DefWndProc(ref m);
    }
  }
}
