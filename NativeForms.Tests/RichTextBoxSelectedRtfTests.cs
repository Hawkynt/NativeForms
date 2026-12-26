using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="RichTextBox.SelectedRtf"/>: the selection as RTF, and RTF pasted over it (#766).</summary>
[TestFixture]
internal sealed class RichTextBoxSelectedRtfTests {
  private const string BoldThenPlain = @"{\rtf1\ansi\deff0{\fonttbl{\f0\fnil;}}\pard\ql {\b bold} and plain}";

  private static HeadlessBackend Realize(RichTextBox box) {
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    return backend;
  }

  [Test]
  public void Getting_it_returns_the_selected_runs_with_their_format() {
    var box = new RichTextBox();
    Realize(box);
    box.Rtf = BoldThenPlain;
    box.Select(2, 5);

    var selected = RtfSerializer.Parse(box.SelectedRtf).Paragraphs.Single();

    Assert.Multiple(() => {
      Assert.That(box.SelectedRtf, Does.StartWith(@"{\rtf1"));
      Assert.That(selected.ToPlainText(), Is.EqualTo("ld an"));
      Assert.That(selected.Runs.Select(static r => r.Style), Is.EqualTo(new[] { FontStyle.Bold, FontStyle.Regular }));
    });
  }

  [Test]
  public void Getting_it_with_nothing_selected_is_an_empty_document() {
    var box = new RichTextBox { Text = "abc" };
    Realize(box);
    box.Select(1, 0);

    Assert.That(RtfSerializer.Parse(box.SelectedRtf).ToPlainText(), Is.Empty);
  }

  [Test]
  public void Setting_it_replaces_the_selection_keeps_the_rest_and_parks_the_caret_after_it() {
    var box = new RichTextBox();
    var backend = Realize(box);
    box.Rtf = BoldThenPlain;
    var changes = 0;
    box.TextChanged += (_, _) => ++changes;
    box.Select(5, 3);

    box.SelectedRtf = @"{\rtf1\ansi{\colortbl ;\red0\green128\blue0;}{\i\cf1 or}}";

    var document = RtfSerializer.Parse(box.Rtf);
    var runs = document.Paragraphs.Single().Runs;
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("bold or plain"));
      Assert.That(backend.Created.OfType<HeadlessRichTextBoxPeer>().Single().Text, Is.EqualTo("bold or plain"));
      Assert.That(runs.Select(static r => r.Text), Is.EqualTo(new[] { "bold", " ", "or", " plain" }));
      Assert.That(runs[0].Style, Is.EqualTo(FontStyle.Bold));
      Assert.That(runs[2].Style, Is.EqualTo(FontStyle.Italic));
      Assert.That(runs[2].Color.ToArgb(), Is.EqualTo(Color.FromArgb(0, 128, 0).ToArgb()));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((7, 0)));
      Assert.That(changes, Is.EqualTo(1));
    });
  }

  [Test]
  public void Setting_it_at_a_caret_inserts_and_appends_a_formatted_log_line() {
    var box = new RichTextBox { Text = "line one" };
    Realize(box);
    box.Select(box.Text.Length, 0);

    box.SelectedRtf = @"{\rtf1\ansi\par{\b two}}";

    var document = RtfSerializer.Parse(box.Rtf);
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("line one\ntwo"));
      Assert.That(document.Paragraphs[1].Runs.Single().Style, Is.EqualTo(FontStyle.Bold));
      Assert.That(box.SelectionStart, Is.EqualTo("line one\ntwo".Length));
    });
  }

  [Test]
  public void Setting_it_to_empty_or_null_deletes_the_selection() {
    var box = new RichTextBox { Text = "keep drop keep" };
    Realize(box);
    box.Select(4, 5);

    box.SelectedRtf = null!;

    Assert.That(box.Text, Is.EqualTo("keep keep"));
  }

  [Test]
  public void Setting_it_to_text_that_is_not_rtf_inserts_the_text_as_it_is() {
    var box = new RichTextBox { Text = "a c" };
    Realize(box);
    box.Select(2, 0);

    box.SelectedRtf = "b ";

    Assert.That(box.Text, Is.EqualTo("a b c"));
  }

  [Test]
  public void Before_realization_it_reads_and_edits_the_buffered_document() {
    var box = new RichTextBox { Rtf = BoldThenPlain };
    box.Select(0, 4);

    Assert.That(RtfSerializer.Parse(box.SelectedRtf).Paragraphs.Single().Runs.Single().Style, Is.EqualTo(FontStyle.Bold));

    box.SelectedRtf = @"{\rtf1\ansi{\ul under}}";
    var backend = Realize(box);

    var runs = RtfSerializer.Parse(box.Rtf).Paragraphs.Single().Runs;
    Assert.Multiple(() => {
      Assert.That(box.Text, Is.EqualTo("under and plain"));
      Assert.That(backend.Created.OfType<HeadlessRichTextBoxPeer>().Single().Text, Is.EqualTo("under and plain"));
      Assert.That(runs[0].Style, Is.EqualTo(FontStyle.Underline));
    });
  }
}
