using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #152: <c>MeasureText</c> measures at the scale <c>GetDpiScale</c> reports — the scale the window
/// paints at — not at the screen DC's system DPI, so callers never rescale what they measured.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class Win32MeasureTextDpiTests {
  [Test]
  public void Measuring_uses_the_dpi_the_backend_reports_as_its_scale() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Measures with the real Win32 text engine.");

    var backend = new Win32Backend();

    Assert.That(backend.MeasureDpi, Is.EqualTo((int)Math.Round(96 * backend.GetDpiScale())));
  }

  [Test]
  public void The_measured_size_is_the_one_the_text_engine_gives_at_that_dpi() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Measures with the real Win32 text engine.");

    var backend = new Win32Backend();
    var font = backend.Theme.DefaultFont;
    var hdc = NativeMethods.GetDC(0);
    Size expected, atDoubleDpi;
    try {
      expected = Win32Graphics.MeasureText(hdc, "Ag measured", font, backend.MeasureDpi);
      atDoubleDpi = Win32Graphics.MeasureText(hdc, "Ag measured", font, backend.MeasureDpi * 2);
    } finally {
      NativeMethods.ReleaseDC(0, hdc);
    }

    var measured = backend.MeasureText("Ag measured", font);

    Assert.Multiple(() => {
      Assert.That(measured, Is.EqualTo(expected));
      Assert.That(atDoubleDpi.Height, Is.GreaterThan(expected.Height), "the engine really measures per DPI");
    });
  }
}
