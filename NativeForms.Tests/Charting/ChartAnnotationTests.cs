using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Annotations over a chart: where they stand, what they draw, and what the user can do with them, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartAnnotationTests {
  private Chart _chart = null!;
  private HeadlessCanvasPeer _peer = null!;

  [SetUp]
  public void SetUp() {
    _chart = new Chart { Bounds = new(0, 0, 1000, 500), ShowLegend = false, ChartType = ChartType.Column };
    _chart.ChartAreas.Add("Main");
    var series = _chart.Series.Add("Sales");
    foreach (var y in (double[])[3, 8, 5, 6])
      series.Points.AddY(y);
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1100, 800) };
    form.Controls.Add(_chart);
    Application.Run(form, backend);
    _peer = backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  private T Add<T>(T annotation) where T : ChartAnnotation {
    _chart.Annotations.Add(annotation);
    _chart.UpdateLayout();
    return annotation;
  }

  private Point TopOf(int point) {
    var geometry = _chart.Series[0].Geometry;
    var bar = geometry.Hits[Array.IndexOf(geometry.HitPoints, point)];
    return new(bar.X + bar.Width / 2, bar.Y);
  }

  private void Drag(Point from, Point to) {
    _peer.RaiseMouseDown(from.X, from.Y);
    _peer.RaiseMouseMove(to.X, to.Y);
    _peer.RaiseMouseUp(to.X, to.Y);
  }

  [Test]
  public void Without_axes_a_place_is_percent_of_the_chart() {
    var text = this.Add(new TextAnnotation { Text = "Peak", X = 20, Y = 10, Width = 30, Height = 20 });
    Assert.That(text.Box, Is.EqualTo(new Rectangle(200, 50, 300, 100)));
    Assert.That(_peer.RaisePaint().Operations, Has.Some.Contains("\"Peak\""));
  }

  [Test]
  public void Without_a_size_it_fits_its_text_and_grows_with_it() {
    var text = this.Add(new TextAnnotation { Text = "Peak", X = 20, Y = 10 });
    var narrow = text.Box;
    text.Text = "Peak of the year\\nand more";
    _chart.UpdateLayout();
    Assert.Multiple(() => {
      Assert.That(narrow.Width, Is.GreaterThan(_chart.Measure("Peak", _chart.Font).Width));
      Assert.That(text.Box.Width, Is.GreaterThan(narrow.Width));
      Assert.That(text.Box.Height, Is.GreaterThan(narrow.Height * 3 / 2));
      Assert.That(_peer.RaisePaint().Operations.Count(o => o.Contains("\"Peak of the year\"") || o.Contains("\"and more\"")), Is.EqualTo(2));
    });
  }

  [Test]
  public void Attached_to_a_point_it_stands_above_its_bar() {
    var text = this.Add(new RectangleAnnotation { Text = "Best", AnchorDataPoint = _chart.Series[0].Points[0] });
    var top = this.TopOf(0);
    Assert.Multiple(() => {
      Assert.That(text.Box.Bottom, Is.EqualTo(top.Y).Within(1));
      Assert.That(text.Box.X + text.Box.Width / 2, Is.EqualTo(top.X).Within(1));
      Assert.That(text.AnchorDataPointName, Is.EqualTo(@"Sales\r0"));
    });
  }

  [Test]
  public void A_point_can_be_named_before_it_exists() {
    var text = new RectangleAnnotation { Text = "Late", AnchorDataPointName = @"Later\r0" };
    this.Add(text);
    Assert.That(text.IsPlaced, Is.False);
    _chart.Series.Add("Later").Points.AddY(4);
    _chart.UpdateLayout();
    Assert.Multiple(() => {
      Assert.That(text.IsPlaced, Is.True);
      Assert.That(text.AnchorDataPoint, Is.SameAs(_chart.Series["Later"].Points[0]));
    });
  }

  [Test]
  public void With_axes_a_place_and_a_size_are_their_values() {
    var line = this.Add(new HorizontalLineAnnotation { AxisX = _chart.XAxis, AxisY = _chart.YAxis, IsSizeAlwaysRelative = false, X = 1, Y = 6, Width = 2 });
    Assert.Multiple(() => {
      Assert.That(line.Place.X, Is.EqualTo(_chart.XAxis.ValueToPixelPosition(1)).Within(1));
      Assert.That(line.Place.Right, Is.EqualTo(_chart.XAxis.ValueToPixelPosition(3)).Within(1));
      Assert.That(line.Place.Y, Is.EqualTo(_chart.YAxis.ValueToPixelPosition(6)).Within(1));
      Assert.That((line.AxisXName, line.AxisYName), Is.EqualTo((@"Main\rX", @"Main\rY")));
    });
  }

  [Test]
  public void Two_points_stretch_it_from_one_to_the_other() {
    var line = new LineAnnotation { LineColor = Color.Red };
    this.Add(line);
    line.SetAnchor(_chart.Series[0].Points[0], _chart.Series[0].Points[2]);
    _chart.UpdateLayout();
    Assert.Multiple(() => {
      Assert.That(Point.Round(line.Place.Location), Is.EqualTo(this.TopOf(0)));
      Assert.That(Point.Round(new PointF(line.Place.Right, line.Place.Bottom)), Is.EqualTo(this.TopOf(2)));
    });
  }

  [Test]
  public void An_infinite_line_runs_across_the_chart() {
    this.Add(new VerticalLineAnnotation { X = 40, Y = 0, Height = 10, IsInfinite = true, LineColor = Color.Red });
    var line = _chart.Annotations[0];
    Assert.Multiple(() => {
      Assert.That(line.Covers(new(400, 1)), Is.True);
      Assert.That(line.Covers(new(400, 499)), Is.True);
      Assert.That(line.Covers(new(410, 250)), Is.False);
    });
  }

  [Test]
  public void An_infinite_level_line_needs_only_its_value() {
    var line = this.Add(new HorizontalLineAnnotation { AxisY = _chart.YAxis, Y = 6, IsInfinite = true });
    var y = (int)_chart.YAxis.ValueToPixelPosition(6);
    Assert.That((line.Covers(new(1, y)), line.Covers(new(999, y)), line.Covers(new(500, y + 20))), Is.EqualTo((true, true, false)));
  }

  [Test]
  public void Places_in_a_group_are_percent_of_the_group() {
    var group = new ChartAnnotationGroup { X = 20, Y = 20, Width = 30, Height = 20 };
    var star = new PolygonAnnotation { X = 0, Y = 0, Width = 100, Height = 100, BackColor = Color.Yellow };
    star.SetPath([new(0, 0), new(100, 0), new(50, 100)], [0, 1, 129]);
    var text = new TextAnnotation { Name = "Inner", Text = "New", X = 50, Y = 50, Width = 50, Height = 50 };
    group.Annotations.Add(star);
    group.Annotations.Add(text);
    this.Add(group);
    Assert.Multiple(() => {
      Assert.That(text.Box, Is.EqualTo(new Rectangle(350, 150, 150, 50)));
      Assert.That(text.AnnotationGroup, Is.SameAs(group));
      Assert.That(group.Annotations["Inner"], Is.SameAs(text));
      Assert.That(group.Covers(new(350, 120)), Is.True, "in the triangle");
      Assert.That(group.Covers(new(205, 195)), Is.False, "beside the triangle and the text");
    });
  }

  // #1098: what GraphicsPath.AddLine and AddPolygon of an imported annotation become.
  [Test]
  public void Given_ALine_When_PathsAreAdded_Then_OnlyAnOpenFigureIsJoined() {
    var line = new PolylineAnnotation();
    line.AddPath([new(0, 0), new(10, 0)], [0, 1], true);
    line.AddPath([new(20, 5), new(30, 5)], [0, 1], true);
    line.AddPath([new(50, 50), new(60, 50), new(55, 60)], [0, 1, 129]);
    line.AddPath([new(70, 70), new(80, 70)], [0, 1], true);
    Assert.That(line.PathPoints.Select(static p => (int)p.PointType), Is.EqualTo(new[] { 0, 1, 1, 1, 0, 1, 129, 0, 1 }));
  }

  [Test]
  public void Every_callout_reaches_its_anchor([Values] ChartCalloutStyle style) {
    var callout = this.Add(new CalloutAnnotation { Text = "Look here", CalloutStyle = style, BackColor = Color.Yellow, LineColor = Color.Red, X = 60, Y = 20, AnchorX = 40, AnchorY = 70 });
    var operations = _peer.RaisePaint().Operations;
    Assert.Multiple(() => {
      Assert.That(operations, Has.Some.Contains("\"Look here\""));
      Assert.That(callout.Covers(new(callout.Box.X + 5, callout.Box.Y + callout.Box.Height / 2)), Is.True);
      Assert.That(NearAnchor(callout), Is.True, "a tip, a line or a bubble at the anchor");
      Assert.That(callout.Covers(new(100, 100)), Is.False);
    });

    static bool NearAnchor(CalloutAnnotation callout) {
      for (var dy = -15; dy <= 15; ++dy)
        for (var dx = -15; dx <= 15; ++dx)
          if (callout.Covers(new((int)callout.AnchorAt.X + dx, (int)callout.AnchorAt.Y + dy)))
            return true;
      return false;
    }
  }

  [Test]
  public void An_arrow_has_its_head_at_its_place([Values] ChartArrowAnnotationStyle style) {
    var arrow = this.Add(new ArrowAnnotation { ArrowStyle = style, ArrowSize = 10, X = 50, Y = 50, Width = -20, Height = 0, BackColor = Color.Blue });
    Assert.Multiple(() => {
      Assert.That(arrow.Covers(new(400, 250)), Is.True, "the shaft");
      Assert.That(arrow.Covers(new(480, 266)), Is.True, "the head is wider than the shaft");
      Assert.That(arrow.Covers(new(400, 266)), Is.False);
      Assert.That(arrow.Covers(new(520, 250)), Is.False);
    });
  }

  [Test]
  public void A_clipped_one_ends_at_the_plot() {
    this.Add(new RectangleAnnotation { X = 0, Y = 0, Width = 100, Height = 100, ClipToChartArea = "Main", BackColor = Color.Yellow });
    var plot = _chart.ChartAreas[0].Context.PlotArea;
    Assert.Multiple(() => {
      Assert.That(_chart.HitTest(plot.X + 5, plot.Y + 5).ElementType, Is.EqualTo(ChartHitTestElement.Annotation));
      Assert.That(_chart.HitTest(2, 2).ElementType, Is.Not.EqualTo(ChartHitTestElement.Annotation));
    });
  }

  [Test]
  public void The_uppermost_is_hit_and_the_order_can_change() {
    var below = this.Add(new RectangleAnnotation { X = 10, Y = 10, Width = 20, Height = 20 });
    var above = this.Add(new RectangleAnnotation { X = 10, Y = 10, Width = 20, Height = 20 });
    Assert.That(_chart.HitTest(150, 80).Object, Is.SameAs(above));
    below.BringToFront();
    Assert.That(_chart.HitTest(150, 80).Object, Is.SameAs(below));
    below.SendToBack();
    Assert.That(_chart.HitTest(150, 80).Object, Is.SameAs(above));
  }

  [Test]
  public void The_user_moves_one_only_where_allowed_and_the_handler_has_the_last_word() {
    var note = this.Add(new RectangleAnnotation { X = 10, Y = 10, Width = 20, Height = 20 });
    this.Drag(new(150, 80), new(250, 130));
    Assert.That((note.X, note.Y), Is.EqualTo((10d, 10d)));

    note.AllowMoving = true;
    var changed = 0;
    _chart.AnnotationPositionChanged += (sender, _) => changed += ReferenceEquals(sender, note) ? 1 : 100;
    this.Drag(new(150, 80), new(250, 130));
    Assert.Multiple(() => {
      Assert.That((note.X, note.Y, note.Width), Is.EqualTo((20d, 20d, 20d)));
      Assert.That(changed, Is.EqualTo(1));
    });

    _chart.AnnotationPositionChanging += (_, e) => e.NewLocationX = 33;
    this.Drag(new(250, 130), new(300, 130));
    Assert.That((note.X, note.Y), Is.EqualTo((33d, 20d)));
  }

  [Test]
  public void A_click_selects_shows_the_grips_and_lets_the_size_change() {
    var note = this.Add(new RectangleAnnotation { X = 10, Y = 10, Width = 20, Height = 20, AllowSelecting = true, AllowResizing = true });
    var selections = 0;
    _chart.AnnotationSelectionChanged += (_, _) => ++selections;
    var before = _peer.RaisePaint().Operations.Count;
    this.Drag(new(150, 80), new(150, 80));
    Assert.That((note.IsSelected, selections, _peer.RaisePaint().Operations.Count - before), Is.EqualTo((true, 1, 16)), "eight grips of a surface and a frame");

    this.Drag(new(300, 150), new(400, 200));
    Assert.That((note.X, note.Y, note.Width, note.Height), Is.EqualTo((10d, 10d, 30d, 30d)));

    this.Drag(new(900, 20), new(900, 20));
    Assert.That((note.IsSelected, selections), Is.EqualTo((false, 2)));
  }

  [Test]
  public void An_annotation_nobody_may_touch_leaves_the_press_to_the_cursor_below_it() {
    this.Add(new RectangleAnnotation { X = 0, Y = 0, Width = 100, Height = 100 });
    _chart.ChartAreas[0].CursorX.IsUserEnabled = true;
    var top = this.TopOf(1);
    this.Drag(top, top);
    Assert.That(_chart.ChartAreas[0].CursorX.Position, Is.EqualTo(2));
  }

  [Test]
  public void Dragging_the_anchor_moves_what_follows_it() {
    var callout = this.Add(new CalloutAnnotation { Text = "Here", AnchorX = 40, AnchorY = 70, AllowSelecting = true, AllowAnchorMoving = true });
    var before = callout.Box;
    callout.IsSelected = true;
    this.Drag(new(400, 350), new(500, 300));
    _chart.UpdateLayout();
    Assert.Multiple(() => {
      Assert.That((callout.AnchorX, callout.AnchorY), Is.EqualTo((50d, 60d)));
      Assert.That(double.IsNaN(callout.X), Is.True);
      Assert.That(callout.Box.X - before.X, Is.EqualTo(100).Within(1));
    });
  }

  [Test]
  public void The_user_draws_a_line_freehand() {
    var line = this.Add(new PolylineAnnotation { IsFreeDrawPlacement = true, LineColor = Color.Red });
    var placed = 0;
    _chart.AnnotationPlaced += (_, _) => ++placed;
    line.BeginPlacement();
    _peer.RaiseMouseDown(100, 100);
    foreach (var at in (Point[])[new(150, 200), new(300, 120)])
      _peer.RaiseMouseMove(at.X, at.Y);
    _peer.RaiseMouseUp(300, 120);
    Assert.That(placed, Is.Zero, "the application or the right button ends it");
    line.EndPlacement();
    _chart.UpdateLayout();
    Assert.Multiple(() => {
      Assert.That(placed, Is.EqualTo(1));
      Assert.That(line.PathPoints, Has.Count.EqualTo(3));
      Assert.That((line.X, line.Y, line.Width, line.Height), Is.EqualTo((10d, 20d, 20d, 20d)).Using<double>((a, b) => Math.Abs(a - b) < 0.01));
      Assert.That(line.Covers(new(150, 200)), Is.True);
    });
  }

  [Test]
  public void The_user_places_a_rectangle_by_drawing_it() {
    var note = this.Add(new RectangleAnnotation { AllowMoving = true, AllowResizing = true });
    ChartAnnotation? placed = null;
    _chart.AnnotationPlaced += (sender, _) => placed = (ChartAnnotation)sender!;
    note.BeginPlacement();
    this.Drag(new(100, 100), new(300, 200));
    Assert.That((placed, note.X, note.Y, note.Width, note.Height), Is.EqualTo(((ChartAnnotation)note, 10d, 20d, 20d, 20d)));
  }

  [Test]
  public void A_change_of_an_annotation_leaves_the_layout_of_the_chart() {
    var note = this.Add(new TextAnnotation { Text = "a", X = 1, Y = 1 });
    var layouts = 0;
    _chart.Customize += (_, _) => ++layouts;
    note.X = 5;
    _peer.RaisePaint();
    Assert.That((layouts, note.Box.X), Is.EqualTo((0, 50)));
  }

  [Test]
  public void A_framed_text_keeps_clear_of_its_frame() {
    var plain = this.Add(new RectangleAnnotation { Text = "Framed", X = 5, Y = 5 });
    var framed = this.Add(new Border3DAnnotation { Text = "Framed", X = 5, Y = 5 });
    framed.BorderSkin.SkinStyle = ChartBorderSkinStyle.FrameThin1;
    _chart.UpdateLayout();
    Assert.That(framed.Box.Height, Is.GreaterThan(plain.Box.Height));
  }
}
