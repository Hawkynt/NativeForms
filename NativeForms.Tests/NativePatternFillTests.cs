using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Pattern fills (#572) on the platform's own renderer — a GDI+ texture brush on Windows, a Cairo surface
/// pattern on Linux, a Core Graphics tiled image on macOS — painted onto an off-screen surface and read back:
/// the same pixels <see cref="PatternFillTests"/> pins for the default member. Also the images' own pixels
/// read back through <see cref="IImage.TryCopyPixels"/>. Skips where the renderer is absent.
/// </summary>
[TestFixture]
public sealed class NativePatternFillTests {
  private const int _A = unchecked((int)0xFF102030);
  private const int _B = unchecked((int)0xFFA0B0C0);
  private const int _Paper = unchecked((int)0xFFFFFFFF);

  private static readonly int[] _Checker = [_A, _B, _B, _A];

  private static IBitmapSurface Create(int width, int height) {
    if (OperatingSystem.IsWindows())
      return new Win32BitmapSurface(width, height, Color.White);
    if (OperatingSystem.IsMacOS())
      return new CocoaBackend().CreateBitmapSurface(width, height, Color.White);
    if (OperatingSystem.IsLinux() && NativeLibrary.TryLoad("libcairo.so.2", out _))
      return new GtkBitmapSurface(width, height, Color.White);

    Assert.Ignore("No native renderer on this machine.");
    return null!;
  }

  private static IImage CreateImage(int width, int height, int[] argb) {
    if (OperatingSystem.IsWindows())
      return new Win32Image(width, height, argb);
    if (OperatingSystem.IsMacOS())
      return new CocoaBackend().CreateImage(width, height, argb);
    if (OperatingSystem.IsLinux() && NativeLibrary.TryLoad("libcairo.so.2", out _))
      return new GtkImage(width, height, argb);

    Assert.Ignore("No native renderer on this machine.");
    return null!;
  }

  private static int[] Read(IBitmapSurface surface) {
    var pixels = new int[surface.Width * surface.Height];
    surface.CopyPixels(pixels);
    return pixels;
  }

  private static Point[] Square(int left, int top, int size) => [new(left, top), new(left + size, top), new(left + size, top + size), new(left, top + size)];

  [Test]
  public void A_tiled_pattern_lands_pixel_for_pixel_from_the_surface_origin() {
    using var surface = Create(10, 10);
    surface.Graphics.FillPath(new PixelPattern(_Checker, 2, 2, Matrix3x2.Identity), Square(1, 1, 8), [4]);
    var pixels = Read(surface);

    Assert.Multiple(() => {
      for (var y = 0; y < 10; ++y)
        for (var x = 0; x < 10; ++x) {
          var inside = x is >= 1 and < 9 && y is >= 1 and < 9;
          Assert.That(pixels[(y * 10) + x], Is.EqualTo(!inside ? _Paper : ((x + y) & 1) == 0 ? _A : _B), $"pixel {x},{y}");
        }
    });
  }

  [Test]
  public void A_flipping_wrap_mirrors_every_other_tile() {
    using var surface = Create(6, 1);
    surface.Graphics.FillPath(new PixelPattern([_A, _B], 2, 1, Matrix3x2.Identity, PatternWrap.TileFlipX), Square(0, 0, 6), [4]);

    Assert.That(Read(surface), Is.EqualTo(new[] { _A, _B, _B, _A, _A, _B }));
  }

  [Test]
  public void A_clamped_pattern_fills_only_its_own_pixels_where_the_transform_puts_them() {
    using var surface = Create(6, 6);
    surface.Graphics.FillPath(new PixelPattern(_Checker, 2, 2, Matrix3x2.CreateTranslation(2, 2), PatternWrap.Clamp), Square(0, 0, 6), [4]);
    var pixels = Read(surface);

    Assert.Multiple(() => {
      Assert.That(pixels[(2 * 6) + 2], Is.EqualTo(_A));
      Assert.That(pixels[(2 * 6) + 3], Is.EqualTo(_B));
      Assert.That(pixels[(3 * 6) + 3], Is.EqualTo(_A));
      Assert.That(pixels[(1 * 6) + 1], Is.EqualTo(_Paper), "before the pattern");
      Assert.That(pixels[(4 * 6) + 4], Is.EqualTo(_Paper), "after the pattern");
    });
  }

  [Test]
  public void A_hole_of_the_path_keeps_the_background() {
    using var surface = Create(10, 10);
    surface.Graphics.FillPath(new PixelPattern(_Checker, 2, 2, Matrix3x2.Identity),
        [new(0, 0), new(10, 0), new(10, 10), new(0, 10), new(3, 3), new(7, 3), new(7, 7), new(3, 7)], [4, 4]);
    var pixels = Read(surface);

    Assert.Multiple(() => {
      Assert.That(pixels[(5 * 10) + 5], Is.EqualTo(_Paper), "the hole");
      Assert.That(pixels[(1 * 10) + 1], Is.EqualTo(_A), "the ring");
    });
  }

  [Test]
  public void A_half_transparent_pattern_pixel_blends_over_the_background() {
    using var surface = Create(2, 1);
    surface.Graphics.FillPath(new PixelPattern([unchecked((int)0x80000000)], 1, 1, Matrix3x2.Identity), Square(0, 0, 2), [4]);
    var red = (Read(surface)[0] >> 16) & 0xFF;

    Assert.That(red, Is.InRange(120, 135));
  }

  [Test]
  public void An_image_gives_back_the_pixels_it_was_made_from() {
    int[] argb = [_A, _B, unchecked((int)0xFF00FF00), unchecked((int)0xFFFF0000), 0, unchecked((int)0x80FF0000)];
    using var image = CreateImage(3, 2, argb);
    var copy = new int[6];

    Assert.Multiple(() => {
      Assert.That(image.TryCopyPixels(copy), Is.True);
      Assert.That(copy[..5], Is.EqualTo(argb[..5]));
      Assert.That((uint)copy[5] >> 24, Is.EqualTo(0x80u), "alpha kept");
      Assert.That((copy[5] >> 16) & 0xFF, Is.InRange(250, 255), "colour un-premultiplied");
      Assert.That(image.TryCopyPixels(new int[5]), Is.False, "too short");
    });
  }

  [Test]
  public void A_bitmap_surface_gives_back_its_pixels_as_an_image() {
    using var surface = Create(2, 2);
    surface.Graphics.FillRectangle(Color.FromArgb(_A), new Rectangle(0, 0, 1, 1));
    var copy = new int[4];

    Assert.Multiple(() => {
      Assert.That(((IImage)surface).TryCopyPixels(copy), Is.True);
      Assert.That(copy, Is.EqualTo(new[] { _A, _Paper, _Paper, _Paper }));
    });
  }
}
