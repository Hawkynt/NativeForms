using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="RichTextBox.Find(string)"/> and its overloads (#766): the Rich Edit <c>EM_FINDTEXT</c> semantics
/// WinForms exposes, searched in the core over <see cref="TextBox.Text"/> so every backend answers alike.
/// </summary>
[TestFixture]
internal sealed class RichTextBoxFindTests {
  private const string Sample = "The cat sat on the Cathedral mat; the cat left.";

  private static RichTextBox Realized(string text) {
    var box = new RichTextBox { Text = text };
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, new HeadlessBackend());
    return box;
  }

  [Test]
  public void Find_returns_the_first_match_ignoring_case_and_selects_it() {
    var box = Realized(Sample);

    var found = box.Find("CAT");

    Assert.That(found, Is.EqualTo(4));
    Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((4, 3)));
  }

  [Test]
  public void MatchCase_skips_matches_that_differ_in_case() {
    var box = Realized(Sample);

    Assert.That(box.Find("Cat", RichTextBoxFinds.MatchCase), Is.EqualTo(19));
  }

  [Test]
  public void WholeWord_skips_matches_inside_a_longer_word() {
    var box = Realized("Cathedral, cat");

    Assert.That(box.Find("cat", RichTextBoxFinds.WholeWord), Is.EqualTo(11));
  }

  [Test]
  public void NoHighlight_leaves_the_selection_alone() {
    var box = Realized(Sample);
    box.Select(1, 0);

    var found = box.Find("sat", RichTextBoxFinds.NoHighlight);

    Assert.That(found, Is.EqualTo(8));
    Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((1, 0)));
  }

  [Test]
  public void A_start_index_searches_from_there_to_the_end() {
    var box = Realized(Sample);

    Assert.That(box.Find("cat", 5, RichTextBoxFinds.None), Is.EqualTo(19));
  }

  [Test]
  public void A_range_only_finds_matches_that_end_inside_it() {
    var box = Realized(Sample);

    Assert.Multiple(() => {
      Assert.That(box.Find("cat", 5, 21, RichTextBoxFinds.None), Is.EqualTo(-1));
      Assert.That(box.Find("cat", 5, 22, RichTextBoxFinds.None), Is.EqualTo(19));
    });
  }

  [Test]
  public void Reverse_finds_the_last_match_in_the_range() {
    var box = Realized(Sample);

    Assert.Multiple(() => {
      Assert.That(box.Find("cat", 0, -1, RichTextBoxFinds.Reverse), Is.EqualTo(38));
      Assert.That(box.Find("cat", 0, 30, RichTextBoxFinds.Reverse | RichTextBoxFinds.MatchCase), Is.EqualTo(4));
    });
  }

  [Test]
  public void An_empty_range_searches_the_whole_text() {
    var box = Realized(Sample);

    Assert.That(box.Find("left", 10, 10, RichTextBoxFinds.None), Is.EqualTo(42));
  }

  [Test]
  public void A_missing_string_returns_minus_one_and_keeps_the_selection() {
    var box = Realized(Sample);
    box.Select(2, 1);

    Assert.That(box.Find("dog"), Is.EqualTo(-1));
    Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((2, 1)));
  }

  [Test]
  public void Find_works_before_the_box_is_realized() {
    var box = new RichTextBox { Text = Sample };

    Assert.That(box.Find("mat"), Is.EqualTo(29));
    Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((29, 3)));
  }

  [Test]
  public void Bad_arguments_throw_as_in_WinForms() {
    var box = new RichTextBox { Text = "abc" };

    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => box.Find((string)null!));
      Assert.Throws<ArgumentOutOfRangeException>(() => box.Find("a", -1, RichTextBoxFinds.None));
      Assert.Throws<ArgumentOutOfRangeException>(() => box.Find("a", 4, RichTextBoxFinds.None));
      Assert.Throws<ArgumentOutOfRangeException>(() => box.Find("a", 0, -2, RichTextBoxFinds.None));
      Assert.Throws<ArgumentException>(() => box.Find("a", 2, 1, RichTextBoxFinds.None));
      Assert.Throws<ArgumentNullException>(() => box.Find((char[])null!));
      Assert.Throws<ArgumentOutOfRangeException>(() => box.Find(['a'], 4));
      Assert.Throws<ArgumentOutOfRangeException>(() => box.Find(['a'], 2, 1));
    });
  }

  [Test]
  public void A_character_set_finds_the_first_character_of_it_without_selecting() {
    var box = Realized("hello, world; bye");
    box.Select(0, 0);

    Assert.Multiple(() => {
      Assert.That(box.Find([';', ',']), Is.EqualTo(5));
      Assert.That(box.Find([';', ','], 6), Is.EqualTo(12));
      Assert.That(box.Find([';'], 0, 10), Is.EqualTo(-1));
      Assert.That(box.Find(['x']), Is.EqualTo(-1));
      Assert.That(box.Find([]), Is.EqualTo(-1));
      Assert.That((box.SelectionStart, box.SelectionLength), Is.EqualTo((0, 0)));
    });
  }
}
