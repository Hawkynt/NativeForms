using System.Collections.Generic;
using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> brackets: the pair beside the caret highlighted (strings and comments
/// skipped), Ctrl+] to jump, auto-closing pairs with type-over, wrapping and pair deletion, and smart
/// indentation on Enter and on a typed closing brace.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxBracketTests {
  // Headless metrics: 7 px per character, 16 px per line, text starting at x = 30.
  private const int _Left = 30;

  private static CodeTextBox Create(out HeadlessCanvasPeer canvas) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 300) };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  /// <summary>Marks "..." spans as strings and everything after // as a comment.</summary>
  private static IReadOnlyList<CodeToken> StringsAndComments(string line) {
    var tokens = new List<CodeToken>();
    for (var i = 0; i < line.Length; ++i) {
      if (line[i] == '/' && i + 1 < line.Length && line[i + 1] == '/') {
        tokens.Add(new(i, line.Length - i, CodeTokenKind.Comment));
        break;
      }

      if (line[i] != '"')
        continue;

      var end = line.IndexOf('"', i + 1);
      end = end < 0 ? line.Length : end + 1;
      tokens.Add(new(i, end - i, CodeTokenKind.String));
      i = end - 1;
    }

    return tokens;
  }

  private static void Type(HeadlessCanvasPeer canvas, string text) {
    foreach (var c in text)
      canvas.RaiseKeyPress(c);
  }

  [Test]
  public void The_caret_after_an_opening_parenthesis_highlights_the_outer_closing_one() {
    var box = Create(out var canvas);
    box.Text = "f(a[1])";
    box.Focus();
    box.Select(2, 0); // after "f("

    Assert.That(box.GetMatchingBracketOffset(), Is.EqualTo(6));

    var g = canvas.RaisePaint();
    var boxes = g.Operations.Where(o => o.StartsWith("rect ")).Select(o => o[(o.LastIndexOf(' ') + 1)..]).ToList();
    Assert.Multiple(() => {
      Assert.That(boxes, Has.Member($"{_Left + 7},0,6,15"), "the opening parenthesis");
      Assert.That(boxes, Has.Member($"{_Left + 42},0,6,15"), "its partner");
    });
  }

  [Test]
  public void Brackets_inside_strings_and_comments_are_skipped() {
    var box = Create(out _);
    box.Tokenizer = StringsAndComments;
    box.Text = "f(\")\", x) // )";
    box.Select(2, 0);

    Assert.That(box.GetMatchingBracketOffset(), Is.EqualTo(8));
  }

  [Test]
  public void Brackets_inside_strings_with_an_explicit_colour_are_still_skipped() {
    var box = Create(out var canvas);
    var orange = System.Drawing.Color.FromArgb(0xFF, 0xD6, 0x9D, 0x85);
    box.Tokenizer = line => [.. StringsAndComments(line).Select(t => new CodeToken(t.Start, t.Length, t.Kind, orange))];
    box.Text = "f(\")\", x) // )";
    box.Select(2, 0);

    var g = canvas.RaisePaint();
    var token = box.Tokenizer(box.Text)[0];

    Assert.Multiple(() => {
      Assert.That(box.GetMatchingBracketOffset(), Is.EqualTo(8));
      Assert.That((token.Kind, token.Color), Is.EqualTo((CodeTokenKind.String, orange)));
      Assert.That(g.Operations, Has.Some.Contains("#FFD69D85"), "drawn in its own colour");
    });
  }

  [Test]
  public void An_unmatched_bracket_has_no_partner_and_is_boxed_in_red() {
    var box = Create(out var canvas);
    box.Text = "f(a";
    box.Focus();
    box.Select(2, 0);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(box.GetMatchingBracketOffset(), Is.EqualTo(-1));
      Assert.That(g.Operations, Has.Some.StartWith("rect #FFD13438"));
    });
  }

  [Test]
  public void Ctrl_close_bracket_jumps_to_the_partner_and_back() {
    var box = Create(out var canvas);
    box.Text = "{\n  a;\n}";
    box.Select(1, 0); // after "{"

    canvas.RaiseKeyDown(Keys.OemCloseBrackets, KeyModifiers.Control);
    canvas.RaiseKeyPress(']'); // the character GTK reports for the chord
    Assert.Multiple(() => {
      Assert.That(box.SelectionStart, Is.EqualTo(8), "after the closing brace");
      Assert.That(box.Text, Is.EqualTo("{\n  a;\n}"));
    });

    canvas.RaiseKeyDown(Keys.OemCloseBrackets, KeyModifiers.Control);
    Assert.That(box.SelectionStart, Is.EqualTo(1));
  }

  [Test]
  public void An_opening_bracket_inserts_its_partner_and_typing_the_partner_steps_over_it() {
    var box = Create(out var canvas);

    Type(canvas, "f(x");
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("f(x)"));
      Assert.That(box.SelectionStart, Is.EqualTo(3));
    });

    Type(canvas, ")");
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("f(x)"), "typed over, not doubled");
      Assert.That(box.SelectionStart, Is.EqualTo(4));
    });
  }

  [Test]
  public void No_partner_is_inserted_before_a_word() {
    var box = Create(out var canvas);
    box.Text = "abc";

    Type(canvas, "(");

    Assert.That(box.Text, Is.EqualTo("(abc"));
  }

  [Test]
  public void A_quote_typed_inside_a_string_is_not_paired() {
    var box = Create(out var canvas);
    box.Tokenizer = StringsAndComments;
    box.Text = "s = \"ab\";";
    box.Select(6, 0); // between a and b

    Type(canvas, "\"");

    Assert.That(box.Text, Is.EqualTo("s = \"a\"b\";"));
  }

  [Test]
  public void A_quote_is_paired_in_code_and_stepped_over_at_the_strings_end() {
    var box = Create(out var canvas);
    box.Tokenizer = StringsAndComments;

    Type(canvas, "s = \"hi\"");

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("s = \"hi\""));
      Assert.That(box.SelectionStart, Is.EqualTo(8));
    });
  }

  [Test]
  public void An_apostrophe_in_a_word_is_not_paired() {
    var box = Create(out var canvas);

    Type(canvas, "don't");

    Assert.That(box.Text, Is.EqualTo("don't"));
  }

  [Test]
  public void Backspace_between_an_empty_pair_deletes_both() {
    var box = Create(out var canvas);
    Type(canvas, "f(");

    canvas.RaiseKeyDown(Keys.Back);

    Assert.That(box.Text, Is.EqualTo("f"));
  }

  [Test]
  public void An_opening_bracket_typed_over_a_selection_wraps_it() {
    var box = Create(out var canvas);
    box.Text = "a + b";
    box.SelectAll();

    Type(canvas, "(");

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("(a + b)"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((1, 5)), "the wrapped text stays selected");
    });
  }

  [Test]
  public void Brace_and_enter_put_the_caret_on_an_indented_line_and_the_closing_brace_below() {
    var box = Create(out var canvas);
    box.Text = "  if (x) ";
    box.Select(9, 0);

    Type(canvas, "{");
    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(box.Lines, Is.EqualTo(new[] { "  if (x) {", "      ", "  }" }));
      Assert.That((box.CaretLine, box.CaretColumn), Is.EqualTo((1, 6)));
    });

    box.Undo();
    Assert.That(box.Text, Is.EqualTo("  if (x) {}"), "Enter is one undo step");
  }

  [Test]
  public void Enter_after_an_opening_brace_without_a_partner_indents_one_level() {
    var box = Create(out var canvas);
    box.AutoCloseBrackets = false;
    box.Text = "void M() {";
    box.Select(10, 0);

    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(box.Lines, Is.EqualTo(new[] { "void M() {", "    " }));
  }

  [Test]
  public void A_closing_brace_typed_first_on_a_line_outdents_to_its_partner_in_one_undo_step() {
    var box = Create(out var canvas);
    box.AutoCloseBrackets = false;
    box.Text = "  {\n    a;\n        ";
    box.Select(box.Text.Length, 0);

    Type(canvas, "}");

    Assert.That(box.Lines[2], Is.EqualTo("  }"));
    box.Undo();
    Assert.That(box.Lines[2], Is.EqualTo("        "), "the brace and the outdent undo together");
  }

  [Test]
  public void An_indentation_strategy_overrides_the_built_in_rule() {
    var box = Create(out var canvas);
    box.Text = "x";
    box.Select(1, 0);
    box.IndentationStrategy = (snapshot, offset) => snapshot.GetText(0, offset) == "x" ? "\t\t" : null;

    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(box.Lines, Is.EqualTo(new[] { "x", "\t\t" }));
  }
}
