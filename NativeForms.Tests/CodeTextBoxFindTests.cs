using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> find and replace: the search API (case, whole word, regex with a timeout, in
/// selection), replace-all as one undo step with group substitution, and the find bar (Ctrl+F/Ctrl+H,
/// F3, Alt+Enter, highlights, the match count and the error row).
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxFindTests {
  private static CodeTextBox Create(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var box = new CodeTextBox { Bounds = new(0, 0, 600, 300) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().First(c => c.Bounds.Size == new System.Drawing.Size(600, 300));
    return box;
  }

  private static CodeTextBox Create() => Create(out _, out _);

  [Test]
  public void Replace_all_with_a_group_renames_every_match_in_one_undo_step() {
    var box = Create();
    box.Text = "await LoadAsync();\nawait SaveAsync(x);\nAsync();";
    var options = new CodeSearchOptions(@"(\w+)Async") { UseRegex = true };

    var result = box.ReplaceAll(options, "$1");

    Assert.Multiple(() => {
      Assert.That(result.Matches, Has.Count.EqualTo(2), "a bare 'Async' has no word before it");
      Assert.That(box.Text, Is.EqualTo("await Load();\nawait Save(x);\nAsync();"));
    });

    box.Undo();
    Assert.That(box.Text, Is.EqualTo("await LoadAsync();\nawait SaveAsync(x);\nAsync();"), "one undo reverts every replacement");
  }

  [Test]
  public void An_invalid_regex_reports_the_parser_message_and_replaces_nothing() {
    var box = Create();
    box.Text = "a(b";

    var result = box.ReplaceAll(new CodeSearchOptions("a(") { UseRegex = true }, "x");

    Assert.Multiple(() => {
      Assert.That(result.Succeeded, Is.False);
      Assert.That(result.Error, Is.Not.Empty);
      Assert.That(box.Text, Is.EqualTo("a(b"));
      Assert.That(box.CanUndo, Is.False);
    });
  }

  [Test]
  public void The_bar_shows_the_parser_message_for_an_invalid_regex() {
    var box = Create(out var canvas, out _);
    box.Text = "a(b";
    box.ShowFindBar();

    box.FindBarOptions = new CodeSearchOptions("a(") { UseRegex = true };
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(box.FindBarResult.Error, Is.Not.Null);
      Assert.That(g.TextDraws.Select(t => t.Text), Has.Member(box.FindBarResult.Error), "the error row");
    });
  }

  [Test]
  public void A_catastrophic_pattern_times_out_and_is_reported() {
    var box = Create();
    box.Text = new string('x', 40);

    var result = box.Find(new CodeSearchOptions("(x+x+)+y") { UseRegex = true, Timeout = TimeSpan.FromMilliseconds(50) });

    Assert.Multiple(() => {
      Assert.That(result.TimedOut, Is.True);
      Assert.That(result.Error, Is.EqualTo(Strings.FindTimedOut));
      Assert.That(result.Matches, Is.Empty);
    });
  }

  [Test]
  public void In_selection_ignores_matches_outside_the_selection() {
    var box = Create();
    box.Text = "foo\nfoo\nfoo\nfoo";
    box.Select(4, 7); // lines 2 and 3

    var result = box.ReplaceAll(new CodeSearchOptions("foo") { InSelection = true }, "bar");

    Assert.Multiple(() => {
      Assert.That(result.Matches, Has.Count.EqualTo(2));
      Assert.That(box.Text, Is.EqualTo("foo\nbar\nbar\nfoo"));
    });
  }

  [Test]
  public void Match_case_and_whole_word_narrow_the_matches() {
    var box = Create();
    box.Text = "Item item items ITEM";

    Assert.Multiple(() => {
      Assert.That(box.Find(new("item")).Matches, Has.Count.EqualTo(4));
      Assert.That(box.Find(new("item") { MatchCase = true }).Matches, Is.EqualTo(new CodeSearchMatch[] { new(5, 4), new(10, 4) }));
      Assert.That(box.Find(new("item") { WholeWord = true }).Matches.Select(m => m.Offset), Is.EqualTo(new[] { 0, 5, 16 }));
    });
  }

  [Test]
  public void A_plain_pattern_is_literal_and_its_replacement_is_not_expanded() {
    var box = Create();
    box.Text = "a.b a+b";

    box.ReplaceAll(new CodeSearchOptions("a.b"), "$1");

    Assert.That(box.Text, Is.EqualTo("$1 a+b"));
  }

  [Test]
  public void FindNext_from_a_bare_caret_selects_the_match_starting_there() {
    var box = Create();
    box.Text = "ab ab ab";

    Assert.That(box.FindNext(new CodeSearchOptions("ab")), Is.True);
    Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((0, 2)));
  }

  [Test]
  public void FindNext_and_previous_cycle_through_every_match() {
    var box = Create();
    box.Text = "ab ab ab";
    box.Select(0, 2);
    var options = new CodeSearchOptions("ab");

    box.FindNext(options);
    Assert.That(box.SelectionStart, Is.EqualTo(3));
    box.FindNext(options);
    Assert.That(box.SelectionStart, Is.EqualTo(6));
    box.FindNext(options);
    Assert.That(box.SelectionStart, Is.EqualTo(0), "wraps to the first");
    box.FindNext(options, backward: true);
    Assert.That(box.SelectionStart, Is.EqualTo(6), "and back to the last");
  }

  [Test]
  public void Replace_replaces_the_selected_match_and_moves_on() {
    var box = Create();
    box.Text = "cat cat cat";
    box.Select(4, 3);

    var replaced = box.Replace(new CodeSearchOptions("cat"), "dog");

    Assert.Multiple(() => {
      Assert.That(replaced, Is.True);
      Assert.That(box.Text, Is.EqualTo("cat dog cat"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((8, 3)), "the next match is selected");
    });
  }

  [Test]
  public void Select_all_matches_puts_a_caret_on_each() {
    var box = Create(out var canvas, out _);
    box.Text = "x = x + x;";

    var count = box.SelectAllMatches(new("x") { WholeWord = true });
    canvas.RaiseKeyPress('y');

    Assert.Multiple(() => {
      Assert.That(count, Is.EqualTo(3));
      Assert.That(box.Text, Is.EqualTo("y = y + y;"));
    });
  }

  [Test]
  public void Ctrl_f_opens_the_bar_with_the_selected_word_and_highlights_every_match() {
    var box = Create(out var canvas, out _);
    box.Text = "foo bar foo\nfoo";
    box.Select(0, 3);
    box.Focus();

    canvas.RaiseKeyDown(Keys.F, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(box.FindBarVisible, Is.True);
      Assert.That(box.FindText, Is.EqualTo("foo"));
      Assert.That(box.FindBarResult.Matches, Has.Count.EqualTo(3));
      Assert.That(box.Markers.Count(m => m.Kind == TextMarkerKind.Background), Is.EqualTo(3), "every match is highlighted");
    });

    var g = canvas.RaisePaint();
    Assert.That(g.TextDraws.Select(t => t.Text), Has.Member("1 of 3"));
  }

  [Test]
  public void The_character_a_platform_reports_for_a_handled_chord_is_not_typed() {
    var box = Create(out var canvas, out _);
    box.Text = "abc";

    // GTK raises KeyPress for Ctrl+F's 'f' and Ctrl+A's 'a' after the chord's KeyDown.
    canvas.RaiseKeyDown(Keys.F, KeyModifiers.Control);
    canvas.RaiseKeyPress('f');
    canvas.RaiseKeyDown(Keys.Escape);
    canvas.RaiseKeyDown(Keys.A, KeyModifiers.Control);
    canvas.RaiseKeyPress('a');

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("abc"));
      Assert.That(box.SelectionLength, Is.EqualTo(3), "Ctrl+A still selected everything");
    });

    canvas.RaiseKeyDown(Keys.X);
    canvas.RaiseKeyPress('x');
    Assert.That(box.Text, Is.EqualTo("x"), "a plain key types again");
  }

  [Test]
  public void Typing_in_the_bar_selects_the_first_match_after_where_it_opened() {
    var box = Create();
    box.Text = "one two one two";
    box.Select(5, 0);
    box.ShowFindBar();

    box.FindText = "one";

    Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((8, 3)));
  }

  [Test]
  public void Escape_closes_the_bar_and_drops_the_highlights() {
    var box = Create(out var canvas, out _);
    box.Text = "foo foo";
    box.ShowFindBar();
    box.FindText = "foo";

    canvas.RaiseKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(box.FindBarVisible, Is.False);
      Assert.That(box.Markers, Is.Empty);
    });
  }

  [Test]
  public void F3_finds_the_next_match_with_the_bar_closed() {
    var box = Create(out var canvas, out _);
    box.Text = "foo foo foo";
    box.ShowFindBar();
    box.FindText = "foo";
    box.HideFindBar();
    box.Select(0, 3);

    canvas.RaiseKeyDown(Keys.F3);
    Assert.That(box.SelectionStart, Is.EqualTo(4));
    canvas.RaiseKeyDown(Keys.F3, KeyModifiers.Shift);
    Assert.That(box.SelectionStart, Is.EqualTo(0));
  }

  [Test]
  public void A_multi_line_selection_turns_on_in_selection_when_the_bar_opens() {
    var box = Create();
    box.Text = "foo\nfoo\nfoo";
    box.Select(4, 7);

    box.ShowFindBar(replace: true);
    box.FindText = "foo";
    box.ReplaceText = "x";
    var result = box.ReplaceAll(box.FindBarOptions, box.ReplaceText);

    Assert.Multiple(() => {
      Assert.That(box.FindBarOptions.InSelection, Is.True);
      Assert.That(result.Matches, Has.Count.EqualTo(2));
      Assert.That(box.Text, Is.EqualTo("foo\nx\nx"));
    });
  }

  [Test]
  public void Highlights_follow_an_edit_and_refresh_after_the_delay() {
    var box = Create(out var canvas, out var backend);
    box.Text = "foo\nfoo";
    box.ShowFindBar();
    box.FindText = "foo";
    box.Select(7, 0);
    box.Focus();

    canvas.RaiseKeyPress(' ');
    canvas.RaiseKeyPress('f');
    canvas.RaiseKeyPress('o');
    canvas.RaiseKeyPress('o');
    backend.Timers.Last(t => t.IsRunning && t.StartedIntervals.LastOrDefault() == 250).FireTick();

    Assert.That(box.FindBarResult.Matches, Has.Count.EqualTo(3));
  }

  [Test]
  public void Clicking_the_match_case_toggle_searches_again() {
    var box = Create(out var canvas, out _);
    box.Text = "Foo foo";
    box.ShowFindBar();
    box.FindText = "foo";
    Assert.That(box.FindBarResult.Matches, Has.Count.EqualTo(2));

    // The bar sits at the top-right: close, next, previous, count, then the four toggles from the right.
    var button = 22;
    var right = 600 - 1 - 4;
    var matchCaseX = right - (3 * (button + 1)) - (76 + 1) - (4 * (button + 1)) + (button / 2);
    canvas.RaiseMouseDown(matchCaseX, 1 + 2 + 2 + (button / 2));

    Assert.Multiple(() => {
      Assert.That(box.FindBarOptions.MatchCase, Is.True);
      Assert.That(box.FindBarResult.Matches, Has.Count.EqualTo(1));
    });
  }
}
