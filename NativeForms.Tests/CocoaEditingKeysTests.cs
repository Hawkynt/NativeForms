using Hawkynt.NativeForms.Backends.MacOS;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Which editing action a key equivalent stands for in a native text view on macOS (#578); that AppKit then performs
/// it is checked there by <see cref="CocoaRuntimeServicesTests"/>.
/// </summary>
[TestFixture]
internal sealed class CocoaEditingKeysTests {
  private const ulong Shift = 1 << 17, Control = 1 << 18, Option = 1 << 19, Command = 1 << 20, CapsLock = 1 << 16;

  [TestCase(Keys.A, Command, "selectAll:")]
  [TestCase(Keys.C, Command, "copy:")]
  [TestCase(Keys.V, Command, "paste:")]
  [TestCase(Keys.X, Command, "cut:")]
  [TestCase(Keys.Z, Command, "undo:")]
  [TestCase(Keys.Z, Command | Shift, "redo:")]
  [TestCase(Keys.C, Command | CapsLock, "copy:")]
  [TestCase(Keys.A, Control, null)]
  [TestCase(Keys.C, Command | Option, null)]
  [TestCase(Keys.C, Command | Shift, null)]
  [TestCase(Keys.B, Command, null)]
  [TestCase(Keys.A, 0ul, null)]
  public void A_key_equivalent_has_the_action_of_its_Edit_item(Keys key, ulong flags, string? action)
    => Assert.That(CocoaEditingKeys.ActionOf(key, flags), Is.EqualTo(action));
}
