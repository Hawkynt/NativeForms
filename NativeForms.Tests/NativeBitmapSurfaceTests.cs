using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
#if !NETFRAMEWORK
using Hawkynt.NativeForms.Backends.MacOS;
#endif
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The off-screen bitmap surface (#66) on the platform's own renderer: Cairo on Linux, GDI/GDI+ on
/// Windows, CoreGraphics on macOS. The same assertions on each, read back through
/// <see cref="IBitmapSurface.CopyPixels"/>: where drawing lands, that the surface stays opaque under
/// translucent paint and text, and that it draws as an image. Skips where the renderer is absent.
/// </summary>
[TestFixture]
public sealed class NativeBitmapSurfaceTests {
  private const int _Opaque = unchecked((int)0xFF000000);

  private static readonly Color _Paper = Color.FromArgb(255, 0x10, 0x20, 0x30);

  /// <summary>A surface on the renderer of the OS the tests run on.</summary>
  private static IBitmapSurface Create(int width, int height, Color background) {
    if (OperatingSystem.IsWindows())
      return new Win32BitmapSurface(width, height, background);
#if !NETFRAMEWORK
    if (OperatingSystem.IsMacOS())
      return new CocoaBackend().CreateBitmapSurface(width, height, background);
#endif
    if (OperatingSystem.IsLinux() && NativeLibrary.TryLoad("libcairo.so.2", out _))
      return new GtkBitmapSurface(width, height, background);

    Assert.Ignore("No native renderer on this machine.");
    return null!;
  }

  private static Font TextFont
      => new(OperatingSystem.IsWindows() ? "Segoe UI" : OperatingSystem.IsMacOS() ? "Helvetica" : "Sans", 12f);

  private static int[] Read(IBitmapSurface surface) {
    var pixels = new int[surface.Width * surface.Height];
    surface.CopyPixels(pixels);
    return pixels;
  }

  [Test]
  public void A_new_surface_reads_back_as_its_background() {
    using var surface = Create(5, 3, _Paper);

    Assert.That(Read(surface), Is.All.EqualTo(_Paper.ToArgb()));
  }

  [Test]
  public void A_fill_lands_on_exactly_its_pixels_counted_from_the_top_left() {
    using var surface = Create(7, 5, Color.White);
    surface.Graphics.FillRectangle(Color.FromArgb(255, 200, 0, 0), new Rectangle(2, 1, 3, 2));
    var pixels = Read(surface);

    Assert.Multiple(() => {
      for (var y = 0; y < 5; ++y)
        for (var x = 0; x < 7; ++x) {
          var inside = x is >= 2 and < 5 && y is >= 1 and < 3;
          Assert.That(pixels[(y * 7) + x], Is.EqualTo(inside ? unchecked((int)0xFFC80000) : Color.White.ToArgb()), $"pixel {x},{y}");
        }
    });
  }

  [Test]
  public void A_translucent_fill_is_composited_over_the_background_and_the_pixel_stays_opaque() {
    using var surface = Create(4, 4, Color.White);
    surface.Graphics.FillRectangle(Color.FromArgb(128, 0, 0, 0), new Rectangle(0, 0, 4, 4));
    var pixel = Read(surface)[5];

    Assert.Multiple(() => {
      Assert.That(pixel & _Opaque, Is.EqualTo(_Opaque), "alpha");
      Assert.That((pixel >> 16) & 0xFF, Is.InRange(120, 135), "half of white");
    });
  }

  [Test]
  public void Text_leaves_ink_inside_its_bounds_and_every_pixel_opaque() {
    using var surface = Create(60, 36, Color.White);
    var bounds = new Rectangle(5, 5, 50, 26);
    surface.Graphics.DrawText("Wg", TextFont, Color.Black, bounds);
    var pixels = Read(surface);

    var ink = 0;
    var strays = 0;
    for (var y = 0; y < 36; ++y)
      for (var x = 0; x < 60; ++x) {
        var pixel = pixels[(y * 60) + x];
        if (pixel == Color.White.ToArgb())
          continue;

        // A glyph's ink may overhang its logical box by a pixel (an antialiased stem, a descender);
        // only text that overflows its rectangle is clipped, so the margin allows for that.
        if (bounds.Contains(x, y))
          ++ink;
        else if (Rectangle.Inflate(bounds, 2, 2).Contains(x, y))
          continue;
        else
          ++strays;
      }

    Assert.Multiple(() => {
      Assert.That(ink, Is.GreaterThan(10), "the glyphs are there");
      Assert.That(strays, Is.Zero, "nothing well outside the text's rectangle");
      Assert.That(pixels, Has.All.Matches<int>(p => (p & _Opaque) == _Opaque), "GDI's alpha 0 does not leak out");
    });
  }

  [Test]
  public void The_lines_of_a_font_are_drawn_and_a_plain_font_after_it_has_none() {
    // Narrow letters with gaps: no row of them is dark for long unless a line runs through it.
    const string text = "i i i i i i i i";
    var font = new Font(TextFont.Family, 18f);
    int Lines(FontStyle style) {
      using var surface = Create(200, 50, Color.White);
      surface.Graphics.DrawText(text, font.WithStyle(FontStyle.Underline | FontStyle.Strikeout), Color.White, new Rectangle(5, 5, 190, 40));
      surface.Graphics.DrawText(text, font.WithStyle(style), Color.Black, new Rectangle(5, 5, 190, 40));
      return TextLineInk.Count(Read(surface), 200, 40);
    }

    Assert.Multiple(() => {
      Assert.That(Lines(FontStyle.Regular), Is.Zero, "plain");
      Assert.That(Lines(FontStyle.Underline), Is.EqualTo(1), "underline");
      Assert.That(Lines(FontStyle.Strikeout), Is.EqualTo(1), "strikeout");
      Assert.That(Lines(FontStyle.Underline | FontStyle.Strikeout), Is.EqualTo(2), "both");
      Assert.That(Lines(FontStyle.Bold | FontStyle.Underline), Is.EqualTo(1), "bold and underlined");
    });
  }

  [Test]
  public void Painting_text_again_allocates_nothing_with_or_without_lines() {
    if (!OperatingSystem.IsLinux())
      Assert.Ignore("Pango's paint path.");

    using var surface = Create(200, 50, Color.White);
    var graphics = surface.Graphics;
    var bounds = new Rectangle(5, 5, 190, 40);
    long Allocated(Font font) {
      for (var i = 0; i < 50; ++i)
        graphics.DrawText("Text", font, Color.Black, bounds);

      var before = GC.GetAllocatedBytesForCurrentThread();
      for (var i = 0; i < 50; ++i)
        graphics.DrawText("Text", font, Color.Black, bounds);
      return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    var (plain, lined) = (TextFont, new Font(TextFont.Family, 12f, FontStyle.Underline | FontStyle.Strikeout));
    Assert.Multiple(() => {
      Assert.That(Allocated(plain), Is.Zero, "plain");
      Assert.That(Allocated(lined), Is.Zero, "with lines");
    });
  }

  [Test]
  public void A_surface_draws_as_an_image_onto_another_scaled_to_the_bounds() {
    using var source = Create(10, 10, Color.FromArgb(255, 0, 0, 255));
    source.Graphics.FillRectangle(Color.FromArgb(255, 255, 0, 0), new Rectangle(0, 0, 5, 10));
    using var target = Create(40, 40, Color.White);
    target.Graphics.DrawImage(source, new Rectangle(10, 10, 20, 20));
    var pixels = Read(target);

    int At(int x, int y) => pixels[(y * 40) + x];
    Assert.Multiple(() => {
      Assert.That(At(13, 20), Is.EqualTo(unchecked((int)0xFFFF0000)), "left half, away from the seam");
      Assert.That(At(27, 20), Is.EqualTo(unchecked((int)0xFF0000FF)), "right half, away from the seam");
      Assert.That(At(5, 20), Is.EqualTo(Color.White.ToArgb()), "left of the bounds");
      Assert.That(At(35, 20), Is.EqualTo(Color.White.ToArgb()), "right of the bounds");
      Assert.That(At(20, 5), Is.EqualTo(Color.White.ToArgb()), "above the bounds");
    });
  }

  [Test]
  public void Drawing_after_a_draw_shows_on_the_next_draw() {
    using var source = Create(4, 4, Color.FromArgb(255, 0, 0, 255));
    using var target = Create(4, 4, Color.White);
    target.Graphics.DrawImage(source, new Rectangle(0, 0, 4, 4));
    source.Graphics.FillRectangle(Color.FromArgb(255, 0, 255, 0), new Rectangle(0, 0, 4, 4));
    target.Graphics.DrawImage(source, new Rectangle(0, 0, 4, 4));

    Assert.That(Read(target)[5], Is.EqualTo(unchecked((int)0xFF00FF00)));
  }

  [Test]
  public void A_disposed_surface_draws_nothing_and_refuses_readback() {
    var source = Create(4, 4, Color.Black);
    source.Dispose();
    using var target = Create(4, 4, Color.White);
    target.Graphics.DrawImage(source, new Rectangle(0, 0, 4, 4));

    Assert.Multiple(() => {
      Assert.That(Read(target), Is.All.EqualTo(Color.White.ToArgb()));
      Assert.Throws<ObjectDisposedException>(() => source.CopyPixels(new int[16]));
      Assert.Throws<ObjectDisposedException>(() => _ = source.Graphics);
    });
  }

  [Test]
  public void The_shared_argument_checks_hold_on_the_native_surface() {
    Assert.Multiple(() => {
      Assert.Throws<ArgumentOutOfRangeException>(() => Create(0, 4, Color.White));
      Assert.Throws<ArgumentException>(() => Create(4, 4, Color.FromArgb(128, Color.White)));
      using var surface = Create(4, 4, Color.White);
      Assert.Throws<ArgumentException>(() => surface.CopyPixels(new int[15]));
    });
  }

  [Test]
  public void The_gtk_backend_hands_out_cairo_surfaces() {
    if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      Assert.Ignore("Needs GTK on a display.");

    using var surface = new GtkBackend().CreateBitmapSurface(3, 2, _Paper);

    Assert.Multiple(() => {
      Assert.That(surface, Is.InstanceOf<GtkBitmapSurface>());
      Assert.That(Read(surface), Is.All.EqualTo(_Paper.ToArgb()));
    });
  }
}
