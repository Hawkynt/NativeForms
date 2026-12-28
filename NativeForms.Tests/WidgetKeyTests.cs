using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The core's half of #1061 and #1075: the one route a key on a platform widget takes (<see cref="Control.OfferWidgetKey"/>,
/// <see cref="Control.OfferWidgetCharacter"/>, <see cref="Control.OfferWidgetKeyUp"/>) and the click of a native check box and radio button. The backends' half works in real windows: see
/// <see cref="GtkDialogKeyTests"/>, <see cref="Win32DialogKeyTests"/> and the gallery's shoot run.
/// </summary>
[TestFixture]
public sealed class WidgetKeyTests {
  private readonly List<string> _log = [];
  private HeadlessBackend _backend = null!;
  private Form _form = null!;
  private Button _ok = null!;

  [SetUp]
  public void Build() {
    _log.Clear();
    _backend = new() { OfferNativeCheckBox = true, OfferNativeRadioButton = true, OfferNativeListBox = true, OfferNativeTrackBar = true, OfferNativeComboBox = true };
    _form = new();
    _ok = this.Named(new Button { TabIndex = 90 }, "ok");
    var cancel = this.Named(new Button { TabIndex = 91 }, "cancel");
    _form.AcceptButton = _ok;
    _form.CancelButton = cancel;
  }

  private T Named<T>(T control, string name) where T : Control {
    control.Click += (_, _) => _log.Add($"{name} Click");
    _form.Controls.Add(control);
    return control;
  }

  private HeadlessPeer Realize(Control control) {
    if (_backend.Created.Count == 0)
      Application.Run(_form, _backend);
    return _backend.Created.Single(p => ReferenceEquals(p.AccessibleOwner, control));
  }

  private static CheckBox Logging(CheckBox check, List<string> log) {
    check.CheckedChanged += (_, _) => log.Add("CheckedChanged");
    check.CheckStateChanged += (_, _) => log.Add("CheckStateChanged");
    return check;
  }

  [Test]
  public void Given_a_native_check_box_or_list_When_Enter_or_Escape_goes_down_Then_the_dialog_buttons_get_it([Values] bool list) {
    var control = list ? (Control)this.Named(new ListBox(), "list") : this.Named(new CheckBox(), "check");
    var peer = this.Realize(control);
    Assume.That(control.IsNativeWidget, Is.True);
    control.Focus();

    var enter = peer.RaiseWidgetKey(Keys.Enter);
    var escape = peer.RaiseWidgetKey(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(_log, Is.EqualTo(new[] { "ok Click", "cancel Click" }));
      Assert.That(enter && escape, Is.True, "the widget must not act on them as well");
    });
  }

  [Test]
  public void Given_a_focused_native_button_When_Enter_goes_down_Then_it_is_clicked_once_and_not_the_AcceptButton() {
    var push = this.Named(new Button(), "push");
    var peer = this.Realize(push);
    push.Focus();

    Assert.That(peer.RaiseWidgetKey(Keys.Enter), Is.True);
    Assert.That(_log, Is.EqualTo(new[] { "push Click" }));
  }

  /// <summary>As in Windows Forms, whose <c>Form.ProcessDialogKey</c> does not ask whether the key repeats.</summary>
  [Test]
  public void Given_a_focused_native_button_When_Enter_is_held_Then_every_repeat_clicks() {
    var push = this.Named(new Button(), "push");
    var peer = this.Realize(push);
    push.Focus();

    for (var i = 0; i < 3; ++i)
      peer.RaiseWidgetKey(Keys.Enter);

    Assert.That(_log, Is.EqualTo(new[] { "push Click", "push Click", "push Click" }));
  }

  [Test]
  public void Given_no_AcceptButton_When_Enter_goes_down_on_a_check_box_Then_nobody_takes_it() {
    var check = this.Named(new CheckBox(), "check");
    _form.AcceptButton = null;
    var peer = this.Realize(check);
    check.Focus();

    Assert.That(peer.RaiseWidgetKey(Keys.Enter), Is.False);
    Assert.That(_log, Is.Empty);
  }

  [Test]
  public void Given_a_native_list_When_an_arrow_goes_down_Then_KeyDown_is_raised_and_the_widget_alone_moves() {
    var list = this.Named(new ListBox(), "list");
    list.Items.AddRange(["a", "b"]);
    list.SelectedIndex = 0;
    list.KeyDown += (_, e) => _log.Add($"{e.KeyCode}");
    var peer = this.Realize(list);

    Assert.Multiple(() => {
      Assert.That(peer.RaiseWidgetKey(Keys.Down), Is.False);
      Assert.That(_log, Is.EqualTo(new[] { "Down" }));
      Assert.That(list.SelectedIndex, Is.Zero, "the painted list's key handling is not run on top of the widget's");
    });
  }

  [Test]
  public void Given_a_native_track_bar_When_an_arrow_goes_down_Then_the_core_leaves_the_value_to_the_widget() {
    var track = this.Named(new TrackBar { Value = 3, TickStyle = TickStyle.None }, "track");
    var peer = this.Realize(track);
    Assert.That(track.IsNativeWidget, Is.True);

    Assert.That(peer.RaiseWidgetKey(Keys.Right), Is.False);
    Assert.That(track.Value, Is.EqualTo(3));
  }

  [Test]
  public void Given_KeyPreview_When_the_form_handles_the_key_Then_the_widget_does_not_get_it() {
    var list = this.Named(new ListBox(), "list");
    _form.KeyPreview = true;
    _form.KeyDown += (_, e) => {
      _log.Add($"form {e.KeyCode}");
      e.Handled = true;
    };
    var peer = this.Realize(list);

    Assert.That(peer.RaiseWidgetKey(Keys.Down), Is.True);
    Assert.That(_log, Is.EqualTo(new[] { "form Down" }));
  }

  [Test]
  public void Given_a_disabled_control_or_a_plain_F1_When_a_key_goes_down_Then_it_is_not_offered() {
    var list = this.Named(new ListBox(), "list");
    list.HelpRequested += (_, _) => _log.Add("help");
    var peer = this.Realize(list);

    var help = peer.RaiseWidgetKey(Keys.F1); // offered at the top level before the widget saw it
    list.Enabled = false;

    Assert.Multiple(() => {
      Assert.That(help || peer.RaiseWidgetKey(Keys.Enter), Is.False);
      Assert.That(_log, Is.Empty);
    });
  }

  [Test]
  public void Given_a_native_check_box_When_the_user_clicks_it_Then_it_raises_what_the_painted_one_does([Values] bool native) {
    _backend.OfferNativeCheckBox = native;
    var check = Logging(this.Named(new CheckBox { Size = new(100, 24) }, "check"), _log);
    check.Command = new RelayCommand(() => _log.Add("command"));
    var peer = this.Realize(check);
    Assume.That(check.IsNativeWidget, Is.EqualTo(native));

    if (peer is HeadlessCheckBoxPeer widget)
      widget.RaiseUserToggle();
    else {
      ((HeadlessCanvasPeer)peer).RaiseMouseDown(5, 5);
      ((HeadlessCanvasPeer)peer).RaiseMouseUp(5, 5);
    }

    Assert.That(_log, Is.EqualTo(new[] { "CheckedChanged", "CheckStateChanged", "check Click", "command" }));
    Assert.That(check.Checked, Is.True);
  }

  [Test]
  public void Given_a_native_check_box_When_Checked_is_set_from_code_Then_there_is_no_Click() {
    var check = Logging(this.Named(new CheckBox(), "check"), _log);
    var widget = (HeadlessCheckBoxPeer)this.Realize(check);

    check.Checked = true;

    Assert.That(_log, Is.EqualTo(new[] { "CheckedChanged", "CheckStateChanged" }));
    Assert.That(widget.GetChecked(), Is.True);
  }

  [Test]
  public void Given_a_handler_that_unchecks_again_When_the_user_clicks_a_native_check_box_Then_the_widget_follows() {
    var check = this.Named(new CheckBox(), "check");
    check.Click += (_, _) => check.Checked = false;
    var widget = (HeadlessCheckBoxPeer)this.Realize(check);

    widget.RaiseUserToggle();

    Assert.That((check.Checked, widget.GetChecked()), Is.EqualTo((false, false)));
  }

  [Test]
  public void Given_an_invalid_field_When_the_user_clicks_a_native_check_box_or_radio_button_Then_the_widget_goes_back() {
    var field = this.Named(new TextBox(), "field");
    var check = this.Named(new CheckBox(), "check");
    var first = this.Named(new RadioButton { Checked = true }, "first");
    var second = this.Named(new RadioButton(), "second");
    field.Validating += (_, e) => e.Cancel = true;
    var box = (HeadlessCheckBoxPeer)this.Realize(check);
    var one = (HeadlessRadioButtonPeer)this.Realize(first);
    var two = (HeadlessRadioButtonPeer)this.Realize(second);
    field.Focus();

    box.RaiseUserToggle();
    one.SetChecked(false); // a platform that groups its radio buttons itself has cleared the neighbour
    two.RaiseUserSelect();

    Assert.Multiple(() => {
      Assert.That((check.Checked, first.Checked, second.Checked), Is.EqualTo((false, true, false)));
      Assert.That((box.GetChecked(), one.GetChecked(), two.GetChecked()), Is.EqualTo((false, true, false)));
      Assert.That(_log, Is.Empty);
    });
  }

  [Test]
  public void Given_a_radio_button_without_AutoCheck_When_the_user_clicks_it_Then_only_Click_is_raised_and_the_widget_stays_off() {
    var radio = this.Named(new RadioButton { AutoCheck = false }, "radio");
    radio.CheckedChanged += (_, _) => _log.Add("CheckedChanged");
    var widget = (HeadlessRadioButtonPeer)this.Realize(radio);
    radio.Focus();

    widget.RaiseUserSelect();

    Assert.That(_log, Is.EqualTo(new[] { "radio Click" }));
    Assert.That((radio.Checked, widget.GetChecked()), Is.EqualTo((false, false)));
  }

  private void Trace(Control control, string name) {
    control.KeyDown += (_, e) => _log.Add($"{name} down {e.KeyCode}");
    control.KeyPress += (_, e) => _log.Add($"{name} press {e.KeyChar}");
    control.KeyUp += (_, e) => _log.Add($"{name} up {e.KeyCode}");
  }

  [Test]
  public void Given_KeyPreview_When_a_key_is_typed_on_a_native_widget_Then_the_form_hears_all_three_events_first() {
    var list = this.Named(new ListBox(), "list");
    _form.KeyPreview = true;
    this.Trace(_form, "form");
    this.Trace(list, "list");
    var peer = this.Realize(list);
    var typed = 'k';

    var taken = peer.RaiseWidgetKey(Keys.K) | peer.RaiseWidgetCharacter(ref typed) | peer.RaiseWidgetKeyUp(Keys.K);

    Assert.That(_log, Is.EqualTo(new[] { "form down K", "list down K", "form press k", "list press k", "form up K", "list up K" }));
    Assert.That(taken, Is.False);
  }

  [Test]
  public void Given_a_native_widget_When_a_handler_takes_or_changes_the_character_Then_the_backend_hears_of_it() {
    var list = this.Named(new ListBox(), "list");
    list.KeyPress += (_, e) => {
      e.Handled = e.KeyChar == 'x';
      e.KeyChar = char.ToUpperInvariant(e.KeyChar);
    };
    var peer = this.Realize(list);
    char dropped = 'x', changed = 'y';

    Assert.Multiple(() => {
      Assert.That(peer.RaiseWidgetCharacter(ref dropped), Is.True);
      Assert.That(peer.RaiseWidgetCharacter(ref changed), Is.False);
      Assert.That(changed, Is.EqualTo('Y'));
    });
  }

  [Test]
  public void Given_a_native_button_When_Space_goes_up_Then_the_widget_clicks_once_and_hears_whether_the_release_was_handled() {
    var handled = false;
    var push = this.Named(new Button(), "push");
    var check = this.Named(new CheckBox(), "check");
    var radio = this.Named(new RadioButton(), "radio");
    Control[] controls = [push, check, radio];
    foreach (var control in controls)
      control.KeyUp += (_, e) => e.Handled = handled;

    foreach (var control in controls) {
      var peer = this.Realize(control);
      Assume.That(control.IsNativeWidget, Is.True);
      handled = false;
      Assert.That(peer.RaiseWidgetKeyUp(Keys.Space), Is.False);
      handled = true;
      Assert.That(peer.RaiseWidgetKeyUp(Keys.Space), Is.True);
    }

    Assert.That(_log, Is.EqualTo(new[] { "push Click", "push Click", "check Click", "check Click", "radio Click", "radio Click" }), "Handled comes after the click, as in Windows Forms");
  }

  [Test]
  public void Given_a_disabled_control_When_a_key_goes_up_or_types_Then_nothing_is_raised() {
    var list = this.Named(new ListBox(), "list");
    this.Trace(list, "list");
    var peer = this.Realize(list);
    list.Enabled = false;
    var typed = 'k';

    Assert.That(peer.RaiseWidgetCharacter(ref typed) || peer.RaiseWidgetKeyUp(Keys.K), Is.False);
    Assert.That(_log, Is.Empty);
  }

  [Test]
  public void Given_a_dialog_button_When_Shift_is_held_with_Enter_or_Escape_Then_it_is_clicked_all_the_same() {
    var check = this.Named(new CheckBox(), "check");
    var push = this.Named(new Button(), "push");
    var peer = this.Realize(check);

    check.Focus();
    Assert.That(peer.RaiseWidgetKey(Keys.Enter, KeyModifiers.Shift), Is.True);
    Assert.That(peer.RaiseWidgetKey(Keys.Escape, KeyModifiers.Shift), Is.True);
    Assert.That(peer.RaiseWidgetKey(Keys.Enter, KeyModifiers.Control), Is.False, "only Shift is overlooked");
    push.Focus();
    Assert.That(this.Realize(push).RaiseWidgetKey(Keys.Enter, KeyModifiers.Shift), Is.True);

    Assert.That(_log, Is.EqualTo(new[] { "ok Click", "cancel Click", "push Click" }));
  }

  [Test]
  public void Given_a_native_combo_box_When_F4_or_Alt_Down_goes_down_Then_its_list_opens_and_F4_closes_it() {
    var combo = this.Named(new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, "combo");
    combo.Items.AddRange(["one", "two"]);
    var peer = this.Realize(combo);
    Assume.That(combo.IsNativeWidget, Is.True);

    Assert.Multiple(() => {
      Assert.That(peer.RaiseWidgetKey(Keys.F4), Is.True);
      Assert.That(combo.DroppedDown, Is.True);
      Assert.That(peer.RaiseWidgetKey(Keys.F4), Is.True);
      Assert.That(combo.DroppedDown, Is.False);
      Assert.That(peer.RaiseWidgetKey(Keys.F4, KeyModifiers.Alt), Is.False, "Alt+F4 closes the window");
      Assert.That(combo.DroppedDown, Is.False);
      Assert.That(peer.RaiseWidgetKey(Keys.Down, KeyModifiers.Alt), Is.True);
      Assert.That(combo.DroppedDown, Is.True);
    });
  }
}
