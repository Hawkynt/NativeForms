namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ToolStripItem.UseMnemonic"/> decides whether <c>&amp;</c> in a caption marks a mnemonic
/// or is shown as typed: a status label holding a path such as <c>F:\F&amp;T</c> must show it intact.
/// </summary>
[TestFixture]
internal sealed class ToolStripMnemonicTests {
  [Test]
  public void A_status_label_shows_ampersands_as_typed() {
    var label = new ToolStripStatusLabel(@"F:\F&T\report.ftv");

    Assert.Multiple(() => {
      Assert.That(label.UseMnemonic, Is.False);
      Assert.That(label.DisplayText, Is.EqualTo(@"F:\F&T\report.ftv"));
      Assert.That(label.MnemonicIndex, Is.EqualTo(-1));
    });
  }

  [Test]
  public void A_menu_item_still_parses_its_mnemonic_by_default() {
    var item = new ToolStripMenuItem("&File");

    Assert.Multiple(() => {
      Assert.That(item.UseMnemonic, Is.True);
      Assert.That(item.DisplayText, Is.EqualTo("File"));
      Assert.That(item.MnemonicIndex, Is.Zero);
    });
  }

  [Test]
  public void Turning_mnemonics_off_shows_the_caption_verbatim_and_drops_the_mnemonic() {
    var item = new ToolStripButton("&Save && Close");

    item.UseMnemonic = false;

    Assert.Multiple(() => {
      Assert.That(item.DisplayText, Is.EqualTo("&Save && Close"));
      Assert.That(item.MnemonicIndex, Is.EqualTo(-1));
      Assert.That(item.MnemonicPrefix, Is.Empty);
      Assert.That(item.MnemonicCharText, Is.Empty);
    });
  }

  [Test]
  public void Turning_mnemonics_back_on_reparses_the_caption() {
    var label = new ToolStripStatusLabel("&Ready && waiting");

    label.UseMnemonic = true;

    Assert.Multiple(() => {
      Assert.That(label.DisplayText, Is.EqualTo("Ready & waiting"));
      Assert.That(label.MnemonicIndex, Is.Zero);
    });
  }

  [Test]
  public void Toggling_notifies_the_owning_strip() {
    var strip = new StatusStrip();
    var label = new ToolStripStatusLabel("a&b");
    strip.Items.Add(label);
    var changes = 0;
    strip.Items.Changed += (_, _) => ++changes;

    label.UseMnemonic = true;
    label.UseMnemonic = true; // no change, no notification

    Assert.That(changes, Is.EqualTo(1));
  }
}
