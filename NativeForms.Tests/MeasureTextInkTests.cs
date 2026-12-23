using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;
using Pango = Hawkynt.NativeForms.Backends.Gtk.NativeMethods;
using Win32 = Hawkynt.NativeForms.Backends.Windows.NativeMethods;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #427: a measured width covers the ink <c>DrawText</c> paints and is at most a pixel wider than
/// it, at every scale — so a window or column sized from <c>MeasureText</c> needs no safety margin.
/// The ink is found by painting into a bitmap and looking for the rightmost column that is not
/// paper; the measurement may also be the advance (where the next character would start), which a
/// glyph with room after its ink ends short of.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class MeasureTextInkTests {
  /// <summary>The two strings of the report, and three more whose last glyph overhangs or ends flush.</summary>
  private static readonly string[] _Samples = [
    "Hamburgefonstiv",
    "Die Datei wurde für 800x600 entworfen — Ihre Auflösung ist größer",
    "Wavy Afy",
    "Quick brown fox jumps over the lazy dog",
    "Tf rv/",
  ];

  private static readonly int[] _ScalesPercent = [100, 125, 150, 175, 200];

  private static IEnumerable<TestCaseData> Win32Cases() {
    foreach (var scale in _ScalesPercent)
      foreach (var text in _Samples)
        yield return new TestCaseData(scale, text).SetName($"Win32 ink at {scale} % is covered: {text}");
  }

  // ---- the rounding helper, on every runner ------------------------------------------------------

  [TestCase(139.4, 140)]
  [TestCase(140.0, 140)]
  [TestCase(139.01, 140)]
  [TestCase(140.00001, 140)]
  [TestCase(0.2, 1)]
  [TestCase(0.0, 0)]
  [TestCase(-3.5, 0)]
  public void A_fractional_extent_rounds_up_to_whole_pixels(double extent, int expected)
      => Assert.That(TextExtents.CeilingToPixels(extent), Is.EqualTo(expected));

  [Test]
  public void A_missing_extent_is_no_pixels()
      => Assert.That(TextExtents.CeilingToPixels(double.NaN), Is.Zero);

  // ---- Win32: GDI into a DIB -----------------------------------------------------------------------

  private const int _DibWidth = 1100;
  private const int _DibHeight = 90;
  private const int _Origin = 10;

  private static Font Win32Font => new("Segoe UI", 9f);

  [TestCaseSource(nameof(Win32Cases))]
  public void Win32_measured_width_covers_the_drawn_ink(int scalePercent, string text)
      => AssertWin32Covers(text, Win32Font, (96 * scalePercent) / 100);

  [TestCase(150)]
  [TestCase(200)]
  public void Win32_measured_width_covers_italic_ink(int scalePercent) {
    foreach (var text in _Samples)
      AssertWin32Covers(text, new Font("Segoe UI", 9f, FontStyle.Italic), (96 * scalePercent) / 100);
  }

  [Test]
  public void Win32_an_empty_string_is_no_width_and_a_space_is_some() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Measures with the real Win32 text engine.");

    var hdc = Win32.GetDC(0);
    try {
      Assert.Multiple(() => {
        Assert.That(Win32Graphics.MeasureText(hdc, string.Empty, Win32Font, 144).Width, Is.Zero);
        Assert.That(Win32Graphics.MeasureText(hdc, " ", Win32Font, 144).Width, Is.GreaterThan(0));
      });
    } finally {
      Win32.ReleaseDC(0, hdc);
    }
  }

  private static unsafe void AssertWin32Covers(string text, Font font, int dpi) {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Paints and measures with the real Win32 text engine.");

    var info = new Win32.BITMAPINFO {
      bmiHeader = new Win32.BITMAPINFOHEADER {
        biSize = 40,
        biWidth = _DibWidth,
        biHeight = -_DibHeight,
        biPlanes = 1,
        biBitCount = 32,
        biCompression = Win32.BI_RGB,
      },
    };
    var dc = Win32.CreateCompatibleDC(0);
    var bitmap = Win32.CreateDIBSection(dc, in info, Win32.DIB_RGB_COLORS, out var bits, 0, 0);
    var oldBitmap = Win32.SelectObject(dc, bitmap);
    try {
      var graphics = new Win32Graphics(dc, dpi);
      graphics.FillRectangle(Color.White, new Rectangle(0, 0, _DibWidth, _DibHeight));
      graphics.DrawText(text, font, Color.Black, new Rectangle(_Origin, _Origin, _DibWidth - (2 * _Origin), _DibHeight - (2 * _Origin)));
      Win32.GdiFlush();

      var pixels = (uint*)bits;
      var inkRight = 0;
      for (var y = 0; y < _DibHeight; ++y)
        for (var x = _DibWidth - 1; x >= inkRight; --x)
          if ((pixels[(y * _DibWidth) + x] & 0x00FFFFFF) != 0x00FFFFFF) {
            inkRight = x + 1;
            break;
          }

      var drawn = inkRight - _Origin;
      var measured = graphics.MeasureText(text, font).Width;

      var oldFont = Win32.SelectObject(dc, Win32FontCache.Get(font, dpi));
      Win32.GetTextExtentPoint32W(dc, text, text.Length, out var advance);
      Win32.GetCharABCWidthsW(dc, text[^1], text[^1], out var abc);
      Win32.SelectObject(dc, oldFont);

      // Progress, not Out: printed for passing cases too, so a CI log shows every scale's numbers.
      TestContext.Progress.WriteLine($"dpi={dpi} style={font.Style} measured={measured} drawn={drawn} advance={advance.cx} C={abc.abcC} '{text}'");
      Assert.Multiple(() => {
        Assert.That(drawn, Is.GreaterThan(0), "the text was painted");
        Assert.That(drawn, Is.LessThan(_DibWidth - (3 * _Origin)), "the ink was not clipped by the bitmap");
        Assert.That(measured, Is.GreaterThanOrEqualTo(drawn), $"measured covers the ink at {dpi} dpi: '{text}'");
        Assert.That(measured, Is.LessThanOrEqualTo(Math.Max(drawn, advance.cx) + 1), $"at most a pixel past the ink or the advance at {dpi} dpi: '{text}'");
      });
    } finally {
      Win32.SelectObject(dc, oldBitmap);
      Win32.DeleteObject(bitmap);
      Win32.DeleteDC(dc);
    }
  }

  // ---- GTK: Pango into a Cairo image surface --------------------------------------------------------

  private static void RequireCairo() {
    if (!OperatingSystem.IsLinux() || !NativeLibrary.TryLoad("libcairo.so.2", out _) || !NativeLibrary.TryLoad("libpangocairo-1.0.so.0", out _))
      Assert.Ignore("Paints and measures with Cairo and Pango.");
  }

  [TestCase(FontStyle.Regular)]
  [TestCase(FontStyle.Italic)]
  [TestCase(FontStyle.Bold | FontStyle.Italic)]
  public void Gtk_measured_width_covers_the_drawn_ink(FontStyle style) {
    RequireCairo();

    var font = new Font("Sans", 13f, style);
    foreach (var text in _Samples) {
      using var surface = new GtkBitmapSurface(_DibWidth, _DibHeight, Color.White);
      surface.Graphics.DrawText(text, font, Color.Black, new Rectangle(_Origin, _Origin, _DibWidth - (2 * _Origin), _DibHeight - (2 * _Origin)));
      var pixels = new int[_DibWidth * _DibHeight];
      surface.CopyPixels(pixels);

      var inkRight = 0;
      for (var y = 0; y < _DibHeight; ++y)
        for (var x = _DibWidth - 1; x >= inkRight; --x)
          if ((pixels[(y * _DibWidth) + x] & 0x00FFFFFF) != 0x00FFFFFF) {
            inkRight = x + 1;
            break;
          }

      var drawn = inkRight - _Origin;
      var measured = surface.Graphics.MeasureText(text, font).Width;
      var logical = PangoLogicalWidth(text, font);

      TestContext.Out.WriteLine($"style={style} measured={measured} drawn={drawn} logical={logical} '{text}'");
      Assert.Multiple(() => {
        Assert.That(drawn, Is.GreaterThan(0), "the text was painted");
        Assert.That(measured, Is.GreaterThanOrEqualTo(drawn), $"measured covers the ink: '{text}'");
        Assert.That(measured, Is.LessThanOrEqualTo(Math.Max(drawn, logical) + 1), $"at most a pixel past the ink or the advance: '{text}'");
      });
    }
  }

  /// <summary>The width Pango's logical rectangle gives — the advances, without the ink.</summary>
  private static int PangoLogicalWidth(string text, Font font) {
    var surface = Pango.cairo_image_surface_create(Pango.CAIRO_FORMAT_ARGB32, 4, 4);
    var cr = Pango.cairo_create(surface);
    var layout = Pango.pango_cairo_create_layout(cr);
    try {
      GtkGraphics.ConfigureLayout(layout, text, font);
      Pango.pango_layout_get_pixel_size(layout, out var width, out _);
      return width;
    } finally {
      Pango.g_object_unref(layout);
      Pango.cairo_destroy(cr);
      Pango.cairo_surface_destroy(surface);
    }
  }

  [Test]
  public void Gtk_an_empty_string_is_no_width_and_a_space_is_some() {
    RequireCairo();

    using var surface = new GtkBitmapSurface(20, 20, Color.White);
    var font = new Font("Sans", 13f);
    Assert.Multiple(() => {
      Assert.That(surface.Graphics.MeasureText(string.Empty, font).Width, Is.Zero);
      Assert.That(surface.Graphics.MeasureText(" ", font).Width, Is.GreaterThan(0));
    });
  }
}
