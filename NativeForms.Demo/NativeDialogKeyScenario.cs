namespace Hawkynt.NativeForms.Demo;

/// <summary>
/// What a key does that is pressed on a focused platform widget (#1061, #1075, #1092), on a real window of the backend it is run with:
/// one gesture per timer tick, delivered by the platform's own loop, and the events it raised. The caller supplies the
/// platform's way to press a key and to click; the tests and the gallery's shoot run share the steps.
/// </summary>
internal sealed class NativeDialogKeyScenario {
  private readonly List<string> _log = [];
  private readonly List<Step> _steps = [];
  private readonly Dictionary<string, string> _seen = [];

  /// <summary>How many ticks a result may take to arrive: a second and a half.</summary>
  private const int _Patience = 25;

  private sealed record Step(string? Name, Action Act, Func<string>? Look);

  /// <summary>Presses and releases a key, with modifiers, as the user does.</summary>
  internal required Action<Keys> Press { get; init; }

  /// <summary>Clicks the middle of a control with the left mouse button.</summary>
  internal required Action<Control> Click { get; init; }

  /// <summary>Whether <see cref="Click"/> hands the click to the widget at once rather than putting it in the platform's queue.</summary>
  internal bool ClicksAtOnce { get; init; }

  /// <summary>Opens the list of a focused combo box, on a platform where Alt+Down does not.</summary>
  internal Action<Control>? OpenList { get; init; }

  /// <summary>Whether the platform widget itself shows as checked, which its control has to agree with.</summary>
  internal required Func<Control, bool> ShowsChecked { get; init; }

  internal Exception? Failure { get; private set; }

  /// <summary>What <paramref name="step"/> led to, or why it was not reached.</summary>
  internal string Seen(string step)
    => _seen.TryGetValue(step, out var seen) ? seen
      : this.Failure is { } failure ? $"not reached: {failure}"
      : $"not reached, {_seen.Count} steps were";

  /// <summary>Goes through every step on a new form, which <paramref name="show"/> shows until it closes.</summary>
  internal void Run(Action<Form> show) {
    var form = new Form { Text = "native dialog keys", ClientSize = new(520, 560) };
    var push = new Button { Text = "Push", Bounds = new(20, 10, 100, 28), TabIndex = 0 };
    var check = new CheckBox { Text = "Chec&k", Bounds = new(20, 45, 160, 24), TabIndex = 1 };
    var radio = new RadioButton { Text = "Radio", Bounds = new(20, 75, 160, 24), TabIndex = 2 };
    var list = new ListBox { Bounds = new(20, 105, 160, 80), TabIndex = 3 };
    list.Items.AddRange(["alpha", "beta", "gamma"]);
    var combo = new ComboBox { Bounds = new(20, 195, 160, 28), TabIndex = 4, DropDownStyle = ComboBoxStyle.DropDownList };
    combo.Items.AddRange(["one", "two", "three", "back"]);
    combo.SelectedIndex = 0;
    var track = new TrackBar { Bounds = new(20, 235, 160, 40), TabIndex = 5, TickStyle = TickStyle.None };
    var editor = new TextBox { Bounds = new(20, 285, 200, 26), TabIndex = 6 };
    var ok = new Button { Text = "OK", Bounds = new(300, 10, 100, 28), TabIndex = 7 };
    var cancel = new Button { Text = "Cancel", Bounds = new(300, 45, 100, 28), TabIndex = 8 };
    var lines = new TextBox { Bounds = new(20, 320, 200, 60), TabIndex = 9, Multiline = true, AcceptsReturn = true, AcceptsTab = true };
    var panel = new Panel { Bounds = new(300, 100, 200, 140), TabIndex = 10 };
    var inner = new CheckBox { Text = "Inner", Bounds = new(0, 0, 160, 24), TabIndex = 0 };
    var manual = new RadioButton { Text = "Manual", Bounds = new(0, 30, 160, 24), TabIndex = 1, AutoCheck = false };
    var picky = new RadioButton { Text = "Picky", Bounds = new(0, 60, 160, 24), TabIndex = 2 };
    var link = new LinkLabel { Text = "Link", Bounds = new(0, 90, 60, 20), TabIndex = 3 };
    var note = new TextBox { Bounds = new(0, 112, 160, 26), TabIndex = 4 };
    panel.Controls.AddRange([inner, manual, picky, link, note]);
    form.Controls.AddRange([push, check, radio, list, combo, track, editor, ok, cancel, lines, panel]);
    form.AcceptButton = ok;
    form.CancelButton = cancel;
    cancel.DialogResult = DialogResult.None; // a modal run goes on after Escape

    (string Name, Control Control)[] named = [
      ("push", push), ("check", check), ("radio", radio), ("list", list), ("combo", combo), ("track", track), ("editor", editor),
      ("ok", ok), ("cancel", cancel), ("lines", lines), ("inner", inner), ("manual", manual), ("picky", picky), ("link", link), ("note", note),
    ];
    foreach (var (name, control) in named)
      control.Click += (_, _) => _log.Add($"{name} Click");
    foreach (var box in new[] { check, inner }) {
      box.CheckedChanged += (_, _) => _log.Add("CheckedChanged");
      box.CheckStateChanged += (_, _) => _log.Add("CheckStateChanged");
    }

    foreach (var button in new[] { radio, manual, picky })
      button.CheckedChanged += (_, _) => _log.Add("CheckedChanged");

    link.LinkClicked += (_, _) => _log.Add("LinkClicked");

    string Focused() {
      foreach (var (name, control) in named)
        if (control.Focused)
          return name;
      return "nothing";
    }

    // The keys on every widget. A display without a window manager gives the window no focus by itself.
    this.Do(form.Activate);
    this.Do(() => { }, "native", () => $"{push.IsNativeWidget} {check.IsNativeWidget} {radio.IsNativeWidget} {list.IsNativeWidget} {combo.IsNativeWidget} {track.IsNativeWidget}");
    foreach (var (name, control) in named.AsSpan(0, 6)) {
      this.Key($"Enter on {name}", control, Keys.Enter);
      this.Key($"Escape on {name}", control, Keys.Escape);
      this.Do(() => this.Start(control, Keys.Tab), $"Tab from {name}", Focused);
      this.Do(() => this.Start(control, Keys.Tab | Keys.Shift), $"Shift+Tab from {name}", Focused);
    }

    this.Key("Enter on link", link, Keys.Enter);
    this.Key("Escape on link", link, Keys.Escape);
    this.Do(() => this.Start(link, Keys.Tab), "Tab from link", Focused);
    this.Do(() => this.Start(note, Keys.Tab | Keys.Shift), "Shift+Tab to link", Focused);

    // Clicks.
    this.Key("Space on push", push, Keys.Space);
    this.Do(() => { check.Checked = false; this.Start(check, Keys.Space); }, "Space on check", () => $"{this.Take()}: {check.Checked} {this.ShowsChecked(check)}");
    this.Do(() => { check.Checked = false; check.Focus(); _log.Clear(); this.ClickOn(check); }, "click on check", () => $"{this.Take()}: {check.Checked} {this.ShowsChecked(check)}");
    this.Do(() => { check.ThreeState = true; check.CheckState = CheckState.Checked; _log.Clear(); this.ClickOn(check); }, "click on check, three states",
      () => $"{this.Take()}: {check.CheckState}");
    this.Do(() => { check.ThreeState = false; check.Checked = false; _log.Clear(); check.PerformClick(); }, "PerformClick on check", () => $"{this.Take()}: {check.Checked} {this.ShowsChecked(check)}");
    this.Do(() => { check.Checked = true; check.Checked = false; _log.Clear(); check.Checked = true; }, "check from code", this.Take);
    this.Do(() => { radio.Focus(); radio.Checked = false; _log.Clear(); this.Stroke(Keys.Space); }, "Space on radio", () => $"{this.Take()}: {radio.Checked} {this.ShowsChecked(radio)}");
    this.Do(() => { _log.Clear(); this.ClickOn(radio); }, "click on checked radio", () => $"{this.Take()}: {radio.Checked} {this.ShowsChecked(radio)}");
    this.Do(() => { radio.Checked = false; _log.Clear(); radio.Checked = true; }, "radio from code", this.Take);
    this.Do(() => { manual.Focus(); _log.Clear(); this.ClickOn(manual); }, "click on manual radio", () => $"{this.Take()}: {manual.Checked} {this.ShowsChecked(manual)}");

    // Nothing to accept: the key does nothing, on every platform.
    this.Do(() => { form.AcceptButton = null; check.Checked = false; this.Start(check, Keys.Enter); }, "Enter on check, no accept button", () => $"{this.Take()}: {check.Checked}");
    this.Do(() => { radio.Focus(); radio.Checked = false; _log.Clear(); this.Stroke(Keys.Enter); }, "Enter on radio, no accept button", () => $"{this.Take()}: {radio.Checked}");
    this.Do(() => this.Start(push, Keys.Enter), "Enter on push, no accept button", this.Take);
    this.Do(() => form.AcceptButton = ok);

    // The open list of a combo box is the combo box's own, and may take the keys from the queue itself: its events show
    // that they came. The keys follow the opening at once: a pop-up button's list
    // on macOS runs a loop of its own that no timer interrupts.
    this.Do(() => { this.Open(combo); this.Stroke(Keys.Escape); _undelivered.Clear(); }, "Escape in the open list", () => $"{this.Take()}: {combo.DroppedDown} {combo.Focused}");
    this.Do(() => { this.Open(combo); this.Stroke(Keys.Down); this.Stroke(Keys.Enter); _undelivered.Clear(); }, "Enter in the open list", () => $"{this.Take()}: {combo.DroppedDown} {combo.SelectedIndex}");

    // Text boxes keep the keys they accept.
    this.Do(() => this.Start(lines, Keys.Enter), "Enter in lines", () => $"{this.Take()}: {lines.Text.Replace("\r", string.Empty).Replace("\n", "|")}");
    this.Do(() => { lines.Text = string.Empty; this.Start(lines, Keys.Tab); }, "Tab in lines", () => $"{Focused()}: {lines.Text.Replace("\t", "|")}");
    this.Do(() => { lines.Text = string.Empty; lines.AcceptsReturn = lines.AcceptsTab = false; this.Start(lines, Keys.Enter); }, "Enter in lines, not accepted", () => $"{this.Take()}: {lines.Text}");
    this.Do(() => this.Start(lines, Keys.Tab), "Tab in lines, not accepted", Focused);

    // Mnemonics, previews and claims.
    this.Do(() => { check.Checked = false; this.Start(list, Keys.K | Keys.Alt); }, "Alt+K", () => $"{this.Take()}: {check.Checked}");
    var keep = true;
    EventHandler<KeyEventArgs> preview = (_, e) => {
      _log.Add($"form {e.KeyCode}");
      e.Handled = keep && e.KeyCode == Keys.Down;
    };
    this.Do(() => { form.KeyPreview = true; form.KeyDown += preview; list.SelectedIndex = 0; this.Start(list, Keys.Down); }, "form keeps Down from list", () => $"{this.Take()}: {list.SelectedIndex}");
    this.Do(() => { keep = false; this.Start(list, Keys.Down); }, "form sees Down on list", () => $"{this.Take()}: {list.SelectedIndex}");
    this.Do(() => this.Start(inner, Keys.F5), "form sees F5 on a check box in a panel", this.Take);
    this.Do(() => this.Start(note, Keys.F5), "form sees F5 on a text box in a panel", this.Take);
    this.Do(() => { form.KeyPreview = false; form.KeyDown -= preview; });
    EventHandler<PreviewKeyDownEventArgs> claim = (_, e) => e.IsInputKey = e.KeyCode == Keys.Enter;
    EventHandler<KeyEventArgs> down = (_, e) => _log.Add(e.KeyCode == Keys.Enter ? "check KeyDown" : "other key");
    this.Do(() => { check.PreviewKeyDown += claim; check.KeyDown += down; this.Start(check, Keys.Enter); }, "Enter claimed by check", this.Take);
    this.Do(() => { check.PreviewKeyDown -= claim; check.KeyDown -= down; });

    // KeyDown, KeyPress and KeyUp.
    this.Do(() => {
      foreach (var (name, control) in named)
        this.Trace(control, name);
      this.Trace(panel, "panel");
      this.Trace(form, "form");
    });
    this.Key("Space typed on push", push, Keys.Space);
    this.Do(() => { check.Checked = false; this.Start(check, Keys.Space); }, "Space typed on check", this.Take);
    this.Do(() => { radio.Focus(); radio.Checked = false; this.Start(radio, Keys.Space); }, "Space typed on radio", this.Take);
    this.Do(() => { list.SelectedIndex = 0; this.Start(list, Keys.Down); }, "Down typed on list", () => $"{this.Take()}: {list.SelectedIndex}");
    foreach (var (name, control) in new (string, Control)[] { ("combo", combo), ("track", track), ("link", link), ("editor", editor) })
      this.Key($"K typed on {name}", control, Keys.K);
    foreach (var (name, control) in new (string, Control)[] { ("radio", radio), ("a check box in a panel", inner), ("push", push) })
      this.Do(() => { this.Start(control, Keys.K); }, $"K typed on {name}", () => $"{this.Take()}: {Focused()}");
    this.Key("K typed on a text box in a panel", note, Keys.K);
    this.Key("Enter typed on check", check, Keys.Enter);
    this.Key("Tab typed on check", check, Keys.Tab);
    this.Do(() => { form.AcceptButton = null; this.Start(check, Keys.Enter); }, "Enter typed on check, no accept button", this.Take);
    this.Do(() => form.AcceptButton = ok);
    this.Do(() => { form.KeyPreview = true; this.Start(push, Keys.Space); }, "form previews Space on push", this.Take);
    this.Do(() => form.KeyPreview = false);
    this.Do(() => { list.SelectedIndex = 0; _handles = "down"; this.Start(list, Keys.B); }, "B on list, KeyDown handled", () => $"{this.Take()}: {list.SelectedIndex}");
    this.Do(() => { list.SelectedIndex = 0; _handles = "suppress"; this.Start(list, Keys.B); }, "B on list, KeyDown suppressed", () => $"{this.Take()}: {list.SelectedIndex}");
    this.Do(() => { list.SelectedIndex = 0; _handles = "press"; this.Start(list, Keys.B); }, "B on list, KeyPress handled", () => $"{this.Take()}: {list.SelectedIndex}");
    this.Do(() => { list.SelectedIndex = 0; _handles = string.Empty; this.Start(list, Keys.B); }, "B on list", () => $"{this.Take()}: {list.SelectedIndex}");
    this.Do(() => { combo.SelectedIndex = 0; this.Start(combo, Keys.B); }, "B on combo", () => $"{this.Take()}: {combo.SelectedIndex}");
    this.Do(() => { list.SelectedIndex = 0; _replacement = 'G'; this.Start(list, Keys.B); }, "B on list, changed to G", () => $"{this.Take()}: {list.SelectedIndex}");
    this.Do(() => { combo.SelectedIndex = 0; _replacement = 't'; this.Start(combo, Keys.B); }, "B on combo, changed to t", () => $"{this.Take()}: {combo.SelectedIndex}");
    this.Do(() => _replacement = '\0');
    foreach (var (name, control) in named.AsSpan(0, 3))
      this.Do(() => { radio.Checked = false; _handles = "up"; this.Start(control, Keys.Space); }, $"Space on {name}, KeyUp handled", this.Take);
    this.Do(() => { _handles = "down"; this.Start(push, Keys.Space); }, "Space on push, KeyDown handled", this.Take);
    this.Do(() => _handles = string.Empty);
    this.Key("Space on push once more", push, Keys.Space);
    this.Do(() => _traces = false);

    // Shift does not change what Enter and Escape do.
    this.Key("Shift+Enter on check", check, Keys.Enter | Keys.Shift);
    this.Key("Shift+Enter on push", push, Keys.Enter | Keys.Shift);
    this.Key("Shift+Escape on list", list, Keys.Escape | Keys.Shift);
    this.Do(() => { lines.Text = string.Empty; lines.AcceptsReturn = true; this.Start(lines, Keys.Enter | Keys.Shift); }, "Shift+Enter in lines", () => $"{this.Take()}: {lines.Text.Replace("\r", string.Empty).Replace("\n", "|")}");

    // The keyboard goes on from what the code selected, and F4 opens a list.
    this.Do(() => { list.SelectedIndex = 0; list.SelectedIndex = 1; this.Start(list, Keys.Down); }, "Down after SelectedIndex", () => $"{list.SelectedIndex}");
    this.Do(() => { combo.Focus(); _log.Clear(); this.Stroke(Keys.F4); this.Stroke(Keys.Escape); _undelivered.Clear(); }, "F4 on combo", () => $"{this.Take()}: {combo.DroppedDown}");

    // Validation.
    var refuse = true;
    void Refuse(object? sender, System.ComponentModel.CancelEventArgs e) => e.Cancel = refuse;
    this.Do(() => { check.Validating += Refuse; this.Start(check, Keys.Enter); }, "Enter on an invalid check", () => $"{this.Take()}: {Focused()}");
    this.Do(() => this.Start(null, Keys.Tab), "Tab from an invalid check", Focused);
    this.Do(() => { cancel.CausesValidation = false; this.Start(null, Keys.Escape); }, "Escape on an invalid check", () => $"{this.Take()}: {Focused()}");
    this.Do(() => { refuse = false; check.Validating -= Refuse; });
    this.Do(() => { editor.Validating += Refuse; editor.Focus(); refuse = true; check.Checked = false; picky.Checked = false; _log.Clear(); this.ClickOn(check); }, "refused click on check",
      () => $"{this.Take()}: {Focused()} {check.Checked} {this.ShowsChecked(check)}");
    this.Do(() => this.ClickOn(picky), "refused click on radio", () => $"{this.Take()}: {Focused()} {picky.Checked} {this.ShowsChecked(picky)}");
    this.Do(() => { refuse = false; editor.Validating -= Refuse; });

    // Hosted in a drop-down.
    var hostedCheck = new CheckBox { Text = "Hosted", Size = new(160, 24) };
    var hostedPush = new Button { Text = "Hosted push", Size = new(160, 28) };
    var hostedCombo = new ComboBox { Size = new(160, 28), DropDownStyle = ComboBoxStyle.DropDownList };
    hostedCombo.Items.AddRange(["one", "two"]);
    hostedCheck.Click += (_, _) => _log.Add("hosted check Click");
    hostedPush.Click += (_, _) => _log.Add("hosted push Click");
    var dropDown = new ToolStripDropDown();
    foreach (var control in new Control[] { hostedCheck, hostedPush, hostedCombo })
      dropDown.Items.Add(new ToolStripControlHost(control));
    this.Do(() => { editor.Focus(); dropDown.Show(editor, 0, 30); });
    this.Do(() => hostedCheck.Focus());
    this.Do(() => { _log.Clear(); this.Stroke(Keys.Enter); }, "Enter on a hosted check", () => $"{this.Take()}: {dropDown.IsOpen} {hostedCheck.Checked}");
    this.Do(() => this.Stroke(Keys.Tab), "Tab from a hosted check", () => $"{hostedPush.Focused} {dropDown.IsOpen}");
    this.Do(() => { hostedPush.Focus(); _log.Clear(); this.Stroke(Keys.Enter); }, "Enter on a hosted push", () => $"{this.Take()}: {dropDown.IsOpen}");
    this.Do(() => this.Stroke(Keys.Tab), "Tab from a hosted push", () => $"{hostedCombo.Focused} {dropDown.IsOpen}");
    this.Do(() => { this.Open(hostedCombo); this.Stroke(Keys.Escape); _undelivered.Clear(); }, "Escape in the open hosted list", () => $"{this.Take()}: {hostedCombo.DroppedDown} {dropDown.IsOpen}");
    this.Do(() => { hostedPush.Focus(); _log.Clear(); this.Stroke(Keys.Escape); }, "Escape on a hosted push", () => $"{this.Take()}: {dropDown.IsOpen}");

    foreach (var box in new[] { combo, hostedCombo }) {
      box.DropDown += (_, _) => _log.Add("DropDown");
      box.DropDownClosed += (_, _) => _log.Add("DropDownClosed");
    }

    var step = 0;
    var waited = -1; // not acted yet
    var timer = new Timer { Interval = 60 };
    timer.Tick += (_, _) => {
      try {
        if (waited >= 0) {
          var (name, _, look) = _steps[step];
          if (name is not null) {
            var seen = _seen[name] = look!();
            if ((_undelivered.Count > 0 || seen != ExpectedOf(name)) && ++waited < _Patience)
              return; // a loaded machine delivers late, and a key on its way would go to the next step's control
            if (_undelivered.Count > 0)
              _seen[name] = $"{seen} ({string.Join(", ", _undelivered)} never arrived)";
          }

          ++step;
        }

        if (step < _steps.Count) {
          waited = 0;
          _log.Clear();
          _undelivered.Clear();
          _steps[step].Act();
          return;
        }
      } catch (Exception e) {
        this.Failure = new($"step {step} ({(step < _steps.Count ? _steps[step].Name : "end")})", e);
      }

      timer.Stop();
      refuse = false;
      form.Close();
    };
    var deliveries = new Deliveries(_undelivered);
    Application.AddMessageFilter(deliveries);
    timer.Start();
    try {
      show(form);
    } finally {
      timer.Stop();
      Application.RemoveMessageFilter(deliveries);
    }
  }

  /// <summary>The keys and clicks of the step that the platform has not delivered yet.</summary>
  private readonly List<Keys> _undelivered = [];

  private void Stroke(Keys key) {
    _undelivered.Add(key & Keys.KeyCode);
    this.Press(key);
  }

  private void ClickOn(Control control) {
    if (!this.ClicksAtOnce)
      _undelivered.Add(Keys.LButton);
    this.Click(control);
  }

  /// <summary>Strikes off what the loop takes from the queue: a key when it goes up, a click when the button goes down.</summary>
  private sealed class Deliveries(List<Keys> undelivered) : IMessageFilter {
    private const int WM_KEYUP = 0x0101, WM_SYSKEYUP = 0x0105, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONDBLCLK = 0x0203;

    public bool PreFilterMessage(ref Message m) {
      if (m.Msg is WM_KEYUP or WM_SYSKEYUP)
        undelivered.Remove((Keys)(int)m.WParam);
      else if (m.Msg is WM_LBUTTONDOWN or WM_LBUTTONDBLCLK)
        undelivered.Remove(Keys.LButton);
      return false;
    }
  }

  private void Do(Action act) => _steps.Add(new(null, act, null));

  private void Do(Action act, string name, Func<string> look) => _steps.Add(new(name, act, look));

  private void Key(string name, Control control, Keys key) => this.Do(() => this.Start(control, key), name, this.Take);

  /// <summary>Focuses <paramref name="control"/> and presses <paramref name="key"/> there.</summary>
  private void Start(Control? control, Keys key) {
    control?.Focus();
    _log.Clear();
    this.Stroke(key);
  }

  /// <summary>The event the traced controls handle: "down", "suppress" (the key with its character), "press" or "up".</summary>
  private string _handles = string.Empty;

  private bool _traces = true;

  /// <summary>The character the traced controls put in the place of the typed one, if any.</summary>
  private char _replacement;

  /// <summary>Notes the key events of <paramref name="control"/>, except those of a modifier.</summary>
  private void Trace(Control control, string name) {
    bool Note(string text, string kind) {
      if (_traces)
        _log.Add($"{name} {text}");
      return _traces && _handles == kind;
    }

    control.KeyDown += (_, e) => {
      if (e.KeyCode is Keys.ShiftKey or Keys.Menu)
        return;
      e.Handled = Note($"down {e.KeyCode}", "down");
      if (_traces && _handles == "suppress")
        e.SuppressKeyPress = true;
    };
    control.KeyPress += (_, e) => {
      e.Handled = Note($"press {(int)e.KeyChar}", "press");
      if (_replacement != '\0')
        e.KeyChar = _replacement;
    };
    control.KeyUp += (_, e) => {
      if (e.KeyCode is not (Keys.ShiftKey or Keys.Menu))
        e.Handled = Note($"up {e.KeyCode}", "up");
    };
  }

  private void Open(ComboBox combo) {
    combo.Focus();
    if (this.OpenList is { } open)
      open(combo);
    else
      this.Stroke(Keys.Down | Keys.Alt);
  }

  private string Take() => string.Join(", ", _log);

  private static string? ExpectedOf(string step) => Array.Find(Expected, e => e.Step == step).Expected;

  /// <summary>What each step has to show, the same on every backend.</summary>
  internal static readonly (string Step, string Expected)[] Expected = [
    ("native", "True True True True True True"),
    ("Enter on push", "push Click"),
    ("Enter on check", "ok Click"),
    ("Enter on radio", "ok Click"),
    ("Enter on list", "ok Click"),
    ("Enter on combo", "ok Click"),
    ("Enter on track", "ok Click"),
    ("Escape on push", "cancel Click"),
    ("Escape on check", "cancel Click"),
    ("Escape on radio", "cancel Click"),
    ("Escape on list", "cancel Click"),
    ("Escape on combo", "cancel Click"),
    ("Escape on track", "cancel Click"),
    ("Tab from push", "check"),
    ("Tab from check", "radio"),
    ("Tab from radio", "list"),
    ("Tab from list", "combo"),
    ("Tab from combo", "track"),
    ("Tab from track", "editor"),
    ("Shift+Tab from check", "push"),
    ("Shift+Tab from radio", "check"),
    ("Shift+Tab from list", "radio"),
    ("Shift+Tab from combo", "list"),
    ("Shift+Tab from track", "combo"),
    ("Enter on link", "link Click, LinkClicked"),
    ("Escape on link", "cancel Click"),
    ("Tab from link", "note"),
    ("Shift+Tab to link", "link"),
    ("Space on push", "push Click"),
    ("Space on check", "CheckedChanged, CheckStateChanged, check Click: True True"),
    ("click on check", "CheckedChanged, CheckStateChanged, check Click: True True"),
    ("click on check, three states", "CheckStateChanged, check Click: Indeterminate"),
    ("PerformClick on check", "CheckedChanged, CheckStateChanged, check Click: True True"),
    ("check from code", "CheckedChanged, CheckStateChanged"),
    ("Space on radio", "CheckedChanged, radio Click: True True"),
    ("click on checked radio", "radio Click: True True"),
    ("radio from code", "CheckedChanged"),
    ("click on manual radio", "manual Click: False False"),
    ("Enter on check, no accept button", ": False"),
    ("Enter on radio, no accept button", ": False"),
    ("Enter on push, no accept button", "push Click"),
    ("Escape in the open list", "DropDown, DropDownClosed: False True"),
    ("Enter in the open list", "DropDown, DropDownClosed: False 1"),
    ("Enter in lines", ": |"),
    ("Tab in lines", "lines: |"),
    ("Enter in lines, not accepted", "ok Click: "),
    ("Tab in lines, not accepted", "inner"),
    ("Alt+K", "CheckedChanged, CheckStateChanged, check Click: True"),
    ("form keeps Down from list", "form Down: 0"),
    ("form sees Down on list", "form Down: 1"),
    ("form sees F5 on a check box in a panel", "form F5"),
    ("form sees F5 on a text box in a panel", "form F5"),
    ("Enter claimed by check", "check KeyDown"),
    ("Space typed on push", "push down Space, push press 32, push Click, push up Space"),
    ("K typed on link", "link down K, CheckedChanged, CheckStateChanged, check Click, check up K"),
    ("Space typed on check", "check down Space, check press 32, CheckedChanged, CheckStateChanged, check Click, check up Space"),
    ("Space typed on radio", "radio down Space, radio press 32, CheckedChanged, radio Click, radio up Space"),
    ("Down typed on list", "list down Down, list up Down: 1"),
    ("K typed on combo", "combo down K, combo press 107, combo up K"),
    ("K typed on track", "track down K, CheckedChanged, CheckStateChanged, check Click, check up K"),
    ("K typed on editor", "editor down K, editor press 107, editor up K"),
    ("K typed on radio", "radio down K, CheckedChanged, CheckStateChanged, check Click, check up K: check"),
    ("K typed on a check box in a panel", "inner down K, CheckedChanged, CheckStateChanged, check Click, check up K: check"),
    ("K typed on push", "push down K, CheckedChanged, CheckStateChanged, check Click, check up K: check"),
    ("K typed on a text box in a panel", "note down K, note press 107, note up K"),
    ("Enter typed on check", "ok Click, check up Return"),
    ("Tab typed on check", "radio up Tab"),
    ("Enter typed on check, no accept button", "check down Return, check press 13, check up Return"),
    ("form previews Space on push", "form down Space, push down Space, form press 32, push press 32, form up Space, push Click, push up Space"),
    ("B on list, KeyDown handled", "list down B, list press 98, list up B: 1"),
    ("B on list", "list down B, list press 98, list up B: 1"),
    ("B on combo", "combo down B, combo press 98, combo up B: 3"),
    ("B on list, changed to G", "list down B, list press 98, list up B: 2"),
    ("B on combo, changed to t", "combo down B, combo press 98, combo up B: 1"),
    ("B on list, KeyDown suppressed", "list down B, list up B: 0"),
    ("B on list, KeyPress handled", "list down B, list press 98, list up B: 0"),
    ("Space on push, KeyUp handled", "push down Space, push press 32, push Click, push up Space"),
    ("Space on check, KeyUp handled", "check down Space, check press 32, CheckedChanged, CheckStateChanged, check Click, check up Space"),
    ("Space on radio, KeyUp handled", "radio down Space, radio press 32, radio Click, radio up Space"),
    ("Space on push, KeyDown handled", "push down Space, push press 32, push up Space"),
    ("Space on push once more", "push down Space, push press 32, push Click, push up Space"),
    ("Shift+Enter on check", "ok Click"),
    ("Shift+Enter on push", "push Click"),
    ("Shift+Escape on list", "cancel Click"),
    ("Shift+Enter in lines", ": |"),
    ("Down after SelectedIndex", "2"),
    ("F4 on combo", "DropDown, DropDownClosed: False"),
    ("Enter on an invalid check", ": check"),
    ("Tab from an invalid check", "check"),
    ("Escape on an invalid check", "cancel Click: check"),
    ("refused click on check", ": editor False False"),
    ("refused click on radio", ": editor False False"),
    ("Enter on a hosted check", ": True False"),
    ("Tab from a hosted check", "True True"),
    ("Enter on a hosted push", "hosted push Click: True"),
    ("Tab from a hosted push", "True True"),
    ("Escape in the open hosted list", "DropDown, DropDownClosed: False True"),
    ("Escape on a hosted push", ": False"),
  ];
}
