using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A clip to a path (#572) on the platform's own renderer — a GDI polygon region on Windows, <c>cairo_clip</c> on
/// Linux, <c>CGContextEOClip</c>/<c>CGContextClip</c> on macOS — read back from an off-screen surface: an even-odd
/// hole stays unpainted, a winding one is painted, and popping the clip gives the whole surface back.
/// </summary>
[TestFixture]
public sealed class NativePathClipTests {
  private const int _Ink = unchecked((int)0xFF204080);
  private const int _Paper = unchecked((int)0xFFFFFFFF);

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

  private static readonly Point[] _Framed = [
    new(2, 2), new(18, 2), new(18, 18), new(2, 18),
    new(6, 6), new(14, 6), new(14, 14), new(6, 14),
  ];

  private static int[] Paint(FillMode mode) {
    using var surface = Create(20, 20);
    var g = surface.Graphics;
    g.PushClip(_Framed, [4, 4], mode);
    g.FillRectangle(Color.FromArgb(_Ink), new Rectangle(0, 0, 20, 20));
    g.PopClip();
    g.FillRectangle(Color.FromArgb(_Ink), new Rectangle(19, 19, 1, 1));

    var pixels = new int[400];
    surface.CopyPixels(pixels);
    return pixels;
  }

  [Test]
  public void An_even_odd_path_clip_leaves_the_inner_figure_unpainted() {
    var pixels = Paint(FillMode.Alternate);

    Assert.Multiple(() => {
      Assert.That(pixels[(3 * 20) + 3], Is.EqualTo(_Ink), "inside the frame");
      Assert.That(pixels[(10 * 20) + 10], Is.EqualTo(_Paper), "in the hole");
      Assert.That(pixels[(1 * 20) + 1], Is.EqualTo(_Paper), "outside the path");
      Assert.That(pixels[(19 * 20) + 19], Is.EqualTo(_Ink), "after the pop the whole surface is drawable");
    });
  }

  [Test]
  public void A_winding_path_clip_paints_the_inner_figure_wound_the_same_way() {
    var pixels = Paint(FillMode.Winding);

    Assert.Multiple(() => {
      Assert.That(pixels[(10 * 20) + 10], Is.EqualTo(_Ink));
      Assert.That(pixels[(1 * 20) + 1], Is.EqualTo(_Paper));
    });
  }
}
