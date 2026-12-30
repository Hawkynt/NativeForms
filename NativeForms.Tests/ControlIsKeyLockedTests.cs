using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <see cref="Control.IsKeyLocked"/> asks the platform for the toggle keys, as WinForms does.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class ControlIsKeyLockedTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  [Test]
  public void Given_ABackendWithCapsLockOn_When_AskedForEachToggle_Then_OnlyCapsLockIsLocked() {
    var backend = new HeadlessBackend();
    backend.LockedKeys.Add(Keys.CapsLock);
    BackendRegistry.Register(backend);

    Assert.Multiple(() => {
      Assert.That(Control.IsKeyLocked(Keys.CapsLock), Is.True);
      Assert.That(Control.IsKeyLocked(Keys.NumLock), Is.False);
      Assert.That(Control.IsKeyLocked(Keys.Scroll), Is.False);
      Assert.That(Control.IsKeyLocked(Keys.Insert), Is.False);
    });
  }

  [Test]
  public void Given_NoBackend_When_Asked_Then_NothingIsLocked()
      => Assert.That(Control.IsKeyLocked(Keys.NumLock), Is.False);

  [TestCase(Keys.A)]
  [TestCase(Keys.Shift)]
  [TestCase(Keys.CapsLock | Keys.Control)]
  public void Given_AKeyWithoutALockedState_When_Asked_Then_ItThrowsAsWinForms(Keys key)
      => Assert.That(() => Control.IsKeyLocked(key), Throws.TypeOf<NotSupportedException>());
}
