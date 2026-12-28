using System.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Focus-change validation (#437), the Windows Forms model: <see cref="Control.CausesValidation"/>,
/// <see cref="Control.Validating"/>/<see cref="Control.Validated"/>, <see cref="Form.AutoValidate"/> and
/// <see cref="UserControl.AutoValidate"/>, <see cref="Form.ValidateChildren(ValidationConstraints)"/>,
/// validation on close and on <see cref="Control.PerformClick"/>, the click a refused focus drops, and the
/// <see cref="ToolStripControlHost"/> forwarding. The focus moves through the headless peers, the same
/// path every backend's focus notifications take.
/// </summary>
[TestFixture]
internal sealed class ControlValidationTests {
  private static HeadlessBackend Realize(Form form) {
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  /// <summary>A form with two owner-drawn fields, the first focused.</summary>
  private static (Form Form, CheckBox First, CheckBox Second) TwoFields() {
    var form = new Form();
    var first = new CheckBox { TabIndex = 0 };
    var second = new CheckBox { TabIndex = 1 };
    form.Controls.Add(first);
    form.Controls.Add(second);
    Realize(form);
    Assert.That(first.Focused, Is.True);
    return (form, first, second);
  }

  // --- CausesValidation ---------------------------------------------------------------------------

  [Test]
  public void CausesValidation_defaults_to_true_and_raises_its_changed_event_only_on_a_change() {
    var box = new TextBox();
    var raised = 0;
    box.CausesValidationChanged += (_, _) => ++raised;

    Assert.That(box.CausesValidation, Is.True);
    box.CausesValidation = true;
    Assert.That(raised, Is.Zero);

    box.CausesValidation = false;
    Assert.Multiple(() => {
      Assert.That(box.CausesValidation, Is.False);
      Assert.That(raised, Is.EqualTo(1));
    });

    box.CausesValidation = true;
    Assert.Multiple(() => {
      Assert.That(box.CausesValidation, Is.True);
      Assert.That(raised, Is.EqualTo(2));
    });
  }

  // --- Focus-change validation ---------------------------------------------------------------------

  [Test]
  public void Tab_from_a_field_whose_Validating_cancels_keeps_the_focus_and_skips_Validated() {
    var (form, first, second) = TwoFields();
    var validated = 0;
    first.Validating += (_, e) => e.Cancel = true;
    first.Validated += (_, _) => ++validated;

    CanvasOf(first).RaiseKeyDown(Keys.Tab);

    Assert.Multiple(() => {
      Assert.That(first.Focused, Is.True);
      Assert.That(second.Focused, Is.False);
      Assert.That(form.ActiveControl, Is.SameAs(first));
      Assert.That(validated, Is.Zero);
    });
  }

  [Test]
  public void Tab_from_a_valid_field_validates_it_between_its_Leave_and_the_next_Enter() {
    var (_, first, second) = TwoFields();
    var sequence = new List<string>();
    first.LostFocus += (_, _) => sequence.Add("first.LostFocus");
    first.Leave += (_, _) => sequence.Add("first.Leave");
    first.Validating += (s, e) => sequence.Add($"first.Validating:{ReferenceEquals(s, first)}:{e.Cancel}");
    first.Validated += (_, _) => sequence.Add("first.Validated");
    second.Enter += (_, _) => sequence.Add("second.Enter");
    second.GotFocus += (_, _) => sequence.Add("second.GotFocus");
    second.Validating += (_, _) => sequence.Add("second.Validating");

    CanvasOf(first).RaiseKeyDown(Keys.Tab);

    Assert.Multiple(() => {
      Assert.That(second.Focused, Is.True);
      Assert.That(sequence, Is.EqualTo(new[] {
        "first.LostFocus", "first.Leave", "first.Validating:True:False", "first.Validated", "second.Enter", "second.GotFocus",
      }));
    });
  }

  [Test]
  public void A_refused_arrival_announces_nothing_on_the_target_and_returns_the_focus_with_its_events() {
    var (_, first, second) = TwoFields();
    first.Validating += (_, e) => e.Cancel = true;
    var sequence = new List<string>();
    second.Enter += (_, _) => sequence.Add("second.Enter");
    second.GotFocus += (_, _) => sequence.Add("second.GotFocus");
    second.LostFocus += (_, _) => sequence.Add("second.LostFocus");
    second.Leave += (_, _) => sequence.Add("second.Leave");
    first.Enter += (_, _) => sequence.Add("first.Enter");
    first.GotFocus += (_, _) => sequence.Add("first.GotFocus");

    second.Focus();

    Assert.Multiple(() => {
      Assert.That(first.Focused, Is.True);
      Assert.That(second.Focused, Is.False);
      Assert.That(sequence, Is.EqualTo(new[] { "first.Enter", "first.GotFocus" }));
    });
  }

  [Test]
  public void A_target_that_does_not_cause_validation_runs_none_and_the_field_is_validated_on_the_next_move() {
    var form = new Form();
    var field = new CheckBox { TabIndex = 0 };
    var cancel = new CheckBox { TabIndex = 1, CausesValidation = false };
    var other = new CheckBox { TabIndex = 2 };
    form.Controls.AddRange(field, cancel, other);
    Realize(form);
    var validating = new List<Control>();
    field.Validating += (s, _) => validating.Add((Control)s!);
    cancel.Validating += (s, _) => validating.Add((Control)s!);

    cancel.Focus();
    Assert.Multiple(() => {
      Assert.That(cancel.Focused, Is.True);
      Assert.That(validating, Is.Empty, "Cancel does not cause validation");
    });

    other.Focus();
    Assert.Multiple(() => {
      Assert.That(other.Focused, Is.True);
      Assert.That(validating, Is.EqualTo(new Control[] { field }), "the field still waited; the Cancel button does not validate");
    });
  }

  [Test]
  public void AutoValidate_Disable_never_validates_on_a_focus_change_but_ValidateChildren_still_does() {
    var (form, first, second) = TwoFields();
    form.AutoValidate = AutoValidate.Disable;
    var validating = 0;
    first.Validating += (_, e) => {
      ++validating;
      e.Cancel = true;
    };

    second.Focus();
    Assert.Multiple(() => {
      Assert.That(second.Focused, Is.True);
      Assert.That(validating, Is.Zero);
    });

    Assert.Multiple(() => {
      Assert.That(form.ValidateChildren(), Is.False);
      Assert.That(validating, Is.EqualTo(1));
      Assert.That(second.Focused, Is.True, "ValidateChildren does not move the focus");
    });
  }

  [Test]
  public void AutoValidate_EnableAllowFocusChange_lets_the_focus_go_although_Validating_cancels() {
    var (form, first, second) = TwoFields();
    form.AutoValidate = AutoValidate.EnableAllowFocusChange;
    var validated = 0;
    first.Validating += (_, e) => e.Cancel = true;
    first.Validated += (_, _) => ++validated;

    second.Focus();

    Assert.Multiple(() => {
      Assert.That(second.Focused, Is.True);
      Assert.That(form.ActiveControl, Is.SameAs(second));
      Assert.That(validated, Is.Zero);
    });
  }

  [Test]
  public void Moving_within_a_container_validates_the_field_and_leaving_it_validates_the_container_too() {
    var form = new Form();
    var group = new GroupBox { TabIndex = 0 };
    var a = new CheckBox { TabIndex = 0 };
    var b = new CheckBox { TabIndex = 1 };
    group.Controls.AddRange(a, b);
    var outside = new CheckBox { TabIndex = 1 };
    form.Controls.AddRange(group, outside);
    Realize(form);
    var validating = new List<Control>();
    foreach (var control in new Control[] { a, b, group, outside })
      control.Validating += (s, _) => validating.Add((Control)s!);

    b.Focus();
    Assert.That(validating, Is.EqualTo(new Control[] { a }), "the group box is shared, so it is not left");

    outside.Focus();
    Assert.That(validating, Is.EqualTo(new Control[] { a, b, group }), "the field, then the container it left");
  }

  [Test]
  public void A_cancelling_container_keeps_the_focus_on_the_field_inside_it() {
    var form = new Form();
    var group = new GroupBox { TabIndex = 0 };
    var field = new CheckBox();
    group.Controls.Add(field);
    var outside = new CheckBox { TabIndex = 1 };
    form.Controls.AddRange(group, outside);
    Realize(form);
    group.Validating += (_, e) => e.Cancel = true;

    outside.Focus();

    Assert.That(field.Focused, Is.True);
  }

  [Test]
  public void Assigning_ActiveControl_on_a_shown_form_validates_the_control_the_focus_leaves() {
    var (form, first, second) = TwoFields();
    first.Validating += (_, e) => e.Cancel = true;

    form.ActiveControl = second;

    Assert.Multiple(() => {
      Assert.That(first.Focused, Is.True);
      Assert.That(form.ActiveControl, Is.SameAs(first));
    });
  }

  [Test]
  public void A_focus_returning_to_the_same_control_validates_nothing() {
    var (_, first, _) = TwoFields();
    var validating = 0;
    first.Validating += (_, _) => ++validating;

    // The window lost and regained activation: the platform reports the loss and the arrival again.
    CanvasOf(first).RaiseLostFocus();
    CanvasOf(first).RaiseGotFocus();

    Assert.That(validating, Is.Zero);
  }

  // --- UserControl.AutoValidate --------------------------------------------------------------------

  [Test]
  public void A_user_control_inherits_the_forms_AutoValidate_until_it_sets_its_own() {
    var form = new Form { AutoValidate = AutoValidate.EnableAllowFocusChange };
    var user = new UserControl();
    form.Controls.Add(user);

    Assert.That(user.AutoValidate, Is.EqualTo(AutoValidate.EnableAllowFocusChange));

    user.AutoValidate = AutoValidate.Disable;
    Assert.That(user.AutoValidate, Is.EqualTo(AutoValidate.Disable));

    user.AutoValidate = AutoValidate.Inherit;
    Assert.That(user.AutoValidate, Is.EqualTo(AutoValidate.EnableAllowFocusChange));
  }

  [Test]
  public void A_user_controls_AutoValidate_governs_the_fields_inside_it() {
    var form = new Form();
    var user = new UserControl { TabIndex = 0, AutoValidate = AutoValidate.Disable };
    var inner = new CheckBox();
    user.Controls.Add(inner);
    var outside = new CheckBox { TabIndex = 1 };
    form.Controls.AddRange(user, outside);
    Realize(form);
    var validating = new List<Control>();
    inner.Validating += (s, e) => {
      validating.Add((Control)s!);
      e.Cancel = true;
    };
    outside.Validating += (s, e) => {
      validating.Add((Control)s!);
      e.Cancel = true;
    };

    outside.Focus();
    Assert.Multiple(() => {
      Assert.That(outside.Focused, Is.True, "the user control disabled validation of its field");
      Assert.That(validating, Is.Empty);
    });

    inner.Focus();
    Assert.Multiple(() => {
      Assert.That(outside.Focused, Is.True, "the form still prevents a focus change from its own field");
      Assert.That(validating, Is.EqualTo(new Control[] { outside }));
    });
  }

  [Test]
  public void AutoValidate_raises_its_changed_event_once_per_change_and_rejects_unknown_values() {
    var form = new Form();
    var raised = 0;
    form.AutoValidateChanged += (_, _) => ++raised;

    Assert.That(form.AutoValidate, Is.EqualTo(AutoValidate.EnablePreventFocusChange), "the Windows Forms default");
    form.AutoValidate = AutoValidate.Disable;
    form.AutoValidate = AutoValidate.Disable;

    Assert.Multiple(() => {
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(() => form.AutoValidate = (AutoValidate)7, Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => new UserControl().AutoValidate = (AutoValidate)(-2), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  // --- ValidateChildren --------------------------------------------------------------------------

  [Test]
  public void ValidateChildren_validates_in_tab_order_with_each_containers_controls_first_and_does_not_stop_at_a_failure() {
    var form = new Form();
    var last = new TextBox { TabIndex = 2 };
    var group = new GroupBox { TabIndex = 1 };
    var inner = new TextBox();
    group.Controls.Add(inner);
    var first = new TextBox { TabIndex = 0 };
    form.Controls.AddRange(last, group, first);
    var order = new List<Control>();
    foreach (var control in new Control[] { last, group, inner, first })
      control.Validating += (s, e) => {
        order.Add((Control)s!);
        e.Cancel = ReferenceEquals(s, first);
      };

    var valid = form.ValidateChildren(ValidationConstraints.None);

    Assert.Multiple(() => {
      Assert.That(valid, Is.False);
      Assert.That(order, Is.EqualTo(new Control[] { first, inner, group, last }));
    });
  }

  [Test]
  public void ValidateChildren_skips_what_the_constraints_exclude() {
    var form = new Form();
    var label = new Label { TabIndex = 0 };
    var disabled = new TextBox { TabIndex = 1, Enabled = false };
    var hidden = new TextBox { TabIndex = 2, Visible = false };
    var noStop = new TextBox { TabIndex = 3, TabStop = false };
    var group = new GroupBox { TabIndex = 4 };
    var nested = new TextBox();
    group.Controls.Add(nested);
    var off = new TextBox { TabIndex = 5, CausesValidation = false };
    form.Controls.AddRange(label, disabled, hidden, noStop, group, off);
    var seen = new List<Control>();
    foreach (var control in new Control[] { label, disabled, hidden, noStop, group, nested, off })
      control.Validating += (s, _) => seen.Add((Control)s!);

    List<Control> Run(ValidationConstraints constraints) {
      seen.Clear();
      Assert.That(form.ValidateChildren(constraints), Is.True);
      return [.. seen];
    }

    Assert.Multiple(() => {
      Assert.That(Run(ValidationConstraints.Selectable), Is.EqualTo(new Control[] { disabled, hidden, noStop, nested }), "labels and group boxes take no focus; CausesValidation off never validates");
      Assert.That(Run(ValidationConstraints.Enabled), Is.EqualTo(new Control[] { label, hidden, noStop, nested, group }));
      Assert.That(Run(ValidationConstraints.Visible), Is.EqualTo(new Control[] { label, disabled, noStop, nested, group }));
      Assert.That(Run(ValidationConstraints.TabStop), Is.EqualTo(new Control[] { disabled, hidden, nested }));
      Assert.That(Run(ValidationConstraints.ImmediateChildren), Is.EqualTo(new Control[] { label, disabled, hidden, noStop, group }));
      Assert.That(() => form.ValidateChildren((ValidationConstraints)0x20), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void A_user_control_validates_its_own_children() {
    var user = new UserControl();
    var inner = new TextBox();
    user.Controls.Add(inner);
    var raised = 0;
    inner.Validating += (_, e) => {
      ++raised;
      e.Cancel = true;
    };

    Assert.Multiple(() => {
      Assert.That(user.ValidateChildren(), Is.False);
      Assert.That(raised, Is.EqualTo(1));
    });
  }

  // --- Validate, closing, clicks -----------------------------------------------------------------

  [Test]
  public void Validate_checks_the_focused_control_and_honours_Disable_only_when_asked() {
    var (form, first, _) = TwoFields();
    var raised = 0;
    first.Validating += (_, e) => {
      ++raised;
      e.Cancel = true;
    };

    Assert.Multiple(() => {
      Assert.That(form.Validate(), Is.False);
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(first.Focused, Is.True);
    });

    form.AutoValidate = AutoValidate.Disable;
    Assert.Multiple(() => {
      Assert.That(form.Validate(checkAutoValidate: true), Is.True);
      Assert.That(raised, Is.EqualTo(1));
      Assert.That(form.Validate(), Is.False);
      Assert.That(raised, Is.EqualTo(2));
    });
  }

  [Test]
  public void Closing_a_form_with_an_invalid_field_presets_Cancel_and_a_handler_may_clear_it() {
    var (form, first, _) = TwoFields();
    first.Validating += (_, e) => e.Cancel = true;
    var window = (HeadlessWindowPeer)form.WindowPeer!;
    bool? preset = null;
    form.FormClosing += (_, e) => preset = e.Cancel;

    form.Close();
    Assert.Multiple(() => {
      Assert.That(preset, Is.True);
      Assert.That(window.Shown, Is.True, "the invalid field keeps the form open");
    });

    form.FormClosing += (_, e) => e.Cancel = false;
    form.Close();
    Assert.That(window.Shown, Is.False);
  }

  [Test]
  public void Closing_a_form_whose_validation_is_disabled_does_not_validate() {
    var (form, first, _) = TwoFields();
    form.AutoValidate = AutoValidate.Disable;
    var raised = 0;
    first.Validating += (_, e) => {
      ++raised;
      e.Cancel = true;
    };

    var window = (HeadlessWindowPeer)form.WindowPeer!;

    form.Close();

    Assert.Multiple(() => {
      Assert.That(raised, Is.Zero);
      Assert.That(window.Shown, Is.False);
    });
  }

  [Test]
  public void A_modal_dialog_closes_without_validating_as_in_Windows_Forms() {
    var backend = new HeadlessBackend { ModalAction = static window => window.Close() };
    var dialog = new Form();
    var field = new CheckBox();
    dialog.Controls.Add(field);
    var raised = 0;
    field.Validating += (_, e) => {
      ++raised;
      e.Cancel = true;
    };

    dialog.ShowDialog(null, backend);

    Assert.That(raised, Is.Zero);
  }

  [Test]
  public void PerformClick_on_the_accept_button_validates_the_active_control_first() {
    var form = new Form();
    var field = new CheckBox { TabIndex = 0 };
    var ok = new Button { TabIndex = 1 };
    var cancel = new Button { TabIndex = 2, CausesValidation = false };
    form.Controls.AddRange(field, ok, cancel);
    form.AcceptButton = ok;
    Realize(form);
    var valid = false;
    field.Validating += (_, e) => e.Cancel = !valid;
    var clicks = new List<Control>();
    ok.Click += (s, _) => clicks.Add((Control)s!);
    cancel.Click += (s, _) => clicks.Add((Control)s!);

    CanvasOf(field).RaiseKeyDown(Keys.Enter);
    cancel.PerformClick();
    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(new Control[] { cancel }), "an invalid field blocks OK; Cancel does not validate");
      Assert.That(field.Focused, Is.True);
    });

    valid = true;
    CanvasOf(field).RaiseKeyDown(Keys.Enter);
    Assert.That(clicks, Is.EqualTo(new Control[] { cancel, ok }));
  }

  [Test]
  public void PerformClick_under_EnableAllowFocusChange_clicks_although_the_field_is_invalid() {
    var form = new Form { AutoValidate = AutoValidate.EnableAllowFocusChange };
    var field = new CheckBox { TabIndex = 0 };
    var ok = new Button { TabIndex = 1 };
    form.Controls.AddRange(field, ok);
    Realize(form);
    field.Validating += (_, e) => e.Cancel = true;
    var clicked = 0;
    ok.Click += (_, _) => ++clicked;

    ok.PerformClick();

    Assert.That(clicked, Is.EqualTo(1));
  }

  [Test]
  public void A_click_whose_press_validation_refused_the_focus_is_dropped() {
    var form = new Form();
    var field = new CheckBox { TabIndex = 0 };
    var ok = new Button { TabIndex = 1, UseNativeWidget = true };
    form.Controls.AddRange(field, ok);
    Realize(form);
    var peer = (HeadlessButtonPeer)ok.Peer!;
    var valid = false;
    field.Validating += (_, e) => e.Cancel = !valid;
    var clicked = 0;
    ok.Click += (_, _) => ++clicked;

    // The press focuses the button, validation sends the focus back, then the release clicks.
    peer.Focus();
    peer.RaiseClicked();
    Assert.Multiple(() => {
      Assert.That(field.Focused, Is.True);
      Assert.That(clicked, Is.Zero);
    });

    valid = true;
    peer.Focus();
    peer.RaiseClicked();
    Assert.Multiple(() => {
      Assert.That(ok.Focused, Is.True);
      Assert.That(clicked, Is.EqualTo(1));
    });
  }

  [TestCase("Button")]
  [TestCase("CheckBox")]
  [TestCase("RadioButton")]
  public void A_painted_press_validation_refused_the_focus_clicks_nothing(string kind) {
    var form = new Form();
    var field = new CheckBox { TabIndex = 0 };
    ButtonBase target = kind switch {
      "Button" => new Button(),
      "CheckBox" => new CheckBox(),
      _ => new RadioButton(),
    };
    target.TabIndex = 1;
    target.UseNativeWidget = false;
    target.Bounds = new(0, 40, 80, 24);
    form.Controls.AddRange(field, target);
    Realize(form);
    var canvas = CanvasOf(target);
    var valid = false;
    field.Validating += (_, e) => e.Cancel = !valid;
    var clicked = 0;
    target.Click += (_, _) => ++clicked;
    field.Focus();

    canvas.RaiseMouseDown(10, 10);
    canvas.RaiseMouseUp(10, 10);
    var refused = (clicked, field.Focused, Checked(target));

    valid = true;
    canvas.RaiseMouseDown(10, 10);
    canvas.RaiseMouseUp(10, 10);

    Assert.Multiple(() => {
      Assert.That(refused, Is.EqualTo((0, true, false)), "the field keeps the focus and the press changes nothing");
      Assert.That(clicked, Is.EqualTo(1));
      Assert.That(target.Focused, Is.True);
      Assert.That(Checked(target), Is.EqualTo(kind != "Button"));
    });

    static bool Checked(ButtonBase control) => control switch {
      CheckBox check => check.Checked,
      RadioButton radio => radio.Checked,
      _ => false,
    };
  }

  [TestCase("ToggleSwitch")]
  [TestCase("SplitButton")]
  [TestCase("ProgressTile")]
  [TestCase("LinkLabel")]
  public void A_press_validation_refused_the_focus_clicks_no_other_clickable_control(string kind) {
    var form = new Form();
    var field = new CheckBox { TabIndex = 0 };
    Control target = kind switch {
      "ToggleSwitch" => new ToggleSwitch { Text = "on" },
      "SplitButton" => new SplitButton(),
      "ProgressTile" => new ProgressTile { Clickable = true },
      _ => new LinkLabel { Text = "a link to follow", AutoSize = false, UseNativeWidget = false },
    };
    target.TabIndex = 1;
    target.Bounds = new(0, 40, 160, 48);
    form.Controls.AddRange(field, target);
    Realize(form);
    var canvas = CanvasOf(target);
    var valid = false;
    field.Validating += (_, e) => e.Cancel = !valid;
    var clicks = 0;
    var mouseClicks = 0;
    var links = 0;
    target.Click += (_, _) => ++clicks;
    target.MouseClick += (_, _) => ++mouseClicks;
    if (target is LinkLabel label)
      label.LinkClicked += (_, _) => ++links;
    field.Focus();
    canvas.RaisePaint();

    canvas.RaiseMouseDown(5, 5);
    canvas.RaiseMouseUp(5, 5);
    var refused = (clicks, mouseClicks, field.Focused, target is ToggleSwitch { Checked: true });
    var followed = links;

    // Far enough from the first press to be no double click.
    valid = true;
    canvas.RaiseMouseDown(35, 5);
    canvas.RaiseMouseUp(35, 5);

    Assert.Multiple(() => {
      Assert.That(refused, Is.EqualTo((0, 0, true, false)), "the field keeps the focus and the press is no click");
      Assert.That((clicks, mouseClicks), Is.EqualTo((1, 1)));
      Assert.That(target.Focused, Is.True);
      if (kind == "LinkLabel")
        Assert.That((followed, links), Is.EqualTo((1, 2)), "Windows Forms follows the link all the same");
    });
  }

  [Test]
  public void A_click_that_leaves_the_focus_where_it_was_validates_like_PerformClick() {
    // A macOS push button takes no focus on a click, so the click itself has to validate.
    var form = new Form();
    var field = new CheckBox { TabIndex = 0 };
    var ok = new Button { TabIndex = 1, UseNativeWidget = true };
    form.Controls.AddRange(field, ok);
    Realize(form);
    var valid = false;
    field.Validating += (_, e) => e.Cancel = !valid;
    var clicked = 0;
    ok.Click += (_, _) => ++clicked;

    ((HeadlessButtonPeer)ok.Peer!).RaiseClicked();
    Assert.That(clicked, Is.Zero);

    valid = true;
    ((HeadlessButtonPeer)ok.Peer!).RaiseClicked();
    Assert.Multiple(() => {
      Assert.That(clicked, Is.EqualTo(1));
      Assert.That(field.Focused, Is.True);
    });
  }

  // --- MaskedTextBox ------------------------------------------------------------------------------

  /// <summary>A masked box that rejects what is no date, focused, then a field and a Cancel button.</summary>
  private static (Form Form, MaskedTextBox Date, CheckBox Next, CheckBox Cancel, List<string> Events) DateField() {
    var form = new Form();
    var date = new MaskedTextBox { Mask = "00/00/0000", ValidatingType = typeof(DateTime), TabIndex = 0 };
    var next = new CheckBox { TabIndex = 1 };
    var cancel = new CheckBox { TabIndex = 2, CausesValidation = false };
    var events = new List<string>();
    date.TypeValidationCompleted += (_, e) => {
      events.Add("type " + e.IsValidInput);
      e.Cancel = !e.IsValidInput;
    };
    date.Validating += (_, e) => events.Add("validating " + e.Cancel);
    date.Validated += (_, _) => events.Add("validated");
    date.Leave += (_, _) => events.Add("leave");
    form.Controls.AddRange(date, next, cancel);
    Realize(form);
    date.Focus();
    events.Clear();
    return (form, date, next, cancel, events);
  }

  [Test]
  public void A_type_validation_that_cancels_keeps_the_focus_through_Validating() {
    var (_, date, next, _, events) = DateField();

    next.Focus();

    Assert.Multiple(() => {
      Assert.That(events, Is.EqualTo((string[])["leave", "type False", "validating True"]));
      Assert.That(date.Focused, Is.True);
      Assert.That(next.Focused, Is.False);
    });
  }

  [Test]
  public void Type_validation_waits_for_a_control_that_causes_validation() {
    var (_, _, next, cancel, events) = DateField();

    cancel.Focus();
    Assert.That(events, Is.EqualTo((string[])["leave"]), "a Cancel button lets the user out of a half-typed date");
    Assert.That(cancel.Focused, Is.True);

    next.Focus();
    Assert.That(events, Is.EqualTo((string[])["leave", "type False", "validating True"]));
  }

  [Test]
  public void A_form_with_an_invalid_masked_box_reports_and_does_not_close() {
    var (form, _, _, _, events) = DateField();

    Assert.That(form.Validate(), Is.False);
    Assert.That(form.ValidateChildren(), Is.False);
    form.Close();

    Assert.That(form.IsHandleCreated, Is.True);
    Assert.That(events, Has.Exactly(3).EqualTo("type False"));
  }

  [Test]
  public void Text_that_does_not_complete_the_mask_is_not_valid_even_when_it_parses() {
    var box = new MaskedTextBox { Mask = "0000", ValidatingType = typeof(int), Text = "12" };
    TypeValidationEventArgs? result = null;
    box.TypeValidationCompleted += (_, e) => result = e;

    Assert.That(box.ValidateText(), Is.Null);
    Assert.That(result!.IsValidInput, Is.False);
    Assert.That(result.Message, Does.Contain("mask"));
  }

  // --- ErrorProvider, ToolStripControlHost ---------------------------------------------------------

  [Test]
  public void An_ErrorProvider_set_from_Validating_flags_the_field_without_extra_wiring() {
    var (_, first, second) = TwoFields();
    var errors = new ErrorProvider();
    var valid = false;
    first.Validating += (_, e) => {
      e.Cancel = !valid;
      errors.SetError(first, valid ? "" : "Required");
    };

    second.Focus();
    Assert.Multiple(() => {
      Assert.That(errors.GetError(first), Is.EqualTo("Required"));
      Assert.That(first.Focused, Is.True);
    });

    valid = true;
    second.Focus();
    Assert.Multiple(() => {
      Assert.That(errors.GetError(first), Is.Empty);
      Assert.That(second.Focused, Is.True);
    });
  }

  [Test]
  public void ToolStripControlHost_forwards_CausesValidation_Validating_and_Validated_as_its_own_events() {
    var combo = new ComboBox();
    var host = new ToolStripControlHost(combo);
    var events = new List<string>();
    EventHandler<CancelEventArgs> validating = (s, _) => events.Add($"validating:{ReferenceEquals(s, host)}");
    EventHandler validated = (_, _) => events.Add("validated");
    host.Validating += validating;
    host.Validated += validated;

    host.CausesValidation = false;
    Assert.That(combo.CausesValidation, Is.False);
    host.CausesValidation = true;

    var form = new Form();
    form.Controls.Add(combo);
    form.ValidateChildren(ValidationConstraints.None);
    Assert.That(events, Is.EqualTo(new[] { "validating:True", "validated" }));

    host.Validating -= validating;
    host.Validated -= validated;
    events.Clear();
    form.ValidateChildren(ValidationConstraints.None);
    Assert.That(events, Is.Empty);
  }

  [Test]
  public void A_control_that_never_touches_validation_costs_nothing_for_it() {
    var control = new TextBox();
    var allocated = AllocationMeter.Measure(() => {
      _ = control.CausesValidation;
      control.CausesValidation = true;
    }, 1, warmups: 0);

    Assert.That(allocated, Is.Zero);
  }
}
