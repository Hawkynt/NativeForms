using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #770: the <c>ContainerControl</c> members below the form — <see cref="UserControl.ActiveControl"/> and
/// <see cref="SplitContainer.ActiveControl"/> remembered while the focus is elsewhere, <c>ProcessTabKey</c> asked by
/// Tab innermost first, <c>UpdateDefaultButton</c> after each focus move (the form showing a focused button as its
/// default), <c>AutoScaleFactor</c>, and <see cref="Control.SelectNextControl"/> kept inside a container.
/// </summary>
[TestFixture]
internal sealed class ContainerControlMembersTests {
  private static void Realize(Form form) => Application.Run(form, new HeadlessBackend());

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  private sealed class TabCountingUserControl : UserControl {
    public int Asked;
    public bool Keep;
    public int DefaultButtonUpdates;

    protected override bool ProcessTabKey(bool forward) {
      ++this.Asked;
      return this.Keep || base.ProcessTabKey(forward);
    }

    protected override void UpdateDefaultButton() => ++this.DefaultButtonUpdates;

    public SizeF Factor => this.AutoScaleFactor;
  }

  private sealed class TabCountingForm : Form {
    public int Asked;

    protected override bool ProcessTabKey(bool forward) {
      ++this.Asked;
      return base.ProcessTabKey(forward);
    }
  }

  /// <summary>A form with a check box, then a user control holding two, then another check box, in tab order.</summary>
  private static (Form Form, TabCountingUserControl User, CheckBox Before, CheckBox Inner1, CheckBox Inner2, CheckBox After) Layout(Form? form = null) {
    form ??= new Form();
    var before = new CheckBox { TabIndex = 0 };
    var user = new TabCountingUserControl { TabIndex = 1 };
    var inner1 = new CheckBox { TabIndex = 0 };
    var inner2 = new CheckBox { TabIndex = 1 };
    user.Controls.AddRange(inner1, inner2);
    var after = new CheckBox { TabIndex = 2 };
    form.Controls.AddRange(before, user, after);
    Realize(form);
    return (form, user, before, inner1, inner2, after);
  }

  [Test]
  public void ActiveControl_follows_the_focus_inside_and_is_kept_when_it_leaves() {
    var (_, user, before, _, inner2, _) = Layout();
    Assert.That(user.ActiveControl, Is.Null, "the focus never was inside");

    inner2.Focus();
    Assert.That(user.ActiveControl, Is.SameAs(inner2));

    before.Focus();
    Assert.Multiple(() => {
      Assert.That(before.Focused, Is.True);
      Assert.That(user.ActiveControl, Is.SameAs(inner2), "remembered until the focus enters again");
    });
  }

  [Test]
  public void Assigning_ActiveControl_while_the_focus_is_elsewhere_remembers_it_for_when_the_user_control_is_focused() {
    var (form, user, before, _, inner2, _) = Layout();
    before.Focus();

    user.ActiveControl = inner2;
    Assert.Multiple(() => {
      Assert.That(before.Focused, Is.True, "the focus stays where it is");
      Assert.That(user.ActiveControl, Is.SameAs(inner2));
    });

    user.Focus();
    Assert.Multiple(() => {
      Assert.That(inner2.Focused, Is.True, "focusing the user control focuses its active control");
      Assert.That(form.ActiveControl, Is.SameAs(inner2));
    });
  }

  [Test]
  public void Assigning_ActiveControl_while_the_focus_is_inside_moves_it() {
    var (_, user, _, inner1, inner2, _) = Layout();
    inner1.Focus();

    user.ActiveControl = inner2;
    Assert.That(inner2.Focused, Is.True);

    user.ActiveControl = null;
    Assert.Multiple(() => {
      Assert.That(user.ActiveControl, Is.Null);
      Assert.That(inner2.Focused, Is.True, "a user control that cannot take the focus leaves it where it is");
    });
  }

  [Test]
  public void ActiveControl_rejects_a_control_outside_the_user_control() {
    var (_, user, before, _, _, _) = Layout();
    Assert.Throws<ArgumentException>(() => user.ActiveControl = before);
  }

  [Test]
  public void A_removed_active_control_is_no_longer_the_active_control() {
    var (_, user, _, inner1, _, _) = Layout();
    inner1.Focus();

    user.Controls.Remove(inner1);
    Assert.That(user.ActiveControl, Is.Null);
  }

  [Test]
  public void SplitContainer_ActiveControl_follows_the_focus_in_its_panels() {
    var form = new Form();
    var split = new SplitContainer { Dock = DockStyle.Fill };
    var left = new CheckBox();
    var right = new CheckBox();
    var outside = new CheckBox();
    split.Panel1.Controls.Add(left);
    split.Panel2.Controls.Add(right);
    form.Controls.AddRange(split, outside);
    Realize(form);

    right.Focus();
    outside.Focus();
    Assert.That(split.ActiveControl, Is.SameAs(right));

    split.ActiveControl = left;
    Assert.That(outside.Focused, Is.True, "only remembered: the focus is outside");
  }

  [Test]
  public void Tab_asks_the_user_control_first_and_walks_on_past_its_last_control() {
    var (_, user, _, inner1, inner2, after) = Layout();
    inner1.Focus();

    CanvasOf(inner1).RaiseKeyDown(Keys.Tab);
    Assert.Multiple(() => {
      Assert.That(user.Asked, Is.EqualTo(1));
      Assert.That(inner2.Focused, Is.True);
    });

    CanvasOf(inner2).RaiseKeyDown(Keys.Tab);
    Assert.Multiple(() => {
      Assert.That(user.Asked, Is.EqualTo(2), "asked again; at its last control it declines");
      Assert.That(after.Focused, Is.True, "the form's walk goes on past the user control");
    });
  }

  [Test]
  public void A_ProcessTabKey_override_that_keeps_the_key_keeps_the_focus() {
    var (_, user, _, inner1, _, _) = Layout();
    user.Keep = true;
    inner1.Focus();

    CanvasOf(inner1).RaiseKeyDown(Keys.Tab);
    Assert.That(inner1.Focused, Is.True);
  }

  [Test]
  public void Tab_outside_any_user_control_asks_the_form() {
    var (form, user, before, inner1, _, _) = Layout(new TabCountingForm());
    before.Focus();

    CanvasOf(before).RaiseKeyDown(Keys.Tab);
    Assert.Multiple(() => {
      Assert.That(((TabCountingForm)form).Asked, Is.EqualTo(1));
      Assert.That(user.Asked, Is.Zero, "the focus was not inside it");
      Assert.That(inner1.Focused, Is.True);
    });
  }

  [Test]
  public void SelectNextControl_on_a_container_stays_inside_it_unless_it_wraps() {
    var (_, user, _, inner1, inner2, _) = Layout();
    inner2.Focus();

    Assert.That(user.SelectNextControl(inner2, forward: true, tabStopOnly: true, nested: true, wrap: false), Is.False);
    Assert.That(inner2.Focused, Is.True);

    Assert.That(user.SelectNextControl(inner2, forward: true, tabStopOnly: true, nested: true, wrap: true), Is.True);
    Assert.That(inner1.Focused, Is.True, "wraps to the container's first control");
  }

  [Test]
  public void SelectNextControl_not_nested_considers_the_containers_own_children_only() {
    var form = new Form();
    var group = new GroupBox { TabIndex = 0 };
    var nested = new CheckBox();
    group.Controls.Add(nested);
    var direct = new CheckBox { TabIndex = 1 };
    form.Controls.AddRange(group, direct);
    Realize(form);

    Assert.That(form.SelectNextControl(null, forward: true, tabStopOnly: true, nested: false, wrap: false), Is.True);
    Assert.That(direct.Focused, Is.True, "the check box in the group box is not the form's own child");
  }

  [Test]
  public void A_focused_button_is_the_default_until_the_focus_moves_on() {
    var form = new Form();
    var accept = new Button { TabIndex = 0 };
    var other = new Button { TabIndex = 1 };
    var box = new CheckBox { TabIndex = 2 };
    form.Controls.AddRange(accept, other, box);
    form.AcceptButton = accept;
    Realize(form);

    other.Focus();
    Assert.Multiple(() => {
      Assert.That(other.IsDefault, Is.True);
      Assert.That(accept.IsDefault, Is.False);
    });

    box.Focus();
    Assert.Multiple(() => {
      Assert.That(other.IsDefault, Is.False);
      Assert.That(accept.IsDefault, Is.True, "back to the accept button");
    });
  }

  [Test]
  public void UpdateDefaultButton_runs_on_a_user_control_when_the_focus_moves_inside_it() {
    var (_, user, before, inner1, inner2, _) = Layout();
    before.Focus();
    var updates = user.DefaultButtonUpdates;

    inner1.Focus();
    inner2.Focus();
    Assert.That(user.DefaultButtonUpdates - updates, Is.EqualTo(2));
  }

  [Test]
  public void AutoScaleFactor_of_a_user_control_is_its_forms() {
    var user = new TabCountingUserControl();
    Assert.That(user.Factor, Is.EqualTo(new SizeF(1f, 1f)), "off a form");

    var (form, placed, _, _, _, _) = Layout();
    Assert.That(placed.Factor, Is.EqualTo(form.AutoScaleFactor));
  }

  [Test]
  public void A_user_control_with_nothing_inside_to_focus_takes_the_focus_itself() {
    var form = new Form();
    var before = new CheckBox { TabIndex = 0 };
    var drawn = new UserControl { TabIndex = 1 };
    drawn.Controls.Add(new Label());
    form.Controls.AddRange(before, drawn);
    Realize(form);
    before.Focus();

    Assert.Multiple(() => {
      Assert.That(drawn.CanFocus, Is.True);
      Assert.That(drawn.TabStop, Is.True);
      Assert.That(CanvasOf(drawn).Focusable, Is.True);
    });

    CanvasOf(drawn).RaiseMouseDown(5, 5);

    Assert.That(drawn.Focused, Is.True, "a click focuses it, as in Windows Forms");
  }

  [Test]
  public void A_user_control_with_a_control_to_focus_is_no_tab_stop_of_its_own() {
    var (_, user, _, _, _, _) = Layout();

    Assert.That(user.CanFocus, Is.False);
  }

  [Test]
  public void A_user_control_takes_the_focus_from_the_first_control_added_to_it_on() {
    var form = new Form();
    var user = new UserControl();
    form.Controls.Add(user);
    Realize(form);

    user.Controls.Add(new CheckBox());

    Assert.Multiple(() => {
      Assert.That(user.CanFocus, Is.False);
      Assert.That(CanvasOf(user).Focusable, Is.False);
    });
  }
}
