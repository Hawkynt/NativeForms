using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1130: the letter a <see cref="GroupBox"/> caption marks moves the focus to the first tab stop inside the group, as in
/// Windows Forms, and the caption shows the letter underlined instead of the ampersand.
/// </summary>
[TestFixture]
public sealed class GroupBoxMnemonicTests {
  private HeadlessBackend _backend = null!;
  private Form _form = null!;
  private GroupBox _group = null!;
  private Button _outside = null!, _first = null!, _second = null!;

  [SetUp]
  public void Build() {
    _backend = new() { OfferNativeGroupBox = true };
    _form = new();
    _outside = new() { TabIndex = 0 };
    _group = new() { Text = "&Paper", TabIndex = 1, Bounds = new(0, 0, 200, 100) };
    _second = new() { TabIndex = 2 };
    _first = new() { TabIndex = 1 };
    _group.Controls.AddRange([new Label { Text = "size", TabIndex = 0 }, _second, _first]);
    _form.Controls.AddRange([_outside, _group]);
  }

  private bool Press(Control from) {
    Application.Run(_form, _backend);
    from.Focus();
    return _form.ProcessMnemonic(Keys.P);
  }

  [Test]
  public void Given_the_focus_anywhere_When_the_mnemonic_is_typed_Then_the_first_tab_stop_inside_has_the_focus([Values] bool native, [Values] bool inside) {
    _group.UseNativeWidget = native;

    var taken = this.Press(inside ? _second : _outside);

    Assert.Multiple(() => {
      Assert.That(taken, Is.True);
      Assert.That(_form.ActiveControl, Is.SameAs(_first));
      Assert.That(_group.IsNativeWidget, Is.EqualTo(native));
    });
  }

  [Test]
  public void Given_a_button_with_the_focus_When_the_plain_letter_is_typed_Then_the_group_takes_it() {
    Application.Run(_form, _backend);
    _outside.Focus();

    var peer = _backend.Created.Last(p => ReferenceEquals(p.AccessibleOwner, _outside));
    if (peer is HeadlessCanvasPeer canvas)
      canvas.RaiseKeyPress('p');
    else {
      var character = 'p';
      peer.RaiseWidgetCharacter(ref character);
    }

    Assert.That(_form.ActiveControl, Is.SameAs(_first));
  }

  [Test]
  public void Given_the_first_tab_stop_in_a_nested_panel_When_the_mnemonic_is_typed_Then_it_has_the_focus() {
    var panel = new Panel { TabIndex = 0 };
    var nested = new Button();
    panel.Controls.Add(nested);
    _group.Controls.Add(panel);

    this.Press(_outside);

    Assert.That(_form.ActiveControl, Is.SameAs(nested));
  }

  [Test]
  public void Given_controls_that_cannot_take_the_focus_When_the_mnemonic_is_typed_Then_they_are_passed_over([Range(0, 2)] int how) {
    switch (how) {
      case 0: _first.TabStop = false; break;
      case 1: _first.Enabled = false; break;
      default: _first.Visible = false; break;
    }

    this.Press(_outside);

    Assert.That(_form.ActiveControl, Is.SameAs(_second));
  }

  [Test]
  public void Given_a_group_with_nothing_to_focus_When_the_mnemonic_is_typed_Then_it_is_taken_and_the_focus_stays() {
    (_first.TabStop, _second.TabStop) = (false, false);

    var taken = this.Press(_outside);

    Assert.Multiple(() => {
      Assert.That(taken, Is.True);
      Assert.That(_form.ActiveControl, Is.SameAs(_outside));
    });
  }

  [Test]
  public void Given_a_disabled_or_hidden_group_When_the_mnemonic_is_typed_Then_nothing_answers([Values] bool disabled) {
    if (disabled)
      _group.Enabled = false;
    else
      _group.Visible = false;

    var taken = this.Press(_outside);

    Assert.Multiple(() => {
      Assert.That(taken, Is.False);
      Assert.That(_form.ActiveControl, Is.SameAs(_outside));
    });
  }

  [Test]
  public void Given_two_groups_with_one_letter_When_it_is_typed_twice_Then_they_take_turns() {
    var other = new GroupBox { Text = "&Pens", TabIndex = 2 };
    var pen = new Button();
    other.Controls.Add(pen);
    _form.Controls.Add(other);

    this.Press(_outside);
    var once = _form.ActiveControl;
    _form.ProcessMnemonic(Keys.P);

    Assert.Multiple(() => {
      Assert.That(once, Is.SameAs(_first));
      Assert.That(_form.ActiveControl, Is.SameAs(pen));
    });
  }

  [TestCase("&Paper", "Paper", 1)]
  [TestCase("Pens && &Ink", "Pens & Ink", 1)]
  [TestCase("Pens && Ink", "Pens & Ink", 0)]
  public void Given_a_painted_frame_When_it_paints_Then_the_caption_has_no_mark_up_and_the_letter_is_underlined(string text, string shown, int lines) {
    _group.UseNativeWidget = false;
    _group.Text = text;
    Application.Run(_form, _backend);

    var operations = _backend.Created.OfType<HeadlessCanvasPeer>().Single(p => ReferenceEquals(p.AccessibleOwner, _group)).RaisePaint().Operations;

    Assert.Multiple(() => {
      Assert.That(operations.Exists(o => o.StartsWith($"text \"{shown}\"")), Is.True, string.Join('\n', operations));
      Assert.That(operations.Count(o => o.StartsWith("line ")), Is.EqualTo(lines), string.Join('\n', operations));
    });
  }
}
