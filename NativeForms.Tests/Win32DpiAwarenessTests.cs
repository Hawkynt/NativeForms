using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #45: constructing the Win32 backend declares per-monitor DPI awareness, so a metric read before the
/// first window (a theme font, a text measurement) is already measured at the display's real DPI.
/// </summary>
[TestFixture]
public sealed class Win32DpiAwarenessTests {
  [Test]
  public void Given_a_constructed_backend_and_no_window_then_the_thread_is_per_monitor_aware() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Asks Windows for the process DPI awareness.");

    _ = new Win32Backend();

    Assert.That(
        NativeMethods.AreDpiAwarenessContextsEqual(
            NativeMethods.GetThreadDpiAwarenessContext(),
            NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2),
        Is.True);
  }

  [Test]
  public void Given_a_constructed_backend_then_the_scale_matches_the_system_dpi() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Asks Windows for the system DPI.");

    var backend = new Win32Backend();

    Assert.That(backend.GetDpiScale(), Is.EqualTo(NativeMethods.GetDpiForSystem() / 96.0));
  }
}
