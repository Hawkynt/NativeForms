using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Text and images drawn through a rotation (#572) on the platform's own renderer — GDI's world transform and
/// GDI+ on Windows, Cairo on Linux, Core Graphics on macOS — read back from an off-screen surface: the ink
/// lands where the turned box is, not upright where the box was. Skips where the renderer is absent.
/// </summary>
[TestFixture]
public sealed class NativeTransformedDrawTests {
  private const int _A = unchecked((int)0xFF102030);
  private const int _B = unchecked((int)0xFFA0B0C0);
  private const int _Paper = unchecked((int)0xFFFFFFFF);

  /// <summary>A quarter turn clockwise, then 10 pixels right: (x, y) lands on (10 - y, x).</summary>
  private static readonly Matrix3x2 _Quarter = Matrix3x2.CreateRotation(MathF.PI / 2) * Matrix3x2.CreateTranslation(10, 0);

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
    return new GtkImage(width, height, argb);
  }

  private static Font TextFont
      => new(OperatingSystem.IsWindows() ? "Segoe UI" : OperatingSystem.IsMacOS() ? "Helvetica" : "Sans", 14f);

  private static int[] Read(IBitmapSurface surface) {
    var pixels = new int[surface.Width * surface.Height];
    surface.CopyPixels(pixels);
    return pixels;
  }

  [Test]
  public void A_turned_image_lands_in_the_turned_box_the_right_way_round() {
    using var surface = Create(12, 10);
    using var image = CreateImage(4, 2, [_A, _A, _B, _B, _A, _A, _B, _B]);

    surface.Graphics.DrawImage(image, new Rectangle(0, 0, 8, 4), ImageScaling.Crisp, _Quarter);
    var pixels = Read(surface);

    Assert.Multiple(() => {
      Assert.That(pixels[(1 * 12) + 8], Is.EqualTo(_A), "the image's left half, turned to the top");
      Assert.That(pixels[(6 * 12) + 8], Is.EqualTo(_B), "its right half, turned to the bottom");
      Assert.That(pixels[(2 * 12) + 2], Is.EqualTo(_Paper), "where the unturned box was");
      Assert.That(pixels[(9 * 12) + 8], Is.EqualTo(_Paper), "below the turned box");
    });
  }

  [Test]
  public void A_turned_text_inks_a_tall_strip_where_the_turned_box_is() {
    const int size = 80;
    using var surface = Create(size, size);
    var turn = Matrix3x2.CreateRotation(MathF.PI / 2) * Matrix3x2.CreateTranslation(70, 5);

    surface.Graphics.DrawText("MMMMMM", TextFont, Color.Black, new Rectangle(0, 0, 70, 24), ContentAlignment.TopLeft, TextTrimming.None, turn);
    var pixels = Read(surface);

    int left = size, top = size, right = -1, bottom = -1, ink = 0;
    for (var y = 0; y < size; ++y)
      for (var x = 0; x < size; ++x)
        if (((pixels[(y * size) + x] >> 16) & 0xFF) < 128) {
          ++ink;
          (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x), Math.Max(bottom, y));
        }

    Assert.Multiple(() => {
      Assert.That(ink, Is.GreaterThan(30), "the text was drawn");
      Assert.That(left, Is.GreaterThanOrEqualTo(44), "within the turned box, x 46..70");
      Assert.That(right, Is.LessThanOrEqualTo(71));
      Assert.That(bottom - top, Is.GreaterThan(2 * (right - left)), "running down, not across");
    });
  }

  [Test]
  public void A_translated_text_is_drawn_where_the_translation_puts_it() {
    using var surface = Create(60, 40);

    surface.Graphics.DrawText("MM", TextFont, Color.Black, new Rectangle(0, 0, 30, 20), ContentAlignment.TopLeft, TextTrimming.None, Matrix3x2.CreateTranslation(25, 15));
    var pixels = Read(surface);

    var inkBefore = 0;
    var inkAfter = 0;
    for (var y = 0; y < 40; ++y)
      for (var x = 0; x < 60; ++x)
        if (((pixels[(y * 60) + x] >> 16) & 0xFF) < 128) {
          if (x < 25 || y < 15)
            ++inkBefore;
          else
            ++inkAfter;
        }

    Assert.Multiple(() => {
      Assert.That(inkAfter, Is.GreaterThan(10));
      Assert.That(inkBefore, Is.Zero);
    });
  }
}
