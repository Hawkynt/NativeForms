using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The focus of the stock <c>BUTTON</c> widgets on real Win32 windows (#1048): the push button, the check box and the
/// radio button report it, and reporting it changes nothing about how they are clicked. Presses and keys are posted.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed partial class Win32ButtonFocusTests {
  private static readonly TimeSpan _Limit = TimeSpan.FromSeconds(30);
  private readonly Dictionary<string, object?> _seen = [];
  private Exception? _failure;
  private bool _finished;

  [OneTimeSetUp]
  public void RunTheFormOnce() {
    if (!OperatingSystem.IsWindows())
      return;

    var thread = new Thread(() => {
      try {
        this.Run();
        _finished = true;
      } catch (Exception e) {
        _failure = e;
      }
    }) { IsBackground = true };
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join(_Limit);
  }

  private void Run() {
    var form = new Form { Text = "button focus", ClientSize = new(420, 360) };
    var editor = new TextBox { Bounds = new(20, 20, 200, 26), TabIndex = 0 };
    var button = new Button { Text = "Go", Bounds = new(20, 60, 100, 26), TabIndex = 1 };
    var check = new CheckBox { Text = "Check", Bounds = new(20, 100, 200, 22), TabIndex = 2 };
    var group = new Panel { Bounds = new(20, 130, 200, 60), TabIndex = 3 };
    var first = new RadioButton { Text = "First", Bounds = new(0, 0, 150, 22), TabIndex = 0 };
    var second = new RadioButton { Text = "Second", Bounds = new(0, 28, 150, 22), TabIndex = 1 };
    group.Controls.AddRange([first, second]);
    var pictured = new Button { Bounds = new(20, 210, 40, 40), Image = Square(0xFF0000), TabIndex = 4 };
    form.Controls.AddRange([editor, button, check, group, pictured]);

    var log = new List<string>();
    foreach (var (name, control) in new (string, Control)[] { ("button", button), ("check", check), ("first", first), ("second", second), ("pictured", pictured) }) {
      control.Enter += (_, _) => log.Add($"{name} Enter");
      control.GotFocus += (_, _) => log.Add($"{name} GotFocus");
      control.LostFocus += (_, _) => log.Add($"{name} LostFocus");
      control.Leave += (_, _) => log.Add($"{name} Leave");
      control.Click += (_, _) => log.Add($"{name} Click");
    }

    var toggles = 0;
    check.CheckedChanged += (_, _) => ++toggles;

    var refuse = false;
    editor.Validating += (_, e) => {
      log.Add("Validating");
      e.Cancel = refuse;
    };

    string Take() {
      var taken = string.Join(", ", log);
      log.Clear();
      return taken;
    }

    nint handle = 0;
    Action[] steps = [
      () => {
        _seen["native"] = (button.IsNativeWidget, check.IsNativeWidget, first.IsNativeWidget, pictured.IsNativeWidget);
        editor.Focus();
        log.Clear();
        button.Focus();
        _seen["button"] = (button.Focused, HasFocus(button), ReferenceEquals(form.ActiveControl, button), Take());
        check.Focus();
        _seen["check"] = (check.Focused, HasFocus(check), ReferenceEquals(form.ActiveControl, check), Take());
        second.Focus();
        _seen["radio"] = (second.Focused, HasFocus(second), ReferenceEquals(form.ActiveControl, second), Take());
        editor.Focus();
        first.Checked = second.Checked = false;
        log.Clear();
        handle = button.Handle;
        Click(button);
      },
      () => {
        _seen["click"] = (Take(), button.Handle == handle, HasFocus(button));
        ClickTwice(button);
        ClickTwice(check);
      },
      () => {
        _seen["button twice"] = log.Count(static e => e == "button Click");
        _seen["check twice"] = (toggles, check.Checked);
        ClickTwice(second);
      },
      () => {
        _seen["radio twice"] = (log.Count(static e => e == "second Click"), second.Checked);
        editor.Focus();
        log.Clear();
        refuse = true;
        Click(button);
      },
      () => {
        _seen["refused"] = (Take(), HasFocus(editor), editor.Focused, button.Focused);
        Click(check);
      },
      () => {
        _seen["check refused"] = (Take(), HasFocus(editor), check.Checked);
        refuse = false;
        Click(button);
      },
      () => {
        _seen["accepted"] = (Take(), HasFocus(button));
        first.Checked = second.Checked = false;
        log.Clear();
        Key(button, _Tab);
      },
      () => {
        _seen["tab from the button"] = (HasFocus(check), Take());
        Key(check, _Tab);
      },
      () => {
        _seen["tab into the group"] = (HasFocus(first), first.Checked, Take());
        Key(first, 0x28);
      },
      () => {
        _seen["arrow"] = (HasFocus(second), second.Checked, Take());
        editor.Focus();
        first.Checked = second.Checked = false;
        log.Clear();
        Press(second, held: true);
        _seen["radio pressed"] = (HasFocus(second), second.Checked);
        Press(second, held: false);
        _seen["radio released"] = (second.Checked, Take());
        pictured.Focus();
        log.Clear();
        pictured.Image = Square(0x00FF00);
        _seen["new picture"] = (HasFocus(pictured), pictured.Focused, Take());
      },
    ];

    var step = 0;
    var timer = new Timer { Interval = 50 };
    timer.Tick += (_, _) => {
      try {
        if (step < steps.Length) {
          steps[step++]();
          return;
        }
      } catch (Exception e) {
        _failure = e;
      }

      timer.Stop();
      refuse = false;
      form.Close();
    };
    timer.Start();
    Application.Run(form, new Win32Backend());
  }

  private const nint _Tab = 0x09;

  private static AnimatedImage Square(int rgb) {
    var pixels = new int[16 * 16];
    Array.Fill(pixels, unchecked((int)0xFF000000) | rgb);
    return new(new DecodedImage(16, 16, [new ImageFrame(pixels, 0)]));
  }

  private static bool HasFocus(Control control) => GetFocus() == control.Handle;

  private static nint Middle(Control control) => (nint)(((control.Height / 2) << 16) | (control.Width / 2));

  private static void Click(Control control) => Post(control, NativeMethods.WM_LBUTTONDOWN);

  /// <summary>The four messages of a fast double click: the second press comes as <c>WM_LBUTTONDBLCLK</c>.</summary>
  private static void ClickTwice(Control control) {
    Post(control, NativeMethods.WM_LBUTTONDOWN);
    Post(control, NativeMethods.WM_LBUTTONDBLCLK);
  }

  private static void Post(Control control, uint press) {
    NativeMethods.PostMessageW(control.Handle, press, 1, Middle(control));
    NativeMethods.PostMessageW(control.Handle, NativeMethods.WM_LBUTTONUP, 0, Middle(control));
  }

  /// <summary>Half a click with the state of the mouse button a real one has.</summary>
  private static unsafe void Press(Control control, bool held) {
    var keys = stackalloc byte[256];
    GetKeyboardState(keys);
    keys[1] = held ? (byte)0x80 : (byte)0;
    SetKeyboardState(keys);
    NativeMethods.SendMessageW(control.Handle, held ? NativeMethods.WM_LBUTTONDOWN : NativeMethods.WM_LBUTTONUP, held ? 1 : 0, Middle(control));
  }

  private static void Key(Control control, nint key) => NativeMethods.PostMessageW(control.Handle, NativeMethods.WM_KEYDOWN, key, 1);

  private void Expect(string what, object expected) {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Works in real Win32 windows.");

    Assert.That(_failure, Is.Null, _failure?.ToString());
    Assert.That(_finished, Is.True, $"the form did not get through its steps, only {string.Join(", ", _seen.Keys)}");
    Assert.That(_seen[what], Is.EqualTo(expected));
  }

  [Test]
  public void The_buttons_are_stock_widgets() => this.Expect("native", (true, true, true, true));

  [Test]
  public void A_push_button_reports_the_focus() => this.Expect("button", (true, true, true, "Validating, button Enter, button GotFocus"));

  [Test]
  public void A_check_box_reports_the_focus_and_the_push_button_its_loss()
    => this.Expect("check", (true, true, true, "button LostFocus, button Leave, check Enter, check GotFocus"));

  [Test]
  public void A_radio_button_reports_the_focus() => this.Expect("radio", (true, true, true, "check LostFocus, check Leave, second Enter, second GotFocus"));

  [Test]
  public void A_click_focuses_the_same_window_and_clicks_once()
    => this.Expect("click", ("Validating, button Enter, button GotFocus, button Click", true, true));

  [Test]
  public void A_fast_double_click_on_a_push_button_clicks_twice() => this.Expect("button twice", 2);

  [Test]
  public void A_fast_double_click_on_a_check_box_toggles_it_back() => this.Expect("check twice", (2, false));

  [Test]
  public void A_fast_double_click_on_a_radio_button_clicks_twice() => this.Expect("radio twice", (2, true));

  [Test]
  public void A_refused_validation_keeps_the_focus_and_drops_the_click() => this.Expect("refused", ("Validating", true, true, false));

  [Test]
  public void A_refused_validation_leaves_a_check_box_as_it_is() => this.Expect("check refused", ("Validating", true, false));

  [Test]
  public void The_next_press_clicks_once_the_field_is_valid()
    => this.Expect("accepted", ("Validating, button Enter, button GotFocus, button Click", true));

  [Test]
  public void Tab_leaves_a_push_button()
    => this.Expect("tab from the button", (true, "button LostFocus, button Leave, check Enter, check GotFocus"));

  [Test]
  public void Tab_leaves_a_check_box_and_selects_nothing_in_the_radio_group()
    => this.Expect("tab into the group", (true, false, "check LostFocus, check Leave, first Enter, first GotFocus"));

  [Test]
  public void An_arrow_moves_through_the_radio_group_and_clicks_once()
    => this.Expect("arrow", (true, true, "first LostFocus, first Leave, second Enter, second GotFocus, second Click"));

  [Test]
  public void A_press_on_a_radio_button_focuses_it_and_the_release_selects_it() {
    this.Expect("radio pressed", (true, false));
    this.Expect("radio released", (true, "Validating, second Enter, second GotFocus, second Click"));
  }

  [Test]
  public void A_new_picture_leaves_the_focus_where_it_is() => this.Expect("new picture", (true, true, ""));

  [LibraryImport("user32.dll")]
  private static partial nint GetFocus();

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static unsafe partial bool GetKeyboardState(byte* keys);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static unsafe partial bool SetKeyboardState(byte* keys);
}
