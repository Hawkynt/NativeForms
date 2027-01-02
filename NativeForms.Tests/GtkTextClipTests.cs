using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Cairo/Pango paints text that is wider than its rectangle only inside that rectangle, as GDI does
/// — a right-aligned column title must not spill into the column on its left. Painted onto an
/// in-memory Cairo image surface, so no display is needed.
/// </summary>
[TestFixture]
public sealed partial class GtkTextClipTests {
  private const string Cairo = "libcairo.so.2";
  private const int _ArgB32 = 0;
  private const int _Width = 120;
  private const int _Height = 24;
  private static readonly Rectangle _Cell = new(60, 2, 20, 18);
  private static readonly Font _Bold = new("Sans", 12f, FontStyle.Bold);

  [LibraryImport(Cairo)] private static partial nint cairo_create(nint surface);
  [LibraryImport(Cairo)] private static partial void cairo_destroy(nint cr);
  [LibraryImport(Cairo)] private static partial void cairo_surface_flush(nint surface);

  private nint _pixels;
  private int _stride;
  private nint _surface;
  private nint _cr;
  private GtkGraphics _graphics = null!;

  [SetUp]
  public void CreateSurface() {
    if (!OperatingSystem.IsLinux() || !NativeLibrary.TryLoad(Cairo, out _) || !NativeLibrary.TryLoad("libpangocairo-1.0.so.0", out _))
      Assert.Ignore("Paints through Cairo and Pango.");

    _stride = NativeMethods.cairo_format_stride_for_width(_ArgB32, _Width);
    _pixels = Marshal.AllocHGlobal(_stride * _Height);
    _surface = NativeMethods.cairo_image_surface_create_for_data(_pixels, _ArgB32, _Width, _Height, _stride);
    _cr = cairo_create(_surface);
    _graphics = new GtkGraphics(_cr);
    _graphics.FillRectangle(Color.White, new Rectangle(0, 0, _Width, _Height));
  }

  [TearDown]
  public void ReleaseSurface() {
    if (_cr != 0)
      cairo_destroy(_cr);
    if (_surface != 0)
      NativeMethods.cairo_surface_destroy(_surface);
    if (_pixels != 0)
      Marshal.FreeHGlobal(_pixels);

    _cr = _surface = _pixels = 0;
  }

  private bool IsInk(int x, int y) => (Marshal.ReadInt32(_pixels, (y * _stride) + (x * 4)) & 0xFFFFFF) != 0xFFFFFF;

  private int Ink(Func<int, int, bool> where) {
    cairo_surface_flush(_surface);
    var ink = 0;
    for (var y = 0; y < _Height; ++y)
      for (var x = 0; x < _Width; ++x)
        if (where(x, y) && this.IsInk(x, y))
          ++ink;

    return ink;
  }

  [TestCase(ContentAlignment.MiddleLeft)]
  [TestCase(ContentAlignment.MiddleCenter)]
  [TestCase(ContentAlignment.MiddleRight)]
  [TestCase(ContentAlignment.TopRight)]
  public void Given_a_cell_narrower_than_the_text_then_nothing_is_painted_outside_it(ContentAlignment alignment) {
    Assume.That(_graphics.MeasureText("Amount", _Bold).Width, Is.GreaterThan(_Cell.Width), "the text must overflow");

    _graphics.DrawText("Amount", _Bold, Color.Black, _Cell, alignment);

    Assert.Multiple(() => {
      Assert.That(this.Ink((x, y) => !_Cell.Contains(x, y)), Is.Zero);
      Assert.That(this.Ink(_Cell.Contains), Is.GreaterThan(0), "the visible part is still drawn");
    });
  }

  [Test]
  public void Text_that_fits_is_drawn_and_leaves_the_clip_as_it_was() {
    _graphics.DrawText("A", _Bold, Color.Black, new Rectangle(0, 0, 40, 24), ContentAlignment.TopLeft);
    _graphics.FillRectangle(Color.Black, new Rectangle(100, 0, 10, 10)); // outside any text rectangle

    Assert.Multiple(() => {
      Assert.That(this.Ink((x, _) => x < 40), Is.GreaterThan(0));
      Assert.That(this.Ink((x, _) => x >= 100), Is.EqualTo(100), "no clip left behind");
    });
  }

  [Test]
  public void An_overflowing_draw_leaves_no_clip_behind() {
    _graphics.DrawText("Amount", _Bold, Color.Black, _Cell, ContentAlignment.MiddleRight);
    _graphics.FillRectangle(Color.Black, new Rectangle(0, 0, 10, 10));

    Assert.That(this.Ink((x, y) => x < 10 && y < 10), Is.EqualTo(100));
  }
}
