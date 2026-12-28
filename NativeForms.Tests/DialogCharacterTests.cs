using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #1092: a character goes through <see cref="Control.IsInputChar"/> and <see cref="Control.ProcessDialogChar"/> before
/// <see cref="Control.KeyPress"/>, as in Windows Forms, so a plain letter activates a mnemonic only from a control that is
/// not typed into; and a button clicks for Space before its <see cref="Control.KeyUp"/>. The same in real windows:
/// <see cref="GtkDialogKeyTests"/>, <see cref="Win32DialogKeyTests"/> and the gallery's shoot run.
/// </summary>
[TestFixture]
public sealed class DialogCharacterTests {
  private readonly List<string> _log = [];
  private HeadlessBackend _backend = null!;
  private Form _form = null!;
  private Button _save = null!;

  [SetUp]
  public void Build() {
    _log.Clear();
    _backend = new() { OfferNativeCheckBox = true, OfferNativeRadioButton = true, OfferNativeListBox = true, OfferNativeTrackBar = true, OfferNativeComboBox = true };
    _form = new();
    _save = this.Add(new Button { Text = "&Save", TabIndex = 50 }, "save");
  }

  private T Add<T>(T control, string name, Control? parent = null) where T : Control {
    control.Click += (_, _) => _log.Add($"{name} Click");
    control.KeyPress += (_, e) => _log.Add($"{name} {e.KeyChar}");
    control.KeyUp += (_, e) => _log.Add($"{name} up {e.KeyCode}");
    (parent ?? _form).Controls.Add(control);
    return control;
  }

  /// <summary>Types a key on the focused control the way its peer does, painted or native.</summary>
  private void Type(Control control, Keys key, char character, KeyModifiers modifiers = KeyModifiers.None) {
    if (_backend.Created.Count == 0)
      Application.Run(_form, _backend);
    control.Focus();
    var peer = _backend.Created.Last(p => ReferenceEquals(p.AccessibleOwner, control));
    if (peer is HeadlessCanvasPeer canvas) {
      canvas.RaiseKeyDown(key, modifiers);
      if (character != '\0')
        canvas.RaiseKeyPress(character);
      canvas.RaiseKeyUp(key, modifiers);
      return;
    }

    if (!peer.RaiseWidgetKey(key, modifiers) && character != '\0')
      peer.RaiseWidgetCharacter(ref character);
    peer.RaiseWidgetKeyUp(key, modifiers);
  }

  private static Control[] TakeNone(bool native) => [
    new Button { UseNativeWidget = native }, new CheckBox { UseNativeWidget = native }, new RadioButton { UseNativeWidget = native },
    new TrackBar { UseNativeWidget = native, TickStyle = TickStyle.None }, new LinkLabel { Text = "link", UseNativeWidget = native }, new ToggleSwitch(), new VScrollBar(),
  ];

  [Test]
  public void Given_a_focused_control_that_takes_no_characters_When_a_mnemonic_letter_is_typed_Then_it_is_activated_and_there_is_no_KeyPress(
    [Range(0, 6)] int kind, [Values] bool native) {
    var focused = this.Add(TakeNone(native)[kind], "focused");

    this.Type(focused, Keys.S, 's');

    Assert.That(_log, Is.EqualTo(new[] { "save Click", "focused up S" }));
  }

  [Test]
  public void Given_a_focused_button_When_a_letter_that_marks_nothing_is_typed_Then_KeyPress_is_raised() {
    var focused = this.Add(new Button(), "focused");

    this.Type(focused, Keys.X, 'x');

    Assert.That(_log, Is.EqualTo(new[] { "focused x", "focused up X" }));
  }

  private static Control[] TakeText() => [
    new ListBox(), new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }, new ListBox { UseNativeWidget = false },
    new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, UseNativeWidget = false }, new DataGridView(), new TreeView(), new ListView(), new CodeTextBox(),
    new DateTimePicker(), new MonthCalendar(), new PropertyGrid(), new CulturePicker(), new TypedCanvas(), new TypedPanel(),
  ];

  private sealed class TypedCanvas : OwnerDrawnControl {
    protected override bool Focusable => true;
  }

  private sealed class TypedPanel : UserControl;

  [Test]
  public void Given_a_focused_control_that_is_typed_into_When_a_mnemonic_letter_is_typed_Then_it_keeps_the_letter([Range(0, 13)] int kind) {
    var focused = this.Add(TakeText()[kind], "focused");

    this.Type(focused, Keys.S, 's');

    Assert.That(_log, Is.EqualTo(new[] { "focused s", "focused up S" }));
  }

  /// <summary>The editors report what is typed through a seam of their own.</summary>
  [Test]
  public void Given_a_focused_editor_When_a_mnemonic_letter_is_typed_Then_it_goes_into_the_text([Range(0, 3)] int kind) {
    Control focused = kind switch {
      0 => new TextBox(),
      1 => new TextBox { ReadOnly = true },
      2 => new ComboBox { DropDownStyle = ComboBoxStyle.DropDown },
      _ => new NumericUpDown(),
    };
    this.Add(focused, "focused");
    Application.Run(_form, _backend);
    focused.Focus();

    var editor = _backend.Created.OfType<HeadlessTextBoxPeer>().Single();
    editor.OfferKeyPress('s');

    Assert.That(_log, Is.EqualTo(new[] { "focused s" }));
  }

  [Test]
  public void Given_a_grid_cell_being_edited_When_a_mnemonic_letter_is_typed_Then_the_cell_gets_it() {
    var grid = this.Add(new DataGridView { Bounds = new(0, 0, 200, 100) }, "grid");
    grid.Columns.Add("a", "A");
    grid.Rows.Add("x");
    Application.Run(_form, _backend);
    grid.Focus();
    grid.CurrentCell = grid.Rows[0].Cells[0];

    this.Type(grid, Keys.S, 's');

    Assert.That(_log, Has.None.EqualTo("save Click"));
    Assert.That(grid.IsCurrentCellInEditMode, Is.True, "the letter opens the cell's editor");
  }

  [Test]
  public void Given_KeyPreview_When_a_mnemonic_letter_is_typed_on_a_button_Then_the_form_gets_no_KeyPress_either() {
    var focused = this.Add(new Button(), "focused");
    _form.KeyPreview = true;
    _form.KeyPress += (_, e) => _log.Add($"form {e.KeyChar}");

    this.Type(focused, Keys.S, 's');
    this.Type(focused, Keys.X, 'x');

    Assert.That(_log, Is.EqualTo(new[] { "save Click", "focused up S", "form x", "focused x", "focused up X" }));
  }

  [Test]
  public void Given_a_mnemonic_letter_with_Control_or_a_Space_When_it_is_typed_Then_nothing_is_activated([Values] bool native) {
    var focused = this.Add(new TrackBar { UseNativeWidget = native, TickStyle = TickStyle.None }, "focused");
    this.Add(new Button { Text = "& space" }, "space");

    this.Type(focused, Keys.S, 's', KeyModifiers.Control); // GTK's and macOS' character of a command key
    this.Type(focused, Keys.Space, ' ');

    Assert.That(_log, Is.EqualTo(new[] { "focused s", "focused up S", "focused  ", "focused up Space" }));
  }

  [Test]
  public void Given_SuppressKeyPress_When_a_mnemonic_letter_is_typed_on_a_painted_button_Then_nothing_is_activated_but_a_handled_key_changes_nothing() {
    var suppress = true;
    var focused = this.Add(new Button { UseNativeWidget = false }, "focused");
    focused.KeyDown += (_, e) => {
      e.Handled = true;
      e.SuppressKeyPress = suppress;
    };

    this.Type(focused, Keys.S, 's');
    suppress = false;
    this.Type(focused, Keys.S, 's');

    Assert.That(_log, Is.EqualTo(new[] { "focused up S", "save Click", "focused up S" }));
  }

  [Test]
  public void Given_two_buttons_with_the_same_letter_When_it_is_typed_again_and_again_Then_they_take_turns_from_the_focus() {
    var first = this.Add(new Button { Text = "&One", TabIndex = 0 }, "first");
    var second = this.Add(new Button { Text = "&Other", TabIndex = 1 }, "second");

    this.Type(first, Keys.O, 'o');
    this.Type(second, Keys.O, 'o');

    Assert.That(_log, Is.EqualTo(new[] { "second Click", "first up O", "first Click", "second up O" }));
  }

  [Test]
  public void Given_a_container_with_a_mnemonic_of_the_form_When_the_letter_is_typed_inside_Then_the_inner_one_wins_and_others_reach_the_form() {
    var container = new UserControl { TabIndex = 90 };
    _form.Controls.Add(container);
    var panel = new Panel();
    container.Controls.Add(panel);
    var focused = this.Add(new Button { TabIndex = 9 }, "focused", panel);
    this.Add(new Button { Text = "in&side", TabIndex = 1 }, "inside", container);
    this.Add(new Button { Text = "&Quit" }, "quit");

    this.Type(focused, Keys.S, 's');
    this.Type(focused, Keys.Q, 'q');
    this.Type(_save, Keys.Q, 'q');

    Assert.That(_log.Where(e => e.EndsWith("Click", StringComparison.Ordinal)), Is.EqualTo(new[] { "inside Click", "quit Click", "quit Click" }));
  }

  [Test]
  public void Given_hidden_or_disabled_controls_When_their_letter_is_typed_Then_they_are_passed_over() {
    var focused = this.Add(new Button(), "focused");
    this.Add(new Button { Text = "&Gone", Visible = false }, "hidden");
    this.Add(new Button { Text = "&Grey", Enabled = false }, "grey");
    var tabs = new TabControl();
    tabs.TabPages.Add(new TabPage("one"));
    tabs.TabPages.Add(new TabPage("two"));
    _form.Controls.Add(tabs);
    this.Add(new Button { Text = "&Page" }, "paged", tabs.TabPages[1]);

    this.Type(focused, Keys.G, 'g');
    this.Type(focused, Keys.P, 'p');

    Assert.That(_log.Where(e => e.EndsWith("Click", StringComparison.Ordinal)), Is.Empty);
  }

  [Test]
  public void Given_a_label_When_its_letter_is_typed_on_a_button_Then_the_field_after_it_gets_the_focus_and_no_text() {
    var focused = this.Add(new Button { TabIndex = 0 }, "focused");
    this.Add(new Label { Text = "&Name", TabIndex = 1 }, "label");
    var field = this.Add(new TextBox { TabIndex = 2 }, "field");

    this.Type(focused, Keys.N, 'n');

    Assert.Multiple(() => {
      Assert.That(field.Focused, Is.True);
      Assert.That(field.Text, Is.Empty);
    });
  }

  [Test]
  public void Given_a_check_box_and_a_radio_button_When_their_letter_is_typed_Then_they_take_the_focus_and_the_click([Values] bool native) {
    var focused = this.Add(new Button { TabIndex = 0 }, "focused");
    var check = this.Add(new CheckBox { Text = "&Check", UseNativeWidget = native }, "check");
    var radio = this.Add(new RadioButton { Text = "&Radio", UseNativeWidget = native }, "radio");

    this.Type(focused, Keys.C, 'c');
    Assert.That((check.Focused, check.Checked), Is.EqualTo((true, true)));
    this.Type(focused, Keys.R, 'r');

    Assert.Multiple(() => {
      Assert.That((radio.Focused, radio.Checked), Is.EqualTo((true, true)));
      Assert.That(_log.Where(e => e.EndsWith("Click", StringComparison.Ordinal)), Is.EqualTo(new[] { "check Click", "radio Click" }));
    });
  }

  [Test]
  public void Given_a_menu_bar_When_its_letter_is_typed_on_a_button_Then_only_Alt_opens_it() {
    var file = new ToolStripMenuItem("&File");
    file.DropDownItems.Add(new ToolStripMenuItem("New"));
    var menu = new MenuStrip();
    menu.Items.Add(file);
    _form.Controls.Add(menu);
    _form.MainMenuStrip = menu;
    var focused = this.Add(new Button(), "focused");

    this.Type(focused, Keys.F, 'f');
    var plain = file.IsDropDownOpen;
    this.Type(focused, Keys.F, '\0', KeyModifiers.Alt);

    Assert.Multiple(() => {
      Assert.That(plain, Is.False);
      Assert.That(_backend.Created.OfType<HeadlessPopupPeer>().Any(p => p.IsShown), Is.True);
      Assert.That(_log, Does.Contain("focused f"));
    });
  }

  private sealed class Hooked : Button {
    public List<string> Seen { get; } = [];
    public bool Input { get; set; }

    protected override bool IsInputChar(char charCode) {
      this.Seen.Add($"input {charCode}");
      return this.Input;
    }

    protected override bool ProcessDialogChar(char charCode) {
      this.Seen.Add($"dialog {charCode}");
      return charCode == 'z' || base.ProcessDialogChar(charCode);
    }
  }

  [Test]
  public void Given_overrides_of_IsInputChar_and_ProcessDialogChar_When_a_letter_is_typed_Then_they_decide() {
    var focused = this.Add(new Hooked(), "focused");

    this.Type(focused, Keys.Z, 'z');
    focused.Input = true;
    this.Type(focused, Keys.S, 's');

    Assert.Multiple(() => {
      Assert.That(focused.Seen, Is.EqualTo(new[] { "input z", "dialog z", "input s" }));
      Assert.That(_log, Is.EqualTo(new[] { "focused up Z", "focused s", "focused up S" }));
    });
  }

  private static Control[] Clickers(bool native) => [
    new Button { UseNativeWidget = native }, new CheckBox { UseNativeWidget = native }, new RadioButton { UseNativeWidget = native }, new ToggleSwitch(),
  ];

  [Test]
  public void Given_a_focused_button_When_Space_is_typed_Then_Click_comes_once_and_before_KeyUp([Range(0, 3)] int kind, [Values] bool native) {
    var focused = this.Add(Clickers(native)[kind], "focused");

    this.Type(focused, Keys.Space, ' ');

    Assert.That(_log, Is.EqualTo(new[] { "focused  ", "focused Click", "focused up Space" }));
  }

  [Test]
  public void Given_a_handled_release_of_Space_When_the_button_or_the_form_handles_it_Then_only_the_form_prevents_the_click([Values] bool native) {
    var focused = this.Add(new Button { UseNativeWidget = native }, "focused");
    focused.KeyUp += (_, e) => e.Handled = true;

    this.Type(focused, Keys.Space, '\0');
    _form.KeyPreview = true;
    _form.KeyUp += (_, e) => e.Handled = true;
    this.Type(focused, Keys.Space, '\0');

    Assert.That(_log, Is.EqualTo(new[] { "focused Click", "focused up Space" }));
  }

  [Test]
  public void Given_a_click_that_disables_the_button_When_Space_goes_up_Then_KeyUp_is_not_lost([Values] bool native) {
    var focused = this.Add(new Button { UseNativeWidget = native }, "focused");
    focused.Click += (_, _) => focused.Enabled = false;

    this.Type(focused, Keys.Space, '\0');

    Assert.That(_log, Is.EqualTo(new[] { "focused Click", "focused up Space" }));
  }

  [Test]
  public void Given_a_typed_letter_When_the_next_match_is_looked_up_Then_it_wraps_and_ignores_case() {
    string[] items = ["alpha", "Beta", "gamma", "beer", ""];
    Assert.Multiple(() => {
      Assert.That(TypeAhead.Next(items, -1, 'b'), Is.EqualTo(1));
      Assert.That(TypeAhead.Next(items, 1, 'B'), Is.EqualTo(3));
      Assert.That(TypeAhead.Next(items, 3, 'b'), Is.EqualTo(1));
      Assert.That(TypeAhead.Next(items, 0, 'a'), Is.Zero);
      Assert.That(TypeAhead.Next(items, 0, 'x'), Is.EqualTo(-1));
      Assert.That(TypeAhead.Next([], -1, 'x'), Is.EqualTo(-1));
    });
  }
}
