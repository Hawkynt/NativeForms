using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Application.AddMessageFilter"/> and the input messages GTK and Cocoa synthesize for it (#578): the
/// filter chain itself, and the Windows <c>wParam</c>/<c>lParam</c> packing of each synthesized message.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class MessageFilterTests {
  /// <summary>Records every message it sees and swallows the ones <see cref="Swallow"/> names.</summary>
  private sealed class Recorder : IMessageFilter {
    public readonly List<Message> Seen = [];
    public int Swallow = -1;

    public bool PreFilterMessage(ref Message m) {
      this.Seen.Add(m);
      return m.Msg == this.Swallow;
    }
  }

  private readonly List<IMessageFilter> _added = [];

  private Recorder Add() {
    var recorder = new Recorder();
    Application.AddMessageFilter(recorder);
    _added.Add(recorder);
    return recorder;
  }

  [TearDown]
  public void RemoveFilters() {
    foreach (var filter in _added)
      Application.RemoveMessageFilter(filter);
    _added.Clear();
  }

  // --- The chain ----------------------------------------------------------------------------------------

  [Test]
  public void Given_no_filter_Then_nothing_is_offered_and_nothing_swallowed() {
    var m = Message.Create(1, InputMessages.WM_KEYDOWN, 0x41, 1);

    Assert.That(Application.HasMessageFilters, Is.False);
    Assert.That(Application.FilterMessage(ref m), Is.False);
  }

  [Test]
  public void Given_two_filters_When_the_first_swallows_Then_the_second_never_sees_it() {
    var first = this.Add();
    var second = this.Add();
    first.Swallow = InputMessages.WM_CHAR;

    var key = Message.Create(7, InputMessages.WM_KEYDOWN, 0x41, 1);
    var typed = Message.Create(7, InputMessages.WM_CHAR, 'a', 1);

    Assert.That(Application.FilterMessage(ref key), Is.False);
    Assert.That(Application.FilterMessage(ref typed), Is.True);
    Assert.That(first.Seen.Select(m => m.Msg), Is.EqualTo(new[] { InputMessages.WM_KEYDOWN, InputMessages.WM_CHAR }));
    Assert.That(second.Seen.Select(m => m.Msg), Is.EqualTo(new[] { InputMessages.WM_KEYDOWN }));
  }

  [Test]
  public void Given_a_removed_filter_Then_it_sees_nothing_more() {
    var recorder = this.Add();
    Application.RemoveMessageFilter(recorder);
    var m = Message.Create(1, InputMessages.WM_MOUSEMOVE, 0, 0);

    Application.FilterMessage(ref m);

    Assert.That(recorder.Seen, Is.Empty);
    Assert.That(Application.HasMessageFilters, Is.False);
  }

  [Test]
  public void Given_a_filter_that_removes_itself_while_filtering_Then_the_chain_still_runs_to_the_end() {
    var last = new Recorder();
    var self = new SelfRemoving();
    Application.AddMessageFilter(self);
    Application.AddMessageFilter(last);
    _added.Add(self);
    _added.Add(last);
    var m = Message.Create(1, InputMessages.WM_MOUSEMOVE, 0, 0);

    Application.FilterMessage(ref m);

    Assert.That(last.Seen, Has.Count.EqualTo(1));
    Assert.That(Application.HasMessageFilters, Is.True);
  }

  private sealed class SelfRemoving : IMessageFilter {
    public bool PreFilterMessage(ref Message m) {
      Application.RemoveMessageFilter(this);
      return false;
    }
  }

  [Test]
  public void Message_Create_carries_its_fields_and_compares_by_value() {
    var m = Message.Create(5, 0x0201, 1, 0x00140010);

    Assert.That((m.HWnd, m.Msg, m.WParam, m.LParam, m.Result), Is.EqualTo(((nint)5, 0x0201, (nint)1, (nint)0x00140010, (nint)0)));
    Assert.That(m, Is.EqualTo(Message.Create(5, 0x0201, 1, 0x00140010)));
    Assert.That(m.ToString(), Does.Contain("msg=0x201"));
  }

  // --- The synthesized messages -------------------------------------------------------------------------

  [Test]
  public void Given_no_filter_Then_synthesis_offers_nothing() {
    Assert.That(InputMessages.KeyDown(1, Keys.A, KeyModifiers.None, 'a', repeat: false), Is.False);
    Assert.That(InputMessages.Mouse(1, InputMessages.WM_LBUTTONDOWN, MouseButtons.Left, KeyModifiers.None, new Point(3, 4)), Is.False);
  }

  [Test]
  public void A_key_going_down_is_WM_KEYDOWN_with_the_virtual_key_then_WM_CHAR_with_what_it_types() {
    var recorder = this.Add();

    InputMessages.KeyDown(9, Keys.A, KeyModifiers.Shift, 'A', repeat: false);

    Assert.That(recorder.Seen, Is.EqualTo(new[] {
      Message.Create(9, InputMessages.WM_KEYDOWN, (nint)Keys.A, 1),
      Message.Create(9, InputMessages.WM_CHAR, 'A', 1),
    }));
  }

  [Test]
  public void A_repeated_key_sets_the_previous_state_bit() {
    var recorder = this.Add();

    InputMessages.KeyDown(9, Keys.Down, KeyModifiers.None, '\0', repeat: true);

    Assert.That(recorder.Seen, Is.EqualTo(new[] { Message.Create(9, InputMessages.WM_KEYDOWN, (nint)Keys.Down, 1 | (1 << 30)) }));
  }

  [Test]
  public void A_key_going_up_is_WM_KEYUP_with_the_previous_state_and_transition_bits() {
    var recorder = this.Add();

    InputMessages.KeyUp(9, Keys.Enter, KeyModifiers.None);

    Assert.That(recorder.Seen, Is.EqualTo(new[] { Message.Create(9, InputMessages.WM_KEYUP, (nint)Keys.Enter, unchecked((nint)0xC0000001L)) }));
  }

  [Test]
  public void With_Alt_held_the_keys_are_the_system_key_messages_and_the_context_bit_is_set() {
    var recorder = this.Add();

    InputMessages.KeyDown(9, Keys.F, KeyModifiers.Alt, 'f', repeat: false);
    InputMessages.KeyUp(9, Keys.F, KeyModifiers.Alt);

    Assert.That(recorder.Seen, Is.EqualTo(new[] {
      Message.Create(9, InputMessages.WM_SYSKEYDOWN, (nint)Keys.F, 1 | (1 << 29)),
      Message.Create(9, InputMessages.WM_SYSCHAR, 'f', 1 | (1 << 29)),
      Message.Create(9, InputMessages.WM_SYSKEYUP, (nint)Keys.F, unchecked((nint)0xE0000001L)),
    }));
  }

  [Test]
  public void A_swallowed_WM_KEYDOWN_swallows_the_event_and_no_WM_CHAR_follows() {
    var recorder = this.Add();
    recorder.Swallow = InputMessages.WM_KEYDOWN;

    Assert.That(InputMessages.KeyDown(9, Keys.A, KeyModifiers.None, 'a', repeat: false), Is.True);
    Assert.That(recorder.Seen.Select(m => m.Msg), Is.EqualTo(new[] { InputMessages.WM_KEYDOWN }));
  }

  [Test]
  public void A_swallowed_WM_CHAR_swallows_the_event() {
    var recorder = this.Add();
    recorder.Swallow = InputMessages.WM_CHAR;

    Assert.That(InputMessages.KeyDown(9, Keys.A, KeyModifiers.None, 'a', repeat: false), Is.True);
  }

  [Test]
  public void A_key_that_types_a_control_character_still_sends_it_as_WM_CHAR() {
    var recorder = this.Add();

    InputMessages.KeyDown(9, Keys.Enter, KeyModifiers.None, '\r', repeat: false);

    Assert.That(recorder.Seen.Select(m => (m.Msg, m.WParam)), Is.EqualTo(new[] { (InputMessages.WM_KEYDOWN, (nint)Keys.Enter), (InputMessages.WM_CHAR, (nint)'\r') }));
  }

  [Test]
  public void A_press_packs_the_held_buttons_and_modifiers_into_wParam_and_the_client_point_into_lParam() {
    var recorder = this.Add();

    InputMessages.Mouse(4, InputMessages.WM_RBUTTONDOWN, MouseButtons.Right | MouseButtons.Left, KeyModifiers.Shift | KeyModifiers.Control, new Point(16, 20));

    Assert.That(recorder.Seen, Is.EqualTo(new[] {
      Message.Create(4, InputMessages.WM_RBUTTONDOWN, InputMessages.MK_LBUTTON | InputMessages.MK_RBUTTON | InputMessages.MK_SHIFT | InputMessages.MK_CONTROL, 0x00140010),
    }));
  }

  [Test]
  public void A_negative_client_point_keeps_each_coordinate_in_its_own_word() {
    var recorder = this.Add();

    InputMessages.Mouse(4, InputMessages.WM_MOUSEMOVE, MouseButtons.None, KeyModifiers.None, new Point(-1, 2));

    Assert.That(recorder.Seen[0].LParam, Is.EqualTo((nint)0x0002FFFF));
  }

  [TestCase(MouseButtons.XButton1, 1)]
  [TestCase(MouseButtons.XButton2, 2)]
  public void A_side_button_names_itself_in_the_high_word(MouseButtons button, int high) {
    var recorder = this.Add();

    InputMessages.Mouse(4, InputMessages.WM_XBUTTONDOWN, button, KeyModifiers.None, Point.Empty, button);

    var flag = button == MouseButtons.XButton1 ? InputMessages.MK_XBUTTON1 : InputMessages.MK_XBUTTON2;
    Assert.That(recorder.Seen[0].WParam, Is.EqualTo((nint)((high << 16) | flag)));
  }

  [Test]
  public void A_wheel_turn_packs_the_signed_delta_into_the_high_word_and_the_screen_point_into_lParam() {
    var recorder = this.Add();

    InputMessages.Wheel(4, -120, horizontal: false, MouseButtons.None, KeyModifiers.Control, new Point(100, 200));
    InputMessages.Wheel(4, 120, horizontal: true, MouseButtons.None, KeyModifiers.None, new Point(1, 2));

    Assert.That(recorder.Seen, Is.EqualTo(new[] {
      Message.Create(4, InputMessages.WM_MOUSEWHEEL, unchecked((nint)(uint)((-120 << 16) | InputMessages.MK_CONTROL)), (200 << 16) | 100),
      Message.Create(4, InputMessages.WM_MOUSEHWHEEL, 120 << 16, (2 << 16) | 1),
    }));
  }

  [TestCase(MouseButtons.Left, 1, false, InputMessages.WM_LBUTTONDOWN)]
  [TestCase(MouseButtons.Left, 2, false, InputMessages.WM_LBUTTONDBLCLK)]
  [TestCase(MouseButtons.Left, 1, true, InputMessages.WM_LBUTTONUP)]
  [TestCase(MouseButtons.Right, 1, false, InputMessages.WM_RBUTTONDOWN)]
  [TestCase(MouseButtons.Right, 2, false, InputMessages.WM_RBUTTONDBLCLK)]
  [TestCase(MouseButtons.Right, 1, true, InputMessages.WM_RBUTTONUP)]
  [TestCase(MouseButtons.Middle, 1, false, InputMessages.WM_MBUTTONDOWN)]
  [TestCase(MouseButtons.Middle, 2, false, InputMessages.WM_MBUTTONDBLCLK)]
  [TestCase(MouseButtons.Middle, 1, true, InputMessages.WM_MBUTTONUP)]
  [TestCase(MouseButtons.XButton1, 1, false, InputMessages.WM_XBUTTONDOWN)]
  [TestCase(MouseButtons.XButton2, 2, false, InputMessages.WM_XBUTTONDBLCLK)]
  [TestCase(MouseButtons.XButton2, 1, true, InputMessages.WM_XBUTTONUP)]
  [TestCase(MouseButtons.None, 1, false, 0)]
  public void Each_button_and_click_count_names_its_Windows_message(MouseButtons button, int clicks, bool release, int expected)
      => Assert.That(InputMessages.ButtonMessage(button, clicks, release), Is.EqualTo(expected));
}
