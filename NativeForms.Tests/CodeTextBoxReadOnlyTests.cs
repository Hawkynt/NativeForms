using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>A read-only <see cref="CodeTextBox"/> keeps its text against every user edit but still moves, selects, copies and finds.</summary>
[TestFixture]
internal sealed class CodeTextBoxReadOnlyTests {
  private static CodeTextBox Create(out HeadlessBackend backend, out HeadlessCanvasPeer canvas) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 200), Text = "alpha\nbeta", ReadOnly = true };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().First();
    return box;
  }

  [Test]
  public void Typing_and_editing_keys_leave_the_text_alone() {
    var box = Create(out _, out var canvas);
    canvas.RaiseKeyPress('x');
    canvas.RaiseKeyDown(Keys.Enter);
    canvas.RaiseKeyDown(Keys.Tab);
    canvas.RaiseKeyDown(Keys.End);
    canvas.RaiseKeyDown(Keys.Back);
    canvas.RaiseKeyDown(Keys.Home);
    canvas.RaiseKeyDown(Keys.Delete);
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("alpha\nbeta"));
      Assert.That(box.CanUndo, Is.False);
    });
  }

  [Test]
  public void The_caret_moves_and_a_selection_can_be_copied_but_not_cut() {
    var box = Create(out var backend, out var canvas);
    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaiseKeyDown(Keys.End, KeyModifiers.Shift);
    canvas.RaiseKeyDown(Keys.C, KeyModifiers.Control);
    canvas.RaiseKeyDown(Keys.X, KeyModifiers.Control);
    Assert.Multiple(() => {
      Assert.That(box.CaretLine, Is.EqualTo(1));
      Assert.That(box.SelectedText, Is.EqualTo("beta"));
      Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { "beta" }), "copied once, the cut refused");
      Assert.That(box.Text, Is.EqualTo("alpha\nbeta"));
    });
  }

  [Test]
  public void Paste_undo_and_replace_are_refused_and_setting_Text_from_code_still_works() {
    var box = Create(out var backend, out _);
    backend.ClipboardText = "pasted";
    box.Paste();
    Assert.That(box.Replace(new CodeSearchOptions("alpha"), "omega"), Is.False);
    Assert.That(box.ReplaceAll(new CodeSearchOptions("beta"), "gamma").Matches, Has.Count.EqualTo(1));
    Assert.That(box.Text, Is.EqualTo("alpha\nbeta"));

    box.Text = "changed";
    Assert.That(box.Text, Is.EqualTo("changed"));
  }

  [Test]
  public void Turning_it_off_allows_editing_again() {
    var box = Create(out _, out var canvas);
    box.ReadOnly = false;
    canvas.RaiseKeyPress('x');
    Assert.That(box.Text, Is.EqualTo("xalpha\nbeta"));
  }

  [Test]
  public void Ctrl_Space_opens_no_completion_list() {
    var box = Create(out _, out var canvas);
    box.CompletionProvider = _ => ["alpha"];
    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);
    Assert.That(box.CompletionShownForTest, Is.False);
  }
}
