using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Controls hosted in a drop-down on real Win32 windows (#1037). Presses and keys are posted to the windows they belong
/// to, so they come through the message loop, which is where a press outside the drop-down is noticed.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed partial class Win32DropDownHostedControlTests {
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
    var form = new Form { Text = "hosted drop-down", ClientSize = new(420, 360) };
    var editor = new TextBox { Bounds = new(20, 20, 200, 26) };
    var other = new TextBox { Bounds = new(20, 320, 200, 26) };
    form.Controls.Add(editor);
    form.Controls.Add(other);
    var deactivated = 0;
    form.Deactivate += (_, _) => ++deactivated;

    var box = new TextBox { Size = new(180, 26) };
    var clicks = 0;
    var button = new Button { Text = "Go", Bounds = new(10, 4, 80, 26) };
    button.Click += (_, _) => ++clicks;
    var panel = new Panel { Size = new(180, 36) };
    panel.Controls.Add(button);
    var dropDown = new ToolStripDropDown();
    dropDown.Items.Add(new ToolStripControlHost(box));
    dropDown.Items.Add(new ToolStripControlHost(panel));

    var list = new ListBox { Size = new(180, 90) };
    list.Items.AddRange(["alpha", "beta", "gamma"]);
    var completion = new ToolStripDropDown { AutoClose = false };
    completion.Items.Add(new ToolStripControlHost(list));

    Action[] steps = [
      () => editor.Focus(),
      () => dropDown.Show(editor, 0, 28),
      () => {
        _seen["opens"] = (dropDown.IsOpen, Visible(box), Visible(button), HasFocus(editor), NativeMethods.GetCapture() == 0);
        deactivated = 0;
        Click(box);
      },
      () => {
        _seen["click"] = (HasFocus(box), box.Focused, editor.Focused);
        NativeMethods.PostMessageW(box.Handle, NativeMethods.WM_CHAR, 'Z', 0);
      },
      () => {
        _seen["typed"] = (box.Text, editor.Text);
        Key(box, 0x09);
      },
      () => {
        _seen["tab"] = HasFocus(button);
        Click(button);
      },
      () => {
        _seen["button"] = (clicks, dropDown.IsOpen);
        _seen["button focus"] = (HasFocus(button), button.Focused);
        Key(button, 0x09);
      },
      () => {
        _seen["tab from the button"] = (HasFocus(box), box.Focused, button.Focused);
        box.Size = new(260, 40);
      },
      () => {
        GetClientRect(NativeMethods.GetAncestor(box.Handle, 2), out var client);
        _seen["resized"] = (client.right, box.Width);
        box.Focus();
      },
      () => Key(box, 0x1B),
      () => {
        _seen["escape"] = (dropDown.IsOpen, HasFocus(editor), editor.Focused, deactivated);
        dropDown.Show(editor, 0, 28);
      },
      () => box.Focus(),
      () => Click(other),
      () => {
        _seen["outside"] = (dropDown.IsOpen, HasFocus(editor));
        editor.Focus();
        completion.Show(editor, 0, 28);
      },
      () => NativeMethods.PostMessageW(editor.Handle, NativeMethods.WM_CHAR, 'A', 0),
      () => {
        _seen["completion"] = (completion.IsOpen, HasFocus(editor), editor.Text);
        Click(list, new(20, 12));
      },
      () => {
        _seen["pick"] = (completion.IsOpen, list.SelectedIndex);
        completion.Close();
      },
      () => _seen["closed"] = (completion.IsOpen, HasFocus(editor), list.IsHandleCreated),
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
      form.Close();
    };
    timer.Start();
    Application.Run(form, new Win32Backend());
  }

  private static bool Visible(Control control) => NativeMethods.IsWindowVisible(control.Handle);

  private static bool HasFocus(Control control) => GetFocus() == control.Handle;

  private static void Click(Control control) => Click(control, new(control.Width / 2, control.Height / 2));

  private static void Click(Control control, Point at) {
    var where = (nint)((at.Y << 16) | at.X);
    NativeMethods.PostMessageW(control.Handle, NativeMethods.WM_LBUTTONDOWN, 1, where);
    NativeMethods.PostMessageW(control.Handle, NativeMethods.WM_LBUTTONUP, 0, where);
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
  public void Opening_shows_the_controls_and_takes_neither_the_focus_nor_the_mouse() => this.Expect("opens", (true, true, true, true, true));

  [Test]
  public void A_click_moves_the_focus_into_the_popup() => this.Expect("click", (true, true, false));

  [Test]
  public void Typing_reaches_the_hosted_text_box_only() => this.Expect("typed", ("Z", ""));

  [Test]
  public void Tab_moves_to_the_next_hosted_control() => this.Expect("tab", true);

  [Test]
  public void A_button_on_a_hosted_panel_clicks() => this.Expect("button", (1, true));

  [Test]
  public void A_button_on_a_hosted_panel_reports_the_focus() => this.Expect("button focus", (true, true));

  [Test]
  public void Tab_moves_on_from_a_button_on_a_hosted_panel() => this.Expect("tab from the button", (true, true, false));

  [Test]
  public void The_popup_follows_the_hosted_controls_size() => this.Expect("resized", (262, 260));

  [Test]
  public void Escape_closes_gives_the_focus_back_and_the_form_was_never_deactivated() => this.Expect("escape", (false, true, true, 0));

  [Test]
  public void A_press_outside_closes_and_gives_the_focus_back() => this.Expect("outside", (false, true));

  [Test]
  public void A_popup_that_stays_open_leaves_the_keyboard_in_the_owner() => this.Expect("completion", (true, true, "A"));

  [Test]
  public void An_entry_is_picked_with_the_mouse() => this.Expect("pick", (true, 0));

  [Test]
  public void Closing_leaves_the_focus_in_the_owner_and_takes_the_windows_down() => this.Expect("closed", (false, true, false));

  [StructLayout(LayoutKind.Sequential)]
  private struct Rect {
    public int left, top, right, bottom;
  }

  [LibraryImport("user32.dll")]
  private static partial nint GetFocus();

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  private static partial bool GetClientRect(nint window, out Rect rect);
}
