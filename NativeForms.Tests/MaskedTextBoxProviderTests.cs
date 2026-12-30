using System.Globalization;
using Hawkynt.NativeForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="MaskedTextBox.FormatProvider"/> and <see cref="MaskedTextBox.MaskedTextProvider"/> (#766): validation
/// parsing with a provider of its own, and the box's state as the .NET mask provider.
/// </summary>
[TestFixture]
internal sealed class MaskedTextBoxProviderTests {
  [Test]
  public void FormatProvider_is_null_by_default() => Assert.That(new MaskedTextBox().FormatProvider, Is.Null);

  [Test]
  public void Validation_parses_with_the_FormatProvider_when_one_is_set() {
    var box = new MaskedTextBox { Culture = CultureInfo.InvariantCulture, Mask = "00.00.0000", ValidatingType = typeof(DateTime) };
    box.Text = "25122024";

    Assert.That(box.ValidateText(), Is.Null, "the invariant culture reads 25 as the month");

    var dayFirst = (DateTimeFormatInfo)CultureInfo.InvariantCulture.DateTimeFormat.Clone();
    dayFirst.ShortDatePattern = "dd.MM.yyyy";
    dayFirst.DateSeparator = ".";
    box.FormatProvider = dayFirst;
    Assert.That(box.ValidateText(), Is.EqualTo(new DateTime(2024, 12, 25)));
  }

  [Test]
  public void MaskedTextProvider_is_null_without_a_mask() => Assert.That(new MaskedTextBox().MaskedTextProvider, Is.Null);

  [Test]
  public void MaskedTextProvider_carries_the_mask_the_settings_and_the_input() {
    var box = new MaskedTextBox { Culture = CultureInfo.InvariantCulture, Mask = "(000) 000-0000", PromptChar = '#', AsciiOnly = true };
    box.Text = "555123";

    var provider = box.MaskedTextProvider!;

    Assert.Multiple(() => {
      Assert.That(provider.Mask, Is.EqualTo("(000) 000-0000"));
      Assert.That(provider.PromptChar, Is.EqualTo('#'));
      Assert.That(provider.AsciiOnly, Is.True);
      Assert.That(provider.Culture, Is.EqualTo(CultureInfo.InvariantCulture));
      Assert.That(provider.ToDisplayString(), Is.EqualTo("(555) 123-####"));
      Assert.That(provider.AssignedEditPositionCount, Is.EqualTo(6));
    });
  }

  [Test]
  public void Changing_the_copy_leaves_the_box_alone() {
    var box = new MaskedTextBox { Mask = "000" };
    box.Text = "12";

    box.MaskedTextProvider!.Set("999");

    Assert.That(box.GetTextWithoutPromptOrLiterals(), Is.EqualTo("12"));
  }
}
