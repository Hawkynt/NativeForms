using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="RichTextBox.LanguageOption"/> (#766): the Rich Edit language options, held by the widget where it has them.</summary>
[TestFixture]
internal sealed class RichTextBoxLanguageOptionTests {
  private static HeadlessRichTextBoxPeer Realize(RichTextBox box) {
    var form = new Form();
    form.Controls.Add(box);
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessRichTextBoxPeer>().Single();
  }

  [Test]
  public void The_default_is_AutoFont_and_DualFont_as_in_WinForms()
      => Assert.That(new RichTextBox().LanguageOption, Is.EqualTo(RichTextBoxLanguageOptions.AutoFont | RichTextBoxLanguageOptions.DualFont));

  [Test]
  public void A_value_set_before_realization_reaches_the_widget() {
    var box = new RichTextBox { LanguageOption = RichTextBoxLanguageOptions.AutoKeyboard };

    var peer = Realize(box);

    Assert.That(peer.LanguageOptions, Is.EqualTo((int)RichTextBoxLanguageOptions.AutoKeyboard));
  }

  [Test]
  public void A_value_set_while_realized_goes_straight_to_the_widget() {
    var box = new RichTextBox();
    var peer = Realize(box);

    box.LanguageOption = RichTextBoxLanguageOptions.UIFonts | RichTextBoxLanguageOptions.AutoFontSizeAdjust;

    Assert.That(peer.LanguageOptions, Is.EqualTo(0x30));
  }

  [Test]
  public void A_widget_that_holds_the_options_is_the_one_read() {
    var box = new RichTextBox();
    var peer = Realize(box);
    peer.KeepsLanguageOptions = true;
    peer.SetLanguageOptions((int)RichTextBoxLanguageOptions.ImeCancelComplete);

    Assert.That(box.LanguageOption, Is.EqualTo(RichTextBoxLanguageOptions.ImeCancelComplete));
  }

  [Test]
  public void The_values_are_the_WinForms_ones() {
    Assert.That(
      new[] {
        (int)RichTextBoxLanguageOptions.AutoKeyboard, (int)RichTextBoxLanguageOptions.AutoFont, (int)RichTextBoxLanguageOptions.ImeCancelComplete,
        (int)RichTextBoxLanguageOptions.ImeAlwaysSendNotify, (int)RichTextBoxLanguageOptions.AutoFontSizeAdjust, (int)RichTextBoxLanguageOptions.UIFonts,
        (int)RichTextBoxLanguageOptions.DualFont,
      },
      Is.EqualTo(new[] { 0x01, 0x02, 0x04, 0x08, 0x10, 0x20, 0x80 }));
  }
}
