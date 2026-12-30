using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The line and character position members WinForms declares on <c>TextBoxBase</c> (#766): <see cref="TextBox.TextLength"/>,
/// the line lookups and the pixel lookups, on the headless backend (logical lines; positions measured by the core with
/// the backend's text measure, 7 px a character and 16 px a line).
/// </summary>
[TestFixture]
internal sealed class TextBoxLinePositionTests {
  private const string FourLines = "ab\ncd\n\nef";

  private static HeadlessBackend Realize(Control box) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    return backend;
  }

  [Test]
  public void TextLength_is_the_length_of_the_text() {
    var box = new TextBox { Multiline = true, Text = FourLines };

    Assert.Multiple(() => {
      Assert.That(box.TextLength, Is.EqualTo(FourLines.Length));
      Assert.That(new TextBox().TextLength, Is.Zero);
    });
  }

  [TestCase(0, 0)]
  [TestCase(2, 0)]
  [TestCase(3, 1)]
  [TestCase(6, 2)]
  [TestCase(7, 3)]
  [TestCase(9, 3)]
  [TestCase(100, 3)]
  [TestCase(-4, 0)]
  public void GetLineFromCharIndex_counts_the_line_breaks_before_the_index(int index, int line) {
    var box = new TextBox { Multiline = true, Text = FourLines };
    Realize(box);

    Assert.That(box.GetLineFromCharIndex(index), Is.EqualTo(line));
  }

  [TestCase(0, 0)]
  [TestCase(1, 3)]
  [TestCase(2, 6)]
  [TestCase(3, 7)]
  [TestCase(4, -1)]
  public void GetFirstCharIndexFromLine_finds_where_a_line_starts_and_minus_one_past_the_last(int line, int index) {
    var box = new TextBox { Multiline = true, Text = FourLines };

    Assert.That(box.GetFirstCharIndexFromLine(line), Is.EqualTo(index));
  }

  [Test]
  public void GetFirstCharIndexFromLine_refuses_a_negative_line()
    => Assert.That(() => new TextBox().GetFirstCharIndexFromLine(-1), Throws.TypeOf<ArgumentOutOfRangeException>());

  [Test]
  public void GetFirstCharIndexOfCurrentLine_is_the_start_of_the_caret_line() {
    var box = new TextBox { Multiline = true, Text = FourLines };
    Realize(box);
    box.Select(4, 0);

    Assert.That(box.GetFirstCharIndexOfCurrentLine(), Is.EqualTo(3));
  }

  [Test]
  public void The_line_lookups_work_before_realization_and_on_a_rich_text_box() {
    var rich = new RichTextBox { Text = FourLines };

    Assert.Multiple(() => {
      Assert.That(rich.GetLineFromCharIndex(8), Is.EqualTo(3));
      Assert.That(rich.GetFirstCharIndexFromLine(1), Is.EqualTo(3));
    });
  }

  [Test]
  public void GetPositionFromCharIndex_is_the_top_left_of_the_character() {
    var box = new TextBox { Multiline = true, Text = "ab\ncd" };
    Realize(box);

    Assert.Multiple(() => {
      Assert.That(box.GetPositionFromCharIndex(0), Is.EqualTo(new Point(1, 1)));
      Assert.That(box.GetPositionFromCharIndex(1), Is.EqualTo(new Point(8, 1)));
      Assert.That(box.GetPositionFromCharIndex(4), Is.EqualTo(new Point(8, 17)));
    });
  }

  [Test]
  public void GetPositionFromCharIndex_outside_the_text_is_empty_and_a_rich_box_also_places_the_end() {
    var box = new TextBox { Text = "ab" };
    var rich = new RichTextBox { Text = "ab" };
    Realize(box);
    Realize(rich);

    Assert.Multiple(() => {
      Assert.That(box.GetPositionFromCharIndex(-1), Is.EqualTo(Point.Empty));
      Assert.That(box.GetPositionFromCharIndex(2), Is.EqualTo(Point.Empty));
      Assert.That(rich.GetPositionFromCharIndex(2), Is.EqualTo(new Point(15, 1)));
      Assert.That(rich.GetPositionFromCharIndex(3), Is.EqualTo(Point.Empty));
    });
  }

  [Test]
  public void GetCharIndexFromPosition_finds_the_nearest_character() {
    var box = new TextBox { Multiline = true, Text = "ab\ncd" };
    Realize(box);

    Assert.Multiple(() => {
      Assert.That(box.GetCharIndexFromPosition(new Point(2, 2)), Is.EqualTo(0));
      Assert.That(box.GetCharIndexFromPosition(new Point(9, 18)), Is.EqualTo(4));
      Assert.That(box.GetCharIndexFromPosition(new Point(12, 2)), Is.EqualTo(2), "right of the middle of 'b'");
      Assert.That(box.GetCharFromPosition(new Point(9, 18)), Is.EqualTo('d'));
    });
  }

  [Test]
  public void GetCharIndexFromPosition_past_the_text_is_the_last_character_or_on_a_rich_box_the_end() {
    var box = new TextBox { Multiline = true, Text = "ab\ncd" };
    var rich = new RichTextBox { Text = "ab\ncd" };
    Realize(box);
    Realize(rich);

    Assert.Multiple(() => {
      Assert.That(box.GetCharIndexFromPosition(new Point(500, 500)), Is.EqualTo(4));
      Assert.That(rich.GetCharIndexFromPosition(new Point(500, 500)), Is.EqualTo(5));
      Assert.That(rich.GetCharFromPosition(new Point(500, 500)), Is.EqualTo('\0'));
      Assert.That(box.GetCharIndexFromPosition(new Point(-5, -5)), Is.EqualTo(0));
    });
  }

  [Test]
  public void The_pixel_lookups_answer_nothing_before_realization() {
    var box = new TextBox { Text = "ab" };

    Assert.Multiple(() => {
      Assert.That(box.GetPositionFromCharIndex(1), Is.EqualTo(Point.Empty));
      Assert.That(box.GetCharIndexFromPosition(new Point(9, 2)), Is.EqualTo(0));
    });
  }

  [Test]
  public void PreferredHeight_is_a_line_and_the_frame() {
    var framed = new TextBox();
    var bare = new TextBox { BorderStyle = BorderStyle.None };
    Realize(framed);
    Realize(bare);

    Assert.Multiple(() => {
      Assert.That(framed.PreferredHeight, Is.EqualTo(16 + 7));
      Assert.That(bare.PreferredHeight, Is.EqualTo(16));
    });
  }

  [Test]
  public void A_masked_box_is_one_line() {
    var box = new MaskedTextBox { Mask = "000" };

    Assert.Multiple(() => {
      Assert.That(box.GetLineFromCharIndex(2), Is.Zero);
      Assert.That(box.GetFirstCharIndexFromLine(3), Is.Zero);
      Assert.That(box.GetFirstCharIndexOfCurrentLine(), Is.Zero);
    });
  }
}
