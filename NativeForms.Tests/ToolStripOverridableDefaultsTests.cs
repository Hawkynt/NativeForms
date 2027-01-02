namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The Windows Forms defaults a derived strip or item overrides (<c>DefaultAutoToolTip</c>, <c>DefaultDisplayStyle</c>,
/// <c>DefaultShowItemToolTips</c>), the split button's public <c>OnButtonDoubleClick</c>, the settable <c>Owner</c> and
/// <c>ToolStripComboBox.AutoCompleteCustomSource</c>.
/// </summary>
[TestFixture]
internal sealed class ToolStripOverridableDefaultsTests {
  private sealed class IconButton : ToolStripButton {
    protected override bool DefaultAutoToolTip => false;

    protected override ToolStripItemDisplayStyle DefaultDisplayStyle => ToolStripItemDisplayStyle.Image;
  }

  private sealed class QuietStrip : ToolStrip {
    protected override bool DefaultShowItemToolTips => false;
  }

  private sealed class TippedMenu : MenuStrip {
    protected override bool DefaultShowItemToolTips => true;
  }

  [Test]
  public void Given_overridden_defaults_Then_an_item_and_a_strip_nobody_set_them_on_use_them() {
    var button = new IconButton();

    Assert.Multiple(() => {
      Assert.That((button.AutoToolTip, button.DisplayStyle), Is.EqualTo((false, ToolStripItemDisplayStyle.Image)));
      Assert.That((new ToolStripButton().AutoToolTip, new ToolStripButton().DisplayStyle), Is.EqualTo((true, ToolStripItemDisplayStyle.ImageAndText)));
      Assert.That(new QuietStrip().ShowItemToolTips, Is.False);
      Assert.That(new TippedMenu().ShowItemToolTips, Is.True);
      Assert.That(new ToolStrip().ShowItemToolTips, Is.True);
    });

    button.DisplayStyle = ToolStripItemDisplayStyle.Text;
    Assert.That(button.DisplayStyle, Is.EqualTo(ToolStripItemDisplayStyle.Text), "a set value wins over the default");
  }

  [Test]
  public void Given_a_split_button_When_OnButtonDoubleClick_is_called_from_outside_Then_ButtonDoubleClick_is_raised() {
    var split = new ToolStripSplitButton("Open");
    var raised = 0;
    split.ButtonDoubleClick += (_, _) => ++raised;

    split.OnButtonDoubleClick(EventArgs.Empty);

    Assert.That(raised, Is.EqualTo(1));
  }

  [Test]
  public void Given_an_item_When_its_Owner_is_set_Then_it_moves_to_the_end_of_that_strip_and_null_takes_it_off() {
    var (first, second) = (new ToolStrip(), new ContextMenuStrip());
    var other = new ToolStripButton("other");
    second.Items.Add(other);
    var item = new ToolStripButton("Go");
    first.Items.Add(item);

    item.Owner = second;
    Assert.Multiple(() => {
      Assert.That(item.Owner, Is.SameAs(second));
      Assert.That(first.Items, Is.Empty);
      Assert.That(second.Items, Is.EqualTo(new ToolStripItem[] { other, item }));
    });

    item.Owner = second;
    Assert.That(second.Items, Has.Count.EqualTo(2), "the same owner keeps it where it is");

    item.Owner = null;
    Assert.Multiple(() => {
      Assert.That(item.Owner, Is.Null);
      Assert.That(second.Items, Is.EqualTo(new ToolStripItem[] { other }));
    });
  }

  [Test]
  public void Given_a_combo_item_When_a_custom_source_is_assigned_Then_the_hosted_combo_completes_from_it() {
    var item = new ToolStripComboBox();
    var source = new AutoCompleteStringCollection { "alpha", "beta" };

    item.AutoCompleteCustomSource = source;

    Assert.Multiple(() => {
      Assert.That(item.AutoCompleteCustomSource, Is.SameAs(source));
      Assert.That(item.ComboBox.AutoCompleteCustomSource, Is.SameAs(source));
    });
  }
}
