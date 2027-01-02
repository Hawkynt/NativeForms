using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #653: an auto-sized <see cref="Label"/> is as wide as in Windows Forms. Its <c>Label.GetPreferredSizeCore</c>
/// measures through <c>TextRenderer</c> without <c>NoPadding</c>: <c>DrawTextEx</c> with glyph-overhang margins
/// of <c>ceil(tmHeight / 6)</c> left and <c>ceil(tmHeight / 6 * 1.5)</c> right (dotnet/winforms,
/// <c>TextExtensions.GetTextMargins</c>, MIT).
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class Win32LabelTextMeasureTests {
  [Test]
  public void A_Segoe_UI_9_pt_label1_at_96_dpi_is_the_38_by_15_the_Windows_Forms_designer_writes() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Measures with the real Win32 text engine.");

    var hdc = NativeMethods.GetDC(0);
    try {
      var font = new Font("Segoe UI", 9f);

      Assert.Multiple(() => {
        Assert.That(Win32Graphics.MeasureLabelText(hdc, "label1", font, 96), Is.EqualTo(new Size(38, 15)));
        Assert.That(Win32Graphics.MeasureLabelText(hdc, "label1", font, 96).Width - Win32Graphics.MeasureText(hdc, "label1", font, 96).Width,
            Is.EqualTo(7), "3 px left and 4 px right of the extent");
      });
    } finally {
      NativeMethods.ReleaseDC(0, hdc);
    }
  }

  [Test]
  public void The_backend_answers_the_label_measure_at_its_own_dpi() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Measures with the real Win32 text engine.");

    var backend = new Win32Backend();
    var font = backend.Theme.DefaultFont;
    var hdc = NativeMethods.GetDC(0);
    Size expected;
    try {
      expected = Win32Graphics.MeasureLabelText(hdc, "label1", font, backend.MeasureDpi);
    } finally {
      NativeMethods.ReleaseDC(0, hdc);
    }

    Assert.That(backend.MeasureLabelText("label1", font), Is.EqualTo(expected));
  }
}
