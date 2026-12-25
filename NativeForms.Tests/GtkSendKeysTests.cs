using Hawkynt.NativeForms.Backends.Gtk;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The key symbols GTK's <c>SendKeys</c> puts on the GDK queue (#578): each virtual key's unshifted symbol, the inverse
/// of the canvas's key mapping, and the control characters a <c>SendKeys</c> string can hold.
/// </summary>
[TestFixture]
public sealed class GtkSendKeysTests {
  [TestCase(Keys.A, 'a')]
  [TestCase(Keys.Z, 'z')]
  [TestCase(Keys.D0, '0')]
  [TestCase(Keys.D9, '9')]
  [TestCase(Keys.Space, ' ')]
  [TestCase(Keys.OemSemicolon, ';')]
  [TestCase(Keys.OemQuotes, '\'')]
  [TestCase(Keys.OemPipe, '\\')]
  [TestCase(Keys.Oemplus, '=')]
  [TestCase(Keys.OemMinus, '-')]
  public void A_printable_key_sends_its_unshifted_symbol(Keys key, char symbol)
    => Assert.That(GtkBackend.KeyvalOf(key), Is.EqualTo((uint)symbol));

  [TestCase(Keys.Enter, 0xff0du)]
  [TestCase(Keys.Tab, 0xff09u)]
  [TestCase(Keys.Back, 0xff08u)]
  [TestCase(Keys.Escape, 0xff1bu)]
  [TestCase(Keys.Delete, 0xffffu)]
  [TestCase(Keys.Left, 0xff51u)]
  [TestCase(Keys.F1, 0xffbeu)]
  [TestCase(Keys.F12, 0xffc9u)]
  [TestCase(Keys.F24, 0xffd5u)]
  [TestCase(Keys.NumPad0, 0xffb0u)]
  [TestCase(Keys.NumPad9, 0xffb9u)]
  [TestCase(Keys.Add, 0xffabu)]
  [TestCase(Keys.CapsLock, 0xffe5u)]
  [TestCase(Keys.ShiftKey, 0xffe1u)]
  [TestCase(Keys.ControlKey, 0xffe3u)]
  [TestCase(Keys.Menu, 0xffe9u)]
  public void A_named_key_sends_its_GDK_symbol(Keys key, uint keyval)
    => Assert.That(GtkBackend.KeyvalOf(key), Is.EqualTo(keyval));

  [Test]
  public void Every_key_the_canvas_maps_maps_back_to_itself() {
    for (var keyval = 0u; keyval < 0x10000; ++keyval) {
      var key = GtkCanvasPeer.ToKey(keyval);
      if (key == Keys.None || keyval is >= 'A' and <= 'Z')
        continue;

      Assert.That(GtkCanvasPeer.ToKey(GtkBackend.KeyvalOf(key)), Is.EqualTo(key), $"keyval 0x{keyval:x}");
    }
  }

  [TestCase('\r', 0xff0du)]
  [TestCase('\n', 0xff0du)]
  [TestCase('\t', 0xff09u)]
  [TestCase('\b', 0xff08u)]
  public void A_control_character_sends_its_key(char c, uint keyval)
    => Assert.That(GtkBackend.KeyvalOf(new KeyStroke(Keys.None, true, c)), Is.EqualTo(keyval));

  [Test]
  public void A_key_GDK_has_no_symbol_for_sends_nothing() => Assert.That(GtkBackend.KeyvalOf(Keys.LaunchMail), Is.Zero);
}
