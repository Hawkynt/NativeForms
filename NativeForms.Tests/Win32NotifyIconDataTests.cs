using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#463: the balloon members need the full <c>NOTIFYICONDATAW</c>. Its size is what the shell checks
/// <c>cbSize</c> against, so the managed layout must match the C one exactly (shellapi.h).</summary>
[TestFixture]
internal sealed unsafe class Win32NotifyIconDataTests {
  [Test]
  public void Given_TheManagedStruct_Then_ItHasTheSizeOfTheNativeOne()
    => Assert.That(sizeof(NativeMethods.NOTIFYICONDATAW), Is.EqualTo(Environment.Is64BitProcess ? 976 : 956));
}
