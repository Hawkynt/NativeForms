using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Every control raises the public <see cref="Control.KeyDown"/>, <see cref="Control.KeyUp"/> and
/// <see cref="Control.KeyPress"/> events. As on a native control, the event fires before the
/// control's own key handling and a handler that sets <c>Handled</c> keeps the key from the control.
/// </summary>
[TestFixture]
internal sealed class ControlKeyEventTests {
  private sealed class Recorder : OwnerDrawnControl {
    public readonly List<string> Calls = [];

    public Recorder() => this.KeyDown += (_, e) => this.Calls.Add($"event:{e.KeyCode}");

    protected override void OnKeyDown(KeyEventArgs e) {
      this.Calls.Add($"override:{e.KeyCode}");
      base.OnKeyDown(e);
    }
  }

  private static (Form Form, HeadlessBackend Backend) Show(params Control[] controls) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    foreach (var control in controls)
      form.Controls.Add(control);

    Application.Run(form, backend);
    return (form, backend);
  }

  private static HeadlessCanvasPeer CanvasOf(Control control, HeadlessBackend backend)
      => backend.Created.OfType<HeadlessCanvasPeer>().Single(c => ReferenceEquals(c, control.Peer));

  // --- owner-drawn controls ------------------------------------------------------------------------

  [Test]
  public void Given_an_owner_drawn_control_when_a_key_goes_down_is_typed_and_goes_up_then_all_three_events_fire() {
    var box = new CheckBox { Text = "x", Bounds = new(0, 0, 80, 20) };
    var seen = new List<string>();
    box.KeyDown += (s, e) => seen.Add($"down:{e.KeyCode}:{ReferenceEquals(s, box)}");
    box.KeyPress += (s, e) => seen.Add($"press:{e.KeyChar}:{ReferenceEquals(s, box)}");
    box.KeyUp += (s, e) => seen.Add($"up:{e.KeyCode}:{ReferenceEquals(s, box)}");
    var (_, backend) = Show(box);
    var canvas = CanvasOf(box, backend);

    canvas.RaiseKeyDown(Keys.A);
    canvas.RaiseKeyPress('a');
    canvas.RaiseKeyUp(Keys.A);

    Assert.That(seen, Is.EqualTo(new[] { "down:A:True", "press:a:True", "up:A:True" }));
  }

  [Test]
  public void The_public_event_fires_before_the_controls_own_handling() {
    var recorder = new Recorder { Bounds = new(0, 0, 50, 50) };
    var (_, backend) = Show(recorder);

    CanvasOf(recorder, backend).RaiseKeyDown(Keys.Space);

    Assert.That(recorder.Calls, Is.EqualTo(new[] { "event:Space", "override:Space" }));
  }

  [Test]
  public void Given_a_handler_that_sets_Handled_then_the_control_never_sees_the_key() {
    var combo = new ComboBox { Bounds = new(0, 0, 120, 24) };
    combo.Items.AddRange(["a", "b"]);
    combo.KeyDown += (_, e) => e.Handled = e.KeyCode == Keys.F4;
    var (_, backend) = Show(combo);

    CanvasOf(combo, backend).RaiseKeyDown(Keys.F4);

    Assert.That(combo.DroppedDown, Is.False, "F4 would have opened the list");
  }

  [Test]
  public void Given_a_handler_that_leaves_the_key_unhandled_then_the_control_still_acts_on_it() {
    var combo = new ComboBox { Bounds = new(0, 0, 120, 24) };
    combo.Items.AddRange(["a", "b"]);
    var raised = 0;
    combo.KeyDown += (_, _) => ++raised;
    var (_, backend) = Show(combo);

    CanvasOf(combo, backend).RaiseKeyDown(Keys.F4);

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(combo.DroppedDown, Is.True);
    });
  }

  [Test]
  public void A_handled_KeyPress_keeps_the_character_from_the_control() {
    var combo = new ComboBox { Bounds = new(0, 0, 120, 24) };
    combo.Items.AddRange(["apple", "banana"]);
    combo.KeyPress += (_, e) => e.Handled = true;
    var (_, backend) = Show(combo);

    CanvasOf(combo, backend).RaiseKeyPress('b');

    Assert.That(combo.SelectedIndex, Is.EqualTo(-1), "type-ahead would have selected banana");
  }

  [Test]
  public void A_disabled_control_raises_no_key_events() {
    var box = new CheckBox { Text = "x", Bounds = new(0, 0, 80, 20), Enabled = false };
    var raised = 0;
    box.KeyDown += (_, _) => ++raised;
    box.KeyUp += (_, _) => ++raised;
    box.KeyPress += (_, _) => ++raised;
    var (_, backend) = Show(box);
    var canvas = CanvasOf(box, backend);

    canvas.RaiseKeyDown(Keys.A);
    canvas.RaiseKeyPress('a');
    canvas.RaiseKeyUp(Keys.A);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void A_key_the_form_consumes_as_a_dialog_key_does_not_reach_KeyDown() {
    var accept = new Button { Text = "OK", Bounds = new(100, 0, 60, 24) };
    var box = new CheckBox { Text = "x", Bounds = new(0, 0, 80, 20) };
    var raised = 0;
    box.KeyDown += (_, _) => ++raised;
    var (form, backend) = Show(box, accept);
    form.AcceptButton = accept;

    CanvasOf(box, backend).RaiseKeyDown(Keys.Enter);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void A_removed_handler_is_no_longer_called() {
    var box = new CheckBox { Text = "x", Bounds = new(0, 0, 80, 20) };
    var raised = 0;
    void Handler(object? s, KeyEventArgs e) => ++raised;
    box.KeyDown += Handler;
    box.KeyDown -= Handler;
    var (_, backend) = Show(box);

    CanvasOf(box, backend).RaiseKeyDown(Keys.A);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void Removing_a_handler_that_was_never_added_is_harmless()
      => Assert.DoesNotThrow(() => new CheckBox().KeyPress -= (_, _) => { });

  // --- native and hosted editors -------------------------------------------------------------------

  [Test]
  public void Given_an_editable_combo_when_Enter_is_pressed_in_its_editor_then_the_combo_raises_KeyDown() {
    var combo = new ComboBox { Bounds = new(0, 0, 120, 24), DropDownStyle = ComboBoxStyle.DropDown };
    Control? sender = null;
    var key = Keys.None;
    combo.KeyDown += (s, e) => (sender, key) = (s as Control, e.KeyCode);
    var (_, backend) = Show(combo);

    backend.Created.OfType<HeadlessTextBoxPeer>().Single().SimulateKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(key, Is.EqualTo(Keys.Enter));
      Assert.That(sender, Is.SameAs(combo));
    });
  }

  [Test]
  public void Given_an_editable_combo_handler_that_claims_the_key_then_the_editor_never_sees_it() {
    var combo = new ComboBox { Bounds = new(0, 0, 120, 24), DropDownStyle = ComboBoxStyle.DropDown };
    combo.KeyDown += (_, e) => e.Handled = e.KeyCode == Keys.Enter;
    var (_, backend) = Show(combo);
    var editor = backend.Created.OfType<HeadlessTextBoxPeer>().Single();

    Assert.Multiple(() => {
      Assert.That(editor.SimulateKeyDown(Keys.Enter), Is.True);
      Assert.That(editor.SimulateKeyDown(Keys.A), Is.False);
    });
  }

  [Test]
  public void A_native_TextBox_still_raises_KeyDown_and_honours_Handled() {
    var box = new TextBox { Bounds = new(0, 0, 100, 24) };
    var key = Keys.None;
    box.KeyDown += (_, e) => {
      key = e.KeyCode;
      e.Handled = true;
    };
    var (_, backend) = Show(box);

    var handled = backend.Created.OfType<HeadlessTextBoxPeer>().Single().SimulateKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(key, Is.EqualTo(Keys.Escape));
      Assert.That(handled, Is.True);
    });
  }

  [Test]
  public void A_switch_from_editable_to_list_style_stops_forwarding_the_old_editors_keys() {
    var combo = new ComboBox { Bounds = new(0, 0, 120, 24), DropDownStyle = ComboBoxStyle.DropDown };
    var raised = 0;
    combo.KeyDown += (_, _) => ++raised;
    var (_, backend) = Show(combo);
    var editor = backend.Created.OfType<HeadlessTextBoxPeer>().Single();

    combo.DropDownStyle = ComboBoxStyle.DropDownList;
    editor.SimulateKeyDown(Keys.Enter);

    Assert.That(raised, Is.Zero);
  }
}
