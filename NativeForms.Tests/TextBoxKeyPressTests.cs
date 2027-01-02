using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The characters typed into a native text box raise <see cref="Control.KeyPress"/> between
/// <see cref="Control.KeyDown"/> and <see cref="Control.KeyUp"/>, as in WinForms, and a handler decides whether the
/// character goes in (PRD "Typed characters in native text controls"). The headless text-box peer models the
/// <see cref="Backends.ITextBoxPeer.KeyPress"/> contract the native peers implement.
/// </summary>
[TestFixture]
internal sealed class TextBoxKeyPressTests {
  private static (Form Form, HeadlessBackend Backend) Show(params Control[] controls) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    foreach (var control in controls)
      form.Controls.Add(control);

    Application.Run(form, backend);
    return (form, backend);
  }

  private static HeadlessTextBoxPeer EditorOf(HeadlessBackend backend)
      => backend.Created.OfType<HeadlessTextBoxPeer>().Single();

  private sealed class OverridingBox : TextBox {
    public readonly List<char> Seen = [];

    protected override void OnKeyPress(KeyPressEventArgs e) {
      this.Seen.Add(e.KeyChar);
      base.OnKeyPress(e);
    }
  }

  [Test]
  public void Given_a_key_typed_into_a_TextBox_then_KeyDown_KeyPress_and_KeyUp_fire_in_that_order() {
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    var seen = new List<string>();
    box.KeyDown += (s, e) => seen.Add($"down:{e.KeyCode}:{ReferenceEquals(s, box)}");
    box.KeyPress += (s, e) => seen.Add($"press:{e.KeyChar}:{ReferenceEquals(s, box)}");
    box.KeyUp += (s, e) => seen.Add($"up:{e.KeyCode}:{ReferenceEquals(s, box)}");
    var (_, backend) = Show(box);

    EditorOf(backend).SimulateKeystroke(Keys.A, 'a');

    Assert.That(seen, Is.EqualTo(new[] { "down:A:True", "press:a:True", "up:A:True" }));
    Assert.That(box.Text, Is.EqualTo("a"));
  }

  [Test]
  public void Given_a_digits_only_filter_then_the_handled_characters_stay_out_of_the_box() {
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    box.KeyPress += (_, e) => {
      if (!char.IsDigit(e.KeyChar) && e.KeyChar != '\b')
        e.Handled = true;
    };
    var (_, backend) = Show(box);

    EditorOf(backend).SimulateTyping("1a2b3");

    Assert.That(box.Text, Is.EqualTo("123"));
  }

  [Test]
  public void KeyPress_fires_once_per_typed_character() {
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    var seen = new List<char>();
    box.KeyPress += (_, e) => seen.Add(e.KeyChar);
    var (_, backend) = Show(box);

    EditorOf(backend).SimulateTyping("abc");

    Assert.That(seen, Is.EqualTo(new[] { 'a', 'b', 'c' }));
  }

  [Test]
  public void Given_an_input_method_commit_then_KeyPress_fires_once_per_character_and_a_handled_one_is_dropped() {
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    var seen = new List<char>();
    box.KeyPress += (_, e) => {
      seen.Add(e.KeyChar);
      e.Handled = e.KeyChar == '本';
    };
    var (_, backend) = Show(box);

    EditorOf(backend).SimulateImeCommit("日本語");

    Assert.That(seen, Is.EqualTo(new[] { '日', '本', '語' }));
    Assert.That(box.Text, Is.EqualTo("日語"));
  }

  [Test]
  public void A_paste_raises_no_KeyPress() {
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    var presses = 0;
    box.KeyPress += (_, e) => {
      ++presses;
      e.Handled = true;
    };
    var (_, backend) = Show(box);

    EditorOf(backend).SimulatePaste("pasted");

    Assert.That(presses, Is.Zero);
    Assert.That(box.Text, Is.EqualTo("pasted"));
  }

  [Test]
  public void The_programs_own_write_raises_no_KeyPress() {
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    var presses = 0;
    box.KeyPress += (_, _) => ++presses;
    Show(box);

    box.Text = "written";
    box.AppendText(" more");

    Assert.That(presses, Is.Zero);
  }

  [Test]
  public void Given_Enter_in_a_box_without_an_accept_button_then_KeyPress_sees_a_carriage_return() {
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    var seen = new List<char>();
    box.KeyPress += (_, e) => seen.Add(e.KeyChar);
    var (_, backend) = Show(box);

    EditorOf(backend).SimulateKeystroke(Keys.Enter, '\r');

    Assert.That(seen, Is.EqualTo(new[] { '\r' }));
  }

  [Test]
  public void Given_Enter_taken_by_the_accept_button_then_no_KeyPress_follows() {
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    var accept = new Button { Bounds = new(0, 30, 80, 24) };
    var clicks = 0;
    accept.Click += (_, _) => ++clicks;
    var seen = new List<char>();
    box.KeyPress += (_, e) => seen.Add(e.KeyChar);
    var (form, backend) = Show(box, accept);
    form.AcceptButton = accept;

    var editor = EditorOf(backend);
    editor.SimulateKeystroke(Keys.Enter, '\r');

    Assert.That(clicks, Is.EqualTo(1));
    Assert.That(seen, Is.Empty);
    Assert.That(editor.Calls, Does.Contain("discardTypedCharacter"), "a queued WM_CHAR would still type the key");
  }

  [Test]
  public void Given_a_KeyDown_handler_that_sets_Handled_then_the_typed_character_is_not_discarded() {
    // WinForms: Handled alone keeps the character coming, only the preprocessing (and SuppressKeyPress) drops it.
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    box.KeyDown += (_, e) => e.Handled = true;
    var (_, backend) = Show(box);
    var editor = EditorOf(backend);

    editor.SimulateKeyDown(Keys.A);

    Assert.That(editor.Calls, Does.Not.Contain("discardTypedCharacter"));
  }

  [Test]
  public void The_controls_own_OnKeyPress_sees_the_character_after_the_event() {
    var box = new OverridingBox { Bounds = new(0, 0, 120, 24) };
    var (_, backend) = Show(box);

    EditorOf(backend).SimulateTyping("x");

    Assert.That(box.Seen, Is.EqualTo(new[] { 'x' }));
  }

  [Test]
  public void Given_a_form_that_previews_keys_then_it_sees_the_typed_character_first_and_can_take_it() {
    var box = new TextBox { Bounds = new(0, 0, 120, 24) };
    var seen = new List<string>();
    box.KeyPress += (_, e) => seen.Add($"box:{e.KeyChar}");
    var (form, backend) = Show(box);
    form.KeyPreview = true;
    form.KeyPress += (_, e) => {
      seen.Add($"form:{e.KeyChar}");
      e.Handled = e.KeyChar == 'x';
    };

    EditorOf(backend).SimulateTyping("ax");

    Assert.That(seen, Is.EqualTo(new[] { "form:a", "box:a", "form:x" }));
    Assert.That(box.Text, Is.EqualTo("a"));
  }

  [Test]
  public void A_MaskedTextBox_raises_KeyPress_for_its_typing() {
    var box = new MaskedTextBox { Bounds = new(0, 0, 120, 24) };
    var seen = new List<char>();
    box.KeyPress += (_, e) => seen.Add(e.KeyChar);
    var (_, backend) = Show(box);

    EditorOf(backend).SimulateTyping("ab");

    Assert.That(seen, Is.EqualTo(new[] { 'a', 'b' }));
  }

  [Test]
  public void An_editable_ComboBox_raises_its_own_KeyDown_KeyPress_and_KeyUp_for_its_editor() {
    var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Bounds = new(0, 0, 120, 24) };
    combo.Items.AddRange(["apple", "banana"]);
    var seen = new List<string>();
    combo.KeyDown += (s, e) => seen.Add($"down:{e.KeyCode}:{ReferenceEquals(s, combo)}");
    combo.KeyPress += (s, e) => seen.Add($"press:{e.KeyChar}:{ReferenceEquals(s, combo)}");
    combo.KeyUp += (s, e) => seen.Add($"up:{e.KeyCode}:{ReferenceEquals(s, combo)}");
    var (_, backend) = Show(combo);

    EditorOf(backend).SimulateKeystroke(Keys.B, 'b');

    Assert.That(seen, Is.EqualTo(new[] { "down:B:True", "press:b:True", "up:B:True" }));
    Assert.That(combo.Text, Is.EqualTo("b"), "the typed letter is text, not a prefix search of the list");
  }

  [Test]
  public void An_editable_ComboBox_keeps_a_handled_character_out_of_its_editor() {
    var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown, Bounds = new(0, 0, 120, 24) };
    combo.KeyPress += (_, e) => e.Handled = !char.IsDigit(e.KeyChar);
    var (_, backend) = Show(combo);

    EditorOf(backend).SimulateTyping("4x2");

    Assert.That(combo.Text, Is.EqualTo("42"));
  }

  [Test]
  public void A_NumericUpDown_raises_KeyPress_for_its_editor_and_a_handled_character_stays_out() {
    var spinner = new NumericUpDown { Bounds = new(0, 0, 120, 24) };
    var seen = new List<string>();
    spinner.KeyPress += (s, e) => {
      seen.Add($"{e.KeyChar}:{ReferenceEquals(s, spinner)}");
      e.Handled = e.KeyChar == '7';
    };
    var (_, backend) = Show(spinner);
    var editor = EditorOf(backend);
    editor.SimulateUserInput(string.Empty);

    editor.SimulateTyping("17");

    Assert.That(seen, Is.EqualTo(new[] { "1:True", "7:True" }));
    Assert.That(editor.Text, Is.EqualTo("1"));
  }

  [TestCase(Keys.Enter, KeyModifiers.None, 0x0D)]
  [TestCase(Keys.Enter, KeyModifiers.Shift, 0x0D)]
  [TestCase(Keys.Enter, KeyModifiers.Control, 0x0A)]
  [TestCase(Keys.Back, KeyModifiers.None, 0x08)]
  [TestCase(Keys.Back, KeyModifiers.Control, 0x7F)]
  [TestCase(Keys.Escape, KeyModifiers.None, 0x1B)]
  [TestCase(Keys.Tab, KeyModifiers.None, 0x09)]
  [TestCase(Keys.A, KeyModifiers.Control, 0x01)]
  [TestCase(Keys.V, KeyModifiers.Control | KeyModifiers.Shift, 0x16)]
  [TestCase(Keys.Z, KeyModifiers.Control, 0x1A)]
  [TestCase(Keys.OemOpenBrackets, KeyModifiers.Control, 0x1B)]
  [TestCase(Keys.A, KeyModifiers.None, 0x00)]
  [TestCase(Keys.A, KeyModifiers.Control | KeyModifiers.Alt, 0x00)]
  [TestCase(Keys.F5, KeyModifiers.Control, 0x00)]
  public void A_key_types_the_control_character_a_Windows_edit_receives(Keys key, KeyModifiers modifiers, int expected)
      => Assert.That((int)Backends.ControlCharacters.Of(key, modifiers), Is.EqualTo(expected));
}
