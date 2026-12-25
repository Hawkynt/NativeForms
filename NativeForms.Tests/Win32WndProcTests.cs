using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>WndProc</c> and <c>DefWndProc</c> on Win32 (#578): a form gets the real messages of its window procedure and a
/// native control those of its subclass, and what the override does decides what the window does and answers.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32WndProcTests {
  private const uint WM_USER = 0x0400;
  private const uint WM_CHAR = 0x0102;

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

  private sealed class AnsweringForm : Form {
    public readonly List<int> Messages = [];

    protected override void WndProc(ref Message m) {
      if (m.Msg == (int)WM_USER + 7) {
        this.Messages.Add(m.Msg);
        m.Result = m.WParam + m.LParam;
        return;
      }

      base.WndProc(ref m);
    }
  }

  private sealed class FilteringBox : TextBox {
    public char Swallow;
    public char PlatformOnly;

    protected override void WndProc(ref Message m) {
      if (m.Msg == (int)WM_CHAR && (char)m.WParam == this.Swallow)
        return;

      if (m.Msg == (int)WM_CHAR && (char)m.WParam == this.PlatformOnly) {
        this.DefWndProc(ref m);
        return;
      }

      base.WndProc(ref m);
    }
  }

  private (AnsweringForm Form, FilteringBox Box) Realize() {
    var form = new AnsweringForm { ClientSize = new(200, 100) };
    var box = new FilteringBox { Bounds = new(10, 10, 150, 24) };
    form.Controls.Add(box);
    form.RealizeWindow(_backend!);
    _form = form;
    return (form, box);
  }

  [Test]
  public void Given_a_form_that_answers_a_message_Then_SendMessage_returns_its_answer() {
    var (form, _) = this.Realize();

    var answer = NativeMethods.SendMessageW(form.Handle, WM_USER + 7, 40, 2);

    Assert.That(answer, Is.EqualTo((nint)42));
    Assert.That(form.Messages, Is.EqualTo(new[] { (int)WM_USER + 7 }));
  }

  [Test]
  public void Given_a_form_that_calls_base_Then_its_window_works_as_before() {
    var (form, _) = this.Realize();

    form.Text = "Caption";

    Assert.That(form.Text, Is.EqualTo("Caption"));
    Assert.That(form.Messages, Is.Empty);
  }

  [Test]
  public void Given_a_text_box_that_swallows_a_character_Then_the_edit_never_types_it() {
    var (_, box) = this.Realize();
    box.Swallow = 'x';

    NativeMethods.SendMessageW(box.Handle, WM_CHAR, 'a', 1);
    NativeMethods.SendMessageW(box.Handle, WM_CHAR, 'x', 1);
    NativeMethods.SendMessageW(box.Handle, WM_CHAR, 'b', 1);

    Assert.That(box.Text, Is.EqualTo("ab"));
  }

  [Test]
  public void Given_a_text_box_that_passes_a_character_to_DefWndProc_Then_the_stock_edit_still_types_it() {
    var (_, box) = this.Realize();
    box.PlatformOnly = 'y';

    NativeMethods.SendMessageW(box.Handle, WM_CHAR, 'y', 1);

    Assert.That(box.Text, Is.EqualTo("y"));
  }
}
