using Hawkynt.NativeForms.Backends.MacOS;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The virtual key codes Cocoa's <c>SendKeys</c> builds its <c>CGEvent</c>s with (#578): the <c>kVK_*</c> codes of the
/// ANSI layout, agreeing with the ones the canvas reads keys back from.
/// </summary>
[TestFixture]
public sealed class CocoaSendKeysTests {
  [TestCase(Keys.A, 0x00)]
  [TestCase(Keys.S, 0x01)]
  [TestCase(Keys.Q, 0x0C)]
  [TestCase(Keys.Z, 0x06)]
  [TestCase(Keys.M, 0x2E)]
  [TestCase(Keys.D0, 0x1D)]
  [TestCase(Keys.D5, 0x17)]
  [TestCase(Keys.Enter, 0x24)]
  [TestCase(Keys.Tab, 0x30)]
  [TestCase(Keys.Back, 0x33)]
  [TestCase(Keys.Escape, 0x35)]
  [TestCase(Keys.Delete, 0x75)]
  [TestCase(Keys.Left, 0x7B)]
  [TestCase(Keys.Up, 0x7E)]
  [TestCase(Keys.F1, 0x7A)]
  [TestCase(Keys.F12, 0x6F)]
  [TestCase(Keys.NumPad9, 0x5C)]
  [TestCase(Keys.Oemtilde, 0x32)]
  public void A_key_has_its_ANSI_virtual_key_code(Keys key, int code) => Assert.That(CocoaBackend.KeyCodeOf(key), Is.EqualTo(code));

  [Test]
  public void No_two_letters_or_digits_share_a_key_code() {
    var codes = new List<int>();
    for (var key = Keys.A; key <= Keys.Z; ++key)
      codes.Add(CocoaBackend.KeyCodeOf(key));
    for (var key = Keys.D0; key <= Keys.D9; ++key)
      codes.Add(CocoaBackend.KeyCodeOf(key));

    Assert.That(codes, Is.Unique.And.All.InRange(0, 0x7F));
  }

  [TestCase('a', 0x00)]
  [TestCase('A', 0x00)]
  [TestCase('7', 0x1A)]
  [TestCase(' ', 0x31)]
  [TestCase('\r', 0x24)]
  [TestCase('\t', 0x30)]
  public void A_character_on_the_ANSI_layout_is_sent_on_its_key(char c, int code) => Assert.That(CocoaBackend.KeyCodeOf(c), Is.EqualTo(code));

  [Test]
  public void A_key_without_a_code_is_declined() => Assert.That(CocoaBackend.KeyCodeOf(Keys.LaunchMail), Is.EqualTo(-1));
}
