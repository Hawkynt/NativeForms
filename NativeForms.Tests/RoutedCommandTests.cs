using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#485: routed commands, the bindings that run them, and the keys and clicks that start commands.</summary>
[TestFixture]
internal sealed class RoutedCommandTests {
  private static readonly RoutedCommand _reply = new("Reply", Keys.Control | Keys.R);

  private static (Form Form, Panel Panel, TextBox Box, HeadlessBackend Backend) Show(Action<Form, Panel, TextBox>? arrange = null) {
    var backend = new HeadlessBackend();
    var (form, panel, box) = (new Form(), new Panel(), new TextBox());
    panel.Controls.Add(box);
    form.Controls.Add(panel);
    arrange?.Invoke(form, panel, box);
    Application.Run(form, backend);
    form.ActiveControl = box;
    return (form, panel, box, backend);
  }

  private static bool Press(Form form, Control source, Keys keys) => form.ProcessDialogKey(source, new KeyEventArgs(keys));

  [Test]
  public void Given_bindings_around_a_button_Then_the_nearest_that_can_runs_the_command() {
    var log = new List<string>();
    var canPanel = true;
    var (form, panel, button) = (new Form(), new Panel(), new Button());
    panel.Controls.Add(button);
    form.Controls.Add(panel);
    panel.GetCommandBindings().Add(new(_reply, (s, e) => log.Add($"panel {e.Parameter} {ReferenceEquals(s, panel)} {ReferenceEquals(e.Source, button)}"), (_, e) => e.CanExecute = canPanel));
    form.GetCommandBindings().Add(new(_reply, (_, _) => log.Add("form")));
    button.Command = _reply;
    button.CommandParameter = 7;
    button.PerformClick();
    canPanel = false;
    button.PerformClick();
    Assert.That(log, Is.EqualTo(new[] { "panel 7 True True", "form" }));
  }

  [Test]
  public void Given_a_final_no_Then_nobody_further_up_is_asked() {
    var (form, panel) = (new Form(), new Panel());
    form.Controls.Add(panel);
    panel.GetCommandBindings().Add(new(_reply, (_, _) => { }, (_, e) => e.Handled = true));
    form.GetCommandBindings().Add(new(_reply, (_, _) => { }));
    Assert.That((_reply.CanExecute(null, panel), _reply.CanExecute(null, form)), Is.EqualTo((false, true)));
  }

  [Test]
  public void Given_a_guard_that_changes_When_the_application_is_idle_Then_the_button_follows() {
    var can = false;
    var seen = new List<bool>();
    var (form, button, backend) = (new Form(), new Button { Command = _reply }, new HeadlessBackend());
    form.Controls.Add(button);
    form.GetCommandBindings().Add(new(_reply, (_, _) => { }, (_, e) => e.CanExecute = can));
    backend.RunAction = () => {
      foreach (var answer in (bool[])[false, true, false]) {
        can = answer;
        backend.IdleHandler!();
        seen.Add(button.Enabled);
      }
    };
    Application.Run(form, backend);
    Assert.That(seen, Is.EqualTo(new[] { false, true, false }));
  }

  [Test]
  public void Given_an_item_whose_guard_stays_When_asked_again_Then_the_strip_does_not_repaint() {
    var can = true;
    var (strip, form) = (new ToolStrip(), new Form());
    var item = new ToolStripButton("Reply") { Command = _reply };
    strip.Items.Add(item);
    form.Controls.Add(strip);
    form.GetCommandBindings().Add(new(_reply, (_, _) => { }, (_, e) => e.CanExecute = can));
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    Assert.That(item.Enabled, Is.True);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First();
    var before = canvas.InvalidateCount;
    CommandRequery.Suggest();
    CommandRequery.Suggest();
    Assert.That(canvas.InvalidateCount, Is.EqualTo(before));
    can = false;
    CommandRequery.Suggest();
    Assert.That((item.Enabled, canvas.InvalidateCount > before), Is.EqualTo((false, true)));
  }

  [Test]
  public void Given_a_menu_item_with_Copy_When_a_text_box_has_the_focus_Then_it_copies_the_selection() {
    var copy = new ToolStripMenuItem("Copy") { Command = ApplicationCommands.Copy };
    var (_, _, box, backend) = Show((form, _, _) => {
      var menu = new MenuStrip();
      menu.Items.Add(new ToolStripMenuItem("Edit") { DropDownItems = { copy } });
      form.Controls.Add(menu);
    });
    box.Text = "one two";
    Assert.That((copy.Enabled, copy.ShortcutText), Is.EqualTo((false, "Ctrl+C")));
    box.Select(4, 3);
    Assert.That(copy.Enabled, Is.True);
    copy.PerformClick();
    Assert.That(backend.ClipboardTexts.LastOrDefault(), Is.EqualTo("two"));
  }

  [Test]
  public void Given_the_editing_commands_Then_a_text_box_answers_them_as_WPF_does() {
    var (_, _, box, backend) = Show();
    box.Text = "abc";
    bool Can(RoutedCommand command) => command.CanExecute(null, box);
    Assert.That((Can(ApplicationCommands.Cut), Can(ApplicationCommands.Paste), Can(ApplicationCommands.Undo), Can(ApplicationCommands.SelectAll), Can(ApplicationCommands.Delete)), Is.EqualTo((false, true, false, true, false)));
    ApplicationCommands.SelectAll.Execute(null, box);
    ApplicationCommands.Cut.Execute(null, box);
    Assert.That((box.Text, backend.ClipboardTexts.LastOrDefault(), Can(ApplicationCommands.Undo)), Is.EqualTo(("", "abc", true)));
    ApplicationCommands.Undo.Execute(null, box);
    Assert.That(box.Text, Is.EqualTo("abc"));
    box.ReadOnly = true;
    Assert.That((Can(ApplicationCommands.Cut), Can(ApplicationCommands.Paste), Can(ApplicationCommands.Copy)), Is.EqualTo((false, false, true)));
    (box.ReadOnly, box.PasswordChar) = (false, '*');
    Assert.That((Can(ApplicationCommands.Cut), Can(ApplicationCommands.Copy)), Is.EqualTo((false, false)));
  }

  [Test]
  public void Given_a_button_with_a_target_Then_the_command_starts_there() {
    var (button, other) = (new Button(), new TextBox());
    var (_, _, _, backend) = Show((_, panel, _) => {
      panel.Controls.Add(button);
      panel.Controls.Add(other);
    });
    other.Text = "target";
    other.SelectAll();
    button.Command = ApplicationCommands.Copy;
    Assert.That(button.Enabled, Is.False, "a button starts at itself");
    button.CommandTarget = other;
    Assert.That(button.Enabled, Is.True);
    button.PerformClick();
    Assert.That(backend.ClipboardTexts.LastOrDefault(), Is.EqualTo("target"));
  }

  [Test]
  public void Given_a_key_on_the_form_Then_it_runs_from_any_control_and_is_used_up_also_when_it_cannot() {
    var (runs, can) = (0, true);
    var (form, _, box, _) = Show((form, _, _) => form.GetInputBindings().Add(new(new RelayCommand(() => ++runs, () => can), Keys.Control | Keys.S)));
    Assert.That((Press(form, box, Keys.Control | Keys.S), runs), Is.EqualTo((true, 1)));
    can = false;
    Assert.That((Press(form, box, Keys.Control | Keys.S), runs), Is.EqualTo((true, 1)));
    Assert.That(Press(form, box, Keys.Control | Keys.T), Is.False);
  }

  [Test]
  public void Given_two_bindings_of_a_key_Then_the_inner_and_the_later_one_win_and_a_parameter_comes_along() {
    var log = new List<object?>();
    var (form, panel, box, _) = Show();
    form.GetInputBindings().Add(new(new RelayCommand(() => log.Add("form")), Keys.F5));
    Press(form, box, Keys.F5);
    panel.GetInputBindings().Add(new(new RelayCommand(() => log.Add("first")), Keys.F5));
    panel.GetInputBindings().Add(new(new RelayCommand<string>(p => log.Add(p)), Keys.F5) { CommandParameter = "later" });
    Press(form, box, Keys.F5);
    panel.GetInputBindings().Add(new(ApplicationCommands.NotACommand, Keys.F5));
    Press(form, box, Keys.F5);
    Assert.That(log, Is.EqualTo(new object[] { "form", "later", "form" }));
  }

  [Test]
  public void Given_a_command_with_a_key_Then_its_binding_makes_the_key_work() {
    var runs = 0;
    var (can, goOn) = (true, false);
    var (form, _, box, _) = Show((form, _, _) => form.GetCommandBindings().Add(new(_reply, (_, _) => ++runs, (_, e) => (e.CanExecute, e.ContinueRouting) = (can, goOn))));
    Assert.That((Press(form, box, Keys.Control | Keys.R), runs), Is.EqualTo((true, 1)));
    can = false;
    Assert.That(Press(form, box, Keys.Control | Keys.R), Is.True);
    goOn = true;
    Assert.That((Press(form, box, Keys.Control | Keys.R), runs), Is.EqualTo((false, 1)));
  }

  [TestCase(Keys.Control | Keys.C)]
  [TestCase(Keys.Delete)]
  public void Given_a_key_a_text_box_edits_with_Then_the_form_does_not_take_it_from_the_box(Keys key) {
    var runs = 0;
    var (form, panel, box, _) = Show((form, _, _) => {
      form.GetCommandBindings().Add(new(ApplicationCommands.Copy, (_, _) => ++runs));
      form.GetCommandBindings().Add(new(ApplicationCommands.Delete, (_, _) => ++runs));
    });
    Assert.That((Press(form, box, key), runs), Is.EqualTo((false, 0)));
    Assert.That((Press(form, panel, key), runs), Is.EqualTo((true, 1)));
  }

  [Test]
  public void Given_a_double_click_binding_on_a_panel_Then_a_click_on_a_picture_in_it_counts_and_one_on_a_button_does_not() {
    var (single, twice) = (0, 0);
    var (picture, button) = (new PictureBox(), new CheckBox());
    Show((_, panel, _) => {
      panel.Controls.Add(picture);
      panel.Controls.Add(button);
      panel.GetInputBindings().Add(new(MouseButtons.Left) { Command = new RelayCommand(() => ++single) });
      panel.GetInputBindings().Add(new(MouseButtons.Left, 2) { Command = new RelayCommand(() => ++twice) });
    });
    void Click(Control control) => control.RaiseMouseDown(new(MouseButtons.Left, 3, 3, 0));
    Click(picture);
    Click(picture);
    Assert.That((single, twice), Is.EqualTo((1, 1)));
    Click(button);
    Assert.That((single, twice), Is.EqualTo((1, 1)));
  }

  [Test]
  public void Given_listeners_Then_the_requery_keeps_none_alive_and_lets_go_of_those_that_leave() {
    var calls = 0;
    void Count(object? sender, EventArgs e) => ++calls;
    CommandRequery.Suggested += Count;
    CommandRequery.Suggest();
    CommandRequery.Suggested -= Count;
    CommandRequery.Suggest();
    Assert.That(calls, Is.EqualTo(1));

    var gone = Listen();
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
    Assert.That(gone.IsAlive, Is.False);

    var kept = new Button { Command = _reply };
    GC.Collect();
    var asked = 0;
    kept.CommandCanExecuteChanged += (_, _) => ++asked;
    CommandRequery.Suggest();
    Assert.That(asked, Is.EqualTo(1), "a button that lives is asked");

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static WeakReference Listen() => new(new Button { Command = _reply });
  }
}
