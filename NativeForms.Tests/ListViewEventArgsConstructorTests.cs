namespace Hawkynt.NativeForms.Tests;

/// <summary>The WinForms constructors of the list view's event arguments that code builds itself (#765).</summary>
[TestFixture]
internal sealed class ListViewEventArgsConstructorTests {
  [Test]
  public void Given_a_label_edit_made_from_an_index_Then_it_has_no_label_and_is_not_cancelled() {
    var e = new LabelEditEventArgs(3);
    Assert.Multiple(() => {
      Assert.That(e.Item, Is.EqualTo(3));
      Assert.That(e.Label, Is.Null);
      Assert.That(e.CancelEdit, Is.False);
    });
  }

  [TestCase(true)]
  [TestCase(false)]
  public void Given_a_column_resize_made_with_a_cancel_flag_Then_it_starts_cancelled_or_not(bool cancel) {
    var e = new ColumnWidthChangingEventArgs(1, 80, cancel);
    Assert.Multiple(() => {
      Assert.That(e.ColumnIndex, Is.EqualTo(1));
      Assert.That(e.NewWidth, Is.EqualTo(80));
      Assert.That(e.Cancel, Is.EqualTo(cancel));
    });
  }
}
