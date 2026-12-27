using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="RichTextBox.SelectionType"/> (#766): the selection's kind, as Rich Edit's <c>EM_SELECTIONTYPE</c> reports it.</summary>
[TestFixture]
internal sealed class RichTextBoxSelectionTypeTests {
  [TestCase(0, 0, RichTextBoxSelectionTypes.Empty)]
  [TestCase(2, 1, RichTextBoxSelectionTypes.Text)]
  [TestCase(1, 3, RichTextBoxSelectionTypes.Text | RichTextBoxSelectionTypes.MultiChar)]
  public void The_selection_type_follows_the_selected_length(int start, int length, RichTextBoxSelectionTypes expected) {
    var box = new RichTextBox { Text = "abcdef" };
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, new HeadlessBackend());

    box.Select(start, length);

    Assert.That(box.SelectionType, Is.EqualTo(expected));
  }

  [Test]
  public void An_unrealized_box_answers_from_its_buffered_selection() {
    var box = new RichTextBox { Text = "abcdef" };

    box.Select(0, 4);

    Assert.That(box.SelectionType, Is.EqualTo(RichTextBoxSelectionTypes.Text | RichTextBoxSelectionTypes.MultiChar));
  }

  [Test]
  public void The_values_are_the_WinForms_ones() {
    Assert.That(
      new[] { (int)RichTextBoxSelectionTypes.Empty, (int)RichTextBoxSelectionTypes.Text, (int)RichTextBoxSelectionTypes.Object, (int)RichTextBoxSelectionTypes.MultiChar, (int)RichTextBoxSelectionTypes.MultiObject },
      Is.EqualTo(new[] { 0, 1, 2, 4, 8 }));
  }
}
