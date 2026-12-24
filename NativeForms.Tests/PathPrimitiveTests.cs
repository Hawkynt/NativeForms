using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The default interface members behind <see cref="IGraphics.DrawPolyline"/>,
/// <see cref="IGraphics.DrawPolygon"/>, <see cref="IGraphics.FillPolygon"/>,
/// <see cref="IGraphics.DrawBezier"/> and dashed lines: what a surface without native paths (a
/// third-party <see cref="IGraphics"/>) draws them as, composed from lines and rectangles.
/// </summary>
[TestFixture]
internal sealed class PathPrimitiveTests {
  private static readonly Color _Ink = Color.FromArgb(255, 10, 20, 30);

  /// <summary>Implements only the abstract members, so every path call runs the defaults.</summary>
  private sealed class PrimitiveGraphics : IGraphics {
    public List<(Point From, Point To, int Thickness)> Lines { get; } = [];
    public List<Rectangle> Fills { get; } = [];

    public void FillRectangle(Color color, Rectangle bounds) => this.Fills.Add(bounds);
    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillEllipse(Color color, Rectangle bounds) { }
    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) { }
    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) { }
    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) { }
    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => this.Lines.Add((new(x1, y1), new(x2, y2), thickness));
    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) { }
    public Size MeasureText(string text, Font font) => Size.Empty;
    public void DrawImage(IImage image, Rectangle bounds) { }
    public void PushClip(Rectangle bounds) { }
    public void PopClip() { }

    /// <summary>Every pixel the fills cover, each once.</summary>
    public HashSet<Point> Covered() {
      var pixels = new HashSet<Point>();
      foreach (var fill in this.Fills)
        for (var y = fill.Top; y < fill.Bottom; ++y)
          for (var x = fill.Left; x < fill.Right; ++x)
            Assert.That(pixels.Add(new(x, y)), Is.True, $"pixel {x},{y} filled twice");

      return pixels;
    }
  }

  private static (PrimitiveGraphics Recorder, IGraphics Graphics) Surface() {
    var recorder = new PrimitiveGraphics();
    return (recorder, recorder);
  }

  // ---- polylines and polygons -------------------------------------------------------------------

  [Test]
  public void Given_a_solid_polyline_then_each_segment_is_one_line() {
    var (recorder, g) = Surface();

    g.DrawPolyline(_Ink, [new(0, 0), new(10, 0), new(10, 10)], 2);

    Assert.That(recorder.Lines, Is.EqualTo(new[] { (new Point(0, 0), new Point(10, 0), 2), (new Point(10, 0), new Point(10, 10), 2) }));
  }

  [Test]
  public void Given_a_polygon_then_the_last_point_joins_back_to_the_first() {
    var (recorder, g) = Surface();

    g.DrawPolygon(_Ink, [new(0, 0), new(10, 0), new(10, 10)]);

    Assert.That(recorder.Lines.Select(l => (l.From, l.To)), Is.EqualTo(new[] {
      (new Point(0, 0), new Point(10, 0)),
      (new Point(10, 0), new Point(10, 10)),
      (new Point(10, 10), new Point(0, 0)),
    }));
  }

  [TestCase(0)]
  [TestCase(1)]
  public void Given_fewer_than_two_points_then_nothing_is_stroked(int count) {
    var (recorder, g) = Surface();
    ReadOnlySpan<Point> points = [new(1, 1), new(5, 5)];

    g.DrawPolyline(_Ink, points[..count]);
    g.DrawPolygon(_Ink, points[..count]);

    Assert.That(recorder.Lines, Is.Empty);
  }

  [TestCase(0)]
  [TestCase(-1)]
  public void Given_no_thickness_then_nothing_is_stroked(int thickness) {
    var (recorder, g) = Surface();

    g.DrawPolyline(_Ink, [new(0, 0), new(10, 0)], thickness, DashStyle.Dash);
    g.DrawBezier(_Ink, new(0, 0), new(5, 5), new(10, 5), new(15, 0), thickness);

    Assert.That(recorder.Lines, Is.Empty);
  }

  // ---- dashes -----------------------------------------------------------------------------------

  [Test]
  public void Given_a_solid_dash_style_then_DrawLine_is_the_plain_line() {
    var (recorder, g) = Surface();

    g.DrawLine(_Ink, 1, 2, 30, 2, 1, DashStyle.Solid);

    Assert.That(recorder.Lines, Is.EqualTo(new[] { (new Point(1, 2), new Point(30, 2), 1) }));
  }

  [Test]
  public void Given_an_undefined_dash_style_then_the_line_is_solid() {
    var (recorder, g) = Surface();

    g.DrawPolyline(_Ink, [new(0, 0), new(20, 0)], 1, (DashStyle)42);

    Assert.That(recorder.Lines, Has.Count.EqualTo(1));
  }

  [Test]
  public void A_dashed_line_is_three_on_one_off_from_its_start() {
    var (recorder, g) = Surface();

    g.DrawLine(_Ink, 0, 5, 16, 5, 1, DashStyle.Dash);

    Assert.That(recorder.Lines.Select(l => (l.From.X, l.To.X)), Is.EqualTo(new[] { (0, 3), (4, 7), (8, 11), (12, 15) }));
  }

  [Test]
  public void A_dotted_line_alternates_single_pixels() {
    var (recorder, g) = Surface();

    g.DrawLine(_Ink, 0, 0, 0, 6, 1, DashStyle.Dot);

    Assert.That(recorder.Lines.Select(l => (l.From.Y, l.To.Y)), Is.EqualTo(new[] { (0, 1), (2, 3), (4, 5) }));
  }

  [Test]
  public void The_dash_pattern_scales_with_the_thickness() {
    var (recorder, g) = Surface();

    g.DrawLine(_Ink, 0, 0, 16, 0, 2, DashStyle.Dot);

    Assert.That(recorder.Lines.Select(l => (l.From.X, l.To.X, l.Thickness)), Is.EqualTo(new[] { (0, 2, 2), (4, 6, 2), (8, 10, 2), (12, 14, 2) }));
  }

  [Test]
  public void A_dash_dot_dot_line_repeats_its_whole_pattern() {
    var (recorder, g) = Surface();

    g.DrawLine(_Ink, 0, 0, 16, 0, 1, DashStyle.DashDotDot);

    // 3 on, 1 off, 1 on, 1 off, 1 on, 1 off (8 px), then again.
    Assert.That(recorder.Lines.Select(l => (l.From.X, l.To.X)), Is.EqualTo(new[] { (0, 3), (4, 5), (6, 7), (8, 11), (12, 13), (14, 15) }));
  }

  [Test]
  public void The_dash_phase_carries_on_around_a_corner() {
    var (recorder, g) = Surface();

    // Two pixels across, then down: the first dash is 3 long, so it spills one pixel round the corner
    // and the next segment starts mid-pattern instead of with a fresh dash.
    g.DrawPolyline(_Ink, [new(0, 0), new(2, 0), new(2, 9)], 1, DashStyle.Dash);

    Assert.That(recorder.Lines.Select(l => (l.From, l.To)), Is.EqualTo(new[] {
      (new Point(0, 0), new Point(2, 0)),
      (new Point(2, 0), new Point(2, 1)),
      (new Point(2, 2), new Point(2, 5)),
      (new Point(2, 6), new Point(2, 9)),
    }));
  }

  [Test]
  public void A_zero_length_segment_neither_draws_nor_disturbs_the_phase() {
    var (recorder, g) = Surface();

    g.DrawPolyline(_Ink, [new(0, 0), new(2, 0), new(2, 0), new(8, 0)], 1, DashStyle.Dash);

    Assert.That(recorder.Lines.Select(l => (l.From.X, l.To.X)), Is.EqualTo(new[] { (0, 2), (2, 3), (4, 7) }));
  }

  // ---- polygon fill -----------------------------------------------------------------------------

  [Test]
  public void A_polygon_on_the_corners_of_a_rectangle_fills_exactly_that_rectangle() {
    var (recorder, g) = Surface();

    g.FillPolygon(_Ink, [new(2, 3), new(12, 3), new(12, 8), new(2, 8)]);

    Assert.That(recorder.Fills, Is.EqualTo(new[] { new Rectangle(2, 3, 10, 5) }), "one merged rectangle");
  }

  [Test]
  public void The_winding_direction_of_the_points_does_not_matter() {
    var (clockwise, g1) = Surface();
    var (counter, g2) = Surface();

    g1.FillPolygon(_Ink, [new(0, 0), new(10, 0), new(5, 10)]);
    g2.FillPolygon(_Ink, [new(5, 10), new(10, 0), new(0, 0)]);

    Assert.That(clockwise.Covered(), Is.EquivalentTo(counter.Covered()));
  }

  [Test]
  public void A_triangle_covers_the_pixels_whose_centres_are_inside_it() {
    var (recorder, g) = Surface();

    g.FillPolygon(_Ink, [new(0, 0), new(8, 0), new(0, 8)]);

    var covered = recorder.Covered();
    Assert.Multiple(() => {
      for (var y = -1; y < 10; ++y)
        for (var x = -1; x < 10; ++x) {
          var inside = x >= 0 && y >= 0 && (x + 0.5) + (y + 0.5) < 8;
          Assert.That(covered.Contains(new(x, y)), Is.EqualTo(inside), $"pixel {x},{y}");
        }
    });
  }

  [Test]
  public void A_self_intersecting_star_is_filled_solid_by_the_nonzero_rule() {
    var (recorder, g) = Surface();

    // A five-pointed star drawn in one stroke: its pentagon core has winding number 2.
    g.FillPolygon(_Ink, [new(50, 0), new(79, 90), new(2, 35), new(98, 35), new(21, 90)]);

    Assert.That(recorder.Covered(), Does.Contain(new Point(50, 50)), "the core is filled");
  }

  [Test]
  public void A_concave_polygon_leaves_its_notch_empty() {
    var (recorder, g) = Surface();

    // A U shape: the notch between the arms stays unfilled.
    g.FillPolygon(_Ink, [new(0, 0), new(3, 0), new(3, 6), new(7, 6), new(7, 0), new(10, 0), new(10, 10), new(0, 10)]);

    var covered = recorder.Covered();
    Assert.Multiple(() => {
      Assert.That(covered, Does.Contain(new Point(1, 1)));
      Assert.That(covered, Does.Contain(new Point(8, 1)));
      Assert.That(covered, Does.Not.Contain(new Point(5, 2)), "the notch");
      Assert.That(covered, Does.Contain(new Point(5, 8)));
      Assert.That(covered, Has.Count.EqualTo(100 - (4 * 6)));
    });
  }

  [Test]
  public void Given_fewer_than_three_points_or_no_area_then_nothing_is_filled() {
    var (recorder, g) = Surface();

    g.FillPolygon(_Ink, []);
    g.FillPolygon(_Ink, [new(0, 0), new(10, 10)]);
    g.FillPolygon(_Ink, [new(0, 0), new(5, 5), new(10, 10)]);
    g.FillPolygon(_Ink, [new(0, 4), new(5, 4), new(10, 4)]);

    Assert.That(recorder.Fills, Is.Empty);
  }

  [Test]
  public void A_transparent_polygon_fill_paints_nothing() {
    var (recorder, g) = Surface();

    g.FillPolygon(Color.FromArgb(0, 255, 0, 0), [new(0, 0), new(10, 0), new(0, 10)]);

    Assert.That(recorder.Fills, Is.Empty);
  }

  [Test]
  public void A_polygon_with_more_edges_than_the_stack_buffer_still_fills() {
    var (recorder, g) = Surface();
    var circle = new Point[200];
    for (var i = 0; i < circle.Length; ++i) {
      var angle = 2 * Math.PI * i / circle.Length;
      circle[i] = new((int)Math.Round(50 + (40 * Math.Cos(angle))), (int)Math.Round(50 + (40 * Math.Sin(angle))));
    }

    g.FillPolygon(_Ink, circle);

    var covered = recorder.Covered();
    Assert.Multiple(() => {
      Assert.That(covered, Does.Contain(new Point(50, 50)));
      Assert.That(covered, Does.Not.Contain(new Point(12, 12)));
      Assert.That(covered.Count, Is.InRange((int)(Math.PI * 39 * 39), (int)(Math.PI * 41 * 41)));
    });
  }

  // ---- paths of several figures (#470) ----------------------------------------------------------

  [Test]
  public void A_path_with_a_hole_leaves_the_hole_empty_by_the_alternate_rule() {
    var (recorder, g) = Surface();

    // Two squares wound the same way: alternate (even-odd) leaves the inner one open, as GDI+ does.
    g.FillPath(_Ink, [new(0, 0), new(10, 0), new(10, 10), new(0, 10), new(3, 3), new(7, 3), new(7, 7), new(3, 7)], [4, 4]);

    var covered = recorder.Covered();
    Assert.Multiple(() => {
      Assert.That(covered, Does.Contain(new Point(1, 1)));
      Assert.That(covered, Does.Not.Contain(new Point(5, 5)), "the hole");
      Assert.That(covered, Has.Count.EqualTo(100 - 16));
    });
  }

  [Test]
  public void A_path_filled_by_the_winding_rule_fills_a_same_way_inner_figure() {
    var (recorder, g) = Surface();

    g.FillPath(_Ink, [new(0, 0), new(10, 0), new(10, 10), new(0, 10), new(3, 3), new(7, 3), new(7, 7), new(3, 7)], [4, 4], FillMode.Winding);

    Assert.That(recorder.Covered(), Has.Count.EqualTo(100));
  }

  [Test]
  public void Separate_figures_of_a_path_are_each_filled_and_a_short_figure_is_skipped() {
    var (recorder, g) = Surface();

    g.FillPath(_Ink, [new(0, 0), new(4, 0), new(4, 4), new(0, 4), new(20, 20), new(30, 30), new(10, 0), new(14, 0), new(14, 4), new(10, 4)], [4, 2, 4]);

    var covered = recorder.Covered();
    Assert.Multiple(() => {
      Assert.That(covered, Has.Count.EqualTo(32));
      Assert.That(covered, Does.Contain(new Point(12, 2)));
    });
  }

  [Test]
  public void Figure_lengths_beyond_the_points_fill_only_the_points_there_are() {
    var (recorder, g) = Surface();

    g.FillPath(_Ink, [new(0, 0), new(4, 0), new(4, 4), new(0, 4)], [4, 9]);

    Assert.That(recorder.Covered(), Has.Count.EqualTo(16));
  }

  // ---- Bezier -----------------------------------------------------------------------------------

  [Test]
  public void A_curve_starts_and_ends_exactly_at_its_end_points() {
    var (recorder, g) = Surface();

    g.DrawBezier(_Ink, new(0, 0), new(0, 40), new(40, 40), new(40, 0), 3);

    Assert.Multiple(() => {
      Assert.That(recorder.Lines[0].From, Is.EqualTo(new Point(0, 0)));
      Assert.That(recorder.Lines[^1].To, Is.EqualTo(new Point(40, 0)));
      Assert.That(recorder.Lines.All(l => l.Thickness == 3));
      for (var i = 1; i < recorder.Lines.Count; ++i)
        Assert.That(recorder.Lines[i].From, Is.EqualTo(recorder.Lines[i - 1].To), "the chords are joined");
    });
  }

  [Test]
  public void A_curve_passes_through_its_midpoint_and_has_short_chords() {
    var (recorder, g) = Surface();

    g.DrawBezier(_Ink, new(0, 0), new(0, 40), new(40, 40), new(40, 0));

    Assert.Multiple(() => {
      // B(0.5) = (0 + 3*0 + 3*40 + 40) / 8, (0 + 3*40 + 3*40 + 0) / 8 = (20, 30).
      Assert.That(recorder.Lines.Any(l => l.To == new Point(20, 30)), "the midpoint is a vertex");
      Assert.That(recorder.Lines.Count, Is.GreaterThan(10));
      Assert.That(recorder.Lines.All(l => Math.Abs(l.To.X - l.From.X) <= 3 && Math.Abs(l.To.Y - l.From.Y) <= 3), "smooth");
    });
  }

  [Test]
  public void A_degenerate_curve_is_a_single_point_and_draws_no_chord_of_length() {
    var (recorder, g) = Surface();

    g.DrawBezier(_Ink, new(5, 5), new(5, 5), new(5, 5), new(5, 5));

    Assert.That(recorder.Lines.All(l => l.From == l.To), Is.True);
  }

  [Test]
  public void A_dashed_curve_is_broken_into_dashes() {
    var (solid, g1) = Surface();
    var (dashed, g2) = Surface();

    g1.DrawBezier(_Ink, new(0, 0), new(0, 40), new(40, 40), new(40, 0));
    g2.DrawBezier(_Ink, new(0, 0), new(0, 40), new(40, 40), new(40, 0), 1, DashStyle.Dash);

    var gaps = 0;
    for (var i = 1; i < dashed.Lines.Count; ++i)
      if (dashed.Lines[i].From != dashed.Lines[i - 1].To)
        ++gaps;

    Assert.That(gaps, Is.GreaterThan(10), "the pattern runs along the curve");
  }

  // ---- the headless recorder --------------------------------------------------------------------

  [Test]
  public void The_recording_surface_logs_paths_as_one_operation_each() {
    var recorder = new RecordingGraphics();
    IGraphics g = recorder;

    g.DrawPolyline(_Ink, [new(0, 0), new(4, 0), new(4, 4)], 2, DashStyle.Dot);
    g.DrawPolygon(_Ink, [new(0, 0), new(4, 0), new(4, 4)]);
    g.FillPolygon(_Ink, [new(0, 0), new(4, 0), new(4, 4)]);
    g.FillPath(_Ink, [new(0, 0), new(4, 0), new(4, 4), new(5, 5), new(6, 5), new(6, 6)], [3, 3]);
    g.DrawBezier(_Ink, new(0, 0), new(1, 5), new(3, 5), new(4, 0));
    g.DrawLine(_Ink, 0, 0, 9, 0, 1, DashStyle.Dash);
    g.DrawLine(_Ink, 0, 0, 9, 0, 1, DashStyle.Solid);

    Assert.That(recorder.Operations, Is.EqualTo(new[] {
      "polyline #FF0A141E 0,0 4,0 4,4 t2 Dot",
      "polygon #FF0A141E 0,0 4,0 4,4 t1",
      "fillpolygon #FF0A141E 0,0 4,0 4,4",
      "fillpath #FF0A141E 0,0 4,0 4,4 | 5,5 6,5 6,6 Alternate",
      "bezier #FF0A141E 0,0 1,5 3,5 4,0 t1",
      "line #FF0A141E 0,0 9,0 t1 Dash",
      "line #FF0A141E 0,0-9,0",
    }));
  }

  // ---- allocation -------------------------------------------------------------------------------

  [Test]
  public void The_default_paths_allocate_nothing_once_warm() {
    IGraphics g = new NullGraphics();
    ReadOnlySpan<Point> star = [new(50, 0), new(79, 90), new(2, 35), new(98, 35), new(21, 90)];

    void Paint(ReadOnlySpan<Point> points) {
      g.FillPolygon(_Ink, points);
      g.FillPath(_Ink, points, [3, 2], FillMode.Alternate);
      g.DrawPolygon(_Ink, points, 1, DashStyle.DashDot);
      g.DrawBezier(_Ink, new(0, 0), new(0, 40), new(40, 40), new(40, 0), 2, DashStyle.Dot);
      g.DrawLine(_Ink, 0, 0, 30, 30, 1, DashStyle.Dash);
    }

    Paint(star);
    var before = GC.GetAllocatedBytesForCurrentThread();
    Paint(star);
    var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

    Assert.That(allocated, Is.Zero);
  }
}
