using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>A Win32 peer's <see cref="IControlPeer.NativeHandle"/> is its real HWND.</summary>
[TestFixture]
public sealed class Win32NativeHandleTests {
  [Test]
  public void Given_a_real_Win32_peer_then_its_native_handle_is_its_window() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Creates a real Win32 window.");

    using var popup = new Win32PopupPeer(0);
    popup.ShowAt(new System.Drawing.Point(200, 200), new System.Drawing.Size(40, 30)); // the window is created on first show

    Assert.Multiple(() => {
      Assert.That(popup.Handle, Is.Not.EqualTo((nint)0));
      Assert.That(((IControlPeer)popup).NativeHandle, Is.EqualTo(popup.Handle));
    });
  }
}
