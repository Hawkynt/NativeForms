using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #144: a triangle glyph comes to a point. It is painted as 1-px fill rows, pixel-exact on GDI and
/// Cairo alike, that narrow by one pixel per side until the tip, so a drop-down arrow no longer ends
/// flat or blurs into a stem.
/// </summary>
[TestFixture]
internal sealed class TriangleGlyphTests {
  private static readonly Color Ink = Color.FromArgb(255, 1, 2, 3);

  /// <summary>The filled rectangles, in paint order.</summary>
  private static List<Rectangle> Paint(Rectangle bounds, GlyphDirection direction) {
    var g = new RecordingGraphics { Surface = new(0, 0, 200, 200) };
    Glyphs.PaintTriangle(g, Ink, bounds, direction);
    return g.Operations
        .Where(o => o.StartsWith("fill ", StringComparison.Ordinal))
        .Select(o => o.Split(' ')[2].Split(',').Select(int.Parse).ToArray())
        .Select(v => new Rectangle(v[0], v[1], v[2], v[3]))
        .ToList();
  }

  [Test]
  public void An_even_width_down_arrow_narrows_to_a_two_pixel_tip_centred_in_its_box() {
    var rows = Paint(new(10, 20, 6, 4), GlyphDirection.Down);

    Assert.That(rows, Is.EqualTo(new[] {
        new Rectangle(10, 20, 6, 1),
        new Rectangle(11, 21, 4, 1),
        new Rectangle(12, 22, 2, 1),
    }), "three rows fit a 6-px base; the box is 4 tall, so the glyph sits at its top (rounding down)");
  }

  [Test]
  public void An_odd_width_down_arrow_comes_to_a_one_pixel_point() {
    var rows = Paint(new(0, 0, 7, 4), GlyphDirection.Down);

    Assert.That(rows.Select(r => r.Width), Is.EqualTo(new[] { 7, 5, 3, 1 }));
  }

  [Test]
  public void A_box_deeper_than_the_taper_centres_the_glyph_along_the_pointing_axis() {
    var rows = Paint(new(0, 0, 4, 6), GlyphDirection.Down); // 2 rows fit; 4 spare → 2 above

    Assert.That(rows, Is.EqualTo(new[] { new Rectangle(0, 2, 4, 1), new Rectangle(1, 3, 2, 1) }));
  }

  [Test]
  public void An_up_arrow_has_its_tip_on_top() {
    var rows = Paint(new(0, 0, 5, 3), GlyphDirection.Up);

    Assert.That(rows, Is.EqualTo(new[] {
        new Rectangle(2, 0, 1, 1),
        new Rectangle(1, 1, 3, 1),
        new Rectangle(0, 2, 5, 1),
    }));
  }

  [Test]
  public void A_right_arrow_four_by_seven_is_columns_of_seven_five_three_one() {
    var columns = Paint(new(0, 0, 4, 7), GlyphDirection.Right);

    Assert.That(columns, Is.EqualTo(new[] {
        new Rectangle(0, 0, 1, 7),
        new Rectangle(1, 1, 1, 5),
        new Rectangle(2, 2, 1, 3),
        new Rectangle(3, 3, 1, 1),
    }));
  }

  [Test]
  public void A_left_arrow_has_its_tip_on_the_left() {
    var columns = Paint(new(0, 0, 3, 5), GlyphDirection.Left);

    Assert.That(columns, Is.EqualTo(new[] {
        new Rectangle(0, 2, 1, 1),
        new Rectangle(1, 1, 1, 3),
        new Rectangle(2, 0, 1, 5),
    }));
  }

  [Test]
  public void A_one_pixel_box_fills_one_pixel()
      => Assert.That(Paint(new(5, 5, 1, 1), GlyphDirection.Down), Is.EqualTo(new[] { new Rectangle(5, 5, 1, 1) }));

  [TestCase(0, 4)]
  [TestCase(6, 0)]
  [TestCase(-3, 4)]
  public void An_empty_box_paints_nothing(int width, int height)
      => Assert.That(Paint(new(0, 0, width, height), GlyphDirection.Down), Is.Empty);

  [Test]
  public void Every_row_lies_inside_the_box_and_none_is_empty() {
    foreach (var direction in new[] { GlyphDirection.Up, GlyphDirection.Down, GlyphDirection.Left, GlyphDirection.Right })
    foreach (var (w, h) in new[] { (6, 4), (7, 4), (8, 5), (4, 7), (2, 9), (9, 2), (12, 12) }) {
      var box = new Rectangle(3, 3, w, h);
      var parts = Paint(box, direction);

      Assert.That(parts, Is.Not.Empty, $"{direction} {w}×{h}");
      Assert.That(parts.All(r => r.Width > 0 && r.Height > 0 && box.Contains(r)), Is.True, $"{direction} {w}×{h}");
    }
  }

  [Test]
  public void A_drop_down_buttons_arrow_comes_to_a_point_inside_the_control() {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 300, 100) };
    var button = new DropDownButton { Bounds = new(0, 0, 180, 30), Text = "Export" };
    form.Controls.Add(button);
    Application.Run(form, backend);

    var g = ((HeadlessCanvasPeer)button.Peer!).RaisePaint();
    var arrowZone = new Rectangle(180 - 12, 0, 12, 30);
    var rows = g.Operations
        .Where(o => o.StartsWith("fill ", StringComparison.Ordinal))
        .Select(o => o.Split(' ')[2].Split(',').Select(int.Parse).ToArray())
        .Select(v => new Rectangle(v[0], v[1], v[2], v[3]))
        .Where(r => r.Height == 1 && arrowZone.Contains(r))
        .ToList();

    Assert.Multiple(() => {
      Assert.That(rows, Has.Count.GreaterThanOrEqualTo(3));
      Assert.That(rows[^1].Width, Is.LessThan(rows[0].Width), "it narrows to a tip");
      Assert.That(rows.All(r => r.Right <= 180 - 2), Is.True, "clear of the button's frame");
    });
  }
}
