using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="RichTextBox.SelectionIndent"/>, <see cref="RichTextBox.SelectionHangingIndent"/> and
/// <see cref="RichTextBox.SelectionRightIndent"/> (#766): paragraph indents in pixels, carried by the RTF subset as
/// <c>\li</c>, <c>\fi</c> and <c>\ri</c>.
/// </summary>
[TestFixture]
internal sealed class RichTextBoxIndentTests {
  private static RichTextBox Realized(string text) {
    var box = new RichTextBox { Text = text };
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, new HeadlessBackend());
    return box;
  }

  [Test]
  public void Indents_are_written_as_li_fi_and_ri_in_twips() {
    var document = RichDocument.FromPlainText("x");
    document.Paragraphs[0].Indent = 10;
    document.Paragraphs[0].HangingIndent = 20;
    document.Paragraphs[0].RightIndent = 5;

    Assert.That(RtfSerializer.Write(document), Does.Contain(@"\pard\li450\fi-300\ri75"));
  }

  [TestCase(@"{\rtf1\pard\li450\fi-300\ri75 x}")]
  [TestCase(@"{\rtf1\pard\fi-300\ri75\li450 x}")]
  public void Indents_read_back_whatever_the_order_of_li_and_fi(string rtf) {
    var paragraph = RtfSerializer.Parse(rtf).Paragraphs[0];

    Assert.That((paragraph.Indent, paragraph.HangingIndent, paragraph.RightIndent), Is.EqualTo((10, 20, 5)));
  }

  [Test]
  public void A_new_paragraph_keeps_the_indents_until_pard() {
    var document = RtfSerializer.Parse(@"{\rtf1\pard\li300 a\par b\par\pard c}");

    Assert.That(document.Paragraphs.Select(p => p.Indent), Is.EqualTo(new[] { 20, 20, 0 }));
  }

  [Test]
  public void Setting_the_indents_formats_the_paragraph_under_the_caret() {
    var box = Realized("one\ntwo\nthree");
    box.Select(5, 0);

    box.SelectionIndent = 30;
    box.SelectionHangingIndent = -10;
    box.SelectionRightIndent = 15;

    Assert.Multiple(() => {
      Assert.That((box.SelectionIndent, box.SelectionHangingIndent, box.SelectionRightIndent), Is.EqualTo((30, -10, 15)));
      var paragraphs = RtfSerializer.Parse(box.Rtf).Paragraphs;
      Assert.That(paragraphs.Select(p => p.Indent), Is.EqualTo(new[] { 0, 30, 0 }));
      Assert.That(box.Text, Is.EqualTo("one\ntwo\nthree"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((5, 0)));
    });
  }

  [Test]
  public void A_selection_over_several_paragraphs_formats_each_of_them() {
    var box = Realized("one\ntwo\nthree");
    box.Select(2, 6);

    box.SelectionIndent = 12;

    Assert.That(RtfSerializer.Parse(box.Rtf).Paragraphs.Select(p => p.Indent), Is.EqualTo(new[] { 12, 12, 12 }));
  }

  [Test]
  public void Each_indent_leaves_the_others_alone() {
    var box = Realized("text");
    box.SelectionIndent = 8;
    box.SelectionHangingIndent = 16;

    box.SelectionIndent = 4;

    Assert.That((box.SelectionIndent, box.SelectionHangingIndent), Is.EqualTo((4, 16)));
  }

  [Test]
  public void An_unrealized_box_indents_its_buffered_document() {
    var box = new RichTextBox { Text = "a\nb" };
    box.Select(2, 0);

    box.SelectionIndent = 25;

    Assert.Multiple(() => {
      Assert.That(box.SelectionIndent, Is.EqualTo(25));
      Assert.That(RtfSerializer.Parse(box.Rtf).Paragraphs.Select(p => p.Indent), Is.EqualTo(new[] { 0, 25 }));
    });
  }

  [Test]
  public void A_negative_right_indent_throws() {
    var box = new RichTextBox();

    Assert.Throws<ArgumentOutOfRangeException>(() => box.SelectionRightIndent = -1);
  }

  [Test]
  public void A_slice_keeps_the_indents_of_its_paragraphs() {
    var document = RtfSerializer.Parse(@"{\rtf1\pard\li300\fi-150 ab\par cd}");

    var slice = document.Slice(1, 3);

    Assert.That(slice.Paragraphs.Select(p => (p.Indent, p.HangingIndent)), Is.EqualTo(new[] { (10, 10), (10, 10) }));
  }
}
