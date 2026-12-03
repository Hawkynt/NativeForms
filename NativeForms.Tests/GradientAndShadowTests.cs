using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="IGraphics.FillGradient"/> and <see cref="IGraphics.DrawShadow"/>: implemented once on the
/// interface over the fills every backend has, so the geometry is identical everywhere.
/// </summary>
[TestFixture]
internal sealed class GradientAndShadowTests {
  private static readonly Color _Black = Color.FromArgb(255, 0, 0, 0);
  private static readonly Color _White = Color.FromArgb(255, 255, 255, 255);

  private sealed record Fill(string Kind, Color Color, Rectangle Bounds, int Radius);

  /// <summary>Parses the recorder's <c>fill</c>/<c>fillround</c> operations.</summary>
  private static List<Fill> Fills(RecordingGraphics g) {
    var fills = new List<Fill>();
    foreach (var op in g.Operations) {
      var parts = op.Split(' ');
      if (parts[0] is not ("fill" or "fillround"))
        continue;

      var argb = uint.Parse(parts[1][1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
      var xywh = parts[2].Split(',').Select(int.Parse).ToArray();
      var radius = parts[0] == "fillround" ? int.Parse(parts[3][1..], CultureInfo.InvariantCulture) : 0;
      fills.Add(new(parts[0], Color.FromArgb((int)argb), new Rectangle(xywh[0], xywh[1], xywh[2], xywh[3]), radius));
    }

    return fills;
  }

  private static List<Fill> Gradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0) {
    var g = new RecordingGraphics();
    ((IGraphics)g).FillGradient(start, end, bounds, direction, radius);
    return Fills(g);
  }

  // ---- gradient ---------------------------------------------------------------------------------

  [Test]
  public void A_vertical_gradient_runs_from_the_start_colour_in_the_first_row_to_the_end_colour_in_the_last() {
    var fills = Gradient(_Black, _White, new Rectangle(10, 20, 30, 11), GradientDirection.Vertical);

    Assert.Multiple(() => {
      Assert.That(fills, Has.Count.EqualTo(11));
      Assert.That(fills.Select(f => f.Bounds), Is.EqualTo(Enumerable.Range(0, 11).Select(i => new Rectangle(10, 20 + i, 30, 1))));
      Assert.That(fills[0].Color.ToArgb(), Is.EqualTo(_Black.ToArgb()));
      Assert.That(fills[^1].Color.ToArgb(), Is.EqualTo(_White.ToArgb()));
      Assert.That(fills[5].Color.R, Is.InRange(127, 128), "linear: the middle row is half way");
      Assert.That(fills.Select(f => (int)f.Color.R), Is.Ordered, "monotonic");
    });
  }

  [Test]
  public void A_horizontal_gradient_runs_left_to_right_in_columns() {
    var red = Color.FromArgb(255, 255, 0, 0);
    var blue = Color.FromArgb(255, 0, 0, 255);

    var fills = Gradient(red, blue, new Rectangle(0, 0, 5, 8), GradientDirection.Horizontal);

    Assert.Multiple(() => {
      Assert.That(fills.Select(f => f.Bounds), Is.EqualTo(Enumerable.Range(0, 5).Select(i => new Rectangle(i, 0, 1, 8))));
      Assert.That(fills[0].Color.ToArgb(), Is.EqualTo(red.ToArgb()));
      Assert.That(fills[^1].Color.ToArgb(), Is.EqualTo(blue.ToArgb()));
    });
  }

  [Test]
  public void Alpha_is_interpolated_too() {
    var fills = Gradient(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(200, 0, 0, 0), new Rectangle(0, 0, 1, 3), GradientDirection.Vertical);

    Assert.That(fills.Select(f => (int)f.Color.A), Is.EqualTo(new[] { 0, 100, 200 }));
  }

  [Test]
  public void A_one_pixel_extent_is_the_start_colour() {
    var fills = Gradient(_Black, _White, new Rectangle(0, 0, 40, 1), GradientDirection.Vertical);

    Assert.That(fills.Single().Color.ToArgb(), Is.EqualTo(_Black.ToArgb()));
  }

  [TestCase(0, 10)]
  [TestCase(10, 0)]
  [TestCase(-3, 10)]
  public void Empty_bounds_draw_nothing(int width, int height)
      => Assert.That(Gradient(_Black, _White, new Rectangle(0, 0, width, height), GradientDirection.Vertical), Is.Empty);

  [Test]
  public void A_rounded_gradient_insets_the_corner_rows_symmetrically_and_not_the_middle() {
    var fills = Gradient(_Black, _White, new Rectangle(0, 0, 40, 20), GradientDirection.Vertical, radius: 6);

    var insets = fills.Select(f => f.Bounds.X).ToArray();
    Assert.Multiple(() => {
      Assert.That(fills, Has.Count.EqualTo(20));
      Assert.That(insets[0], Is.GreaterThan(2), "the top row is pulled in by the corner");
      Assert.That(insets[10], Is.Zero, "the middle row is full width");
      Assert.That(insets, Is.EqualTo(insets.Reverse()), "top and bottom corners mirror");
      Assert.That(fills.All(f => f.Bounds.Right == 40 - f.Bounds.X), Is.True, "left and right corners mirror");
      Assert.That(insets.Take(6), Is.Ordered.Descending, "the inset shrinks towards the straight edge");
    });
  }

  [Test]
  public void A_radius_larger_than_half_the_shorter_side_is_clamped() {
    var fills = Gradient(_Black, _White, new Rectangle(0, 0, 10, 40), GradientDirection.Horizontal, radius: 100);

    Assert.Multiple(() => {
      Assert.That(fills, Has.Count.EqualTo(10));
      Assert.That(fills.All(f => f.Bounds.Height > 0), Is.True, "every column keeps some height");
      Assert.That(fills[5].Bounds.Height, Is.GreaterThanOrEqualTo(39), "the middle column reaches across");
    });
  }

  // ---- shadow -----------------------------------------------------------------------------------

  private static List<Fill> Shadow(Rectangle shape, int radius, Point offset, int blur, Color color) {
    var g = new RecordingGraphics();
    ((IGraphics)g).DrawShadow(shape, radius, offset, blur, color);
    return Fills(g);
  }

  [Test]
  public void A_blurred_shadow_is_layers_growing_out_from_the_offset_shape() {
    var shape = new Rectangle(20, 20, 40, 30);

    var fills = Shadow(shape, 4, new Point(2, 3), 6, Color.FromArgb(128, 0, 0, 0));

    var offsetShape = new Rectangle(22, 23, 40, 30);
    Assert.Multiple(() => {
      Assert.That(fills, Has.Count.EqualTo(6));
      Assert.That(fills[0].Bounds, Is.EqualTo(Rectangle.Inflate(offsetShape, 6, 6)), "outermost first");
      Assert.That(fills[^1].Bounds, Is.EqualTo(Rectangle.Inflate(offsetShape, 1, 1)), "innermost last");
      Assert.That(fills.Select(f => f.Radius), Is.EqualTo(new[] { 10, 9, 8, 7, 6, 5 }), "corners grow with the layer");
      Assert.That(fills.Select(f => f.Color.ToArgb() & 0xFFFFFF).Distinct(), Is.EqualTo(new[] { 0 }), "the shadow's colour");
    });
  }

  [TestCase(128, 6)]
  [TestCase(255, 4)]
  [TestCase(40, 10)]
  [TestCase(200, 1)]
  public void The_layers_compose_to_the_requested_opacity_at_the_core(int alpha, int blur) {
    var fills = Shadow(new Rectangle(0, 0, 50, 50), 0, Point.Empty, blur, Color.FromArgb(alpha, 0, 0, 0));

    var transparency = fills.Aggregate(1.0, (t, f) => t * (1 - (f.Color.A / 255.0)));
    Assert.That((1 - transparency) * 255, Is.EqualTo(alpha).Within(4));
  }

  [Test]
  public void Without_blur_the_shadow_is_one_hard_fill_at_the_offset() {
    var color = Color.FromArgb(90, 10, 20, 30);

    var fills = Shadow(new Rectangle(5, 5, 10, 10), 3, new Point(-2, 4), 0, color);

    Assert.That(fills.Single(), Is.EqualTo(new Fill("fillround", color, new Rectangle(3, 9, 10, 10), 3)));
  }

  [Test]
  public void A_negative_blur_is_a_hard_shadow_too()
      => Assert.That(Shadow(new Rectangle(0, 0, 10, 10), 0, Point.Empty, -4, Color.FromArgb(90, 0, 0, 0)), Has.Count.EqualTo(1));

  [Test]
  public void A_transparent_shadow_or_an_empty_shape_draws_nothing() {
    Assert.Multiple(() => {
      Assert.That(Shadow(new Rectangle(0, 0, 10, 10), 0, Point.Empty, 4, Color.FromArgb(0, 0, 0, 0)), Is.Empty);
      Assert.That(Shadow(new Rectangle(0, 0, 0, 10), 0, Point.Empty, 4, Color.Black), Is.Empty);
    });
  }
}
