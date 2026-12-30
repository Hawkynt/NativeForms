using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary>The character-range operations of <see cref="RichDocument"/> behind <c>RichTextBox.SelectedRtf</c>.</summary>
[TestFixture]
internal sealed class RichDocumentRangeTests {
  /// <summary>"plain bold\ncentred": a regular and a bold run, then a centred paragraph.</summary>
  private static RichDocument Sample() {
    var document = new RichDocument();
    var first = new RichParagraph();
    first.Runs.Add(new("plain "));
    first.Runs.Add(new("bold", FontStyle.Bold));
    document.Paragraphs.Add(first);
    var second = new RichParagraph { Alignment = ContentAlignment.TopCenter };
    second.Runs.Add(new("centred", FontStyle.Regular, Color.FromArgb(255, 0, 0)));
    document.Paragraphs.Add(second);
    return document;
  }

  [Test]
  public void Length_counts_each_paragraph_break_as_one_character()
    => Assert.That(Sample().Length, Is.EqualTo("plain bold\ncentred".Length));

  [Test]
  public void Slice_inside_one_run_keeps_its_format() {
    var slice = Sample().Slice(7, 2);

    Assert.Multiple(() => {
      Assert.That(slice.ToPlainText(), Is.EqualTo("ol"));
      Assert.That(slice.Paragraphs.Single().Runs.Single().Style, Is.EqualTo(FontStyle.Bold));
    });
  }

  [Test]
  public void Slice_across_a_paragraph_break_keeps_both_paragraphs_and_their_properties() {
    var slice = Sample().Slice(4, 9);

    Assert.Multiple(() => {
      Assert.That(slice.ToPlainText(), Is.EqualTo("n bold\nce"));
      Assert.That(slice.Paragraphs, Has.Count.EqualTo(2));
      Assert.That(slice.Paragraphs[0].Runs.Select(static r => r.Style), Is.EqualTo(new[] { FontStyle.Regular, FontStyle.Bold }));
      Assert.That(slice.Paragraphs[1].Alignment, Is.EqualTo(ContentAlignment.TopCenter));
      Assert.That(slice.Paragraphs[1].Runs.Single().Color.ToArgb(), Is.EqualTo(Color.FromArgb(255, 0, 0).ToArgb()));
    });
  }

  [Test]
  public void Slice_clamps_a_range_past_the_end_and_an_empty_range_is_one_empty_paragraph() {
    var document = Sample();

    Assert.Multiple(() => {
      Assert.That(document.Slice(14, 100).ToPlainText(), Is.EqualTo("tred"));
      Assert.That(document.Slice(3, 0).Paragraphs.Single().Runs, Is.Empty);
      Assert.That(document.Slice(-5, 2).ToPlainText(), Is.EqualTo("pl"));
    });
  }

  [Test]
  public void Replace_with_one_paragraph_splices_its_runs_into_the_paragraph() {
    var document = Sample();
    var fragment = new RichDocument();
    var paragraph = new RichParagraph();
    paragraph.Runs.Add(new("ITALIC", FontStyle.Italic));
    fragment.Paragraphs.Add(paragraph);

    var inserted = document.Replace(6, 4, fragment);

    Assert.Multiple(() => {
      Assert.That(inserted, Is.EqualTo(6));
      Assert.That(document.ToPlainText(), Is.EqualTo("plain ITALIC\ncentred"));
      Assert.That(document.Paragraphs[0].Runs.Select(static r => r.Style), Is.EqualTo(new[] { FontStyle.Regular, FontStyle.Italic }));
    });
  }

  [Test]
  public void Replace_with_several_paragraphs_splits_the_target_paragraph() {
    var document = Sample();
    var fragment = RichDocument.FromPlainText("A\nB");
    fragment.Paragraphs[0].Alignment = ContentAlignment.TopRight;

    var inserted = document.Replace(2, 0, fragment);

    Assert.Multiple(() => {
      Assert.That(inserted, Is.EqualTo(3));
      Assert.That(document.ToPlainText(), Is.EqualTo("plA\nBain bold\ncentred"));
      // The first paragraph ends in the fragment's paragraph mark, so it takes the fragment's properties;
      // the last keeps the target paragraph's own mark.
      Assert.That(document.Paragraphs[0].Alignment, Is.EqualTo(ContentAlignment.TopRight));
      Assert.That(document.Paragraphs[1].Alignment, Is.EqualTo(ContentAlignment.TopLeft));
      Assert.That(document.Paragraphs[1].Runs.Select(static r => r.Text), Is.EqualTo(new[] { "Bain ", "bold" }));
    });
  }

  [Test]
  public void Replace_across_a_paragraph_break_merges_into_the_last_paragraphs_properties() {
    var document = Sample();

    var inserted = document.Replace(5, 8, RichDocument.FromPlainText("-"));

    Assert.Multiple(() => {
      Assert.That(inserted, Is.EqualTo(1));
      Assert.That(document.ToPlainText(), Is.EqualTo("plain-ntred"));
      Assert.That(document.Paragraphs.Single().Alignment, Is.EqualTo(ContentAlignment.TopCenter));
    });
  }

  [Test]
  public void Replace_with_an_empty_fragment_deletes_the_range() {
    var document = Sample();

    var inserted = document.Replace(0, 6, new RichDocument());

    Assert.Multiple(() => {
      Assert.That(inserted, Is.Zero);
      Assert.That(document.ToPlainText(), Is.EqualTo("bold\ncentred"));
      Assert.That(document.Paragraphs[0].Runs.Single().Style, Is.EqualTo(FontStyle.Bold));
    });
  }

  [Test]
  public void Replace_merges_neighbouring_runs_of_the_same_format() {
    var document = RichDocument.FromPlainText("ab");

    document.Replace(1, 0, RichDocument.FromPlainText("X"));

    Assert.That(document.Paragraphs.Single().Runs.Single().Text, Is.EqualTo("aXb"));
  }
}
