using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>Gradients and shadows painted through real GDI onto a DIB.</summary>
[TestFixture]
public sealed class Win32GradientAndShadowTests {
  private const int _Width = 100;
  private const int _Height = 100;

  private nint _dc;
  private nint _bitmap;
  private nint _oldBitmap;
  private IGraphics _graphics = null!;

  [SetUp]
  public void CreateSurface() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Paints through real GDI.");

    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = 40,
        biWidth = _Width,
        biHeight = -_Height,
        biPlanes = 1,
        biBitCount = 32,
        biCompression = NativeMethods.BI_RGB,
      },
    };
    _dc = NativeMethods.CreateCompatibleDC(0);
    _bitmap = NativeMethods.CreateDIBSection(_dc, in info, NativeMethods.DIB_RGB_COLORS, out _, 0, 0);
    _oldBitmap = NativeMethods.SelectObject(_dc, _bitmap);
    _graphics = new Win32Graphics(_dc);
    _graphics.FillRectangle(Color.White, new Rectangle(0, 0, _Width, _Height));
  }

  [TearDown]
  public void ReleaseSurface() {
    if (_dc == 0)
      return;

    NativeMethods.SelectObject(_dc, _oldBitmap);
    NativeMethods.DeleteObject(_bitmap);
    NativeMethods.DeleteDC(_dc);
    _dc = 0;
  }

  /// <summary>The red channel at a pixel (GetPixel answers 0x00BBGGRR).</summary>
  private int Red(int x, int y) => (int)(NativeMethods.GetPixel(_dc, x, y) & 0xFF);

  [Test]
  public void A_vertical_gradient_has_the_start_colour_on_top_and_the_end_colour_at_the_bottom() {
    _graphics.FillGradient(Color.Black, Color.FromArgb(255, 255, 0, 0), new Rectangle(10, 10, 50, 51), GradientDirection.Vertical);

    Assert.Multiple(() => {
      Assert.That(this.Red(30, 10), Is.Zero);
      Assert.That(this.Red(30, 60), Is.EqualTo(255));
      Assert.That(this.Red(30, 35), Is.InRange(126, 129));
      Assert.That(this.Red(30, 9), Is.EqualTo(255), "the row above is untouched white");
    });
  }

  [Test]
  public void A_shadow_darkens_outside_the_shape_and_fades_with_distance() {
    var shape = new Rectangle(30, 30, 40, 40);

    _graphics.DrawShadow(shape, 6, new Point(0, 4), 8, Color.FromArgb(160, 0, 0, 0));

    // Below the shape (the offset side): darkest close to it, lighter further out, white past the blur.
    var near = this.Red(50, 74);
    var mid = this.Red(50, 78);
    var past = this.Red(50, 84);
    Assert.Multiple(() => {
      Assert.That(near, Is.LessThan(mid));
      Assert.That(mid, Is.LessThan(255));
      Assert.That(past, Is.EqualTo(255));
      Assert.That(this.Red(50, 50), Is.InRange(255 - 160 - 6, 255 - 160 + 6), "the core is at the requested opacity");
    });
  }
}
