namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>OnSelectedIndexChanged</c> lives on <see cref="ListControl"/> as in WinForms (#765): a list box or combo box
/// subclass overrides it, sees every selection change and, calling the base, keeps <c>SelectedIndexChanged</c> and
/// <see cref="ListControl.SelectedValueChanged"/> coming.
/// </summary>
[TestFixture]
internal sealed class ListControlSelectedIndexChangedTests {
  private sealed class CountingListBox : ListBox {
    public int Seen;

    protected override void OnSelectedIndexChanged(EventArgs e) {
      ++this.Seen;
      base.OnSelectedIndexChanged(e);
    }
  }

  private sealed class CountingComboBox : ComboBox {
    public int Seen;

    protected override void OnSelectedIndexChanged(EventArgs e) {
      ++this.Seen;
      base.OnSelectedIndexChanged(e);
    }
  }

  [Test]
  public void Given_a_list_box_override_When_the_selection_moves_Then_it_and_both_events_see_it() {
    var list = new CountingListBox();
    list.Items.AddRange(["a", "b"]);
    var index = 0;
    var value = 0;
    list.SelectedIndexChanged += (_, _) => ++index;
    list.SelectedValueChanged += (_, _) => ++value;

    list.SelectedIndex = 1;

    Assert.That((list.Seen, index, value), Is.EqualTo((1, 1, 1)));
  }

  [Test]
  public void Given_a_combo_box_override_When_the_selection_moves_Then_it_and_both_events_see_it() {
    var combo = new CountingComboBox();
    combo.Items.AddRange(["a", "b"]);
    var index = 0;
    var value = 0;
    combo.SelectedIndexChanged += (_, _) => ++index;
    combo.SelectedValueChanged += (_, _) => ++value;

    combo.SelectedIndex = 1;

    Assert.That((combo.Seen, index, value), Is.EqualTo((1, 1, 1)));
  }
}
