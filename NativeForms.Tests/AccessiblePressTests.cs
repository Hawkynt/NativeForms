namespace Hawkynt.NativeForms.Tests;

/// <summary>What a screen reader can have a painted control do and read as its value (#1180), as the backends ask for it.</summary>
[TestFixture]
internal sealed class AccessiblePressTests {
  [Test]
  public void Given_a_button_When_its_default_action_runs_Then_it_clicks() {
    var clicks = 0;
    var button = new Button();
    button.Click += (_, _) => ++clicks;

    button.AccessibilityObject.DoDefaultAction();

    Assert.That(clicks, Is.EqualTo(1));
  }

  [Test]
  public void Given_a_disabled_or_hidden_button_When_its_default_action_runs_Then_nothing_happens([Values] bool disabled) {
    var clicks = 0;
    var button = new Button { Enabled = !disabled, Visible = disabled };
    button.Click += (_, _) => ++clicks;

    button.AccessibilityObject.DoDefaultAction();

    Assert.That(clicks, Is.Zero);
  }

  [Test]
  public void Given_a_check_box_radio_button_and_switch_When_pressed_Then_their_state_is_checked() {
    foreach (var control in (Control[])[new CheckBox(), new RadioButton(), new ToggleSwitch()]) {
      control.AccessibilityObject.DoDefaultAction();

      Assert.That(control.AccessibilityObject.State & AccessibleStates.Checked, Is.EqualTo(AccessibleStates.Checked), control.GetType().Name);
    }
  }

  [Test]
  public void Given_a_link_label_When_pressed_Then_its_link_is_clicked() {
    LinkLabel.Link? clicked = null;
    var label = new LinkLabel { Text = "Project page" };
    label.LinkClicked += (_, e) => clicked = e.Link;

    label.AccessibilityObject.DoDefaultAction();

    Assert.That(clicked, Is.SameAs(label.Links[0]));
  }

  [Test]
  public void Given_a_slider_When_stepped_Then_it_moves_by_the_small_change_and_scrolls() {
    var scrolls = 0;
    var bar = new TrackBar { Minimum = 0, Maximum = 10, Value = 4, SmallChange = 2 };
    bar.Scroll += (_, _) => ++scrolls;

    bar.StepAccessible(1);
    Assert.That((bar.AccessibleRange, scrolls), Is.EqualTo(((AccessibleRange?)new AccessibleRange(0, 10, 6, true), 1)));

    bar.StepAccessible(-1);
    Assert.That((bar.Value, scrolls), Is.EqualTo((4, 2)));

    bar.Enabled = false;
    bar.StepAccessible(1);
    Assert.That((bar.Value, scrolls), Is.EqualTo((4, 2)));
  }

  [Test]
  public void Given_a_combo_box_Then_its_value_is_the_chosen_item() {
    var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    combo.Items.AddRange(["Small", "Large"]);
    combo.SelectedIndex = 1;

    Assert.That((combo.AccessibleValueText, combo.HasAccessiblePress), Is.EqualTo(("Large", true)));
  }

  [Test]
  public void Given_a_label_a_panel_and_a_marquee_Then_there_is_nothing_to_press_and_no_range() {
    foreach (var control in (Control[])[new Label(), new Panel(), new ProgressBar { Style = ProgressBarStyle.Marquee }])
      Assert.That((control.HasAccessiblePress, control.AccessibleRange), Is.EqualTo((false, (AccessibleRange?)null)), control.GetType().Name);
  }
}
