using System.Linq;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="CodeTextBox"/> view options: soft word wrap with row-wise caret movement, visible whitespace
/// and line endings, tab stops, indent guides, column rulers and zoom.
/// </summary>
[TestFixture]
internal sealed class CodeTextBoxViewOptionTests {
  // 7 px per character, 16 px per line; with line numbers the text starts at x 30.
  private const int _TextLeft = 30;

  private static CodeTextBox Create(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, int width = 400) {
    var box = new CodeTextBox { Bounds = new(0, 0, width, 300) };
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return box;
  }

  /// <summary>A box whose viewport is 80 columns wide: the text left, 80 × 7 px, and one column for the caret.</summary>
  private static CodeTextBox Wrapping(out HeadlessCanvasPeer canvas, string text) {
    var box = Create(out canvas, out _, width: _TextLeft + (80 * 7) + 7);
    box.Text = text;
    box.WordWrap = true;
    return box;
  }

  [Test]
  public void A_300_character_line_wraps_into_four_rows_with_one_line_number_and_down_moves_one_row() {
    var box = Wrapping(out var canvas, new string('x', 300) + "\nnext");

    Assert.Multiple(() => {
      Assert.That(box.GetPositionFromCharIndex(79).Y, Is.Zero);
      Assert.That(box.GetPositionFromCharIndex(80).Y, Is.EqualTo(16), "the second row starts at column 80");
      Assert.That(box.GetPositionFromCharIndex(299).Y, Is.EqualTo(3 * 16), "four rows");
      Assert.That(box.GetPositionFromCharIndex(301).Y, Is.EqualTo(4 * 16), "the next line follows them");
    });

    var g = canvas.RaisePaint();
    var numbers = g.TextDraws.Select(t => t.Text).Where(t => t.All(char.IsAsciiDigit)).ToList();
    Assert.That(numbers, Is.EqualTo(new[] { "1", "2" }), "one number per line, not per row");

    box.Select(5, 0);
    canvas.RaiseKeyDown(Keys.Down);
    Assert.That(box.SelectionStart, Is.EqualTo(85), "Down moved one row, keeping the x");
    canvas.RaiseKeyDown(Keys.Up);
    Assert.That(box.SelectionStart, Is.EqualTo(5));
  }

  [Test]
  public void Wrapping_breaks_after_a_space_and_home_and_end_work_per_row() {
    var words = string.Join(' ', Enumerable.Repeat("word", 30)); // 149 characters
    var box = Wrapping(out var canvas, words);

    // 16 words of 5 columns are 80 columns: the second row starts after the 16th space.
    Assert.That(box.GetPositionFromCharIndex(80), Is.EqualTo(new System.Drawing.Point(_TextLeft, 16)));

    box.Select(85, 0);
    canvas.RaiseKeyDown(Keys.Home);
    Assert.That(box.SelectionStart, Is.EqualTo(80));
    box.Select(5, 0);
    canvas.RaiseKeyDown(Keys.End);
    Assert.That(box.SelectionStart, Is.EqualTo(79), "the end of the first row, before its trailing space");
  }

  [Test]
  public void A_click_on_a_wrapped_row_puts_the_caret_in_that_row() {
    var box = Wrapping(out var canvas, new string('x', 200));

    canvas.RaiseMouseDown(_TextLeft + (3 * 7) + 1, 16 + 5);
    canvas.RaiseMouseUp(_TextLeft + (3 * 7) + 1, 16 + 5);

    Assert.That(box.SelectionStart, Is.EqualTo(83));
  }

  [Test]
  public void With_show_whitespace_a_tab_is_an_arrow_across_its_tab_width_and_a_space_a_dot() {
    var box = Create(out var canvas, out _);
    box.Text = "\tx y";
    box.ShowWhitespace = true;

    var g = canvas.RaisePaint();

    // The tab spans 4 × 7 = 28 px: x 30 to 58; the arrow's shaft runs inside it at mid-height.
    Assert.That(g.Operations.Any(o => o.StartsWith("line ", StringComparison.Ordinal) && o.EndsWith(" 33,8-55,8", StringComparison.Ordinal)), Is.True, "the arrow's shaft");
    Assert.That(box.GetPositionFromCharIndex(1).X, Is.EqualTo(_TextLeft + 28), "the text after a tab starts at the tab stop");
    var dot = $"fill #";
    Assert.That(g.Operations.Count(o => o.StartsWith(dot, StringComparison.Ordinal) && o.EndsWith(",7,2,2", StringComparison.Ordinal)), Is.EqualTo(1), "one dot for the space");
  }

  [Test]
  public void Show_line_endings_labels_each_break_with_the_style_the_text_came_with() {
    var box = Create(out var canvas, out _);
    box.Text = "a\r\nb\r\nc";
    box.ShowLineEndings = true;

    var g = canvas.RaisePaint();

    Assert.That(g.TextDraws.Count(t => t.Text == "CRLF"), Is.EqualTo(2), "two breaks; the last line has none");
  }

  [Test]
  public void Indent_guides_mark_each_level_and_carry_across_a_blank_line() {
    var box = Create(out var canvas, out _);
    box.Text = "a\n        b\n\n        c";
    box.IndentGuides = true;

    var g = canvas.RaisePaint();

    // Level 1 at column 4: x 30 + 28 = 58, on lines 2, 3 (blank, carried) and 4.
    var guides = g.Operations.Where(o => o.StartsWith("line ", StringComparison.Ordinal) && o.Contains(" 58,", StringComparison.Ordinal)).ToList();
    Assert.That(guides, Has.Count.EqualTo(3));
  }

  [Test]
  public void A_column_ruler_is_drawn_at_its_column() {
    var box = Create(out var canvas, out _);
    box.Text = "x";
    box.ColumnRulers = [40];

    var g = canvas.RaisePaint();

    Assert.That(g.Operations.Any(o => o.StartsWith("line ", StringComparison.Ordinal) && o.EndsWith($" {_TextLeft + 280},0-{_TextLeft + 280},300", StringComparison.Ordinal)), Is.True);
  }

  [Test]
  public void Zoom_150_scales_the_line_height_and_char_width_and_keeps_the_caret_on_its_character() {
    var box = Create(out var canvas, out var backend);
    backend.FontScaleBase = box.Font.SizeInPoints;
    box.Text = "abcdef\nsecond";
    box.Select(10, 0);
    var before = box.GetPositionFromCharIndex(10);

    box.ZoomPercent = 150;

    var after = box.GetPositionFromCharIndex(10);
    Assert.Multiple(() => {
      Assert.That(box.SelectionStart, Is.EqualTo(10), "the caret stays on its character");
      Assert.That(after.Y, Is.EqualTo(24), "the line height scales 16 → 24");
      Assert.That(box.CaretBounds.Height, Is.EqualTo(24));
      Assert.That(after.X - box.GetPositionFromCharIndex(7).X, Is.EqualTo(32), "three characters: 3 × 10.5 px");
      Assert.That(before.X - box.GetPositionFromCharIndex(7).X, Is.Not.EqualTo(32));
    });
  }

  [Test]
  public void Unrealized_and_drawn_off_screen_the_rows_and_wraps_follow_the_font_the_graphics_measures() {
    // The designer renders an unrealized editor onto a bitmap: no backend, so the graphics is what measures.
    var box = new CodeTextBox { Bounds = new(0, 0, 300, 300), ShowLineNumbers = false };
    var g = new RecordingGraphics { Surface = new(0, 0, 400, 300), FontScaleBase = box.Font.SizeInPoints };
    box.Font = new(box.Font.Family, box.Font.SizeInPoints * 2);
    box.Text = "first\nsecond " + new string('x', 30);
    box.WordWrap = true;

    box.DrawTo(g);

    var rows = g.TextRects.Where(t => t.Text.Trim().Length > 0).Select(t => (t.Text, t.Bounds.Y)).ToList();
    Assert.Multiple(() => {
      Assert.That(rows.First(r => r.Text.StartsWith("second", StringComparison.Ordinal)).Y, Is.EqualTo(32), "a 32 px line, measured at twice the size");
      Assert.That(rows.Any(r => r.Text.StartsWith('x') && r.Y == 64), Is.True, "the long word wraps at 14 px per character onto a third row");
    });
  }

  [Test]
  public void Ctrl_wheel_and_ctrl_keys_change_the_zoom() {
    var box = Create(out var canvas, out _);
    box.Text = "x";

    canvas.RaiseMouseWheel(120, 50, 5, KeyModifiers.Control);
    Assert.That(box.ZoomPercent, Is.EqualTo(110));
    canvas.RaiseKeyDown(Keys.OemMinus, KeyModifiers.Control);
    canvas.RaiseKeyDown(Keys.OemMinus, KeyModifiers.Control);
    Assert.That(box.ZoomPercent, Is.EqualTo(90));
    canvas.RaiseKeyDown(Keys.D0, KeyModifiers.Control);
    Assert.That(box.ZoomPercent, Is.EqualTo(100));
    Assert.That(box.Text, Is.EqualTo("x"), "nothing was typed");
  }
}
