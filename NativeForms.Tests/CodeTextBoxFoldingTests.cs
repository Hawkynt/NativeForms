using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> code folding: sections from a provider or the brace/indent fallback, a fold
/// margin, collapsed rows drawn as placeholders with the real line numbers kept, and caret movement,
/// scrolling and hit testing that skip folded lines.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxFoldingTests {
  private static CodeTextBox Create(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, int height = 600) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, height) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  /// <summary>30 lines; line 9 (1-based) opens a block that closes on line 20.</summary>
  private static string Document() => string.Join('\n', Enumerable.Range(1, 30).Select(n => n switch {
    9 => "void Method() {",
    20 => "}",
    _ when n is > 9 and < 20 => $"    statement{n};",
    _ => $"line{n}",
  }));

  private static void FireFoldingTimer(HeadlessBackend backend) => backend.Timers.Last(t => t.IsRunning && t.StartedIntervals.LastOrDefault() == 250).FireTick();

  [Test]
  public void A_collapsed_region_draws_the_next_line_under_its_header_with_its_real_number() {
    var box = Create(out var canvas, out _);
    box.ShowFolding = true;
    box.Text = Document();
    var section = box.GetFoldingAt(8)!;

    section.IsFolded = true;
    var g = canvas.RaisePaint();

    var numbers = g.TextRects.Where(t => int.TryParse(t.Text, out _)).ToDictionary(t => t.Text, t => t.Bounds.Y);
    Assert.Multiple(() => {
      Assert.That(numbers["9"], Is.EqualTo(8 * 16));
      Assert.That(numbers["21"], Is.EqualTo(9 * 16), "line 21 directly under line 9");
      Assert.That(numbers.Keys, Has.None.EqualTo("10").And.None.EqualTo("20"), "the folded lines are hidden");
      Assert.That(g.TextRects.Any(t => t.Text == "{...}" && t.Bounds.Y == 8 * 16), Is.True, "the placeholder sits on the header row");
    });
  }

  [Test]
  public void The_brace_fallback_finds_the_block_and_marks_a_method_body_a_definition() {
    var box = Create(out _, out _);
    box.ShowFolding = true;
    box.Text = Document();

    var section = box.Foldings.Single();
    Assert.Multiple(() => {
      Assert.That(section.StartOffset, Is.EqualTo(box.GetFirstCharIndexFromLine(8) + "void Method() ".Length));
      Assert.That(section.EndOffset, Is.EqualTo(box.GetFirstCharIndexFromLine(19) + 1));
      Assert.That(section.CollapsedText, Is.EqualTo("{...}"));
      Assert.That(section.IsDefinition, Is.True);
    });
  }

  [Test]
  public void Moving_down_from_the_header_lands_on_the_line_after_the_region() {
    var box = Create(out var canvas, out _);
    box.ShowFolding = true;
    box.Text = Document();
    box.GetFoldingAt(8)!.IsFolded = true;
    box.Select(box.GetFirstCharIndexFromLine(8) + 2, 0);

    canvas.RaiseKeyDown(Keys.Down);
    Assert.That((box.CaretLine, box.CaretColumn), Is.EqualTo((20, 2)));

    canvas.RaiseKeyDown(Keys.Up);
    Assert.That(box.CaretLine, Is.EqualTo(8), "and back up onto the header");
  }

  [Test]
  public void Arrows_step_over_folded_text() {
    var box = Create(out var canvas, out _);
    box.ShowFolding = true;
    box.Text = Document();
    var section = box.GetFoldingAt(8)!;
    section.IsFolded = true;
    box.Select(section.StartOffset, 0);

    canvas.RaiseKeyDown(Keys.Right);
    Assert.That(box.SelectionStart, Is.EqualTo(section.EndOffset), "Right jumps past the fold");

    canvas.RaiseKeyDown(Keys.Left);
    Assert.That(box.SelectionStart, Is.EqualTo(section.StartOffset), "Left jumps back before it");
  }

  [Test]
  public void End_goes_to_the_end_of_the_row_past_the_placeholder() {
    var box = Create(out var canvas, out _);
    box.ShowFolding = true;
    box.Text = "a {\n  b\n} tail\nnext";
    box.GetFoldingAt(0)!.IsFolded = true;
    box.Select(0, 0);

    canvas.RaiseKeyDown(Keys.End);

    Assert.That((box.CaretLine, box.CaretColumn), Is.EqualTo((2, 6)));
  }

  [Test]
  public void An_edit_destroying_the_region_start_removes_it_and_the_text_expands() {
    var box = Create(out var canvas, out _);
    box.ShowFolding = true;
    box.Text = Document();
    var section = box.GetFoldingAt(8)!;
    section.IsFolded = true;

    box.Select(section.StartOffset, 1); // the opening brace
    box.SelectedText = string.Empty;

    Assert.That(box.Foldings, Does.Not.Contain(section));
    Assert.That(section.Owner, Is.Null);
    var numbers = canvas.RaisePaint().TextRects.Select(t => t.Text).ToList();
    Assert.That(numbers, Does.Contain("15"), "the lines show again");
  }

  [Test]
  public void Editing_inside_a_collapsed_region_expands_it() {
    var box = Create(out _, out _);
    box.ShowFolding = true;
    box.Text = Document();
    var section = box.GetFoldingAt(8)!;
    section.IsFolded = true;

    box.Select(box.GetFirstCharIndexFromLine(12) + 4, 0);
    box.SelectedText = "x";

    Assert.That(section.IsFolded, Is.False);
  }

  [Test]
  public void Sections_keep_their_folded_state_when_the_provider_runs_again() {
    var box = Create(out var canvas, out var backend);
    box.ShowFolding = true;
    box.Text = Document();
    var section = box.GetFoldingAt(8)!;
    section.IsFolded = true;

    box.Select(0, 0);
    canvas.RaiseKeyPress('x'); // an edit before the region
    FireFoldingTimer(backend);

    Assert.Multiple(() => {
      Assert.That(box.Foldings.Single(), Is.SameAs(section));
      Assert.That(section.IsFolded, Is.True);
    });
  }

  [Test]
  public void The_fold_margin_glyph_toggles_its_section() {
    var box = Create(out var canvas, out _);
    box.ShowFolding = true;
    box.ShowLineNumbers = false;
    box.Text = Document();

    canvas.RaiseMouseDown(5, (8 * 16) + 5);
    Assert.That(box.GetFoldingAt(8)!.IsFolded, Is.True);

    var ops = canvas.RaisePaint().Operations;
    Assert.That(box.GetPositionFromCharIndex(0).X, Is.EqualTo(16 + 4), "the fold margin is one line wide");

    canvas.RaiseMouseDown(5, (8 * 16) + 5);
    Assert.That(box.GetFoldingAt(8)!.IsFolded, Is.False);
    _ = ops;
  }

  [Test]
  public void Ctrl_M_chords_toggle_collapse_to_definitions_and_expand_all() {
    var box = Create(out var canvas, out _);
    box.ShowFolding = true;
    box.Text = "class C {\n  void M() {\n    if (x) {\n      y();\n    }\n  }\n}";
    var sections = box.Foldings.ToList();
    Assert.That(sections, Has.Count.EqualTo(3));
    var (type, method, statement) = (sections[0], sections[1], sections[2]);
    Assert.That((type.IsDefinition, method.IsDefinition, statement.IsDefinition), Is.EqualTo((false, true, false)), "only the method body is a definition");

    canvas.RaiseKeyDown(Keys.M, KeyModifiers.Control);
    canvas.RaiseKeyDown(Keys.O, KeyModifiers.Control);
    Assert.That((type.IsFolded, method.IsFolded, statement.IsFolded), Is.EqualTo((false, true, false)));

    canvas.RaiseKeyDown(Keys.M, KeyModifiers.Control);
    canvas.RaiseKeyDown(Keys.L, KeyModifiers.Control);
    Assert.That(box.Foldings.Any(s => s.IsFolded), Is.False, "Ctrl+M,L expands all");

    box.Select(box.GetFirstCharIndexFromLine(3) + 6, 0); // inside the if block
    canvas.RaiseKeyDown(Keys.M, KeyModifiers.Control);
    canvas.RaiseKeyDown(Keys.M, KeyModifiers.Control);
    Assert.That(statement.IsFolded, Is.True, "Ctrl+M,M folds the innermost section at the caret");
    Assert.That(box.CaretLine, Is.EqualTo(2), "the caret leaves the folded text");
  }

  [Test]
  public void Braces_inside_strings_and_comments_do_not_fold() {
    var box = Create(out _, out _);
    box.Tokenizer = line => {
      var quote = line.IndexOf('"');
      return quote < 0 ? [] : [new CodeToken(quote, line.LastIndexOf('"') - quote + 1, CodeTokenKind.String)];
    };
    box.ShowFolding = true;

    box.Text = "var s = \"{\";\nx\nvar t = \"}\";";

    Assert.That(box.Foldings, Is.Empty);
  }

  [Test]
  public void An_opening_brace_on_its_own_line_folds_from_the_header_line() {
    var box = Create(out _, out _);
    box.ShowFolding = true;

    box.Text = "void M()\n{\n  x();\n}";

    var section = box.Foldings.Single();
    Assert.Multiple(() => {
      Assert.That(section.StartOffset, Is.EqualTo("void M()".Length));
      Assert.That(section.CollapsedText, Is.EqualTo("..."));
      Assert.That(box.GetFoldingAt(0), Is.SameAs(section));
    });
  }

  [Test]
  public void The_indentation_strategy_folds_deeper_indented_runs() {
    var box = Create(out _, out _);
    box.FoldingStrategy = CodeFoldingStrategy.Indentation;
    box.ShowFolding = true;

    box.Text = "def f():\n    a\n    if b:\n        c\n\nx";

    var ranges = box.Foldings.Select(s => (box.GetLineFromCharIndex(s.StartOffset), box.GetLineFromCharIndex(s.EndOffset))).ToList();
    Assert.That(ranges, Is.EquivalentTo(new[] { (0, 3), (2, 3) }));
  }

  [Test]
  public void A_provider_wins_and_collapsed_by_default_applies_on_load() {
    var box = Create(out _, out _);
    box.FoldingProvider = snapshot => [new FoldingRange(snapshot.GetOffset(0, 5), snapshot.GetOffset(2, 1), "#region", IsCollapsedByDefault: true)];
    box.ShowFolding = true;

    box.Text = "head {\nbody\n}\nafter";

    var section = box.Foldings.Single();
    Assert.Multiple(() => {
      Assert.That(section.IsFolded, Is.True);
      Assert.That(section.CollapsedText, Is.EqualTo("#region"));
      Assert.That(box.GetPositionFromCharIndex(box.GetFirstCharIndexFromLine(3)).Y, Is.EqualTo(16), "line 4 is the second row");
    });
  }

  [Test]
  public void An_async_provider_result_for_old_text_is_discarded_and_asked_again() {
    var box = Create(out var canvas, out var backend);
    var calls = new List<(FoldingRangesRequest Request, TaskCompletionSource<IReadOnlyList<FoldingRange>> Answer)>();
    box.FoldingRangesSource = (request, _) => {
      var answer = new TaskCompletionSource<IReadOnlyList<FoldingRange>>();
      calls.Add((request, answer));
      return new ValueTask<IReadOnlyList<FoldingRange>>(answer.Task);
    };
    box.ShowFolding = true;
    box.Text = "a {\nb\n}";

    box.Select(0, 0);
    box.SelectedText = "z";
    calls[^1].Answer.SetResult([new FoldingRange(2, 7)]);
    Assert.That(box.Foldings, Is.Empty, "stale ranges are dropped");

    FireFoldingTimer(backend);
    calls[^1].Answer.SetResult([new FoldingRange(3, 8)]);
    Assert.That(box.Foldings.Single().StartOffset, Is.EqualTo(3));
  }

  [Test]
  public void Clicking_a_placeholder_unfolds_it_and_hovering_shows_the_folded_text() {
    var box = Create(out var canvas, out var backend);
    box.ShowFolding = true;
    box.ShowLineNumbers = false;
    box.Text = "a {\n  b\n}\nc";
    var section = box.GetFoldingAt(0)!;
    section.IsFolded = true;

    // Text starts at 16 + 4; "a " is 14 px, the placeholder "{...}" starts at 34.
    canvas.RaiseMouseMove(34 + 5, 5);
    backend.Timers.Single(t => t.StartedIntervals.Contains(500)).FireTick();
    Assert.That(box.ToolTipShownForTest, Is.EqualTo("{\n  b\n}"));

    canvas.RaiseMouseDown(34 + 5, 5);
    Assert.That(section.IsFolded, Is.False);
  }

  [Test]
  public void The_wheel_scroll_range_counts_visible_rows() {
    var box = Create(out var canvas, out _, height: 160); // 10 rows
    box.ShowFolding = true;
    box.Text = Document();
    box.GetFoldingAt(8)!.IsFolded = true; // 30 lines, 19 rows

    for (var i = 0; i < 10; ++i)
      canvas.RaiseMouseWheel(-120);

    var numbers = canvas.RaisePaint().TextRects.Where(t => int.TryParse(t.Text, out _)).Select(t => t.Text).ToList();
    Assert.That(numbers.First(), Is.EqualTo("21"), "the last 10 rows start at line 21");
  }

  [Test]
  public void Turning_folding_off_shows_everything_again() {
    var box = Create(out var canvas, out _);
    box.ShowFolding = true;
    box.Text = Document();
    box.GetFoldingAt(8)!.IsFolded = true;

    box.ShowFolding = false;

    Assert.Multiple(() => {
      Assert.That(box.Foldings, Is.Empty);
      Assert.That(box.GetPositionFromCharIndex(box.GetFirstCharIndexFromLine(20)).Y, Is.EqualTo(20 * 16));
    });
  }
}
