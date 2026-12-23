using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Anti-aliased shapes on Win32 (#81) and the path primitives (#66), painted through real GDI/GDI+
/// onto a DIB: curved and slanted edges are blended by coverage as Cairo blends them on GTK, while
/// rectangles and horizontal or vertical lines stay pixel-exact.
/// </summary>
[TestFixture]
public sealed class Win32SmoothShapeTests {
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

  /// <summary>The red channel at a pixel (GetPixel answers 0x00BBGGRR); black ink on white.</summary>
  private int Red(int x, int y) => (int)(NativeMethods.GetPixel(_dc, x, y) & 0xFF);

  /// <summary>How many pixels in <paramref name="area"/> are neither ink nor paper but a blend.</summary>
  private int Blended(Rectangle area) {
    var count = 0;
    for (var y = area.Top; y < area.Bottom; ++y)
      for (var x = area.Left; x < area.Right; ++x)
        if (this.Red(x, y) is > 16 and < 239)
          ++count;

    return count;
  }

  private static readonly Rectangle _Everything = new(0, 0, _Width, _Height);

  // ---- #81: anti-aliasing -----------------------------------------------------------------------

  [Test]
  public void Given_a_filled_ellipse_then_its_edge_pixels_are_blended_and_it_stays_in_its_bounds() {
    _graphics.FillEllipse(Color.Black, new Rectangle(10, 10, 15, 15));

    Assert.Multiple(() => {
      Assert.That(this.Blended(_Everything), Is.GreaterThan(8), "edge pixels have intermediate colours");
      Assert.That(this.Red(17, 17), Is.Zero, "the centre is solid");
      Assert.That(this.Red(10, 10), Is.EqualTo(255), "the corner of the bounds is outside");
      for (var i = 10; i < 25; ++i) {
        Assert.That(this.Red(9, i), Is.EqualTo(255), "nothing left of the bounds");
        Assert.That(this.Red(25, i), Is.EqualTo(255), "nothing right of the bounds");
        Assert.That(this.Red(i, 25), Is.EqualTo(255), "nothing below the bounds");
      }
    });
  }

  [Test]
  public void Given_a_filled_rounded_rectangle_then_its_corners_are_blended_and_its_sides_are_exact() {
    _graphics.FillRoundedRectangle(Color.Black, new Rectangle(10, 10, 30, 20), 6);

    Assert.Multiple(() => {
      Assert.That(this.Blended(new Rectangle(10, 10, 6, 6)), Is.GreaterThan(0), "the top-left corner is blended");
      Assert.That(this.Red(25, 10), Is.Zero, "the top side is a full pixel");
      Assert.That(this.Red(25, 9), Is.EqualTo(255), "and nothing above it");
      Assert.That(this.Red(10, 20), Is.Zero, "the left side is a full pixel");
      Assert.That(this.Red(39, 20), Is.Zero, "the right side is a full pixel");
      Assert.That(this.Red(40, 20), Is.EqualTo(255), "and nothing beyond it");
      Assert.That(this.Red(10, 10), Is.EqualTo(255), "the corner is cut");
    });
  }

  [Test]
  public void Given_a_diagonal_line_then_its_pixels_are_blended() {
    _graphics.DrawLine(Color.Black, 10, 10, 60, 35);

    Assert.That(this.Blended(_Everything), Is.GreaterThan(20));
  }

  [Test]
  public void Given_a_horizontal_or_vertical_line_then_it_stays_pixel_exact() {
    _graphics.DrawLine(Color.Black, 10, 30, 40, 30);
    _graphics.DrawLine(Color.Black, 50, 10, 50, 40);

    Assert.Multiple(() => {
      Assert.That(this.Blended(_Everything), Is.Zero);
      Assert.That(this.Red(20, 30), Is.Zero);
      Assert.That(this.Red(20, 29), Is.EqualTo(255));
      Assert.That(this.Red(20, 31), Is.EqualTo(255));
      Assert.That(this.Red(50, 20), Is.Zero);
    });
  }

  [Test]
  public void Given_rectangles_then_they_stay_pixel_exact() {
    _graphics.FillRectangle(Color.Black, new Rectangle(10, 10, 20, 20));
    _graphics.DrawRectangle(Color.Black, new Rectangle(40, 10, 20, 20), 2);

    Assert.That(this.Blended(_Everything), Is.Zero);
  }

  [Test]
  public void Given_an_outlined_ellipse_then_the_stroke_stays_inside_its_bounds() {
    _graphics.DrawEllipse(Color.Black, new Rectangle(50, 10, 20, 20), 3);

    Assert.Multiple(() => {
      Assert.That(this.Red(50, 20), Is.LessThan(64), "the left of the ring is inked");
      Assert.That(this.Red(60, 20), Is.EqualTo(255), "the middle is hollow");
      // GDI+ flattens a stroked curve into chords, which can leave a fringe of a few percent.
      Assert.That(this.Red(49, 20), Is.GreaterThanOrEqualTo(224), "nothing left of the bounds");
      Assert.That(this.Red(70, 20), Is.GreaterThanOrEqualTo(224), "nothing right of the bounds");
      Assert.That(this.Blended(_Everything), Is.GreaterThan(0));
    });
  }

  [Test]
  public void Given_an_outlined_rounded_rectangle_then_its_sides_are_exact_and_its_corners_blended() {
    _graphics.DrawRoundedRectangle(Color.Black, new Rectangle(10, 10, 30, 20), 6);

    Assert.Multiple(() => {
      Assert.That(this.Red(25, 10), Is.Zero, "the top side is one full row");
      Assert.That(this.Red(25, 11), Is.EqualTo(255), "one row only");
      Assert.That(this.Red(25, 9), Is.EqualTo(255), "inside the bounds");
      Assert.That(this.Red(39, 20), Is.Zero, "the right side is the last column of the bounds");
      Assert.That(this.Blended(new Rectangle(10, 10, 6, 6)), Is.GreaterThan(0), "the corner is blended");
    });
  }

  [Test]
  public void A_smooth_shape_respects_the_clip() {
    _graphics.PushClip(new Rectangle(0, 0, 17, _Height));
    _graphics.FillEllipse(Color.Black, new Rectangle(10, 10, 15, 15));
    _graphics.PopClip();
    _graphics.FillEllipse(Color.Black, new Rectangle(60, 10, 15, 15));

    Assert.Multiple(() => {
      Assert.That(this.Red(15, 17), Is.Zero, "inside the clip");
      Assert.That(this.Red(20, 17), Is.EqualTo(255), "outside the clip");
      Assert.That(this.Red(67, 17), Is.Zero, "the clip is gone after PopClip");
    });
  }

  [Test]
  public void A_smooth_shape_follows_the_device_context_origin() {
    // The canvas paints a parent's background into a child's DC with a moved viewport origin.
    NativeMethods.OffsetViewportOrgEx(_dc, 40, 0, 0);
    _graphics.FillEllipse(Color.Black, new Rectangle(0, 10, 15, 15));
    _graphics.DrawLine(Color.Black, 0, 40, 20, 60);
    NativeMethods.OffsetViewportOrgEx(_dc, -40, 0, 0);

    Assert.Multiple(() => {
      Assert.That(this.Red(47, 17), Is.Zero, "drawn at the moved origin");
      Assert.That(this.Red(7, 17), Is.EqualTo(255), "not at the old one");
      Assert.That(this.Red(50, 50), Is.LessThan(128), "the line moved along");
    });
  }

  // ---- #66: polygons, curves, dashes ------------------------------------------------------------

  [Test]
  public void A_filled_triangle_is_solid_inside_blended_on_its_slant_and_empty_outside() {
    _graphics.FillPolygon(Color.Black, [new(10, 10), new(50, 10), new(10, 50)]);

    Assert.Multiple(() => {
      Assert.That(this.Red(20, 20), Is.Zero);
      Assert.That(this.Red(45, 45), Is.EqualTo(255));
      Assert.That(this.Red(30, 10), Is.Zero, "the horizontal edge is exact");
      Assert.That(this.Red(30, 9), Is.EqualTo(255));
      Assert.That(this.Blended(_Everything), Is.GreaterThan(10), "the slanted edge is blended");
    });
  }

  [Test]
  public void A_self_intersecting_star_is_filled_by_the_nonzero_rule() {
    _graphics.FillPolygon(Color.Black, [new(50, 0), new(79, 90), new(2, 35), new(98, 35), new(21, 90)]);

    Assert.That(this.Red(50, 50), Is.Zero, "the core is filled");
  }

  [Test]
  public void A_path_with_a_hole_is_filled_by_the_alternate_rule() {
    _graphics.FillPath(Color.Black, [new(10, 10), new(60, 10), new(60, 60), new(10, 60), new(25, 25), new(45, 25), new(45, 45), new(25, 45)], [4, 4]);

    Assert.Multiple(() => {
      Assert.That(this.Red(15, 15), Is.Zero, "the ring");
      Assert.That(this.Red(35, 35), Is.EqualTo(255), "the hole");
    });
  }

  [Test]
  public void An_outlined_polygon_is_closed() {
    _graphics.DrawPolygon(Color.Black, [new(10, 10), new(50, 10), new(50, 50), new(10, 50)]);

    Assert.Multiple(() => {
      Assert.That(this.Red(30, 10), Is.Zero, "first side");
      Assert.That(this.Red(10, 30), Is.Zero, "the closing side");
      Assert.That(this.Red(30, 30), Is.EqualTo(255), "hollow");
    });
  }

  [Test]
  public void A_polyline_is_open() {
    _graphics.DrawPolyline(Color.Black, [new(10, 10), new(50, 10), new(50, 50), new(10, 50)]);

    Assert.Multiple(() => {
      Assert.That(this.Red(30, 50), Is.Zero, "last side");
      Assert.That(this.Red(10, 30), Is.EqualTo(255), "no closing side");
    });
  }

  [Test]
  public void A_curve_passes_through_its_midpoint() {
    // B(0.5) of (10,20) (10,60) (60,60) (60,20) is (35, 50).
    _graphics.DrawBezier(Color.Black, new(10, 20), new(10, 60), new(60, 60), new(60, 20), 2);

    Assert.Multiple(() => {
      Assert.That(this.Red(35, 50), Is.LessThan(128), "on the curve");
      Assert.That(this.Red(35, 30), Is.EqualTo(255), "not the chord between the ends");
      Assert.That(this.Blended(_Everything), Is.GreaterThan(10));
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

      Assert.That(this.Red(20, 39), Is.EqualTo(255), "one row only");
      Assert.That(this.Red(20, 41), Is.EqualTo(255), "one row only");
    });
  }

  [Test]
  public void A_dashed_line_is_three_on_one_off() {
    _graphics.DrawLine(Color.Black, 10, 40, 50, 40, 1, DashStyle.Dash);

    Assert.Multiple(() => {
      Assert.That(this.Red(15, 40), Is.LessThan(16));
      Assert.That(this.Red(16, 40), Is.LessThan(16));
      Assert.That(this.Red(17, 40), Is.GreaterThan(239), "the gap after the second dash");
      Assert.That(this.Red(18, 40), Is.LessThan(16));
    });
  }

  [Test]
  public void A_dashed_polyline_carries_its_pattern_round_the_corner() {
    // Ten pixels across, then down. The pattern (3 on, 1 off) starts at x = 10, so the first leg ends
    // half a pixel before the end of a dash; the second leg finishes that dash and then has its gap
    // in row 61. Had the pattern restarted at the corner, rows 60 to 62 would be one fresh dash.
    _graphics.DrawPolyline(Color.Black, [new(10, 60), new(20, 60), new(20, 90)], 1, DashStyle.Dash);

    Assert.Multiple(() => {
      Assert.That(this.Red(20, 61), Is.GreaterThan(239), "the gap right after the corner");
      Assert.That(this.Red(20, 62), Is.LessThan(16), "the next dash");
      Assert.That(this.Red(20, 64), Is.LessThan(16));
      Assert.That(this.Red(20, 65), Is.GreaterThan(239), "and its gap");
      Assert.That(this.Red(20, 66), Is.LessThan(16));
    });
  }
}
