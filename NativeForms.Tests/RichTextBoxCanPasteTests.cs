using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="RichTextBox.CanPaste"/> (#766): whether <see cref="TextBox.Paste()"/> would put something in from the
/// clipboard for a format — the text formats while the clipboard holds text, never in a read-only box.
/// </summary>
[TestFixture]
internal sealed class RichTextBoxCanPasteTests {
  private static (RichTextBox Box, HeadlessBackend Backend) Realized() {
    var box = new RichTextBox();
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    return (box, backend);
  }

  [TestCase(DataFormats.Text)]
  [TestCase(DataFormats.UnicodeText)]
  [TestCase(DataFormats.Rtf)]
  public void A_text_format_can_be_pasted_while_the_clipboard_holds_text(string format) {
    var (box, backend) = Realized();
    backend.ClipboardText = "hello";

    Assert.That(box.CanPaste(format), Is.True);
  }

  [Test]
  public void Nothing_can_be_pasted_from_an_empty_clipboard() {
    var (box, backend) = Realized();
    backend.ClipboardText = null;

    Assert.That(box.CanPaste(DataFormats.Text), Is.False);
  }

  [TestCase(DataFormats.Bitmap)]
  [TestCase(DataFormats.FileDrop)]
  [TestCase("Embedded Object")]
  public void Formats_the_box_does_not_paste_cannot_be_pasted(string format) {
    var (box, backend) = Realized();
    backend.ClipboardText = "hello";

    Assert.That(box.CanPaste(format), Is.False);
  }

  [Test]
  public void A_read_only_box_pastes_nothing() {
    var (box, backend) = Realized();
    backend.ClipboardText = "hello";
    box.ReadOnly = true;

    Assert.That(box.CanPaste(DataFormats.Text), Is.False);
  }
}
