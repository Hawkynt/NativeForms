using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;
using CairoMethods = Hawkynt.NativeForms.Backends.Gtk.NativeMethods;
using GdiMethods = Hawkynt.NativeForms.Backends.Windows.NativeMethods;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Which pixels an outline covers (#1084), read back from the running system's own surface: Cairo on Linux, GDI on
/// Windows, CoreGraphics on macOS. The stroke lies inside the bounds, so a frame over a whole control reaches its last
/// column and row; GDI+, whose <c>DrawRectangle</c> goes one pixel beyond, is the exception.
/// </summary>
[TestFixture]
public sealed partial class FramePixelTests {
  private const int _Size = 80;
  private const uint _White = 0xFFFFFFFF;

  /// <summary>CoreGraphics rounds the corner of a stroke to 254 of 255.</summary>
  private const int _Rounding = 1;
  private static readonly Rectangle _Bounds = new(20, 10, 40, 30);

  [LibraryImport("libcairo.so.2")] private static partial nint cairo_create(nint surface);
  [LibraryImport("libcairo.so.2")] private static partial void cairo_destroy(nint cr);
  [LibraryImport("libcairo.so.2")] private static partial void cairo_surface_flush(nint surface);

  /// <summary>Paints black on white with the system's backend and returns each pixel's coverage, 0 to 255.</summary>
  private static int[,] Paint(Action<IGraphics> paint) {
    if (OperatingSystem.IsWindows())
      return PaintGdi(paint);
    if (OperatingSystem.IsMacOS())
      return PaintQuartz(paint);
    if (OperatingSystem.IsLinux() && NativeLibrary.TryLoad("libcairo.so.2", out _))
      return PaintCairo(paint);

    Assert.Ignore("No surface to paint on.");
    return null!;
  }

  private static int[,] PaintCairo(Action<IGraphics> paint) {
    var stride = CairoMethods.cairo_format_stride_for_width(0, _Size);
    var pixels = Marshal.AllocHGlobal(stride * _Size);
    var surface = CairoMethods.cairo_image_surface_create_for_data(pixels, 0, _Size, _Size, stride);
    var cr = cairo_create(surface);
    try {
      Run(new GtkGraphics(cr), paint);
      cairo_surface_flush(surface);
      return Read((x, y) => Marshal.ReadInt32(pixels, (y * stride) + (x * 4)) & 0xFF);
    } finally {
      cairo_destroy(cr);
      CairoMethods.cairo_surface_destroy(surface);
      Marshal.FreeHGlobal(pixels);
    }
  }

  private static int[,] PaintGdi(Action<IGraphics> paint) {
    var info = new GdiMethods.BITMAPINFO {
      bmiHeader = new GdiMethods.BITMAPINFOHEADER { biSize = 40, biWidth = _Size, biHeight = -_Size, biPlanes = 1, biBitCount = 32, biCompression = GdiMethods.BI_RGB },
    };
    var dc = GdiMethods.CreateCompatibleDC(0);
    var bitmap = GdiMethods.CreateDIBSection(dc, in info, GdiMethods.DIB_RGB_COLORS, out _, 0, 0);
    var old = GdiMethods.SelectObject(dc, bitmap);
    try {
      Run(new Win32Graphics(dc), paint);
      return Read((x, y) => (int)(GdiMethods.GetPixel(dc, x, y) & 0xFF));
    } finally {
      GdiMethods.SelectObject(dc, old);
      GdiMethods.DeleteObject(bitmap);
      GdiMethods.DeleteDC(dc);
    }
  }

  private static int[,] PaintQuartz(Action<IGraphics> paint) {
    var space = CocoaNative.CGColorSpaceCreateDeviceRGB();
    var context = CocoaNative.CGBitmapContextCreate(0, _Size, _Size, 8, _Size * 4, space, 2 | (2u << 12));
    CocoaNative.CGColorSpaceRelease(space);
    try {
      using (var g = new CocoaGraphics(context))
        Run(g, paint);
      var data = CocoaNative.CGBitmapContextGetData(context);
      var stride = (int)CocoaNative.CGBitmapContextGetBytesPerRow(context);

      // Without a flipped view the origin is at the bottom, while the first row in memory is the top one.
      return Read((x, y) => Marshal.ReadInt32(data, ((_Size - 1 - y) * stride) + (x * 4)) & 0xFF);
    } finally {
      CocoaNative.CGContextRelease(context);
    }
  }

  private static void Run(IGraphics g, Action<IGraphics> paint) {
    g.FillRectangle(Color.FromArgb(unchecked((int)_White)), new Rectangle(0, 0, _Size, _Size));
    paint(g);
  }

  private static int[,] Read(Func<int, int, int> blue) {
    var coverage = new int[_Size, _Size];
    for (var y = 0; y < _Size; ++y)
      for (var x = 0; x < _Size; ++x)
        coverage[x, y] = 255 - blue(x, y);
    return coverage;
  }

  [TestCase(1)]
  [TestCase(2)]
  [TestCase(3)]
  [TestCase(4)]
  public void Given_ARectangle_When_Outlined_Then_TheStrokeFillsItsEdgesAndNothingElse(int thickness) {
    var coverage = Paint(g => g.DrawRectangle(Color.Black, _Bounds, thickness));
    var inside = Rectangle.Inflate(_Bounds, -thickness, -thickness);
    var wrong = new List<string>();
    for (var y = 0; y < _Size; ++y)
      for (var x = 0; x < _Size; ++x) {
        var wanted = _Bounds.Contains(x, y) && !inside.Contains(x, y) ? 255 : 0;
        if (Math.Abs(coverage[x, y] - wanted) > _Rounding)
          wrong.Add($"{x},{y}: {coverage[x, y]} instead of {wanted}");
      }

    Assert.That(wrong, Is.Empty);
  }

  [TestCase(1)]
  [TestCase(2)]
  [TestCase(3)]
  [TestCase(4)]
  public void Given_ARoundedRectangle_When_Outlined_Then_ItsStraightEdgesLieInsideTheBounds(int thickness) {
    var coverage = Paint(g => g.DrawRoundedRectangle(Color.Black, _Bounds, 6, thickness));
    var (x, y) = (_Bounds.X + (_Bounds.Width / 2), _Bounds.Y + (_Bounds.Height / 2));
    var stroke = Enumerable.Repeat(255, thickness);
    var expected = new[] { 0 }.Concat(stroke).Append(0).ToArray();
    Assert.Multiple(() => {
      Assert.That(Enumerable.Range(-1, thickness + 2).Select(i => coverage[_Bounds.Left + i, y]), Is.EqualTo(expected).Within(_Rounding), "left");
      Assert.That(Enumerable.Range(-1, thickness + 2).Select(i => coverage[x, _Bounds.Top + i]), Is.EqualTo(expected).Within(_Rounding), "top");
      Assert.That(Enumerable.Range(-1, thickness + 2).Select(i => coverage[_Bounds.Right - 1 - i, y]), Is.EqualTo(expected).Within(_Rounding), "right");
      Assert.That(Enumerable.Range(-1, thickness + 2).Select(i => coverage[x, _Bounds.Bottom - 1 - i]), Is.EqualTo(expected).Within(_Rounding), "bottom");
    });
  }
}
