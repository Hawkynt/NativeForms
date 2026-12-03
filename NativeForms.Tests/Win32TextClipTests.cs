using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// GDI paints text that is wider than its rectangle only inside that rectangle, whatever the
/// alignment — a right-aligned column title must not spill into the column on its left.
/// </summary>
[TestFixture]
public sealed class Win32TextClipTests {
  private const int _Width = 120;
  private const int _Height = 24;
  private static readonly Rectangle _Cell = new(60, 2, 20, 18);
  private static readonly Font _Bold = new("Segoe UI", 12f, FontStyle.Bold);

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

  /// <summary>The pixels outside <see cref="_Cell"/> that are no longer white.</summary>
  private int InkOutsideTheCell() {
    var ink = 0;
    for (var y = 0; y < _Height; ++y)
      for (var x = 0; x < _Width; ++x)
        if (!_Cell.Contains(x, y) && (NativeMethods.GetPixel(_dc, x, y) & 0xFFFFFF) != 0xFFFFFF)
          ++ink;

    return ink;
  }

  private int InkInsideTheCell() {
    var ink = 0;
    for (var y = _Cell.Top; y < _Cell.Bottom; ++y)
      for (var x = _Cell.Left; x < _Cell.Right; ++x)
        if ((NativeMethods.GetPixel(_dc, x, y) & 0xFFFFFF) != 0xFFFFFF)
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
      Assert.That(this.InkOutsideTheCell(), Is.Zero);
      Assert.That(this.InkInsideTheCell(), Is.GreaterThan(0), "the visible part is still drawn");
    });
  }

  [Test]
  public void The_ellipsis_overload_stays_inside_the_cell_too() {
    ((IGraphics)_graphics).DrawText("Amount", _Bold, Color.Black, _Cell, ContentAlignment.MiddleRight, TextTrimming.Ellipsis);

    Assert.That(this.InkOutsideTheCell(), Is.Zero);
  }
}
