using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>A Win32 popup blends at the opacity it is given — what a fading tip animates.</summary>
[TestFixture]
public sealed class Win32PopupOpacityTests {
  private static bool IsLayered(nint hwnd)
      => (((uint)NativeMethods.GetWindowLongPtrW(hwnd, NativeMethods.GWL_EXSTYLE)) & NativeMethods.WS_EX_LAYERED) != 0;

  [Test]
  public void An_opacity_set_before_the_first_show_is_applied_when_the_window_appears_and_cleared_at_full() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Creates a real Win32 window.");

    using var popup = new Win32PopupPeer(0) { LightDismiss = false };
    popup.SetOpacity(0.25);
    popup.ShowAt(new Point(200, 200), new Size(40, 30));
    var layeredWhileFading = IsLayered(popup.Handle);

    popup.SetOpacity(1);

    Assert.Multiple(() => {
      Assert.That(layeredWhileFading, Is.True);
      Assert.That(IsLayered(popup.Handle), Is.False, "opaque again: back on the unlayered path");
    });
  }
}
