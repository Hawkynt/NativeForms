using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// §7.3 (#574): a radio group as the keyboard sees it, the Windows Forms way. The arrow keys move the
/// focus to the previous or next radio button of the same parent, wrapping, and select it; only the
/// checked button is a tab stop (<see cref="Control.TabStop"/> defaults to <see langword="false"/> and
/// follows <see cref="RadioButton.Checked"/>), and a group nothing is checked in is entered on its first
/// button. The painted button, the platform widget and a group mixing both take the same path.
/// </summary>
[TestFixture]
internal sealed class RadioButtonKeyboardTests {
  private static HeadlessBackend Realize(Form form, HeadlessBackend? backend = null) {
    backend ??= new HeadlessBackend();
    Application.Run(form, backend);
    return backend;
  }

  private static HeadlessCanvasPeer CanvasOf(Control control) => (HeadlessCanvasPeer)control.Peer!;

  private static RadioButton Radio(string text, int tabIndex) => new() { Text = text, TabIndex = tabIndex, Bounds = new(0, tabIndex * 20, 120, 20) };

  [TearDown]
  public void Restore() => Application.PreferNativeWidgets = true;

  // --- TabStop follows Checked --------------------------------------------------------------------

  [Test]
  public void TabStop_defaults_to_false_and_follows_Checked() {
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    var panel = new Panel();
    panel.Controls.AddRange(first, second);

    Assert.That(first.TabStop, Is.False, "the Windows Forms default");

    first.Checked = true;
    Assert.That(first.TabStop, Is.True, "the checked button is the group's tab stop");

    second.Checked = true;
    Assert.Multiple(() => {
      Assert.That(second.TabStop, Is.True);
      Assert.That(first.TabStop, Is.False, "the button losing the selection loses the stop");
    });
  }

  [Test]
  public void A_manual_button_keeps_its_TabStop_when_checked() {
    var radio = new RadioButton { AutoCheck = false };

    radio.Checked = true;

    Assert.That(radio.TabStop, Is.False, "only an automatic button's stop follows the selection");
  }

  // --- Arrow keys ---------------------------------------------------------------------------------

  [TestCase(Keys.Down)]
  [TestCase(Keys.Right)]
  public void Down_and_Right_move_to_the_next_button_and_check_it(Keys key) {
    var form = new Form();
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    var third = Radio("c", 2);
    form.Controls.AddRange(first, second, third);
    Realize(form);
    first.Focus();
    Assume.That(first.Checked, Is.True);
    var clicks = 0;
    second.Click += (_, _) => ++clicks;

    CanvasOf(first).RaiseKeyDown(key);

    Assert.Multiple(() => {
      Assert.That(second.Focused, Is.True);
      Assert.That(second.Checked, Is.True);
      Assert.That(first.Checked, Is.False);
      Assert.That(clicks, Is.EqualTo(1), "arriving by arrow is a click, as in Windows Forms");
    });
  }

  [TestCase(Keys.Up)]
  [TestCase(Keys.Left)]
  public void Up_and_Left_move_backwards_and_wrap(Keys key) {
    var form = new Form();
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    var third = Radio("c", 2);
    form.Controls.AddRange(first, second, third);
    Realize(form);
    first.Focus();

    CanvasOf(first).RaiseKeyDown(key);

    Assert.Multiple(() => {
      Assert.That(third.Focused, Is.True, "wraps from the first button to the last");
      Assert.That(third.Checked, Is.True);
    });
  }

  [Test]
  public void Down_on_the_last_button_wraps_to_the_first() {
    var form = new Form();
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    form.Controls.AddRange(first, second);
    Realize(form);
    second.Focus();

    CanvasOf(second).RaiseKeyDown(Keys.Down);

    Assert.That(first.Focused && first.Checked, Is.True);
  }

  [Test]
  public void Arrows_follow_TabIndex_rather_than_insertion_order() {
    var form = new Form();
    var last = Radio("c", 2);
    var first = Radio("a", 0);
    var middle = Radio("b", 1);
    form.Controls.AddRange(last, first, middle);
    Realize(form);
    first.Focus();

    CanvasOf(first).RaiseKeyDown(Keys.Down);

    Assert.That(middle.Focused, Is.True);
  }

  [Test]
  public void Arrows_stay_inside_the_parent_and_skip_what_cannot_take_focus() {
    var form = new Form();
    var group = new GroupBox();
    var first = Radio("a", 0);
    var disabled = Radio("b", 1);
    disabled.Enabled = false;
    var hidden = Radio("c", 2);
    hidden.Visible = false;
    var box = new CheckBox { TabIndex = 3 };
    var last = Radio("d", 4);
    group.Controls.AddRange(first, disabled, hidden, box, last);
    var outside = Radio("outside", 1);
    form.Controls.AddRange(group, outside);
    Realize(form);
    first.Focus();

    CanvasOf(first).RaiseKeyDown(Keys.Down);
    Assert.That(last.Focused, Is.True, "a disabled or hidden button, and a check box, are not part of the walk");

    CanvasOf(last).RaiseKeyDown(Keys.Down);
    Assert.That(first.Focused, Is.True, "the walk wraps inside the group, never into the form's other buttons");
    Assert.That(outside.Checked, Is.False);
  }

  [Test]
  public void Arriving_on_a_manual_button_raises_Click_without_checking_it() {
    var form = new Form();
    var first = Radio("a", 0);
    var manual = Radio("b", 1);
    manual.AutoCheck = false;
    form.Controls.AddRange(first, manual);
    Realize(form);
    first.Focus();
    var clicks = 0;
    manual.Click += (_, _) => ++clicks;

    CanvasOf(first).RaiseKeyDown(Keys.Down);

    Assert.Multiple(() => {
      Assert.That(manual.Focused, Is.True);
      Assert.That(manual.Checked, Is.False, "AutoCheck off: the arrival only clicks");
      Assert.That(clicks, Is.EqualTo(1));
      Assert.That(first.Checked, Is.True, "nothing unchecked the first one");
    });
  }

  [Test]
  public void A_single_button_ignores_the_arrows() {
    var form = new Form();
    var only = Radio("a", 0);
    form.Controls.Add(only);
    Realize(form);
    var clicks = 0;
    only.Click += (_, _) => ++clicks;

    CanvasOf(only).RaiseKeyDown(Keys.Down);

    Assert.That(clicks, Is.Zero);
  }

  [Test]
  public void Ctrl_or_Alt_with_an_arrow_is_not_navigation() {
    var form = new Form();
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    form.Controls.AddRange(first, second);
    Realize(form);
    first.Focus();

    CanvasOf(first).RaiseKeyDown(Keys.Down, KeyModifiers.Control);
    CanvasOf(first).RaiseKeyDown(Keys.Down, KeyModifiers.Alt);

    Assert.That(first.Focused, Is.True);
  }

  [Test]
  public void A_handler_claiming_the_arrow_keeps_it() {
    var form = new Form();
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    form.Controls.AddRange(first, second);
    Realize(form);
    first.Focus();
    first.PreviewKeyDown += (_, e) => e.IsInputKey = e.KeyCode == Keys.Down;

    CanvasOf(first).RaiseKeyDown(Keys.Down);

    Assert.That(first.Focused, Is.True, "IsInputKey claims the key for the control");
  }

  // --- Tab enters the group once --------------------------------------------------------------------

  [Test]
  public void Tab_enters_a_group_on_its_checked_button_and_leaves_it_after_one_stop() {
    var form = new Form();
    var before = new Button { TabIndex = 0, UseNativeWidget = false };
    var group = new Panel { TabIndex = 1 };
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    var third = Radio("c", 2);
    group.Controls.AddRange(first, second, third);
    var after = new Button { TabIndex = 2, UseNativeWidget = false };
    form.Controls.AddRange(before, group, after);
    second.Checked = true;
    Realize(form);
    before.Focus();

    CanvasOf(before).RaiseKeyDown(Keys.Tab);
    Assert.That(second.Focused, Is.True, "the checked button is the group's stop");

    CanvasOf(second).RaiseKeyDown(Keys.Tab);
    Assert.That(after.Focused, Is.True, "the rest of the group is not in the tab order");

    CanvasOf(after).RaiseKeyDown(Keys.Tab, KeyModifiers.Shift);
    Assert.That(second.Focused, Is.True, "Shift+Tab enters on the checked button too");
  }

  [Test]
  public void Tab_enters_a_group_with_nothing_checked_on_its_first_button_without_checking_it() {
    var form = new Form();
    var before = new Button { TabIndex = 0, UseNativeWidget = false };
    var group = new Panel { TabIndex = 1 };
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    group.Controls.AddRange(first, second);
    var after = new Button { TabIndex = 2, UseNativeWidget = false };
    form.Controls.AddRange(before, group, after);
    Realize(form);
    before.Focus();

    CanvasOf(before).RaiseKeyDown(Keys.Tab);
    Assert.Multiple(() => {
      Assert.That(first.Focused, Is.True);
      Assert.That(first.Checked, Is.False, "tabbing into a group selects nothing, as in Windows Forms");
    });

    CanvasOf(first).RaiseKeyDown(Keys.Tab);
    Assert.That(after.Focused, Is.True);

    CanvasOf(after).RaiseKeyDown(Keys.Tab, KeyModifiers.Shift);
    Assert.That(first.Focused, Is.True, "entered backwards, the group still starts at its first button");
  }

  [Test]
  public void A_label_mnemonic_lands_on_the_group_it_introduces() {
    var form = new Form();
    var box = new CheckBox { TabIndex = 0 };
    var label = new Label { Text = "&Size", TabIndex = 1 };
    var group = new Panel { TabIndex = 2 };
    var small = Radio("small", 0);
    var large = Radio("large", 1);
    group.Controls.AddRange(small, large);
    form.Controls.AddRange(box, label, group);
    large.Checked = true;
    Realize(form);
    box.Focus();

    CanvasOf(box).RaiseKeyDown(Keys.S, KeyModifiers.Alt);

    Assert.That(large.Focused, Is.True);
  }

  // --- The platform widget and a mixed group --------------------------------------------------------

  [Test]
  public void A_promoted_button_moves_through_the_same_path() {
    var backend = new HeadlessBackend { OfferNativeRadioButton = true };
    var form = new Form();
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    form.Controls.AddRange(first, second);
    Realize(form, backend);
    Assume.That(first.IsNativeWidget, Is.True);
    first.Focus();

    var handled = backend.RadioButtons.Single(p => p.Text == "a").RaiseWidgetKey(Keys.Down);

    Assert.Multiple(() => {
      Assert.That(handled, Is.True, "the widget must not act on the key as well");
      Assert.That(second.Focused && second.Checked, Is.True);
      Assert.That(backend.RadioButtons.Single(p => p.Text == "b").GetChecked(), Is.True);
    });
  }

  [Test]
  public void Tab_from_a_promoted_button_follows_the_core_tab_order() {
    var backend = new HeadlessBackend { OfferNativeRadioButton = true };
    var form = new Form();
    var group = new Panel { TabIndex = 0 };
    var first = Radio("a", 0);
    var second = Radio("b", 1);
    group.Controls.AddRange(first, second);
    var after = new Button { TabIndex = 1, UseNativeWidget = false };
    form.Controls.AddRange(group, after);
    Realize(form, backend);
    first.Focus();

    var handled = backend.RadioButtons.Single(p => p.Text == "a").RaiseWidgetKey(Keys.Tab);

    Assert.Multiple(() => {
      Assert.That(handled, Is.True);
      Assert.That(after.Focused, Is.True, "the unchecked sibling is not a stop, whichever side draws it");
    });
  }

  [Test]
  public void A_promoted_button_leaves_other_keys_to_the_widget() {
    var backend = new HeadlessBackend { OfferNativeRadioButton = true };
    var form = new Form();
    var first = Radio("a", 0);
    form.Controls.Add(first);
    Realize(form, backend);

    var handled = backend.RadioButtons.Single().RaiseWidgetKey(Keys.Space);

    Assert.That(handled, Is.False, "Space is the widget's own");
  }

  [Test]
  public void The_arrows_cross_a_mixed_group_both_ways() {
    var backend = new HeadlessBackend { OfferNativeRadioButton = true };
    var form = new Form();
    var native = Radio("native", 0);
    var drawn = Radio("drawn", 1);
    drawn.Image = new HeadlessImage(8, 8);
    form.Controls.AddRange(native, drawn);
    Realize(form, backend);
    Assume.That(native.IsNativeWidget && !drawn.IsNativeWidget, Is.True);
    native.Focus();

    backend.RadioButtons.Single().RaiseWidgetKey(Keys.Right);
    Assert.That(drawn.Focused && drawn.Checked, Is.True);

    CanvasOf(drawn).RaiseKeyDown(Keys.Left);
    Assert.Multiple(() => {
      Assert.That(native.Focused && native.Checked, Is.True);
      Assert.That(drawn.Checked, Is.False);
      Assert.That(backend.RadioButtons.Single().GetChecked(), Is.True);
    });
  }
}
