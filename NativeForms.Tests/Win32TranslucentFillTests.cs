using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// GDI's solid brushes ignore alpha, so a translucent fill on the Win32 backend used to land fully
/// opaque. <see cref="Win32Graphics"/> now blends such fills onto what is already painted, for every
/// fill shape, while opaque fills keep the direct path.
/// </summary>
[TestFixture]
public sealed class Win32TranslucentFillTests {
  private const int _Size = 20;
  private static readonly Color _Tint = Color.FromArgb(0x40, 0x25, 0x7D, 0xE0);

  private nint _dc;
  private nint _bitmap;
  private nint _oldBitmap;
  private Win32Graphics _graphics = null!;

  [SetUp]
  public void CreateSurface() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Paints through real GDI.");

    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = 40,
        biWidth = _Size,
        biHeight = -_Size,
        biPlanes = 1,
        biBitCount = 32,
        biCompression = NativeMethods.BI_RGB,
      },
    };
    _dc = NativeMethods.CreateCompatibleDC(0);
    _bitmap = NativeMethods.CreateDIBSection(_dc, in info, NativeMethods.DIB_RGB_COLORS, out _, 0, 0);
    _oldBitmap = NativeMethods.SelectObject(_dc, _bitmap);
    _graphics = new Win32Graphics(_dc);
    _graphics.FillRectangle(Color.White, new Rectangle(0, 0, _Size, _Size));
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

  private Color PixelAt(int x, int y) {
    var colorRef = NativeMethods.GetPixel(_dc, x, y);
    return Color.FromArgb((int)(colorRef & 0xFF), (int)((colorRef >> 8) & 0xFF), (int)((colorRef >> 16) & 0xFF));
  }

  /// <summary>The colour <paramref name="tint"/> blended over white.</summary>
  private static Color OverWhite(Color tint) {
    static int Mix(int channel, int alpha) => ((channel * alpha) + (255 * (255 - alpha))) / 255;
    return Color.FromArgb(Mix(tint.R, tint.A), Mix(tint.G, tint.A), Mix(tint.B, tint.A));
  }

  private static void AssertClose(Color actual, Color expected) => Assert.Multiple(() => {
    Assert.That(actual.R, Is.EqualTo(expected.R).Within(2), "red");
    Assert.That(actual.G, Is.EqualTo(expected.G).Within(2), "green");
    Assert.That(actual.B, Is.EqualTo(expected.B).Within(2), "blue");
  });

  [Test]
  public void Given_white_when_a_translucent_rectangle_is_filled_then_the_pixel_is_the_blend() {
    _graphics.FillRectangle(_Tint, new Rectangle(0, 0, _Size, _Size));

    AssertClose(this.PixelAt(10, 10), OverWhite(_Tint));
  }

  [Test]
  public void An_opaque_fill_is_unchanged() {
    _graphics.FillRectangle(Color.FromArgb(255, 0x25, 0x7D, 0xE0), new Rectangle(0, 0, _Size, _Size));

    AssertClose(this.PixelAt(10, 10), Color.FromArgb(0x25, 0x7D, 0xE0));
  }

  [Test]
  public void A_fully_transparent_fill_leaves_the_pixel_alone() {
    _graphics.FillRectangle(Color.FromArgb(0, 0, 0, 0), new Rectangle(0, 0, _Size, _Size));

    AssertClose(this.PixelAt(10, 10), Color.White);
  }

  [Test]
  public void A_translucent_fill_touches_only_its_own_rectangle() {
    _graphics.FillRectangle(_Tint, new Rectangle(5, 5, 5, 5));

    Assert.Multiple(() => {
      AssertClose(this.PixelAt(7, 7), OverWhite(_Tint));
      AssertClose(this.PixelAt(2, 2), Color.White);
      AssertClose(this.PixelAt(12, 12), Color.White);
    });
  }

  [Test]
  public void A_translucent_ellipse_tints_its_centre_and_leaves_its_corners() {
    _graphics.FillEllipse(_Tint, new Rectangle(0, 0, _Size, _Size));

    Assert.Multiple(() => {
      AssertClose(this.PixelAt(10, 10), OverWhite(_Tint));
      AssertClose(this.PixelAt(0, 0), Color.White);
      AssertClose(this.PixelAt(_Size - 1, _Size - 1), Color.White);
    });
  }

  [Test]
  public void A_translucent_rounded_rectangle_tints_its_centre_and_leaves_its_corners() {
    _graphics.FillRoundedRectangle(_Tint, new Rectangle(0, 0, _Size, _Size), 8);

    Assert.Multiple(() => {
      AssertClose(this.PixelAt(10, 10), OverWhite(_Tint));
      AssertClose(this.PixelAt(0, 0), Color.White);
    });
  }

  [Test]
  public void Two_translucent_fills_compound() {
    _graphics.FillRectangle(_Tint, new Rectangle(0, 0, _Size, _Size));
    var once = this.PixelAt(10, 10);
    _graphics.FillRectangle(_Tint, new Rectangle(0, 0, _Size, _Size));

    Assert.That(this.PixelAt(10, 10).R, Is.LessThan(once.R), "the second layer darkens the first");
  }

  [Test]
  public void A_translucent_fill_respects_the_clip() {
    _graphics.PushClip(new Rectangle(0, 0, 10, _Size));
    _graphics.FillRectangle(_Tint, new Rectangle(0, 0, _Size, _Size));
    _graphics.PopClip();

    Assert.Multiple(() => {
      AssertClose(this.PixelAt(5, 10), OverWhite(_Tint));
      AssertClose(this.PixelAt(15, 10), Color.White);
    });
  }
}
