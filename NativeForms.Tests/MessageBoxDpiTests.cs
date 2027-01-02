using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #149: the owner-drawn message box lays out at the display's scale — its paddings, icon and
/// buttons grow with the DPI, so nothing is cut off at 150 % — and shows the message exactly as
/// written, ampersands included.
/// </summary>
[TestFixture]
internal sealed class MessageBoxDpiTests {
  private static MessageBoxForm Box(double scale, string text, MessageBoxIcon icon = MessageBoxIcon.Information, string[]? buttons = null)
      => new(new HeadlessBackend { DpiScale = scale }, text, "Title", null, icon, buttons ?? ["OK", "Cancel"], 0, 1);

  private static Label MessageLabel(Form form) => form.Controls.OfType<Label>().Single();

  private static Button[] Buttons(Form form) => form.Controls.OfType<Button>().ToArray();

  [TestCase(1.0)]
  [TestCase(1.25)]
  [TestCase(1.5)]
  [TestCase(2.0)]
  public void Every_part_lies_inside_the_client_area(double scale) {
    var form = Box(scale, "A message long enough to wrap onto a second line once the box reaches its widest text column, which it does.");
    var client = new Rectangle(Point.Empty, form.ClientSize);

    Assert.That(form.Controls.Cast<Control>().Where(c => !client.Contains(c.Bounds)).Select(c => $"{c.GetType().Name} {c.Bounds}"), Is.Empty);
  }

  [Test]
  public void At_150_percent_the_button_height_padding_and_icon_are_one_and_a_half_times_the_96_dpi_values() {
    var baseline = Box(1.0, "Hello");
    var scaled = Box(1.5, "Hello");

    var baseButton = Buttons(baseline)[0].Bounds;
    var button = Buttons(scaled)[0].Bounds;
    var baseIcon = baseline.Controls.OfType<MessageBoxIconGlyph>().Single().Bounds;
    var icon = scaled.Controls.OfType<MessageBoxIconGlyph>().Single().Bounds;

    Assert.Multiple(() => {
      Assert.That(button.Height, Is.EqualTo(baseButton.Height * 1.5).Within(1), "button height");
      Assert.That(icon.Width, Is.EqualTo(baseIcon.Width * 1.5).Within(1), "icon size");
      Assert.That(icon.X, Is.EqualTo(baseIcon.X * 1.5).Within(1), "padding");
      Assert.That(button.Width, Is.GreaterThanOrEqualTo(baseButton.Width * 1.5 - 1), "minimum button width");
    });
  }

  [Test]
  public void At_scale_one_the_layout_is_the_96_dpi_one() {
    var form = Box(1.0, "Hello");

    Assert.Multiple(() => {
      Assert.That(Buttons(form)[0].Height, Is.EqualTo(26));
      Assert.That(form.Controls.OfType<MessageBoxIconGlyph>().Single().Bounds, Is.EqualTo(new Rectangle(16, 16, 32, 32)));
    });
  }

  [Test]
  public void A_two_line_message_gets_room_for_both_lines() {
    var form = Box(1.5, "first line\nsecond line", MessageBoxIcon.None);
    var label = MessageLabel(form);

    Assert.That(label.Height, Is.GreaterThanOrEqualTo(2 * 16), "two lines of the headless 16-px line height");
  }

  [Test]
  public void The_message_shows_an_ampersand_as_written() {
    var form = Box(1.0, "Save & close");
    var label = MessageLabel(form);

    Assert.Multiple(() => {
      Assert.That(label.Text, Is.EqualTo("Save & close"));
      Assert.That(label.UseMnemonic, Is.False);
    });
  }

  [Test]
  public void Button_captions_keep_their_mnemonics() {
    var form = Box(1.0, "Hello", buttons: ["&Retry", "Cancel"]);

    Assert.That(Buttons(form)[0].Text, Is.EqualTo("&Retry"));
  }

  [Test]
  public void An_empty_message_without_an_icon_is_still_laid_out() {
    var form = Box(1.5, string.Empty, MessageBoxIcon.None, ["OK"]);

    Assert.Multiple(() => {
      Assert.That(form.ClientSize.Width, Is.GreaterThan(0));
      Assert.That(Buttons(form).Single().Bounds.Bottom, Is.LessThanOrEqualTo(form.ClientSize.Height));
    });
  }
}
