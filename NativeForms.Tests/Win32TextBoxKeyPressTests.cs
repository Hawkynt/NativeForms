using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A Win32 <c>EDIT</c> raises <see cref="Control.KeyPress"/> for every <c>WM_CHAR</c> it would type, between
/// <see cref="Control.KeyDown"/> and <see cref="Control.KeyUp"/>, and a handled character is never typed (PRD "Typed
/// characters in native text controls"). Real window messages, sent to the realized edit.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32TextBoxKeyPressTests {
  private const uint WM_KEYDOWN = 0x0100;
  private const uint WM_KEYUP = 0x0101;
  private const uint WM_CHAR = 0x0102;
  private const nint VK_A = 0x41;

  private Win32Backend? _backend;
  private Form? _form;

  [SetUp]
  public void SetUp() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Sends real window messages.");

    _backend = new Win32Backend();
    BackendRegistry.Clear();
    BackendRegistry.Register(_backend);
  }

  [TearDown]
  public void TearDown() {
    _form?.Dispose();
    _form = null;
    BackendRegistry.Clear();
  }

  private TextBox Realize() {
    var form = new Form { ClientSize = new(200, 100) };
    var box = new TextBox { Bounds = new(10, 10, 150, 24) };
    form.Controls.Add(box);
    form.RealizeWindow(_backend!);
    _form = form;
    return box;
  }

  [Test]
  public void Given_a_digits_only_filter_Then_the_edit_types_only_the_digits() {
    var box = this.Realize();
    box.KeyPress += (_, e) => e.Handled = !char.IsDigit(e.KeyChar);

    foreach (var c in "1a2b3")
      NativeMethods.SendMessageW(box.Handle, WM_CHAR, c, 1);

    Assert.That(box.Text, Is.EqualTo("123"));
  }

  [Test]
  public void Given_a_keystroke_Then_KeyDown_KeyPress_and_KeyUp_fire_in_that_order() {
    var box = this.Realize();
    var seen = new List<string>();
    box.KeyDown += (_, e) => seen.Add($"down:{e.KeyCode}");
    box.KeyPress += (_, e) => seen.Add($"press:{e.KeyChar}");
    box.KeyUp += (_, e) => seen.Add($"up:{e.KeyCode}");

    NativeMethods.SendMessageW(box.Handle, WM_KEYDOWN, VK_A, 1);
    NativeMethods.SendMessageW(box.Handle, WM_CHAR, 'a', 1);
    NativeMethods.SendMessageW(box.Handle, WM_KEYUP, VK_A, unchecked((nint)0xC0000001));

    Assert.That(seen, Is.EqualTo(new[] { "down:A", "press:a", "up:A" }));
    Assert.That(box.Text, Is.EqualTo("a"));
  }

  [Test]
  public void The_programs_own_writes_raise_no_KeyPress() {
    var box = this.Realize();
    var presses = 0;
    box.KeyPress += (_, _) => ++presses;

    box.Text = "abc";
    box.AppendText("def");
    box.Paste("ghi");

    Assert.That(presses, Is.Zero);
  }

  [Test]
  public void Given_Enter_taken_by_the_accept_button_Then_its_queued_character_raises_no_KeyPress() {
    var box = this.Realize();
    var accept = new Button { Bounds = new(10, 40, 80, 24) };
    _form!.Controls.Add(accept);
    _form.AcceptButton = accept;
    var clicks = 0;
    accept.Click += (_, _) => ++clicks;
    var presses = 0;
    box.KeyPress += (_, _) => ++presses;

    // TranslateMessage queues the character before the key is dispatched.
    NativeMethods.PostMessageW(box.Handle, WM_CHAR, '\r', 1);
    NativeMethods.SendMessageW(box.Handle, WM_KEYDOWN, 0x0D, 1);
    while (RuntimeNative.PeekMessageW(out var message, box.Handle, 0, 0, RuntimeNative.PM_REMOVE))
      NativeMethods.DispatchMessageW(in message);

    Assert.That(clicks, Is.EqualTo(1));
    Assert.That(presses, Is.Zero);
  }
}
