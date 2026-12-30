using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="RichTextBox.SelectionTabs"/> (#766): the tab stops of a paragraph in pixels, carried by the RTF subset as
/// <c>\tx</c> in twips.
/// </summary>
[TestFixture]
internal sealed class RichTextBoxTabsTests {
  private static RichTextBox Realized(string text) {
    var box = new RichTextBox { Text = text };
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, new HeadlessBackend());
    return box;
  }

  [Test]
  public void Tab_stops_are_written_as_tx_in_twips_and_read_back() {
    var document = RichDocument.FromPlainText("a\tb");
    document.Paragraphs[0].Tabs = [40, 100];

    var rtf = RtfSerializer.Write(document);

    Assert.Multiple(() => {
      Assert.That(rtf, Does.Contain(@"\tx600\tx1500"));
      Assert.That(RtfSerializer.Parse(rtf).Paragraphs[0].Tabs, Is.EqualTo(new[] { 40, 100 }));
    });
  }

  [Test]
  public void A_new_paragraph_keeps_the_tab_stops_until_pard() {
    var document = RtfSerializer.Parse(@"{\rtf1\pard\tx300\tx600 a\par b\par\pard c}");

    Assert.That(document.Paragraphs.Select(p => p.Tabs.Length), Is.EqualTo(new[] { 2, 2, 0 }));
  }

  [Test]
  public void Tab_stops_of_other_writers_with_kinds_and_leaders_are_read() {
    var document = RtfSerializer.Parse(@"{\rtf1\pard\tqr\tldot\tx1500\tqc\tx3000 a}");

    Assert.That(document.Paragraphs[0].Tabs, Is.EqualTo(new[] { 100, 200 }));
  }

  [Test]
  public void SelectionTabs_formats_every_paragraph_the_selection_touches() {
    var box = Realized("one\ntwo\nthree");
    box.Select(1, 5);

    box.SelectionTabs = [20, 60];

    Assert.Multiple(() => {
      Assert.That(box.SelectionTabs, Is.EqualTo(new[] { 20, 60 }));
      Assert.That(RtfSerializer.Parse(box.Rtf).Paragraphs.Select(p => p.Tabs.Length), Is.EqualTo(new[] { 2, 2, 0 }));
      Assert.That(box.Text, Is.EqualTo("one\ntwo\nthree"));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((1, 5)));
    });
  }

  [Test]
  public void A_paragraph_without_tab_stops_reads_an_empty_array() {
    var box = Realized("abc");

    Assert.That(box.SelectionTabs, Is.Empty);
  }

  [Test]
  public void Null_or_empty_clears_the_tab_stops() {
    var box = Realized("abc");
    box.SelectionTabs = [30];

    box.SelectionTabs = null!;

    Assert.That(box.SelectionTabs, Is.Empty);
  }

  [Test]
  public void More_than_32_tab_stops_throw()
    => Assert.That(() => new RichTextBox().SelectionTabs = new int[33], Throws.InstanceOf<ArgumentOutOfRangeException>());

  [Test]
  public void SelectionTabs_works_on_an_unrealized_box() {
    var box = new RichTextBox { Text = "a\tb" };

    box.SelectionTabs = [50];

    Assert.Multiple(() => {
      Assert.That(box.SelectionTabs, Is.EqualTo(new[] { 50 }));
      Assert.That(box.Text, Is.EqualTo("a\tb"));
    });
  }

  [Test]
  public void Tab_stops_survive_a_selected_rtf_copy() {
    var box = Realized("a\tb\nc");
    box.Select(0, 1);
    box.SelectionTabs = [70];
    box.SelectAll();
    var copied = box.SelectedRtf;

    var other = Realized("");
    other.SelectedRtf = copied;
    other.Select(0, 0);

    Assert.That(other.SelectionTabs, Is.EqualTo(new[] { 70 }));
  }
}
