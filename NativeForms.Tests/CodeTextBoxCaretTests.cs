using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> multiple carets and rectangular selection: every caret edits at once and a
/// command is one undo step; carets that meet merge; a rectangle reaches into virtual space and takes a
/// pasted line per caret.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxCaretTests {
  // Headless metrics: 7 px per character, 16 px per line, text starting at x = 30.
  private const int _Left = 30;

  private static CodeTextBox Create(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 300) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  private static int X(int column) => _Left + (column * 7) + 1;

  private static int Y(int line) => (line * 16) + 5;

  [Test]
  public void Typing_with_three_carets_inserts_three_characters_and_one_undo_removes_them() {
    var box = Create(out var canvas, out _);
    box.Text = "one\ntwo\nthree";
    box.SetCarets([new(3), new(7), new(13)]);
    var changes = 0;
    box.TextChanged += (_, _) => ++changes;

    canvas.RaiseKeyPress('x');

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("onex\ntwox\nthreex"));
      Assert.That(changes, Is.EqualTo(1), "one command, one TextChanged");
      Assert.That(box.Carets.Select(c => c.Caret), Is.EquivalentTo(new[] { 4, 9, 16 }));
    });

    box.Undo();
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("one\ntwo\nthree"), "one undo reverts every caret's edit");
      Assert.That(box.Carets.Select(c => c.Caret), Is.EquivalentTo(new[] { 3, 7, 13 }), "and restores the carets");
    });

    box.Redo();
    Assert.That(box.Text, Is.EqualTo("onex\ntwox\nthreex"));
  }

  [Test]
  public void Pasting_three_lines_into_a_three_line_rectangle_gives_each_line_its_own_text() {
    var box = Create(out var canvas, out var backend);
    box.Text = "abcdefg\nabcdefg\nabcdefg";
    box.SelectRectangle(0, 1, 2, 5); // 3 lines x 4 columns

    backend.ClipboardText = "1\n2\n3";
    canvas.RaiseKeyDown(Keys.V, KeyModifiers.Control);

    Assert.Multiple(() => {
      Assert.That(box.Lines, Is.EqualTo(new[] { "a1fg", "a2fg", "a3fg" }));
      Assert.That(box.Carets, Has.Count.EqualTo(3));
    });
  }

  [Test]
  public void Carets_that_meet_after_backspace_merge_into_one() {
    var box = Create(out var canvas, out _);
    box.Text = "abc";
    box.SetCarets([new(1), new(2)]);

    canvas.RaiseKeyDown(Keys.Back);

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("c"));
      Assert.That(box.Carets, Has.Count.EqualTo(1), "the duplicates collapse");
      Assert.That(box.SelectionStart, Is.EqualTo(0));
    });
  }

  [Test]
  public void Overlapping_selections_merge() {
    var box = Create(out _, out _);
    box.Text = "abcdefgh";

    box.SetCarets([new(0, 4), new(2, 6)]);

    Assert.That(box.Carets, Is.EqualTo(new[] { new CaretSelection(0, 6) }));
  }

  [Test]
  public void Ctrl_alt_down_adds_carets_below_at_the_same_column() {
    var box = Create(out var canvas, out _);
    box.Text = "abcd\nabcd\nab";
    box.Select(2, 0);

    canvas.RaiseKeyDown(Keys.Down, KeyModifiers.Control | KeyModifiers.Alt);
    canvas.RaiseKeyDown(Keys.Down, KeyModifiers.Control | KeyModifiers.Alt);
    canvas.RaiseKeyPress('X');

    Assert.That(box.Text, Is.EqualTo("abXcd\nabXcd\nabX"), "the short last line clamps the column");
  }

  [Test]
  public void Ctrl_click_adds_a_caret_and_a_plain_click_drops_it() {
    var box = Create(out var canvas, out _);
    box.Text = "hello world";
    canvas.RaiseMouseDown(X(0), Y(0));
    canvas.RaiseMouseUp(X(0), Y(0));

    canvas.RaiseMouseDown(X(6), Y(0), modifiers: KeyModifiers.Control);
    canvas.RaiseMouseUp(X(6), Y(0));
    canvas.RaiseKeyPress('_');
    Assert.That(box.Text, Is.EqualTo("_hello _world"));

    canvas.RaiseMouseDown(X(0), Y(0));
    canvas.RaiseMouseUp(X(0), Y(0));
    Assert.That(box.Carets, Has.Count.EqualTo(1));
  }

  [Test]
  public void Alt_drag_selects_a_rectangle_and_typing_pads_virtual_space() {
    var box = Create(out var canvas, out _);
    box.Text = "abcdef\nab\nabcdef";

    canvas.RaiseMouseDown(X(4), Y(0), modifiers: KeyModifiers.Alt);
    canvas.RaiseMouseMove(X(4), Y(2));
    canvas.RaiseMouseUp(X(4), Y(2));
    canvas.RaiseKeyPress('Z');

    Assert.That(box.Lines, Is.EqualTo(new[] { "abcdZef", "ab  Z", "abcdZef" }), "the short line is padded to the rectangle's column");
  }

  [Test]
  public void Alt_shift_arrows_grow_a_rectangle_from_the_caret() {
    var box = Create(out var canvas, out _);
    box.Text = "abcdef\nabcdef";
    box.Select(1, 0);

    canvas.RaiseKeyDown(Keys.Down, KeyModifiers.Alt | KeyModifiers.Shift);
    canvas.RaiseKeyDown(Keys.Right, KeyModifiers.Alt | KeyModifiers.Shift);
    canvas.RaiseKeyDown(Keys.Right, KeyModifiers.Alt | KeyModifiers.Shift);
    canvas.RaiseKeyDown(Keys.Delete);

    Assert.That(box.Lines, Is.EqualTo(new[] { "adef", "adef" }));
  }

  [Test]
  public void Escape_collapses_to_the_primary_caret() {
    var box = Create(out var canvas, out _);
    box.Text = "abc\nabc";
    box.SetCarets([new(5), new(1)]);

    canvas.RaiseKeyDown(Keys.Escape);

    Assert.Multiple(() => {
      Assert.That(box.Carets, Is.EqualTo(new[] { new CaretSelection(5) }), "the first caret set is the primary");
      Assert.That(box.CaretLine, Is.EqualTo(1));
    });
  }

  [Test]
  public void Arrows_move_every_caret() {
    var box = Create(out var canvas, out _);
    box.Text = "abc\nabc";
    box.SetCarets([new(1), new(5)]);

    canvas.RaiseKeyDown(Keys.Right);
    canvas.RaiseKeyPress('-');

    Assert.That(box.Text, Is.EqualTo("ab-c\nab-c"));
  }

  [Test]
  public void Copy_joins_the_selections_one_per_line_and_cut_removes_them() {
    var box = Create(out var canvas, out var backend);
    box.Text = "foo bar\nbaz";
    box.SetCarets([new(0, 3), new(8, 11)]);

    canvas.RaiseKeyDown(Keys.C, KeyModifiers.Control);
    Assert.That(backend.ClipboardTexts[^1], Is.EqualTo("foo\nbaz"));

    canvas.RaiseKeyDown(Keys.X, KeyModifiers.Control);
    Assert.That(box.Text, Is.EqualTo(" bar\n"));
  }

  [Test]
  public void Enter_at_every_caret_keeps_each_lines_indent() {
    var box = Create(out var canvas, out _);
    box.Text = "  a\n    b";
    box.SetCarets([new(3), new(9)]);

    canvas.RaiseKeyDown(Keys.Enter);

    Assert.That(box.Lines, Is.EqualTo(new[] { "  a", "  ", "    b", "    " }));
  }

  [Test]
  public void ApplyEdits_is_one_change_and_one_undo_step() {
    var box = Create(out _, out _);
    box.Text = "a b c";
    var changes = 0;
    box.TextChanged += (_, _) => ++changes;

    box.ApplyEdits([new(4, 1, "Z"), new(0, 1, "X")]);

    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("X b Z"));
      Assert.That(changes, Is.EqualTo(1));
    });

    box.Undo();
    Assert.That(box.Text, Is.EqualTo("a b c"));
  }

  [Test]
  public void ApplyEdits_rejects_overlapping_edits() {
    var box = Create(out _, out _);
    box.Text = "abcdef";

    Assert.Throws<ArgumentException>(() => box.ApplyEdits([new(0, 3, "x"), new(2, 1, "y")]));
    Assert.That(box.Text, Is.EqualTo("abcdef"), "nothing is applied");
  }

  [Test]
  public void Every_caret_is_painted() {
    var box = Create(out var canvas, out _);
    box.Text = "abc\nabc";
    box.Focus();
    box.SetCarets([new(1), new(5)]);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.EndsWith($" {_Left + 7},1-{_Left + 7},15"), "the primary");
      Assert.That(g.Operations, Has.Some.EndsWith($" {_Left + 7},17-{_Left + 7},31"), "the secondary");
    });
  }

  [Test]
  public void A_rectangle_paints_into_virtual_space_on_a_short_line() {
    var box = Create(out var canvas, out _);
    box.Text = "abcdef\nab";
    box.SelectRectangle(0, 1, 1, 5);

    var g = canvas.RaisePaint();
    var fills = g.Operations.Where(o => o.StartsWith("fill ")).Select(o => o[(o.LastIndexOf(' ') + 1)..]).ToList();

    Assert.Multiple(() => {
      Assert.That(fills, Has.Member($"{_Left + 7},0,28,16"), "the long line's four columns");
      Assert.That(fills, Has.Member($"{_Left + 7},16,7,16"), "the short line's real column");
      Assert.That(fills, Has.Member($"{_Left + 14},16,21,16"), "and three virtual ones");
    });
  }
}
