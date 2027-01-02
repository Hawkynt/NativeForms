using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Polygons, curves and dashed strokes painted through Cairo onto an in-memory image surface (#66):
/// the same geometry <see cref="Win32SmoothShapeTests"/> pins on GDI+, so both backends agree.
/// </summary>
[TestFixture]
public sealed partial class GtkPathPrimitiveTests {
  private const string Cairo = "libcairo.so.2";
  private const int _ArgB32 = 0;
  private const int _Size = 100;

  [LibraryImport(Cairo)] private static partial nint cairo_create(nint surface);
  [LibraryImport(Cairo)] private static partial void cairo_destroy(nint cr);
  [LibraryImport(Cairo)] private static partial void cairo_surface_flush(nint surface);

  private nint _pixels;
  private int _stride;
  private nint _surface;
  private nint _cr;
  private IGraphics _graphics = null!;

  [SetUp]
  public void CreateSurface() {
    if (!OperatingSystem.IsLinux() || !NativeLibrary.TryLoad(Cairo, out _))
      Assert.Ignore("Paints through Cairo.");

    _stride = NativeMethods.cairo_format_stride_for_width(_ArgB32, _Size);
    _pixels = Marshal.AllocHGlobal(_stride * _Size);
    _surface = NativeMethods.cairo_image_surface_create_for_data(_pixels, _ArgB32, _Size, _Size, _stride);
    _cr = cairo_create(_surface);
    _graphics = new GtkGraphics(_cr);
    _graphics.FillRectangle(Color.White, new Rectangle(0, 0, _Size, _Size));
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

  /// <summary>The red channel at a pixel; black ink on opaque white.</summary>
  private int Red(int x, int y) {
    cairo_surface_flush(_surface);
    return (Marshal.ReadInt32(_pixels, (y * _stride) + (x * 4)) >> 16) & 0xFF;
  }

  [Test]
  public void An_ellipse_or_image_without_an_extent_draws_nothing_and_leaves_the_surface_usable() {
    _graphics.FillEllipse(Color.Black, new Rectangle(10, 10, 0, 0));
    _graphics.DrawEllipse(Color.Black, new Rectangle(10, 10, 0, 8));
    using var picture = new GtkBitmapSurface(4, 4, Color.Black);
    _graphics.DrawImage(picture, new Rectangle(10, 10, 0, 4));
    _graphics.FillRectangle(Color.Black, new Rectangle(20, 20, 10, 10));

    Assert.Multiple(() => {
      Assert.That(this.Red(25, 25), Is.Zero, "what is painted after it still shows");
      Assert.That(this.Red(10, 10), Is.EqualTo(255));
    });
  }

  [Test]
  public void A_filled_triangle_is_solid_inside_exact_on_its_straight_edge_and_empty_outside() {
    _graphics.FillPolygon(Color.Black, [new(10, 10), new(50, 10), new(10, 50)]);

    Assert.Multiple(() => {
      Assert.That(this.Red(20, 20), Is.Zero);
      Assert.That(this.Red(45, 45), Is.EqualTo(255));
      Assert.That(this.Red(30, 10), Is.Zero);
      Assert.That(this.Red(30, 9), Is.EqualTo(255));
    });
  }

  [Test]
  public void A_self_intersecting_star_is_filled_by_the_nonzero_rule() {
    _graphics.FillPolygon(Color.Black, [new(50, 0), new(79, 90), new(2, 35), new(98, 35), new(21, 90)]);

    Assert.That(this.Red(50, 50), Is.Zero);
  }

  [Test]
  public void A_path_with_a_hole_is_filled_by_its_rule_and_the_context_keeps_nonzero() {
    ReadOnlySpan<Point> squares = [new(10, 10), new(60, 10), new(60, 60), new(10, 60), new(25, 25), new(45, 25), new(45, 45), new(25, 45)];
    _graphics.FillPath(Color.Black, squares, [4, 4]);
    var hole = this.Red(35, 35);
    var ring = this.Red(15, 15);
    _graphics.FillPolygon(Color.Black, [new(50, 0), new(79, 90), new(2, 35), new(98, 35), new(21, 90)]);

    Assert.Multiple(() => {
      Assert.That(ring, Is.Zero);
      Assert.That(hole, Is.EqualTo(255), "alternate: the inner square is a hole");
      Assert.That(this.Red(50, 50), Is.Zero, "a later polygon fills by the nonzero rule again");
    });
  }

  [Test]
  public void An_outlined_polygon_is_closed_and_a_polyline_is_not() {
    _graphics.DrawPolygon(Color.Black, [new(10, 10), new(40, 10), new(40, 40), new(10, 40)]);
    _graphics.DrawPolyline(Color.Black, [new(50, 10), new(90, 10), new(90, 40), new(50, 40)]);

    Assert.Multiple(() => {
      Assert.That(this.Red(10, 25), Is.Zero, "the polygon's closing side");
      Assert.That(this.Red(25, 25), Is.EqualTo(255), "hollow");
      Assert.That(this.Red(50, 25), Is.EqualTo(255), "the polyline has no closing side");
    });
  }

  [Test]
  public void A_curve_passes_through_its_midpoint() {
    _graphics.DrawBezier(Color.Black, new(10, 20), new(10, 60), new(60, 60), new(60, 20), 2);

    Assert.Multiple(() => {
      Assert.That(this.Red(35, 50), Is.LessThan(128));
      Assert.That(this.Red(35, 30), Is.EqualTo(255));
    });
  }

  [Test]
  public void A_dotted_one_pixel_line_is_whole_pixels_on_and_off() {
    _graphics.DrawLine(Color.Black, 10, 40, 30, 40, 1, DashStyle.Dot);

    Assert.Multiple(() => {
      for (var x = 12; x < 28; x += 2) {
        Assert.That(this.Red(x, 40), Is.LessThan(16), $"pixel {x} is a dot");
        Assert.That(this.Red(x + 1, 40), Is.GreaterThan(239), $"pixel {x + 1} is a gap");
      }
    });
  }

  [Test]
  public void A_dashed_polyline_carries_its_pattern_round_the_corner() {
    _graphics.DrawPolyline(Color.Black, [new(10, 60), new(20, 60), new(20, 90)], 1, DashStyle.Dash);

    Assert.Multiple(() => {
      Assert.That(this.Red(20, 61), Is.GreaterThan(239), "the gap right after the corner");
      Assert.That(this.Red(20, 62), Is.LessThan(16));
      Assert.That(this.Red(20, 65), Is.GreaterThan(239));
      Assert.That(this.Red(20, 66), Is.LessThan(16));
    });
  }

  [Test]
  public void Dashing_is_switched_off_after_a_dashed_stroke() {
    _graphics.DrawLine(Color.Black, 10, 40, 30, 40, 1, DashStyle.Dot);
    _graphics.DrawLine(Color.Black, 10, 50, 30, 50);

    Assert.That(this.Red(13, 50), Is.LessThan(16), "the solid line after it is unbroken");
  }
}
