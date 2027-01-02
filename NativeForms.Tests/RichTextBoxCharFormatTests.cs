using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.Text;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="RichTextBox.SelectionFont"/>, <see cref="RichTextBox.SelectionBackColor"/> and
/// <see cref="RichTextBox.SelectionCharOffset"/> (#766): character formats carried by the RTF subset as a font table
/// with <c>\f</c>, <c>\highlight</c> and <c>\up</c>/<c>\dn</c>.
/// </summary>
[TestFixture]
internal sealed class RichTextBoxCharFormatTests {
  private static RichTextBox Realized(string text) {
    var box = new RichTextBox { Text = text };
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, new HeadlessBackend());
    return box;
  }

  [Test]
  public void A_font_family_is_written_to_the_font_table_and_read_back() {
    var document = new RichDocument();
    document.Paragraphs.Add(new());
    document.Paragraphs[0].Runs.Add(new("a"));
    document.Paragraphs[0].Runs.Add(new("b", fontFamily: "Courier New"));

    var rtf = RtfSerializer.Write(document);

    Assert.Multiple(() => {
      Assert.That(rtf, Does.Contain(@"{\f1\fnil Courier New;}"));
      Assert.That(rtf, Does.Contain(@"\f1 b"));
      var runs = RtfSerializer.Parse(rtf).Paragraphs[0].Runs;
      Assert.That(runs.Select(r => r.FontFamily), Is.EqualTo(new[] { null, "Courier New" }));
    });
  }

  [TestCase(@"{\rtf1\ansi\deff0{\fonttbl{\f0\fswiss\fcharset0 Arial;}{\f1\froman{\*\panose 02020603050405020304}Times New Roman;}}\f1 x}", "Times New Roman")]
  [TestCase(@"{\rtf1\ansi\deff0{\fonttbl\f0\fswiss\fcharset0 Helvetica;\f1\fmodern Menlo-Regular;}\f1 x}", "Menlo-Regular")]
  [TestCase(@"{\rtf1\ansi\deff0{\fonttbl{\f0\fnil\fcharset0 Segoe UI;}}\fs18 x}", "Segoe UI")]
  public void Font_tables_of_other_writers_are_read(string rtf, string family)
    => Assert.That(RtfSerializer.Parse(rtf).Paragraphs[0].Runs[0].FontFamily, Is.EqualTo(family));

  [Test]
  public void The_default_font_can_be_spelled_out_for_a_native_reader() {
    var document = new RichDocument();
    document.Paragraphs.Add(new());
    document.Paragraphs[0].Runs.Add(new("a"));
    document.Paragraphs[0].Runs.Add(new("b", color: Color.Red, fontSize: 20, fontFamily: "Courier New"));

    var runs = RtfSerializer.Parse(RtfSerializer.WithDefaultFont(RtfSerializer.Write(document), "Segoe UI", 9)).Paragraphs[0].Runs;

    Assert.That(
        runs.Select(r => (r.Text, r.FontFamily, r.FontSize, r.Color.ToArgb())),
        Is.EqualTo(new[] { ("a", "Segoe UI", 9f, Color.Empty.ToArgb()), ("b", "Courier New", 20f, Color.Red.ToArgb()) }));
  }

  [Test]
  public void A_document_that_names_its_default_font_keeps_it() {
    const string rtf = @"{\rtf1\ansi\deff0{\fonttbl{\f0\fnil Arial;}}\pard x}";

    Assert.That(RtfSerializer.WithDefaultFont(rtf, "Segoe UI", 9), Is.EqualTo(rtf));
  }

  [Test]
  public void Back_color_and_offset_round_trip_as_highlight_and_up_or_dn() {
    var document = new RichDocument();
    document.Paragraphs.Add(new());
    document.Paragraphs[0].Runs.Add(new("up", backColor: Color.Yellow, offset: 4));
    document.Paragraphs[0].Runs.Add(new("dn", offset: -3));

    var rtf = RtfSerializer.Write(document);

    Assert.Multiple(() => {
      Assert.That(rtf, Does.Contain(@"\highlight1\up6 up"));
      Assert.That(rtf, Does.Contain(@"\dn5 dn"));
      var runs = RtfSerializer.Parse(rtf).Paragraphs[0].Runs;
      Assert.That(runs.Select(r => (r.BackColor.ToArgb(), r.Offset)), Is.EqualTo(new[] { (Color.Yellow.ToArgb(), 4), (Color.Empty.ToArgb(), -3) }));
    });
  }

  [Test]
  public void Cb_reads_as_a_back_color_and_plain_resets_the_character_format() {
    var runs = RtfSerializer.Parse(@"{\rtf1{\colortbl ;\red255\green0\blue0;}\b\cb1\up4 a\plain b}").Paragraphs[0].Runs;

    Assert.Multiple(() => {
      Assert.That((runs[0].Style, runs[0].BackColor.ToArgb(), runs[0].Offset), Is.EqualTo((FontStyle.Bold, Color.FromArgb(255, 0, 0).ToArgb(), 3)), "4 half-points are 3 pixels");
      Assert.That((runs[1].Style, runs[1].BackColor.IsEmpty, runs[1].Offset), Is.EqualTo((FontStyle.Regular, true, 0)));
    });
  }

  [Test]
  public void SelectionFont_formats_the_selection_and_reads_it_back() {
    var box = Realized("plain mono plain");
    box.Select(6, 4);

    box.SelectionFont = new Font("Courier New", 14, FontStyle.Bold | FontStyle.Italic);

    Assert.Multiple(() => {
      Assert.That(box.SelectionFont, Is.EqualTo(new Font("Courier New", 14, FontStyle.Bold | FontStyle.Italic)));
      var runs = RtfSerializer.Parse(box.Rtf).Paragraphs[0].Runs;
      Assert.That(runs.Select(r => (r.Text, r.FontFamily)), Is.EqualTo(new[] { ("plain ", null), ("mono", "Courier New"), (" plain", (string?)null) }));
      Assert.That(box.Text, Is.EqualTo("plain mono plain"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((6, 4)));
    });
  }

  [Test]
  public void SelectionFont_of_unformatted_text_is_the_box_font() {
    var box = Realized("abc");
    box.Select(1, 1);

    Assert.That(box.SelectionFont, Is.EqualTo(box.Font));
  }

  [Test]
  public void SelectionFont_over_two_families_reads_the_first_and_keeps_only_the_common_styles() {
    var box = Realized("ab");
    box.Select(0, 1);
    box.SelectionFont = new Font("Arial", 10, FontStyle.Bold | FontStyle.Underline);
    box.Select(1, 1);
    box.SelectionFont = new Font("Courier New", 12, FontStyle.Bold);

    box.Select(0, 2);

    Assert.That(box.SelectionFont, Is.EqualTo(new Font("Arial", 10, FontStyle.Bold)));
  }

  [Test]
  public void The_bold_button_toggles_through_WithStyle() {
    var box = Realized("ab");
    box.SelectAll();

    box.SelectionFont = box.SelectionFont.WithStyle(box.SelectionFont.Style ^ FontStyle.Bold);

    Assert.That(RtfSerializer.Parse(box.Rtf).Paragraphs[0].Runs.Select(r => r.Style), Is.EqualTo(new[] { FontStyle.Bold }));
  }

  [Test]
  public void The_shared_format_reports_a_mix_of_families_and_highlights() {
    var document = RtfSerializer.Parse(@"{\rtf1{\fonttbl{\f0\fnil;}{\f1\fnil Arial;}}{\colortbl ;\red255\green255\blue0;}{\f1\highlight1 a}b}");

    var format = RichCharFormat.Of(document, 0, 2);

    Assert.That((format.MixedFamily, format.FontFamily, format.MixedBackColor, format.BackColor.IsEmpty), Is.EqualTo((true, "Arial", true, true)));
  }

  [Test]
  public void An_empty_selection_reads_the_format_of_the_character_before_the_caret() {
    var box = Realized("ab");
    box.Select(0, 1);
    box.SelectionFont = new Font("Arial", 10);
    box.SelectionBackColor = Color.Yellow;

    box.Select(1, 0);

    Assert.Multiple(() => {
      Assert.That(box.SelectionFont.Family, Is.EqualTo("Arial"));
      Assert.That(box.SelectionBackColor.ToArgb(), Is.EqualTo(Color.Yellow.ToArgb()));
    });
  }

  [Test]
  public void SelectionBackColor_highlights_reads_the_box_back_color_when_none_and_empty_when_mixed() {
    var box = Realized("abc");
    box.Select(0, 1);

    box.SelectionBackColor = Color.Yellow;

    Assert.Multiple(() => {
      Assert.That(box.SelectionBackColor.ToArgb(), Is.EqualTo(Color.Yellow.ToArgb()));
      Assert.That(RtfSerializer.Parse(box.Rtf).Paragraphs[0].Runs[0].BackColor.ToArgb(), Is.EqualTo(Color.Yellow.ToArgb()));
      box.Select(2, 1);
      Assert.That(box.SelectionBackColor, Is.EqualTo(box.BackColor));
      box.Select(0, 3);
      Assert.That(box.SelectionBackColor, Is.EqualTo(Color.Empty));
    });
  }

  [Test]
  public void SelectionBackColor_empty_removes_the_highlight() {
    var box = Realized("abc");
    box.SelectAll();
    box.SelectionBackColor = Color.Yellow;

    box.SelectionBackColor = Color.Empty;

    Assert.That(RtfSerializer.Parse(box.Rtf).Paragraphs[0].Runs.Select(r => r.BackColor.IsEmpty), Is.All.True);
  }

  [Test]
  public void SelectionCharOffset_raises_or_lowers_the_selection() {
    var box = Realized("x2y");
    box.Select(1, 1);

    box.SelectionCharOffset = 5;

    Assert.Multiple(() => {
      Assert.That(box.SelectionCharOffset, Is.EqualTo(5));
      Assert.That(RtfSerializer.Parse(box.Rtf).Paragraphs[0].Runs.Select(r => r.Offset), Is.EqualTo(new[] { 0, 5, 0 }));
      box.SelectionCharOffset = -2;
      Assert.That(box.SelectionCharOffset, Is.EqualTo(-2));
      box.Select(0, 2);
      Assert.That(box.SelectionCharOffset, Is.Zero, "a mixed offset reads as 0");
    });
  }

  [TestCase(2001)]
  [TestCase(-2001)]
  public void SelectionCharOffset_outside_plus_minus_2000_throws(int offset)
    => Assert.That(() => new RichTextBox().SelectionCharOffset = offset, Throws.InstanceOf<ArgumentOutOfRangeException>());

  [Test]
  public void Character_formats_work_on_an_unrealized_box() {
    var box = new RichTextBox { Text = "abc" };
    box.Select(1, 1);

    box.SelectionFont = new Font("Arial", 9);
    box.SelectionBackColor = Color.Red;
    box.SelectionCharOffset = 3;

    Assert.Multiple(() => {
      Assert.That(box.SelectionFont, Is.EqualTo(new Font("Arial", 9)));
      Assert.That(box.SelectionBackColor.ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
      Assert.That(box.SelectionCharOffset, Is.EqualTo(3));
      Assert.That(box.Text, Is.EqualTo("abc"));
    });
  }

  [Test]
  public void Character_formats_survive_a_selected_rtf_copy() {
    var box = Realized("ab");
    box.Select(1, 1);
    box.SelectionFont = new Font("Arial", 9);
    box.SelectionBackColor = Color.Red;
    var copied = box.SelectedRtf;

    var other = Realized("");
    other.SelectedRtf = copied;
    other.Select(0, 1);

    Assert.Multiple(() => {
      Assert.That(other.SelectionFont, Is.EqualTo(new Font("Arial", 9)));
      Assert.That(other.SelectionBackColor.ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
    });
  }
}
