using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="RichTextBox.RichTextShortcutsEnabled"/> (#766): the rich edit's alignment shortcuts, as WinForms turns them off.</summary>
[TestFixture]
internal sealed class RichTextBoxShortcutsTests {
  private static (RichTextBox Box, HeadlessRichTextBoxPeer Peer) Realized(bool enabled) {
    var box = new RichTextBox { RichTextShortcutsEnabled = enabled };
    var form = new Form();
    form.Controls.Add(box);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return (box, backend.Created.OfType<HeadlessRichTextBoxPeer>().Single());
  }

  [Test]
  public void The_shortcuts_are_on_by_default() => Assert.That(new RichTextBox().RichTextShortcutsEnabled, Is.True);

  [TestCase(Keys.L)]
  [TestCase(Keys.E)]
  [TestCase(Keys.R)]
  [TestCase(Keys.J)]
  public void Turned_off_the_alignment_shortcuts_are_swallowed(Keys key) {
    var (box, peer) = Realized(enabled: false);
    var seen = false;
    box.KeyDown += (_, _) => seen = true;

    Assert.That(peer.SimulateKeyDown(key, KeyModifiers.Control), Is.True);
    Assert.That(seen, Is.False);
  }

  [Test]
  public void Turned_on_they_reach_the_editor() {
    var (_, peer) = Realized(enabled: true);

    Assert.That(peer.SimulateKeyDown(Keys.E, KeyModifiers.Control), Is.False);
  }

  [Test]
  public void Other_shortcuts_are_left_alone() {
    var (_, peer) = Realized(enabled: false);

    Assert.Multiple(() => {
      Assert.That(peer.SimulateKeyDown(Keys.C, KeyModifiers.Control), Is.False);
      Assert.That(peer.SimulateKeyDown(Keys.E, KeyModifiers.Control | KeyModifiers.Shift), Is.False);
      Assert.That(peer.SimulateKeyDown(Keys.E), Is.False);
    });
  }
}
