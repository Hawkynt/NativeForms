using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> linked editing and snippets: ranges edited together, Enter committing with an
/// event, Escape restoring, conflict marks from the host, and snippet placeholders visited with Tab.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxLinkedEditTests {
  private static CodeTextBox Create(out HeadlessCanvasPeer canvas) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 300) };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  private static void Type(HeadlessCanvasPeer canvas, string text) {
    foreach (var c in text)
      canvas.RaiseKeyPress(c);
  }

  private static readonly LinkedRange[] _ThreeFoos = [new(0, 3), new(6, 3), new(12, 3)];

  [Test]
  public void Typing_into_three_linked_ranges_writes_all_three_and_escape_restores_them() {
    var box = Create(out var canvas);
    box.Text = "foo = foo + foo;";
    box.BeginLinkedEdit(_ThreeFoos);

    Type(canvas, "abc");
    Assert.That(box.Text, Is.EqualTo("abc = abc + abc;"));
    Assert.That(box.LinkedRangesForTest.Select(r => (r.Offset, r.Length)), Is.EqualTo(new[] { (0, 3), (6, 3), (12, 3) }));

    canvas.RaiseKeyDown(Keys.Escape);

    Assert.That(box.Text, Is.EqualTo("foo = foo + foo;"));
    Assert.That(box.LinkedEditActive, Is.False);
  }

  [Test]
  public void Enter_commits_with_the_new_text_and_typing_afterwards_is_plain() {
    var box = Create(out var canvas);
    box.Text = "foo = foo + foo;";
    LinkedEditCommittedEventArgs? committed = null;
    box.LinkedEditCommitted += (_, e) => committed = e;
    box.BeginLinkedEdit(_ThreeFoos, primary: 1);

    Type(canvas, "total");
    canvas.RaiseKeyDown(Keys.Back);
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(box.Text, Is.EqualTo("tota = tota + tota;"));
    Assert.That(committed, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(committed!.OriginalText, Is.EqualTo("foo"));
      Assert.That(committed.Text, Is.EqualTo("tota"));
      Assert.That(committed.Ranges, Is.EqualTo(new[] { new LinkedRange(0, 4), new LinkedRange(7, 4), new LinkedRange(14, 4) }));
      Assert.That(box.LinkedEditActive, Is.False);
    });

    Type(canvas, "x");
    Assert.That(box.Text, Is.EqualTo("tota = totax + tota;"), "only one place changes now");
  }

  [Test]
  public void Each_keystroke_is_one_undo_step_across_all_ranges() {
    var box = Create(out var canvas);
    box.Text = "foo = foo + foo;";
    box.BeginLinkedEdit(_ThreeFoos);
    Type(canvas, "ab");
    canvas.RaiseKeyDown(Keys.Enter);

    box.Undo();
    Assert.That(box.Text, Is.EqualTo("a = a + a;"));
    box.Undo();
    Assert.That(box.Text, Is.EqualTo("foo = foo + foo;"));
  }

  [Test]
  public void A_conflict_marks_a_range_red() {
    var box = Create(out var canvas);
    box.Text = "foo = foo + foo;";
    box.LinkedEditChanged += (_, e) => {
      if (e.Text == "bar")
        e.MarkInvalid(2);
    };
    box.BeginLinkedEdit(_ThreeFoos);

    Type(canvas, "bar");

    Assert.That(box.LinkedRangesForTest.Select(r => r.Invalid), Is.EqualTo(new[] { false, false, true }));
    var g = canvas.RaisePaint();
    Assert.That(g.Operations.Count(o => o.StartsWith("rect #FFE51400", StringComparison.Ordinal)), Is.EqualTo(1));

    Type(canvas, "s");
    Assert.That(box.LinkedRangesForTest.Any(r => r.Invalid), Is.False, "a later change clears it");
  }

  [Test]
  public void Moving_the_caret_out_of_the_ranges_commits() {
    var box = Create(out var canvas);
    box.Text = "foo = foo + foo;\nnext";
    var commits = 0;
    box.LinkedEditCommitted += (_, _) => ++commits;
    box.BeginLinkedEdit(_ThreeFoos);
    Type(canvas, "a");

    canvas.RaiseKeyDown(Keys.Down);

    Assert.That(commits, Is.EqualTo(1));
    Assert.That(box.LinkedEditActive, Is.False);
  }

  [Test]
  public void Tab_moves_from_the_first_snippet_placeholder_to_the_second_and_mirrors_follow() {
    var box = Create(out var canvas);
    box.InsertSnippet("for (${1:i} = 0; $1 < ${2:count}; ++$1) {$0}");
    Assert.That(box.Text, Is.EqualTo("for (i = 0; i < count; ++i) {}"));
    Assert.That(box.SelectedText, Is.EqualTo("i"), "the first placeholder is selected");

    Type(canvas, "n");
    Assert.That(box.Text, Is.EqualTo("for (n = 0; n < count; ++n) {}"));

    canvas.RaiseKeyDown(Keys.Tab);
    Assert.That(box.SelectedText, Is.EqualTo("count"));

    canvas.RaiseKeyDown(Keys.Tab, KeyModifiers.Shift);
    Assert.That(box.SelectedText, Is.EqualTo("n"), "Shift+Tab goes back");

    canvas.RaiseKeyDown(Keys.Tab);
    canvas.RaiseKeyDown(Keys.Tab);
    Assert.Multiple(() => {
      Assert.That(box.LinkedEditActive, Is.False, "Tab after the last placeholder ends the session");
      Assert.That(box.SelectionStart, Is.EqualTo(box.Text.Length - 1), "on $0, inside the braces");
    });
  }

  [Test]
  public void A_snippet_indents_its_lines_like_the_caret_line_and_is_one_undo_step() {
    var box = Create(out _);
    box.Text = "  ";
    box.Select(2, 0);

    box.InsertSnippet("if ($1) {\n  $0\n}");

    Assert.That(box.Text, Is.EqualTo("  if () {\n    \n  }"));
    box.Undo();
    Assert.That(box.Text, Is.EqualTo("  "));
  }

  [Test]
  public void Snippet_escapes_are_literal() {
    var (text, stops) = CodeTextBox.ParseSnippet(@"\$x ${1:a\}b} $$ ${x}");
    Assert.That(text, Is.EqualTo("$x a}b $$ ${x}"));
    Assert.That(stops, Has.Count.EqualTo(1));
  }

  [Test]
  public void Overlapping_ranges_are_rejected() {
    var box = Create(out _);
    box.Text = "abcdef";
    Assert.Throws<ArgumentException>(() => box.BeginLinkedEdit([new(0, 3), new(2, 2)]));
  }
}
