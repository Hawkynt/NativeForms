using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A <see cref="CodeTextBox"/> edits multi-line text with a line-number gutter and a delegate
/// tokenizer: typing inserts at the caret, Enter splits with auto-indent, Backspace merges, Tab inserts
/// spaces, and a tokenizer colours keyword / string / comment spans.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxTests {
  private static CodeTextBox Create(out HeadlessCanvasPeer canvas) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 200) };
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  [Test]
  public void Text_round_trips_through_lines() {
    var box = Create(out _);
    box.Text = "alpha\nbeta\ngamma";

    Assert.Multiple(() => {
      Assert.That(box.Lines.Count, Is.EqualTo(3));
      Assert.That(box.Lines[1], Is.EqualTo("beta"));
      Assert.That(box.Text, Is.EqualTo("alpha\nbeta\ngamma"));
    });
  }

  [Test]
  public void Typing_inserts_characters_at_the_caret() {
    var box = Create(out var canvas);

    canvas.RaiseKeyPress('h');
    canvas.RaiseKeyPress('i');

    Assert.Multiple(() => {
      Assert.That(box.Lines[0], Is.EqualTo("hi"));
      Assert.That(box.CaretColumn, Is.EqualTo(2));
    });
  }

  [Test]
  public void Enter_splits_the_line_and_copies_the_indent() {
    var box = Create(out var canvas);
    box.Text = "  foo";
    canvas.RaiseKeyDown(Keys.End);

    canvas.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(box.Lines.Count, Is.EqualTo(2));
      Assert.That(box.Lines[1], Is.EqualTo("  "), "the new line keeps the two-space indent");
      Assert.That(box.CaretColumn, Is.EqualTo(2));
    });
  }

  [Test]
  public void Backspace_at_the_start_of_a_line_merges_it_upward() {
    var box = Create(out var canvas);
    box.Text = "ab\ncd";
    canvas.RaiseKeyDown(Keys.Down);
    canvas.RaiseKeyDown(Keys.Home);

    canvas.RaiseKeyDown(Keys.Back);

    Assert.Multiple(() => {
      Assert.That(box.Lines.Count, Is.EqualTo(1));
      Assert.That(box.Lines[0], Is.EqualTo("abcd"));
      Assert.That(box.CaretColumn, Is.EqualTo(2));
    });
  }

  [Test]
  public void Tab_inserts_spaces_to_the_tab_width() {
    var box = Create(out var canvas);
    box.TabWidth = 4;

    canvas.RaiseKeyDown(Keys.Tab);

    Assert.That(box.Lines[0], Is.EqualTo("    "));
  }

  [Test]
  public void Shift_selection_then_typing_replaces_the_selection() {
    var box = Create(out var canvas);
    box.Text = "hello";
    canvas.RaiseKeyDown(Keys.Home);
    canvas.RaiseKeyDown(Keys.Right, KeyModifiers.Shift);
    canvas.RaiseKeyDown(Keys.Right, KeyModifiers.Shift); // selects "he"

    canvas.RaiseKeyPress('X');

    Assert.That(box.Lines[0], Is.EqualTo("Xllo"));
  }

  [Test]
  public void The_tokenizer_colours_a_keyword_span() {
    var box = Create(out var canvas);
    box.Text = "int x";
    box.Tokenizer = line => line.StartsWith("int", StringComparison.Ordinal)
        ? new[] { new CodeToken(0, 3, CodeTokenKind.Keyword) }
        : (IReadOnlyList<CodeToken>)System.Array.Empty<CodeToken>();

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Exists(o => o.Contains("\"int\"") && o.Contains("#FF0000FF")), Is.True,
        "the keyword span is drawn in the keyword colour");
  }

  private static CodeTextBox CreateWithBackend(out HeadlessBackend backend, out HeadlessCanvasPeer canvas) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 200) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().First();
    return box;
  }

  [Test]
  public void Ctrl_Space_opens_the_completion_list() {
    var box = CreateWithBackend(out _, out var canvas);
    box.CompletionProvider = _ => new[] { "foo", "bar" };

    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(box.CompletionShownForTest, Is.True);
      Assert.That(box.CompletionsForTest, Is.EqualTo(new[] { "foo", "bar" }));
    });
  }

  [Test]
  public void Typing_an_identifier_opens_completion_and_Enter_accepts_it() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.CompletionProvider = p => new[] { "Console", "Convert" }
        .Where(s => s.StartsWith(p, StringComparison.OrdinalIgnoreCase)).ToArray();

    canvas.RaiseKeyPress('C'); // auto-opens
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Last();
    popup.RaiseKeyDown(Keys.Enter); // accept the first candidate

    Assert.Multiple(() => {
      Assert.That(box.Lines[0], Is.EqualTo("Console"));
      Assert.That(box.CompletionShownForTest, Is.False);
    });
  }

  [Test]
  public void Clicking_a_completion_row_inserts_that_candidate() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.CompletionProvider = _ => new[] { "alpha", "beta" };

    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Last();
    popup.RaiseMouseDown(5, 20); // second row (16-px lines) → "beta"

    Assert.That(box.Lines[0], Is.EqualTo("beta"));
  }

  [Test]
  public void The_gutter_shows_line_numbers() {
    var box = Create(out var canvas);
    box.Text = "one\ntwo";

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations.Exists(o => o.Contains("\"1\"")), Is.True);
      Assert.That(g.Operations.Exists(o => o.Contains("\"2\"")), Is.True);
    });
  }

  // --- Caret and selection from code (#51) ------------------------------------------------------

  [Test]
  public void Select_within_a_line_exposes_start_length_and_text() {
    var box = Create(out _);
    box.Text = "hello\nworld";

    box.Select(2, 3);

    Assert.Multiple(() => {
      Assert.That(box.SelectionStart, Is.EqualTo(2));
      Assert.That(box.SelectionLength, Is.EqualTo(3));
      Assert.That(box.SelectedText, Is.EqualTo("llo"));
      Assert.That(box.CaretLine, Is.EqualTo(0));
      Assert.That(box.CaretColumn, Is.EqualTo(5), "the caret sits at the selection's end");
    });
  }

  [Test]
  public void Select_across_a_line_break_counts_the_newline_as_one_character() {
    var box = Create(out _);
    box.Text = "hello\nworld";

    box.Select(3, 4);

    Assert.Multiple(() => {
      Assert.That(box.SelectedText, Is.EqualTo("lo\nw"));
      Assert.That(box.CaretLine, Is.EqualTo(1));
      Assert.That(box.CaretColumn, Is.EqualTo(1));
    });
  }

  [TestCase(-5, 2, 0, 2)]
  [TestCase(0, 999, 0, 11)]
  [TestCase(11, 0, 11, 0)]
  [TestCase(50, 3, 11, 0)]
  [TestCase(4, -3, 4, 0)]
  public void Select_clamps_out_of_range_arguments(int start, int length, int expectedStart, int expectedLength) {
    var box = Create(out _);
    box.Text = "hello\nworld";

    box.Select(start, length);

    Assert.Multiple(() => {
      Assert.That(box.SelectionStart, Is.EqualTo(expectedStart));
      Assert.That(box.SelectionLength, Is.EqualTo(expectedLength));
    });
  }

  [Test]
  public void A_backward_keyboard_selection_reports_its_lower_end_as_the_start() {
    var box = Create(out var canvas);
    box.Text = "hello";
    canvas.RaiseKeyDown(Keys.End);
    canvas.RaiseKeyDown(Keys.Left, KeyModifiers.Shift);
    canvas.RaiseKeyDown(Keys.Left, KeyModifiers.Shift);

    Assert.Multiple(() => {
      Assert.That(box.SelectionStart, Is.EqualTo(3));
      Assert.That(box.SelectionLength, Is.EqualTo(2));
      Assert.That(box.SelectedText, Is.EqualTo("lo"));
      Assert.That(box.CaretColumn, Is.EqualTo(3), "the caret stays at the moving end");
    });
  }

  [Test]
  public void SelectionStart_setter_keeps_the_length_and_SelectionLength_setter_keeps_the_start() {
    var box = Create(out _);
    box.Text = "abcdefgh";
    box.Select(1, 2);

    box.SelectionStart = 4;
    var afterStart = (box.SelectionStart, box.SelectionLength);
    box.SelectionLength = 3;

    Assert.Multiple(() => {
      Assert.That(afterStart, Is.EqualTo((4, 2)));
      Assert.That(box.SelectedText, Is.EqualTo("efg"));
    });
  }

  [Test]
  public void Assigning_SelectedText_replaces_the_selection_and_raises_TextChanged() {
    var box = Create(out _);
    box.Text = "select * from t";
    var raised = 0;
    box.TextChanged += (_, _) => raised++;
    box.Select(7, 1);

    box.SelectedText = "a,\nb";

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("select a,\nb from t"));
      Assert.That(box.SelectionLength, Is.EqualTo(0));
      Assert.That(box.SelectionStart, Is.EqualTo(11), "the caret lands after the inserted text");
      Assert.That((box.CaretLine, box.CaretColumn), Is.EqualTo((1, 1)));
      Assert.That(raised, Is.EqualTo(1));
    });
  }

  [Test]
  public void Assigning_SelectedText_without_a_selection_inserts_at_the_caret() {
    var box = Create(out _);
    box.Text = "ab";
    box.Select(1, 0);

    Assert.That(box.SelectedText, Is.Empty);
    box.SelectedText = "XY";

    Assert.That(box.Text, Is.EqualTo("aXYb"));
  }

  [Test]
  public void Assigning_null_SelectedText_deletes_the_selection() {
    var box = Create(out _);
    box.Text = "abcd";
    box.Select(1, 2);

    box.SelectedText = null!;

    Assert.That(box.Text, Is.EqualTo("ad"));
  }

  [Test]
  public void SelectAll_selects_the_whole_document() {
    var box = Create(out _);
    box.Text = "ab\ncd";

    box.SelectAll();

    Assert.Multiple(() => {
      Assert.That(box.SelectionStart, Is.EqualTo(0));
      Assert.That(box.SelectionLength, Is.EqualTo(5));
    });
  }

  [Test]
  public void ScrollToCaret_brings_a_far_caret_line_into_view() {
    var box = Create(out var canvas);
    box.Text = string.Join('\n', Enumerable.Range(1, 50).Select(i => "line" + i));
    box.Select(box.GetFirstCharIndexFromLine(40), 0);

    var before = canvas.RaisePaint();
    box.ScrollToCaret();
    var after = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(before.Operations.Exists(o => o.Contains("\"line41\"")), Is.False, "Select alone does not scroll");
      Assert.That(after.Operations.Exists(o => o.Contains("\"line41\"")), Is.True);
    });
  }

  [TestCase(0, 0)]
  [TestCase(1, 6)]
  [TestCase(2, 12)]
  [TestCase(3, -1)]
  [TestCase(-1, -1)]
  public void GetFirstCharIndexFromLine_maps_lines_to_offsets(int line, int expected) {
    var box = Create(out _);
    box.Text = "hello\nworld\n";

    Assert.That(box.GetFirstCharIndexFromLine(line), Is.EqualTo(expected));
  }

  [TestCase(0, 0)]
  [TestCase(5, 0)]
  [TestCase(6, 1)]
  [TestCase(11, 1)]
  [TestCase(-3, 0)]
  [TestCase(999, 1)]
  public void GetLineFromCharIndex_maps_offsets_to_lines_and_clamps(int index, int expected) {
    var box = Create(out _);
    box.Text = "hello\nworld";

    Assert.That(box.GetLineFromCharIndex(index), Is.EqualTo(expected));
  }

  // --- Caret position (#51) --------------------------------------------------------------------
  // Headless metrics: 7 px per character, 16 px lines; a two-digit gutter is 2*7 + 2*6 = 26 px and
  // text starts 4 px after it, at x = 30.

  [TestCase(0, 30, 0)]
  [TestCase(2, 44, 0)]
  [TestCase(5, 65, 0)]
  [TestCase(6, 30, 16)]
  [TestCase(8, 44, 16)]
  [TestCase(999, 65, 16)]
  [TestCase(-4, 30, 0)]
  public void GetPositionFromCharIndex_maps_an_offset_to_client_pixels(int index, int x, int y) {
    var box = Create(out _);
    box.Text = "hello\nworld";

    Assert.That(box.GetPositionFromCharIndex(index), Is.EqualTo(new Point(x, y)));
  }

  [Test]
  public void GetPositionFromCharIndex_follows_the_gutter_and_the_scroll() {
    var box = Create(out _);
    box.ShowLineNumbers = false;
    box.Text = string.Join('\n', Enumerable.Range(1, 50).Select(i => "line" + i));
    box.Select(box.GetFirstCharIndexFromLine(40), 0);
    box.ScrollToCaret(); // 12 visible lines → top line is 29

    Assert.Multiple(() => {
      Assert.That(box.GetPositionFromCharIndex(box.GetFirstCharIndexFromLine(40)), Is.EqualTo(new Point(4, 11 * 16)));
      Assert.That(box.GetPositionFromCharIndex(0).Y, Is.EqualTo(-29 * 16), "lines above the view lie above the client area");
    });
  }

  [Test]
  public void CaretBounds_is_a_line_high_sliver_at_the_caret() {
    var box = Create(out _);
    box.Text = "abc\ndef";
    box.Select(5, 2); // caret at line 1, column 3

    Assert.That(box.CaretBounds, Is.EqualTo(new Rectangle(51, 16, 1, 16)));
  }

  // --- Clipboard (#51) -------------------------------------------------------------------------

  [Test]
  public void Copy_puts_the_selection_on_the_clipboard_and_leaves_the_text() {
    var box = CreateWithBackend(out var backend, out _);
    box.Text = "hello\nworld";
    box.Select(3, 4);

    box.Copy();

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { "lo\nw" }));
      Assert.That(box.Text, Is.EqualTo("hello\nworld"));
    });
  }

  [Test]
  public void Copy_and_Cut_without_a_selection_do_nothing() {
    var box = CreateWithBackend(out var backend, out _);
    box.Text = "abc";
    var raised = 0;
    box.TextChanged += (_, _) => raised++;

    box.Copy();
    box.Cut();

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.Empty);
      Assert.That(box.Text, Is.EqualTo("abc"));
      Assert.That(raised, Is.Zero);
    });
  }

  [Test]
  public void Cut_moves_the_selection_to_the_clipboard() {
    var box = CreateWithBackend(out var backend, out _);
    box.Text = "abcdef";
    box.Select(1, 3);

    box.Cut();

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { "bcd" }));
      Assert.That(box.Text, Is.EqualTo("aef"));
      Assert.That(box.SelectionStart, Is.EqualTo(1));
    });
  }

  [Test]
  public void Paste_replaces_the_selection_with_normalized_clipboard_text() {
    var box = CreateWithBackend(out var backend, out _);
    box.Text = "abcdef";
    box.Select(2, 2);
    backend.ClipboardText = "X\r\nY";

    box.Paste();

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("abX\nYef"));
      Assert.That((box.CaretLine, box.CaretColumn), Is.EqualTo((1, 1)));
    });
  }

  [TestCase(null)]
  [TestCase("")]
  public void Paste_with_no_clipboard_text_changes_nothing(string? clipboard) {
    var box = CreateWithBackend(out var backend, out _);
    box.Text = "abc";
    box.Select(0, 2);
    backend.ClipboardText = clipboard;
    var raised = 0;
    box.TextChanged += (_, _) => raised++;

    box.Paste();

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("abc"));
      Assert.That(raised, Is.Zero);
    });
  }

  [TestCase(Keys.C, KeyModifiers.Control, "bc", "abcd")]
  [TestCase(Keys.Insert, KeyModifiers.Control, "bc", "abcd")]
  [TestCase(Keys.X, KeyModifiers.Control, "bc", "ad")]
  [TestCase(Keys.Delete, KeyModifiers.Shift, "bc", "ad")]
  public void Copy_and_cut_shortcuts_reach_the_clipboard(Keys key, KeyModifiers modifiers, string clipboard, string text) {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.Text = "abcd";
    box.Select(1, 2);

    canvas.RaiseKeyDown(key, modifiers);

    Assert.Multiple(() => {
      Assert.That(backend.ClipboardTexts, Is.EqualTo(new[] { clipboard }));
      Assert.That(box.Text, Is.EqualTo(text));
    });
  }

  [TestCase(Keys.V, KeyModifiers.Control)]
  [TestCase(Keys.Insert, KeyModifiers.Shift)]
  public void Paste_shortcuts_insert_the_clipboard(Keys key, KeyModifiers modifiers) {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.Text = "ad";
    box.Select(1, 0);
    backend.ClipboardText = "bc";

    canvas.RaiseKeyDown(key, modifiers);

    Assert.That(box.Text, Is.EqualTo("abcd"));
  }

  // --- Undo / redo (#51) -----------------------------------------------------------------------

  private static void Type(HeadlessCanvasPeer canvas, string text) {
    foreach (var c in text)
      canvas.RaiseKeyPress(c);
  }

  [Test]
  public void A_fresh_editor_has_nothing_to_undo_or_redo_and_both_are_no_ops() {
    var box = Create(out _);
    box.Text = "abc";
    var raised = 0;
    box.TextChanged += (_, _) => raised++;

    box.Undo();
    box.Redo();

    Assert.Multiple(() => {
      Assert.That(box.CanUndo, Is.False);
      Assert.That(box.CanRedo, Is.False);
      Assert.That(box.Text, Is.EqualTo("abc"));
      Assert.That(raised, Is.Zero);
    });
  }

  [Test]
  public void Consecutive_typing_undoes_as_one_step_and_redoes_with_the_caret_after_it() {
    var box = Create(out var canvas);
    Type(canvas, "abc");

    box.Undo();
    var afterUndo = (box.Text, box.CanUndo, box.CanRedo);
    box.Redo();

    Assert.Multiple(() => {
      Assert.That(afterUndo, Is.EqualTo((string.Empty, false, true)));
      Assert.That(box.Text, Is.EqualTo("abc"));
      Assert.That(box.CaretColumn, Is.EqualTo(3));
      Assert.That(box.CanRedo, Is.False);
    });
  }

  [Test]
  public void Moving_the_caret_ends_a_typing_step() {
    var box = Create(out var canvas);
    Type(canvas, "ab");
    canvas.RaiseKeyDown(Keys.Left);
    Type(canvas, "X");

    box.Undo();

    Assert.That(box.Text, Is.EqualTo("ab"));
  }

  [Test]
  public void Enter_and_Backspace_are_steps_of_their_own() {
    var box = Create(out var canvas);
    Type(canvas, "ab");
    canvas.RaiseKeyDown(Keys.Enter);
    canvas.RaiseKeyDown(Keys.Back);
    canvas.RaiseKeyDown(Keys.Back);

    box.Undo();
    var one = box.Text;
    box.Undo();
    var two = box.Text;
    box.Undo();

    Assert.Multiple(() => {
      Assert.That(one, Is.EqualTo("ab"));
      Assert.That(two, Is.EqualTo("ab\n"));
      Assert.That(box.Text, Is.EqualTo("ab"));
    });
  }

  [Test]
  public void Undo_restores_deleted_text_and_the_selection_it_had() {
    var box = Create(out var canvas);
    box.Text = "hello\nworld";
    box.Select(3, 4);
    canvas.RaiseKeyDown(Keys.Delete);

    box.Undo();

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("hello\nworld"));
      Assert.That(box.SelectionStart, Is.EqualTo(3));
      Assert.That(box.SelectionLength, Is.EqualTo(4));
    });
  }

  [Test]
  public void Typing_over_a_selection_undoes_in_one_step() {
    var box = Create(out var canvas);
    box.Text = "select * from t";
    box.Select(7, 1);
    Type(canvas, "id");

    box.Undo();

    Assert.That(box.Text, Is.EqualTo("select * from t"));
  }

  [Test]
  public void Paste_SelectedText_and_an_accepted_completion_are_undoable() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.Text = "x";
    box.Select(1, 0);
    backend.ClipboardText = "1\n2";
    box.Paste();
    box.SelectedText = " Z";
    box.CompletionProvider = _ => new[] { "Zeta" };
    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);
    backend.Created.OfType<HeadlessPopupPeer>().Last().RaiseKeyDown(Keys.Enter);

    var texts = new List<string> { box.Text };
    for (var i = 0; i < 3; ++i) {
      box.Undo();
      texts.Add(box.Text);
    }

    Assert.That(texts, Is.EqualTo(new[] { "x1\n2 Zeta", "x1\n2 Z", "x1\n2", "x" }));
  }

  [Test]
  public void A_new_edit_after_undo_discards_the_redo_history() {
    var box = Create(out var canvas);
    Type(canvas, "a");
    canvas.RaiseKeyDown(Keys.Enter);
    box.Undo();

    Type(canvas, "b");

    Assert.Multiple(() => {
      Assert.That(box.CanRedo, Is.False);
      Assert.That(box.Text, Is.EqualTo("ab"));
    });
  }

  [Test]
  public void Setting_Text_and_ClearUndo_drop_the_history() {
    var box = Create(out var canvas);
    Type(canvas, "a");
    box.Text = "fresh";
    var afterText = box.CanUndo;
    Type(canvas, "b");

    box.ClearUndo();

    Assert.Multiple(() => {
      Assert.That(afterText, Is.False);
      Assert.That(box.CanUndo, Is.False);
    });
  }

  [Test]
  public void Undo_and_redo_raise_TextChanged() {
    var box = Create(out var canvas);
    Type(canvas, "a");
    var raised = 0;
    box.TextChanged += (_, _) => raised++;

    box.Undo();
    box.Redo();

    Assert.That(raised, Is.EqualTo(2));
  }

  [TestCase(Keys.Y, KeyModifiers.Control)]
  [TestCase(Keys.Z, KeyModifiers.Control | KeyModifiers.Shift)]
  public void Ctrl_Z_undoes_and_the_redo_shortcuts_redo(Keys redoKey, KeyModifiers redoModifiers) {
    var box = Create(out var canvas);
    Type(canvas, "ab");

    canvas.RaiseKeyDown(Keys.Z, KeyModifiers.Control);
    var undone = box.Text;
    canvas.RaiseKeyDown(redoKey, redoModifiers);

    Assert.Multiple(() => {
      Assert.That(undone, Is.Empty);
      Assert.That(box.Text, Is.EqualTo("ab"));
    });
  }

  // --- Stateful tokenizer (#51) ----------------------------------------------------------------

  private const string _CommentColor = "#FF008000";

  /// <summary>A block-comment tokenizer: state 1 means "inside /* … */" entering the line.</summary>
  private static (IReadOnlyList<CodeToken> Tokens, int EndState) BlockComments(string line, int state, ref int calls) {
    ++calls;
    var tokens = new List<CodeToken>();
    var i = 0;
    while (i < line.Length) {
      if (state == 1) {
        var close = line.IndexOf("*/", i, StringComparison.Ordinal);
        var end = close < 0 ? line.Length : close + 2;
        tokens.Add(new(i, end - i, CodeTokenKind.Comment));
        i = end;
        if (close >= 0)
          state = 0;
      } else {
        var open = line.IndexOf("/*", i, StringComparison.Ordinal);
        if (open < 0)
          break;

        i = open;
        state = 1;
      }
    }

    return (tokens, state);
  }

  private static bool DrawnIn(RecordingGraphics g, string text, string color)
      => g.Operations.Exists(o => o.Contains("\"" + text + "\"") && o.Contains(color));

  [Test]
  public void A_block_comment_opened_on_one_line_colours_the_next() {
    var box = Create(out var canvas);
    var calls = 0;
    box.StatefulTokenizer = (line, state) => BlockComments(line, state, ref calls);
    box.Text = "a /* x\nstill\n*/ b";

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(DrawnIn(g, "still", _CommentColor), Is.True);
      Assert.That(DrawnIn(g, " b", _CommentColor), Is.False, "the comment closes on line three");
    });
  }

  [Test]
  public void Editing_an_earlier_line_recomputes_the_state_below_it() {
    var box = Create(out var canvas);
    var calls = 0;
    box.StatefulTokenizer = (line, state) => BlockComments(line, state, ref calls);
    box.Text = "a /* x\nstill\n*/ b";
    canvas.RaisePaint();

    box.Select(2, 2);
    box.SelectedText = string.Empty; // removes "/*"
    var g = canvas.RaisePaint();

    Assert.That(DrawnIn(g, "still", _CommentColor), Is.False);
  }

  [Test]
  public void A_view_scrolled_past_the_comment_start_still_sees_its_state() {
    var box = Create(out var canvas);
    var calls = 0;
    box.StatefulTokenizer = (line, state) => BlockComments(line, state, ref calls);
    box.Text = "/*\n" + string.Join('\n', Enumerable.Range(1, 50).Select(i => "c" + i));
    box.Select(box.GetFirstCharIndexFromLine(45), 0);
    box.ScrollToCaret();

    var g = canvas.RaisePaint();

    Assert.That(DrawnIn(g, "c45", _CommentColor), Is.True);
  }

  [Test]
  public void Repainting_a_scrolled_view_tokenizes_only_the_visible_lines() {
    var box = Create(out var canvas);
    var calls = 0;
    box.StatefulTokenizer = (line, state) => BlockComments(line, state, ref calls);
    box.Text = string.Join('\n', Enumerable.Range(1, 50).Select(i => "c" + i));
    box.Select(box.GetFirstCharIndexFromLine(40), 0);
    box.ScrollToCaret(); // top line 29, lines 29..41 painted
    canvas.RaisePaint();
    calls = 0;

    canvas.RaisePaint();

    Assert.That(calls, Is.EqualTo(13), "the states entering the lines above the view are cached");
  }

  [Test]
  public void The_stateful_tokenizer_wins_over_the_line_tokenizer() {
    var box = Create(out var canvas);
    var calls = 0;
    box.Tokenizer = _ => new[] { new CodeToken(0, 3, CodeTokenKind.Keyword) };
    box.StatefulTokenizer = (line, state) => BlockComments(line, state, ref calls);
    box.Text = "/* x";

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(DrawnIn(g, "/* x", _CommentColor), Is.True);
      Assert.That(g.Operations.Exists(o => o.Contains("#FF0000FF")), Is.False);
    });
  }

  [Test]
  public void Replacing_the_stateful_tokenizer_drops_the_cached_states() {
    var box = Create(out var canvas);
    var calls = 0;
    box.StatefulTokenizer = (line, state) => BlockComments(line, state, ref calls);
    box.Text = "/*\nx";
    canvas.RaisePaint();

    // Colours a line entered in state 1 but never carries state on: only a stale cache could colour "x".
    box.StatefulTokenizer = (line, state) => (state == 1 ? new[] { new CodeToken(0, line.Length, CodeTokenKind.Comment) } : Array.Empty<CodeToken>(), 0);
    var g = canvas.RaisePaint();

    Assert.That(DrawnIn(g, "x", _CommentColor), Is.False);
  }

  // --- Token colours (#51) ---------------------------------------------------------------------

  [Test]
  public void A_token_with_an_explicit_colour_is_drawn_in_it() {
    var box = Create(out var canvas);
    box.Text = "@param";
    box.Tokenizer = _ => new[] { new CodeToken(0, 6, Color.FromArgb(0xFF, 0x12, 0x34, 0x56)) };

    var g = canvas.RaisePaint();

    Assert.That(DrawnIn(g, "@param", "#FF123456"), Is.True);
  }

  [Test]
  public void An_empty_explicit_colour_falls_back_to_the_foreground() {
    var box = Create(out var canvas);
    box.ForeColor = Color.FromArgb(0xFF, 0x01, 0x02, 0x03);
    box.Text = "x";
    box.Tokenizer = _ => new[] { new CodeToken(0, 1, Color.Empty) };

    var g = canvas.RaisePaint();

    Assert.That(DrawnIn(g, "x", "#FF010203"), Is.True);
  }

  [Test]
  public void Token_constructors_expose_kind_and_colour() {
    var byKind = new CodeToken(1, 2, CodeTokenKind.Keyword);
    var byColor = new CodeToken(3, 4, Color.FromArgb(0xFF, 1, 2, 3));

    Assert.Multiple(() => {
      Assert.That((byKind.Start, byKind.Length, byKind.Kind, byKind.Color.IsEmpty), Is.EqualTo((1, 2, CodeTokenKind.Keyword, true)));
      Assert.That((byColor.Start, byColor.Length, byColor.Kind), Is.EqualTo((3, 4, CodeTokenKind.Plain)));
      Assert.That(byColor.Color.ToArgb(), Is.EqualTo(Color.FromArgb(0xFF, 1, 2, 3).ToArgb()));
      Assert.That(default(CodeToken).Color.IsEmpty, Is.True);
    });
  }

  [Test]
  public void Setting_Text_collapses_the_selection_to_the_start() {
    var box = Create(out _);
    box.Text = "abc";
    box.Select(1, 2);

    box.Text = "xyz";

    Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((0, 0)));
  }

  // ---- Rich completion items ----

  private static HeadlessPopupPeer OpenCompletion(HeadlessBackend backend, HeadlessCanvasPeer canvas) {
    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);
    return backend.Created.OfType<HeadlessPopupPeer>().Last();
  }

  [Test]
  public void A_string_converts_to_a_plain_text_item() {
    CodeCompletionItem item = "select";

    Assert.Multiple(() => {
      Assert.That(item.Text, Is.EqualTo("select"));
      Assert.That(item.Kind, Is.EqualTo(CodeCompletionKind.Text));
      Assert.That(item.Detail, Is.Null);
      Assert.That(item.Documentation, Is.Null);
      Assert.That(item.InsertText, Is.Null);
      Assert.That(item.Image, Is.Null);
      Assert.That(item.ToString(), Is.EqualTo("select"));
    });
  }

  [Test]
  public void An_item_without_text_is_refused()
      => Assert.That(() => new CodeCompletionItem(null!, CodeCompletionKind.Method), Throws.ArgumentNullException);

  [Test]
  public void Plain_provider_strings_become_text_items() {
    var box = CreateWithBackend(out _, out var canvas);
    box.CompletionProvider = _ => new[] { "foo", "bar" };

    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(box.CompletionItemsForTest.Select(i => i.Text), Is.EqualTo(new[] { "foo", "bar" }));
      Assert.That(box.CompletionItemsForTest.Select(i => i.Kind), Is.All.EqualTo(CodeCompletionKind.Text));
    });
  }

  [Test]
  public void The_rich_provider_wins_over_the_plain_one() {
    var box = CreateWithBackend(out _, out var canvas);
    box.CompletionProvider = _ => new[] { "plain" };
    box.RichCompletionProvider = _ => new[] { new CodeCompletionItem("Rich", CodeCompletionKind.Class) };

    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);

    Assert.That(box.CompletionsForTest, Is.EqualTo(new[] { "Rich" }));
  }

  [Test]
  public void The_rich_provider_alone_opens_on_typing_and_keeps_kinds() {
    var box = CreateWithBackend(out _, out var canvas);
    box.RichCompletionProvider = p => new CodeCompletionItem[] {
      new("Count", CodeCompletionKind.Property),
      new("CopyTo", CodeCompletionKind.Method),
    }.Where(i => i.Text.StartsWith(p, StringComparison.Ordinal)).ToArray();

    canvas.RaiseKeyPress('C');

    Assert.Multiple(() => {
      Assert.That(box.CompletionShownForTest, Is.True);
      Assert.That(box.CompletionItemsForTest.Select(i => i.Kind), Is.EqualTo(new[] { CodeCompletionKind.Property, CodeCompletionKind.Method }));
    });
  }

  [Test]
  public void Null_lists_and_null_entries_are_skipped() {
    var box = CreateWithBackend(out _, out var canvas);
    box.RichCompletionProvider = _ => new CodeCompletionItem[] { null!, "kept", null! };

    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);
    Assert.That(box.CompletionsForTest, Is.EqualTo(new[] { "kept" }));

    box.RichCompletionProvider = _ => null!;
    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);
    Assert.That(box.CompletionShownForTest, Is.False, "a null list closes the drop-down like an empty one");
  }

  [Test]
  public void Accepting_an_item_commits_its_insert_text() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.Text = "Wr";
    box.Select(2, 0);
    box.RichCompletionProvider = _ => new[] {
      new CodeCompletionItem("WriteLine", CodeCompletionKind.Method) { InsertText = "WriteLine()" },
    };

    OpenCompletion(backend, canvas).RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("WriteLine()"));
      Assert.That(box.CaretColumn, Is.EqualTo(11));
    });
  }

  [Test]
  public void Insert_text_may_span_lines_and_is_normalized() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = _ => new[] {
      new CodeCompletionItem("if", CodeCompletionKind.Snippet) { InsertText = "if (x)\r\n{\r\n}" },
    };

    OpenCompletion(backend, canvas).RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That(box.Lines, Is.EqualTo(new[] { "if (x)", "{", "}" }));
      Assert.That((box.CaretLine, box.CaretColumn), Is.EqualTo((2, 1)));
    });
  }

  [Test]
  public void Without_insert_text_the_item_text_is_committed() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = _ => new[] { new CodeCompletionItem("Length", CodeCompletionKind.Property) { Detail = "int" } };

    OpenCompletion(backend, canvas).RaiseKeyDown(Keys.Tab);

    Assert.That(box.Text, Is.EqualTo("Length"));
  }

  [Test]
  public void Popup_width_follows_the_widest_text_plus_detail() {
    var box = CreateWithBackend(out var backend, out var canvas);
    // 7-px characters: "Substring" 63 + gap 16 + "string Substring(int)" 147 = 226, + glyph cell 16 + 2 after it + 2 * 4 pad = 252.
    box.RichCompletionProvider = _ => new[] {
      new CodeCompletionItem("Substring", CodeCompletionKind.Method) { Detail = "string Substring(int)" },
      new CodeCompletionItem("Length", CodeCompletionKind.Property),
    };

    var popup = OpenCompletion(backend, canvas);

    Assert.That(popup.ShowCalls.Last().Size, Is.EqualTo(new Size(252, 2 * 16)));
  }

  [Test]
  public void A_plain_list_has_no_glyph_column_and_a_narrow_list_gets_the_minimum_width() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.CompletionProvider = _ => new[] { "ab", "abc" };

    var popup = OpenCompletion(backend, canvas);
    var g = popup.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(popup.ShowCalls.Last().Size, Is.EqualTo(new Size(120, 32)));
      Assert.That(g.TextRects.Single(t => t.Text == "ab").Bounds.X, Is.EqualTo(4), "no glyph cell in front of plain text");
    });
  }

  [Test]
  public void A_very_long_item_clamps_to_the_maximum_width_and_is_ellipsized() {
    var box = CreateWithBackend(out var backend, out var canvas);
    var huge = new string('x', 500);
    box.RichCompletionProvider = _ => new[] { new CodeCompletionItem(huge, CodeCompletionKind.Field) { Detail = "very long detail" } };

    var popup = OpenCompletion(backend, canvas);
    var g = popup.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(popup.ShowCalls.Last().Size.Width, Is.EqualTo(480));
      Assert.That(g.TextRects.Any(t => t.Text.StartsWith("xxx", StringComparison.Ordinal) && t.Text.EndsWith('…') && t.Bounds.Right <= 476), Is.True,
          "the text is ellipsized inside the popup");
      Assert.That(g.TextRects.Any(t => t.Text.Contains("detail", StringComparison.Ordinal)), Is.False, "no room is left for the detail");
    });
  }

  [Test]
  public void An_empty_list_measures_the_minimum_width_and_shows_nothing() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = _ => System.Array.Empty<CodeCompletionItem>();

    canvas.RaiseKeyDown(Keys.Space, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(box.CompletionShownForTest, Is.False);
      Assert.That(backend.Created.OfType<HeadlessPopupPeer>(), Is.Empty);
      Assert.That(box.LayoutCompletion(), Is.EqualTo(new Size(120, 0)));
    });
  }

  [Test]
  public void Popup_geometry_scales_with_the_dpi() {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 200) };
    var backend = new HeadlessBackend { DpiScale = 2.0, ScalesText = true };
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().First();
    box.RichCompletionProvider = _ => new[] { new CodeCompletionItem(new string('x', 500), CodeCompletionKind.Field), "a" };

    var popup = OpenCompletion(backend, canvas);

    Assert.That(popup.ShowCalls.Last().Size, Is.EqualTo(new Size(960, 2 * 32)), "maximum width and row height both double");
  }

  [Test]
  public void Refiltering_an_open_list_resizes_it_in_place() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = p => new CodeCompletionItem[] {
      new("alpha", CodeCompletionKind.Variable) { Detail = new string('d', 40) },
      new("alphabet", CodeCompletionKind.Variable),
      new("alps", CodeCompletionKind.Variable),
    }.Where(i => i.Text.StartsWith(p, StringComparison.Ordinal)).ToArray();

    canvas.RaiseKeyPress('a');
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Last();
    var opened = popup.ShowCalls.Last().Size;
    popup.RaiseKeyPress('l');
    popup.RaiseKeyPress('p');
    popup.RaiseKeyPress('s');

    Assert.Multiple(() => {
      Assert.That(popup.ShowCalls, Has.Count.EqualTo(1), "refiltering does not reopen the popup");
      Assert.That(popup.ResizeCalls.Last(), Is.EqualTo(new Size(120, 16)));
      Assert.That(popup.ResizeCalls.Last().Width, Is.LessThan(opened.Width));
    });
  }

  [Test]
  public void Rich_rows_draw_a_glyph_and_the_detail_right_aligned() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = _ => new[] { new CodeCompletionItem("Run", CodeCompletionKind.Method) { Detail = "void Run()" } };

    var g = OpenCompletion(backend, canvas).RaisePaint();
    var text = g.TextRects.Single(t => t.Text == "Run").Bounds;
    var detail = g.TextRects.Single(t => t.Text == "void Run()").Bounds;

    Assert.Multiple(() => {
      Assert.That(text.X, Is.EqualTo(4 + 16 + 2), "the text starts after the glyph cell and its gap");
      // 4 pad + 16 glyph + 2 + "Run" 21 + 16 gap + "void Run()" 70 + 4 pad = 133 px wide.
      Assert.That(detail.Right, Is.EqualTo(133 - 4), "the detail ends at the right padding");
      Assert.That(g.Operations.Any(o => o.StartsWith("fill " + Hex(DefaultTheme.Instance.SelectionText), StringComparison.Ordinal)), Is.True,
          "the selected row's diamond is filled in the selection text colour");
    });
  }

  [TestCaseSource(nameof(AllKinds))]
  public void Every_kind_paints_a_glyph_inside_its_cell(CodeCompletionKind kind) {
    var cell = new Rectangle(4, 16, 16, 16);
    var g = new RecordingGraphics { Surface = cell };

    CompletionGlyphs.Paint(g, DefaultTheme.Instance, kind, cell, selected: false);

    Assert.Multiple(() => {
      Assert.That(g.Operations, Is.Not.Empty);
      Assert.That(g.OutOfBoundsOperations, Is.Empty, "nothing is painted outside the cell");
    });
  }

  private static IEnumerable<CodeCompletionKind> AllKinds() => System.Enum.GetValues<CodeCompletionKind>();

  [Test]
  public void The_selected_row_draws_its_glyph_in_the_selection_text_colour() {
    var theme = DefaultTheme.Instance;
    var g = new RecordingGraphics { Surface = new Rectangle(0, 0, 100, 100) };

    CompletionGlyphs.Paint(g, theme, CodeCompletionKind.Class, new Rectangle(0, 0, 16, 16), selected: true);

    Assert.That(g.Operations.TrueForAll(o => o.Contains(Hex(theme.SelectionText), StringComparison.Ordinal)), Is.True);
  }

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  [Test]
  public void Kinds_map_to_distinct_glyph_colours_by_group() {
    var theme = DefaultTheme.Instance;

    Assert.Multiple(() => {
      Assert.That(CompletionGlyphs.ColorFor(CodeCompletionKind.Field, theme), Is.EqualTo(theme.Accent));
      Assert.That(CompletionGlyphs.ColorFor(CodeCompletionKind.Method, theme), Is.EqualTo(CompletionGlyphs.ColorFor(CodeCompletionKind.Function, theme)));
      Assert.That(CompletionGlyphs.ColorFor(CodeCompletionKind.Method, theme), Is.Not.EqualTo(theme.Accent));
      Assert.That(CompletionGlyphs.ColorFor(CodeCompletionKind.Text, theme), Is.EqualTo(theme.DisabledText));
      Assert.That(CompletionGlyphs.ColorFor(CodeCompletionKind.Keyword, theme), Is.EqualTo(theme.ControlText));
      Assert.That(CompletionGlyphs.ColorFor(CodeCompletionKind.Class, theme), Is.Not.EqualTo(CompletionGlyphs.ColorFor(CodeCompletionKind.Field, theme)));
    });
  }

  [Test]
  public void An_item_image_replaces_the_glyph() {
    var box = CreateWithBackend(out var backend, out var canvas);
    var image = new HeadlessImage(16, 16);
    box.RichCompletionProvider = _ => new[] { new CodeCompletionItem("Table1", CodeCompletionKind.Class) { Image = image } };

    var g = OpenCompletion(backend, canvas).RaisePaint();

    Assert.That(g.DrawnImages, Is.EqualTo(new[] { image }));
  }

  [Test]
  public void Documentation_of_the_selected_item_is_shown_in_a_strip_under_the_list() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = _ => new[] {
      new CodeCompletionItem("Open", CodeCompletionKind.Method) { Documentation = "Opens the connection." },
      new CodeCompletionItem("Close", CodeCompletionKind.Method) { Documentation = "Closes it." },
      new CodeCompletionItem("State", CodeCompletionKind.Property),
    };

    var popup = OpenCompletion(backend, canvas);
    var first = popup.RaisePaint();
    popup.RaiseKeyDown(Keys.Down);
    var second = popup.RaisePaint();
    popup.RaiseKeyDown(Keys.Down);
    var third = popup.RaisePaint();

    Assert.Multiple(() => {
      // 3 rows of 16 px + one 16-px documentation line + 2 * 4 pad + the 1-px separator; minimum width with docs.
      Assert.That(popup.ShowCalls.Last().Size, Is.EqualTo(new Size(240, (3 * 16) + 16 + 8 + 1)));
      Assert.That(first.TextRects.Single(t => t.Text == "Opens the connection.").Bounds.Y, Is.EqualTo((3 * 16) + 1 + 4));
      Assert.That(first.TextRects.Any(t => t.Text == "Closes it."), Is.False);
      Assert.That(second.TextRects.Any(t => t.Text == "Closes it."), Is.True);
      Assert.That(second.TextRects.Any(t => t.Text == "Opens the connection."), Is.False);
      Assert.That(third.TextRects.Any(t => t.Text.Contains('.')), Is.False, "an item without documentation leaves the strip empty");
      Assert.That(popup.ResizeCalls, Is.Empty, "moving the selection never resizes the popup");
    });
  }

  [Test]
  public void Long_documentation_wraps_and_is_capped_with_an_ellipsis() {
    var box = CreateWithBackend(out var backend, out var canvas);
    var words = string.Join(' ', Enumerable.Repeat("word", 100));
    box.RichCompletionProvider = _ => new[] { new CodeCompletionItem("Long", CodeCompletionKind.Function) { Documentation = words } };

    var popup = OpenCompletion(backend, canvas);
    var g = popup.RaisePaint();
    var docLines = g.TextRects.Where(t => t.Text.StartsWith("word", StringComparison.Ordinal)).ToList();

    Assert.Multiple(() => {
      Assert.That(docLines, Has.Count.EqualTo(4));
      Assert.That(docLines[^1].Text, Does.EndWith("…"));
      Assert.That(docLines.TrueForAll(t => t.Bounds.Right <= 240 - 4), Is.True);
      Assert.That(popup.ShowCalls.Last().Size.Height, Is.EqualTo(16 + (4 * 16) + 8 + 1));
    });
  }

  [Test]
  public void A_long_list_shows_eight_rows_and_scrolls_with_the_selection_the_wheel_and_pages() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = _ => [.. Enumerable.Range(0, 30).Select(i => new CodeCompletionItem($"item{i:00}", CodeCompletionKind.Field) { Documentation = $"Doc {i}." })];

    var popup = OpenCompletion(backend, canvas);
    Assert.Multiple(() => {
      Assert.That(box.CompletionsForTest, Has.Count.EqualTo(30), "the whole list is held");
      Assert.That(popup.ShowCalls.Last().Size.Height, Is.EqualTo((8 * 16) + (4 * 16) + 8 + 1), "eight rows and the documentation strip");
    });

    for (var i = 0; i < 9; ++i)
      popup.RaiseKeyDown(Keys.Down);
    var g = popup.RaisePaint();
    Assert.Multiple(() => {
      Assert.That(box.CompletionSelectionForTest, Is.EqualTo(9));
      Assert.That(box.CompletionTopForTest, Is.EqualTo(2), "the selection stays in view");
      Assert.That(g.TextRects.Select(t => t.Text), Has.Member("item09").And.Member("Doc 9.").And.No.Member("item01"));
    });

    popup.RaiseKeyDown(Keys.PageDown);
    Assert.That(box.CompletionSelectionForTest, Is.EqualTo(17));

    popup.RaiseMouseWheel(120);
    Assert.That(box.CompletionTopForTest, Is.EqualTo(7));

    popup.RaiseMouseDown(5, 16 + 4);
    Assert.That(box.Lines[0], Is.EqualTo("item08"), "a click takes the row under it in the scrolled list");
  }

  [Test]
  public void Keyboard_navigation_is_unchanged_for_rich_items() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = _ => new CodeCompletionItem[] {
      new("one", CodeCompletionKind.Keyword), new("two", CodeCompletionKind.Keyword), new("three", CodeCompletionKind.Keyword),
    };

    var popup = OpenCompletion(backend, canvas);
    var start = box.CompletionSelectionForTest;
    popup.RaiseKeyDown(Keys.Up);
    var wrappedUp = box.CompletionSelectionForTest;
    popup.RaiseKeyDown(Keys.Down);
    var wrappedDown = box.CompletionSelectionForTest;
    popup.RaiseKeyDown(Keys.Down);
    popup.RaiseKeyDown(Keys.Escape);
    var closed = !box.CompletionShownForTest;
    popup = OpenCompletion(backend, canvas);
    popup.RaiseKeyDown(Keys.Down);
    popup.RaiseKeyDown(Keys.Enter);

    Assert.Multiple(() => {
      Assert.That((start, wrappedUp, wrappedDown), Is.EqualTo((0, 2, 0)));
      Assert.That(closed, Is.True, "Escape closes the list");
      Assert.That(box.Text, Is.EqualTo("two"), "Escape resets the selection; Down then Enter picks the second row");
    });
  }

  [Test]
  public void Clicking_the_documentation_strip_commits_nothing() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = _ => new[] { new CodeCompletionItem("Open", CodeCompletionKind.Method) { Documentation = "Opens." } };

    var popup = OpenCompletion(backend, canvas);
    popup.RaiseMouseDown(10, 20);

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.Empty);
      Assert.That(box.CompletionShownForTest, Is.True);
    });
  }

  [Test]
  public void A_rich_completion_popup_repaint_allocates_nothing() {
    var box = CreateWithBackend(out var backend, out var canvas);
    box.RichCompletionProvider = _ => new[] {
      new CodeCompletionItem("Substring", CodeCompletionKind.Method) { Detail = "string Substring(int)", Documentation = "Retrieves a substring from this instance." },
      new CodeCompletionItem(new string('x', 200), CodeCompletionKind.Field) { Detail = "a detail that will not fit", Documentation = string.Join(' ', Enumerable.Repeat("long", 80)) },
      new CodeCompletionItem("Image", CodeCompletionKind.Class) { Image = new HeadlessImage(16, 16) },
      new CodeCompletionItem("Event", CodeCompletionKind.Event), new CodeCompletionItem("Ns", CodeCompletionKind.Namespace),
      new CodeCompletionItem("Snip", CodeCompletionKind.Snippet), new CodeCompletionItem("Ctor", CodeCompletionKind.Constructor),
    };
    var popup = OpenCompletion(backend, canvas);
    popup.RaiseKeyDown(Keys.Down); // a row whose text and documentation are both cut
    var graphics = new NullGraphics();
    for (var i = 0; i < 3; ++i)
      popup.RaisePaint(graphics);

    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 100; ++i)
      popup.RaisePaint(graphics);

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }
}
