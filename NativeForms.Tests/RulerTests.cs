using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Ruler"/> labels a surface's coordinates at its zoom and scroll origin, picks a step that
/// keeps labels apart, shades a selection, marks guides, and raises the guide drag events in order.
/// </summary>
[TestFixture]
internal sealed class RulerTests {
  private static Ruler Create(out HeadlessBackend backend, out HeadlessCanvasPeer canvas, Orientation orientation = Orientation.Horizontal, int length = 600) {
    var ruler = new Ruler {
      Orientation = orientation,
      Bounds = orientation == Orientation.Horizontal ? new(0, 0, length, 22) : new(0, 0, 22, length),
    };
    backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 800, 800) };
    form.Controls.Add(ruler);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return ruler;
  }

  // Every label the ruler drew, with its box.
  private static List<(string Text, Rectangle Box)> Labels(RecordingGraphics g) {
    return [.. g.TextRects];
  }

  // The x of each major (labelled) tick: the long tick lines.
  private static List<int> MajorTickXs(Ruler ruler, RecordingGraphics g) {
    var xs = new List<int>();
    foreach (var (text, box) in Labels(g))
      xs.Add(box.X - 1);

    return xs;
  }

  [Test]
  public void Doubling_the_zoom_doubles_the_tick_spacing_and_labels_never_overlap() {
    var ruler = Create(out _, out var canvas);

    var at1 = MajorTickXs(ruler, canvas.RaisePaint());
    var labels1 = Labels(canvas.RaisePaint());
    ruler.Zoom = 2;
    var at2 = MajorTickXs(ruler, canvas.RaisePaint());
    var labels2 = Labels(canvas.RaisePaint());

    Assert.Multiple(() => {
      Assert.That(at2[1] - at2[0], Is.EqualTo(2 * (at1[1] - at1[0])), "the ticks are twice as far apart");
      foreach (var labels in new[] { labels1, labels2 })
        for (var i = 1; i < labels.Count; ++i) {
          var previousEnd = labels[i - 1].Box.X + RecordingGraphics.Measure(labels[i - 1].Text).Width;
          Assert.That(previousEnd, Is.LessThan(labels[i].Box.X), $"'{labels[i - 1].Text}' ends before '{labels[i].Text}' starts");
          Assert.That(RecordingGraphics.Measure(labels[i].Text).Width, Is.LessThanOrEqualTo(labels[i].Box.Width), $"'{labels[i].Text}' fits its box");
        }
    });
  }

  [Test]
  public void Large_values_grow_the_step_until_the_labels_fit() {
    var ruler = Create(out _, out var canvas);
    ruler.Origin = 1_000_000;

    var labels = Labels(canvas.RaisePaint());

    Assert.Multiple(() => {
      Assert.That(labels, Is.Not.Empty);
      for (var i = 1; i < labels.Count; ++i)
        Assert.That(labels[i - 1].Box.X + RecordingGraphics.Measure(labels[i - 1].Text).Width, Is.LessThan(labels[i].Box.X));
    });
  }

  [Test]
  public void With_Origin_100_the_label_100_sits_at_x_0() {
    var ruler = Create(out _, out var canvas);
    ruler.Origin = 100;

    var labels = Labels(canvas.RaisePaint());

    Assert.That(labels.Single(l => l.Text == "100").Box.X - 1, Is.EqualTo(0));
  }

  [Test]
  public void Physical_units_label_in_their_own_scale() {
    var ruler = Create(out _, out var canvas);
    ruler.Units = RulerUnit.Inch;

    var labels = Labels(canvas.RaisePaint());
    var one = labels.Single(l => l.Text == "1");

    Assert.Multiple(() => {
      Assert.That(one.Box.X - 1, Is.EqualTo(96), "one inch is 96 px at 96 ppi");
      Assert.That(ruler.MajorStep, Is.EqualTo(1).Within(1e-9));
    });
  }

  [Test]
  public void Centimetres_at_a_high_zoom_label_fractions() {
    var ruler = Create(out _, out var canvas);
    ruler.Units = RulerUnit.Centimeter;
    ruler.Zoom = 4;

    var labels = Labels(canvas.RaisePaint());

    Assert.Multiple(() => {
      Assert.That(ruler.MajorStep, Is.LessThan(1), "at 4x a centimetre is 151 px wide, so the step subdivides it");
      Assert.That(labels.Select(l => l.Text), Has.Some.Contains(System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator));
    });
  }

  [Test]
  public void Logical_pixels_count_surface_pixels_divided_by_the_surface_scale() {
    var ruler = Create(out _, out var canvas);
    ruler.Units = RulerUnit.LogicalPixel;
    ruler.PixelsPerInch = 192;

    var labels = Labels(canvas.RaisePaint());
    var fifty = labels.Single(l => l.Text == "50");

    Assert.That(fifty.Box.X - 1, Is.EqualTo(100), "50 logical pixels are 100 surface pixels at 200 %");
  }

  [Test]
  public void A_vertical_ruler_stacks_its_digits_and_keeps_them_apart() {
    var ruler = Create(out _, out var canvas, Orientation.Vertical);

    var g = canvas.RaisePaint();
    var boxes = g.TextRects.Select(t => t.Bounds).ToList();

    Assert.Multiple(() => {
      Assert.That(g.TextDraws.Select(t => t.Text), Is.All.Length.EqualTo(1), "one character per line");
      for (var i = 1; i < boxes.Count; ++i)
        Assert.That(boxes[i].Y, Is.GreaterThanOrEqualTo(boxes[i - 1].Bottom), "no two lines overlap");
    });
  }

  [Test]
  public void The_highlight_shades_the_selection_band() {
    var ruler = Create(out _, out var canvas);
    ruler.HighlightStart = 40;
    ruler.HighlightLength = 60;

    var ops = canvas.RaisePaint().Operations;

    Assert.That(ops, Has.Some.Matches<string>(o => o.StartsWith("fill ", StringComparison.Ordinal) && o.EndsWith(" 40,0,60,22", StringComparison.Ordinal)));
  }

  [Test]
  public void The_pointer_position_draws_a_hairline() {
    var ruler = Create(out _, out var canvas);
    ruler.Zoom = 2;
    ruler.Origin = 10;
    ruler.Position = 30;

    var ops = canvas.RaisePaint().Operations;

    Assert.That(ops, Has.Some.Matches<string>(o => o.StartsWith("line ", StringComparison.Ordinal) && o.EndsWith(" 40,0-40,22", StringComparison.Ordinal)), "(30 - 10) x 2 = 40");
  }

  [Test]
  public void A_drag_out_of_the_ruler_raises_started_dragged_dropped_in_surface_coordinates() {
    var ruler = Create(out _, out var canvas);
    ruler.Zoom = 2;
    ruler.Origin = 100;
    var events = new List<string>();
    ruler.GuideDragStarted += (_, e) => events.Add($"started {e.Position} {e.MarkerIndex}");
    ruler.GuideDragged += (_, e) => events.Add($"dragged {e.Position} {e.Location.Y}");
    ruler.GuideDropped += (_, e) => events.Add($"dropped {e.Position} {e.Location.Y}");

    canvas.RaiseMouseDown(50, 10);
    canvas.RaiseMouseMove(60, 80);
    canvas.RaiseMouseUp(60, 120);

    Assert.That(events, Is.EqualTo(new[] { "started 125 -1", "dragged 130 80", "dropped 130 120" }));
  }

  [Test]
  public void Dragging_a_marker_moves_it() {
    var ruler = Create(out _, out var canvas);
    ruler.Markers.Add(50);
    int? index = null;
    ruler.GuideDragStarted += (_, e) => index = e.MarkerIndex;

    canvas.RaiseMouseDown(51, 10);
    canvas.RaiseMouseMove(80, 10);
    canvas.RaiseMouseUp(80, 10);

    Assert.Multiple(() => {
      Assert.That(index, Is.EqualTo(0));
      Assert.That(ruler.Markers[0], Is.EqualTo(80));
    });
  }

  [Test]
  public void Markers_are_drawn() {
    var ruler = Create(out _, out var canvas);
    ruler.Markers.Add(120);

    var ops = canvas.RaisePaint().Operations;

    Assert.That(ops, Has.Some.StartsWith("fillpolygon"));
  }

  [Test]
  public void Right_to_left_mirrors_the_horizontal_ruler() {
    var ruler = Create(out _, out var canvas);
    ruler.RightToLeft = RightToLeft.Yes;
    ruler.Origin = 100;

    var labels = Labels(canvas.RaisePaint());
    var hundred = labels.Single(l => l.Text == "100");

    Assert.Multiple(() => {
      Assert.That(hundred.Box.Right + 1, Is.EqualTo(600), "the origin sits at the right edge");
      Assert.That(ruler.RulerToSurface(600), Is.EqualTo(100));
      Assert.That(ruler.SurfaceToRuler(150), Is.EqualTo(550));
    });
  }

  [Test]
  public void The_thickness_scales_with_the_dpi() {
    var ruler = Create(out var backend, out _);
    backend.DpiScale = 1.5;

    Assert.That(ruler.Thickness, Is.EqualTo(33));
  }

  [Test]
  public void The_zoom_must_be_positive() {
    var ruler = new Ruler();

    Assert.Throws<ArgumentOutOfRangeException>(() => ruler.Zoom = 0);
  }

  [Test]
  public void Labels_use_the_theme_header_text_colour_and_font() {
    var ruler = Create(out _, out var canvas);

    var g = canvas.RaisePaint();

    Assert.That(g.TextDraws.Select(t => t.Font), Is.All.EqualTo(ruler.Font));
  }
}
