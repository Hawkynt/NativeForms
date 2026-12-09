using System.Drawing;
using System.Linq;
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
}
