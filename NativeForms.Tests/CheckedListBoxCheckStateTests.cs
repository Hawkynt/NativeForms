using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The three check states of a <see cref="CheckedListBox"/> (#765), as Windows Forms has them:
/// <see cref="CheckedListBox.GetItemCheckState"/>/<see cref="CheckedListBox.SetItemCheckState"/>, an indeterminate
/// item counting as checked, <see cref="ItemCheckEventArgs"/> in <see cref="CheckState"/>s and the <c>Items.Add</c>
/// overloads with a check state.
/// </summary>
[TestFixture]
internal sealed class CheckedListBoxCheckStateTests {
  private static CheckedListBox List(params string[] items) {
    var list = new CheckedListBox();
    foreach (var item in items)
      list.Items.Add(item);

    return list;
  }

  [Test]
  public void Given_an_indeterminate_item_Then_it_reads_as_checked_and_is_among_the_checked_ones() {
    var list = List("a", "b", "c");
    list.SetItemCheckState(1, CheckState.Indeterminate);
    list.SetItemCheckState(2, CheckState.Checked);
    Assert.Multiple(() => {
      Assert.That(list.GetItemCheckState(0), Is.EqualTo(CheckState.Unchecked));
      Assert.That(list.GetItemCheckState(1), Is.EqualTo(CheckState.Indeterminate));
      Assert.That(list.GetItemChecked(1), Is.True);
      Assert.That(list.CheckedIndices, Is.EqualTo(new[] { 1, 2 }));
      Assert.That(list.CheckedItems, Is.EqualTo(new[] { "b", "c" }));
    });
  }

  [Test]
  public void Given_a_state_change_Then_ItemCheck_carries_both_states_and_can_redirect_it() {
    var list = List("a");
    var seen = new List<(CheckState Current, CheckState New)>();
    list.ItemCheck += (_, e) => {
      seen.Add((e.CurrentValue, e.NewValue));
      if (e.NewValue == CheckState.Checked)
        e.NewValue = CheckState.Indeterminate;
    };

    list.SetItemCheckState(0, CheckState.Checked);
    list.SetItemChecked(0, false);
    Assert.Multiple(() => {
      Assert.That(seen, Is.EqualTo(new[] { (CheckState.Unchecked, CheckState.Checked), (CheckState.Indeterminate, CheckState.Unchecked) }));
      Assert.That(list.GetItemCheckState(0), Is.EqualTo(CheckState.Unchecked));
    });
  }

  [Test]
  public void Given_an_indeterminate_item_When_toggled_by_Space_Then_it_unchecks_as_in_WinForms() {
    var list = List("a");
    list.Bounds = new(0, 0, 120, 44);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(list);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    list.SetItemCheckState(0, CheckState.Indeterminate);
    canvas.RaiseMouseDown(10, 5); // selects row 0; the first click on a row does not toggle
    Assert.That(list.GetItemCheckState(0), Is.EqualTo(CheckState.Indeterminate));
    canvas.RaiseKeyDown(Keys.Space);
    Assert.That(list.GetItemCheckState(0), Is.EqualTo(CheckState.Unchecked));
  }

  [Test]
  public void Given_items_added_with_a_check_state_Then_they_start_in_it_and_the_index_is_returned() {
    var list = new CheckedListBox();
    var first = list.Items.Add("a", CheckState.Indeterminate);
    var second = list.Items.Add("b", true);
    var third = list.Items.Add("c", false);
    Assert.Multiple(() => {
      Assert.That((first, second, third), Is.EqualTo((0, 1, 2)));
      Assert.That(Enumerable.Range(0, 3).Select(list.GetItemCheckState),
        Is.EqualTo(new[] { CheckState.Indeterminate, CheckState.Checked, CheckState.Unchecked }));
    });
  }

  [Test]
  public void Given_a_sorted_list_Then_an_item_added_with_a_state_keeps_it_where_it_is_placed() {
    var list = new CheckedListBox { Sorted = true };
    list.Items.Add("b");
    var index = list.Items.Add("a", CheckState.Checked);
    Assert.Multiple(() => {
      Assert.That(index, Is.Zero);
      Assert.That(list.GetItemCheckState(0), Is.EqualTo(CheckState.Checked));
      Assert.That(list.GetItemCheckState(1), Is.EqualTo(CheckState.Unchecked));
    });
  }

  [Test]
  public void Given_the_items_of_a_plain_list_box_Then_adding_with_a_check_state_is_refused() {
    var list = new ListBox();
    Assert.That(() => list.Items.Add("a", CheckState.Checked), Throws.InvalidOperationException);
  }
}
