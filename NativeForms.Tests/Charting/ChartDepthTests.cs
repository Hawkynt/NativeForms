using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using static Hawkynt.NativeForms.Tests.Charting.ChartTypeTests;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Areas drawn with depth (#1096).</summary>
[TestFixture]
internal sealed class ChartDepthTests {
  private static readonly Color _One = Color.FromArgb(200, 40, 40), _Two = Color.FromArgb(40, 80, 200);

  private static Chart Deep(ChartType type, Action<ChartArea3DStyle>? set = null, params double[][] rows) {
    var chart = Plain(type, rows);
    var area = chart.ChartAreas.Add("Main");
    area.Area3DStyle.Enable3D = true;
    set?.Invoke(area.Area3DStyle);
    if (chart.Series.Count > 0)
      chart.Series[0].Color = _One;
    if (chart.Series.Count > 1)
      chart.Series[1].Color = _Two;
    return chart;
  }

  private static ChartScene Scene(Chart chart) => chart.ChartAreas[0].Context.Scene!;

  private static string[] Faces(IEnumerable<string> operations, Color color) => [.. operations.Where(o => o.StartsWith("fillpoly", StringComparison.Ordinal) && o.Contains(Hex(color), StringComparison.Ordinal))];

  private static Point[] Corners(string operation) => [.. operation.Split(' ').Skip(2).Select(static p => p.Split(',')).Select(static p => new Point(int.Parse(p[0]), int.Parse(p[1])))];

  private static Rectangle Bounds(Point[] corners) => Rectangle.FromLTRB(corners.Min(static p => p.X), corners.Min(static p => p.Y), corners.Max(static p => p.X), corners.Max(static p => p.Y));

  [Test]
  public void Given_AFlatArea_When_Drawn_Then_ThereIsNoSceneAndTheSamePictureAsBefore() {
    var chart = Plain(ChartType.Column, [3, 6, 2]);
    var canvas = Realize(chart);
    var before = canvas.RaisePaint().Operations.ToArray();
    chart.DefaultArea.Area3DStyle.Enable3D = true;
    var deep = canvas.RaisePaint().Operations.ToArray();
    chart.DefaultArea.Area3DStyle.Enable3D = false;
    Assert.Multiple(() => {
      Assert.That(deep, Is.Not.EqualTo(before));
      Assert.That(canvas.RaisePaint().Operations.ToArray(), Is.EqualTo(before));
      Assert.That(chart.DefaultArea.Context.Scene, Is.Null);
    });
  }

  [Test]
  public void Given_AColumn_When_DrawnWithRightAngles_Then_ItHasAnUprightFrontATopAndASide() {
    var chart = Deep(ChartType.Column, null, [5]);
    var operations = Paint(chart).Operations;
    var front = Corners(Faces(operations, _One).Single());
    var side = Corners(Faces(operations, ChartRenderer.Darken(_One, 0.25f)).Single());
    var top = Corners(Faces(operations, ChartRenderer.Darken(_One, 0.15f)).Single());
    var box = Bounds(front);
    Assert.Multiple(() => {
      Assert.That(front.Select(static p => p.X).Distinct().Count(), Is.EqualTo(2), "the front is a rectangle");
      Assert.That(Bounds(side).Left, Is.EqualTo(box.Right), "turned to the left, the right side shows");
      Assert.That(Bounds(top).Bottom, Is.EqualTo(box.Top), "seen from above, the top shows");
    });
  }

  [TestCase(-30, -30)]
  [TestCase(30, -30)]
  [TestCase(-30, 20)]
  public void Given_AnotherTurn_When_Drawn_Then_TheSidesTowardsTheViewerShow(int rotation, int inclination) {
    var chart = Deep(ChartType.Column, s => (s.Rotation, s.Inclination) = (rotation, inclination), [5]);
    var operations = Paint(chart).Operations;
    var box = Bounds(Corners(Faces(operations, _One).Single()));
    var side = Bounds(Corners(Faces(operations, ChartRenderer.Darken(_One, 0.25f)).Single()));
    var level = Bounds(Corners(Faces(operations, ChartRenderer.Darken(_One, 0.15f)).Single()));
    Assert.That((side.Left == box.Right, level.Bottom == box.Top), Is.EqualTo((rotation > 0, inclination > 0)));
  }

  [Test]
  public void Given_TwoSeries_When_Drawn_Then_TheFirstStandsBehindTheSecond() {
    var chart = Deep(ChartType.Column, null, [5, 5], [4, 4]);
    var area = chart.ChartAreas[0];
    var operations = Paint(chart).Operations.ToList();
    Assert.Multiple(() => {
      Assert.That(operations.FindLastIndex(static o => o.Contains(Hex(_One))), Is.LessThan(operations.FindIndex(static o => o.Contains(Hex(_Two)))));
      Assert.That(area.GetSeriesZPosition(chart.Series[0]), Is.EqualTo(25f).Within(0.01f));
      Assert.That(area.GetSeriesZPosition(chart.Series[1]), Is.EqualTo(75f).Within(0.01f));
      Assert.That(area.GetSeriesDepth(chart.Series[0]), Is.EqualTo(100 / 1.8 / 2).Within(0.01), "a depth and 80 percent of it as gap");
    });
  }

  [TestCase(ChartType.RangeArea)]
  [TestCase(ChartType.SplineRange)]
  public void Given_ARange_When_Drawn_Then_ItIsASolidWithoutLinesOfItsOwn(ChartType type) {
    var chart = Deep(type);
    var series = chart.Series.Add("Range");
    series.Color = _One;
    foreach (var (low, high) in ((double, double)[])[(1, 3), (4, 8), (2, 5)])
      series.Points.AddXY(series.Points.Count + 1, low, high);
    var operations = Paint(chart).Operations;
    Assert.Multiple(() => {
      Assert.That(Faces(operations, _One), Has.Length.EqualTo(1), "the front in the full colour");
      Assert.That(Faces(operations, ChartRenderer.Darken(_One, 0.4f)), Is.Empty);
      Assert.That(operations.Any(static o => o.StartsWith("fillpoly", StringComparison.Ordinal) && o.Contains("5AC82828", StringComparison.OrdinalIgnoreCase)), Is.False);
    });
  }

  [TestCase(ChartType.RangeArea, null)]
  [TestCase(ChartType.SplineRange, null)]
  [TestCase(ChartType.BoxPlot, "a")]
  public void Given_TwoSeriesOfShapes_When_TheyHaveRowsOfTheirOwn_Then_EachIsDrawnOnceInItsRowAndFoundThere(ChartType type, string? stack) {
    var chart = Deep(type);
    foreach (var (color, offset) in ((Color, double)[])[(_One, 6), (_Two, 0)]) {
      var series = chart.Series.Add("S" + offset);
      series.Color = color;
      if (stack is not null)
        series.Options.StackedGroupName = stack + offset;
      for (var i = 1; i < 5; ++i)
        series.Points.AddXY(i, offset + 1, offset + 2, offset + 3, offset + 4, offset + 5);
    }

    var operations = Paint(chart).Operations.ToList();
    var area = chart.ChartAreas[0];
    var scene = Scene(chart);
    Assert.Multiple(() => {
      Assert.That(scene.RowCount, Is.EqualTo(2));
      Assert.That(operations.FindLastIndex(static o => o.Contains(Hex(_One))), Is.GreaterThanOrEqualTo(0).And.LessThan(operations.FindIndex(static o => o.Contains(Hex(_Two)))), "the first is behind the second");
      Assert.That(Faces(operations, _One), Has.Length.EqualTo(Faces(operations, _Two).Length), "neither is drawn twice");
      Assert.That(area.GetSeriesZPosition(chart.Series[0]), Is.LessThan(area.GetSeriesZPosition(chart.Series[1])));
    });
    // The one behind stands higher, so that the front row leaves it in sight.
    for (var s = 0; s < 2; ++s) {
      var context = area.Context;
      // Box plots of two series stand beside each other in a slot.
      var aside = type == ChartType.BoxPlot ? (int)((s - 0.5) * context.SlotSize * 0.4) : 0;
      var at = new Point(context.XToPixel(context.PlotX(chart.Series[s], 1)) + aside, context.YToPixel((type == ChartType.BoxPlot ? 3 : 1.5) + (s == 0 ? 6 : 0)));
      Assert.That(chart.HitTest(scene.Show(chart.Series[s], at))?.Series, Is.SameAs(chart.Series[s]), "found in its row");
    }
  }

  [TestCase(ChartType.SplineArea)]
  [TestCase(ChartType.SplineRange)]
  public void Given_ACurve_When_DrawnWithoutABorder_Then_NoSeamShowsBetweenItsPieces(ChartType type) {
    var chart = Deep(type);
    var series = chart.Series.Add("Curve");
    series.Color = _One;
    foreach (var value in (double[])[3, 6, 4, 8])
      series.Points.AddXY(series.Points.Count + 1, value, value + 2);
    var operations = Paint(chart).Operations;
    var shades = operations.Where(static o => o.StartsWith("fillpoly", StringComparison.Ordinal)).Select(static o => o.Split(' ')[1]).ToHashSet();
    Assert.That(operations.Count(o => o.StartsWith("line", StringComparison.Ordinal) && shades.Contains(o.Split(' ')[1])), Is.GreaterThan(10), "each joint is covered in the colour of its piece");
  }

  [TestCase(ChartType.Area)]
  [TestCase(ChartType.SplineArea)]
  public void Given_AnAreaWithABorder_When_Drawn_Then_TheTopOfACurveHasNoEdgesAcross(ChartType type) {
    var chart = Deep(type, null, [3, 4, 5, 4]);
    chart.Series[0].BorderColor = Color.FromArgb(1, 2, 3);
    var across = Paint(chart).Operations.Count(static o => o.StartsWith("polygon", StringComparison.Ordinal) && o.Contains("010203", StringComparison.Ordinal));
    Assert.That(across, type == ChartType.Area ? Is.GreaterThan(3) : Is.LessThan(4));
  }

  [Test]
  public void Given_ARoundMarker_When_Drawn_Then_ItIsABallLitFromTheViewersSide() {
    var chart = Deep(ChartType.Scatter, static s => (s.IsRightAngleAxes, s.Rotation, s.Inclination) = (false, 40, 0), [5]);
    (chart.Series[0].MarkerStyle, chart.Series[0].MarkerSize) = (ChartMarkerStyle.Circle, 30);
    var all = Paint(chart).Operations.Where(static o => o.StartsWith("fillellipse", StringComparison.Ordinal)).ToArray();
    var ball = Array.FindIndex(all, static o => o.Contains(Hex(_One)));
    Assert.That(ball, Is.Not.Negative);
    Assert.That(all.Skip(ball + 1).Count(static o => o.Contains("FFFFFF", StringComparison.OrdinalIgnoreCase)), Is.EqualTo(12), "rings of white, ever smaller");
  }

  [TestCase(ChartType.Scatter)]
  [TestCase(ChartType.Bubble)]
  public void Given_AWallWithoutWidth_When_Drawn_Then_TheThreeWallsAreStillThere(ChartType type) {
    var chart = Deep(type, static s => s.WallWidth = 0, [5]);
    chart.ChartAreas[0].BackColor = Color.FromArgb(10, 20, 30);
    var operations = Paint(chart).Operations;
    Assert.Multiple(() => {
      Assert.That(Faces(operations, ChartRenderer.Darken(Color.FromArgb(10, 20, 30), 0.25f)), Is.Not.Empty, "the side wall");
      Assert.That(Faces(operations, ChartRenderer.Darken(Color.FromArgb(10, 20, 30), 0.15f)), Is.Not.Empty, "the floor");
      Assert.That(operations.Count(static o => o.StartsWith("fillellipse", StringComparison.Ordinal)), Is.GreaterThan(1), "a ball");
    });
  }

  [Test]
  public void Given_ASquareMarker_When_Drawn_Then_ItIsACube() {
    var chart = Deep(ChartType.Scatter, null, [5]);
    (chart.Series[0].MarkerStyle, chart.Series[0].MarkerSize) = (ChartMarkerStyle.Square, 20);
    var operations = Paint(chart).Operations;
    var front = Bounds(Corners(Faces(operations, _One).Single()));
    Assert.Multiple(() => {
      Assert.That((Math.Abs(front.Width - 20) <= 1, Math.Abs(front.Height - 20) <= 1), Is.EqualTo((true, true)), $"{front}");
      Assert.That(Faces(operations, ChartRenderer.Darken(_One, 0.25f)), Has.Length.EqualTo(1), "a side");
      Assert.That(Faces(operations, ChartRenderer.Darken(_One, 0.15f)), Has.Length.EqualTo(1), "the top");
    });
  }

  [Test]
  public void Given_AViewFromBehind_When_Drawn_Then_TheFirstSeriesStandsInFrontAndValuesRunLeft() {
    var chart = Deep(ChartType.Column, static s => (s.IsRightAngleAxes, s.Rotation) = (false, 160), [5, 5], [4, 4]);
    var operations = Paint(chart).Operations.ToList();
    var scene = Scene(chart);
    Assert.Multiple(() => {
      Assert.That(operations.FindLastIndex(static o => o.Contains(Hex(_Two))), Is.LessThan(operations.FindLastIndex(static o => o.Contains(Hex(_One)))));
      Assert.That(scene.Project(scene.Plot.Left, scene.Plot.Bottom, 0).X, Is.GreaterThan(scene.Project(scene.Plot.Right, scene.Plot.Bottom, 0).X));
    });
  }

  [TestCase(ChartType.Column, false, 2)]
  [TestCase(ChartType.Column, true, 1)]
  [TestCase(ChartType.StackedColumn, false, 1)]
  [TestCase(ChartType.StackedArea, false, 1)]
  [TestCase(ChartType.Line, true, 2)]
  public void Given_SeriesOfOneType_When_LaidOut_Then_StacksAndClustersShareAPlace(ChartType type, bool clustered, int rows) {
    var chart = Deep(type, s => s.IsClustered = clustered, [5, 3], [4, 2]);
    Paint(chart);
    Assert.That(Scene(chart).RowCount, Is.EqualTo(rows));
  }

  [Test]
  public void Given_GroupsOfAStack_When_NotClustered_Then_EachStandsInARowOfItsOwn() {
    var chart = Deep(ChartType.StackedColumn, null, [5, 3], [4, 2], [1, 1]);
    chart.Series[2]["StackedGroupName"] = "other";
    Paint(chart);
    Assert.Multiple(() => {
      Assert.That(Scene(chart).RowCount, Is.EqualTo(2));
      Assert.That(chart.Series[2].Geometry.Rects[0].X, Is.EqualTo(chart.Series[0].Geometry.Rects[0].X), "not beside each other as well");
    });
  }

  [Test]
  public void Given_DepthSettings_When_LaidOut_Then_TheyCountInPercentOfTheWidthOfABar() {
    var chart = Deep(ChartType.Column, static s => (s.PointDepth, s.PointGapDepth) = (50, 0), [5, 3], [4, 2]);
    Paint(chart);
    Assert.That(Scene(chart).Depth, Is.EqualTo(chart.Series[0].Geometry.Rects[0].Width).Within(1.5), "two rows of half a bar each");
  }

  [Test]
  public void Given_DepthsInPixels_When_LaidOut_Then_TheyCountInsteadOfThePercentages() {
    var chart = Deep(ChartType.Column, null, [5, 3], [4, 2]);
    chart.Series[1].CustomProperties = "PixelPointDepth=30, PixelPointGapDepth=5";
    Paint(chart);
    Assert.That((Scene(chart).Depth, Scene(chart)[0].Back, Scene(chart)[0].Front), Is.EqualTo((70d, 2.5, 32.5)));
  }

  [Test]
  public void Given_Perspective_When_Drawn_Then_TheFarEndIsSmaller() {
    var chart = Deep(ChartType.Column, static s => (s.Perspective, s.Inclination, s.Rotation) = (30, 0, 0), [5, 3]);
    Paint(chart);
    var scene = Scene(chart);
    double Width(double z) => scene.Project(scene.Plot.Right, scene.Plot.Top, z).X - scene.Project(scene.Plot.Left, scene.Plot.Top, z).X;
    Assert.That(Width(0), Is.LessThan(Width(scene.Depth) - 5));
  }

  [Test]
  public void Given_AnyTurn_When_Projected_Then_TheAreaStaysInItsPlaceAndAPixelLeadsBack(
    [Values(-180, -120, -80, -30, 0, 45, 89, 135)] int rotation, [Values(-60, 0, 30, 90)] int inclination, [Values(0, 40)] int perspective, [Values] bool rightAngles) {
    var chart = Deep(ChartType.Column, s => {
      (s.IsRightAngleAxes, s.Rotation, s.Inclination) = (rightAngles, rotation, inclination);
      if (!rightAngles)
        s.Perspective = perspective;
    }, [5, 3], [4, 2]);
    Paint(chart);
    var scene = Scene(chart);
    var plot = scene.Plot;
    Assert.Multiple(() => {
      for (var corner = 0; corner < 8; ++corner) {
        double x = (corner & 1) == 0 ? plot.Left : plot.Right, y = (corner & 2) == 0 ? plot.Top : plot.Bottom, z = (corner & 4) == 0 ? 0 : scene.Depth;
        var at = scene.Project(x, y, z);
        Assert.That(RectangleF.Inflate(plot, 1, 1).Contains(at), $"{x},{y},{z} at {at} of {plot}");
        if (scene.TryUnproject(Point.Round(at), z, out var backX, out var backY)) {
          var again = scene.Project(backX, backY, z);
          Assert.That((Math.Abs(again.X - Math.Round(at.X)), Math.Abs(again.Y - Math.Round(at.Y))), Is.EqualTo((0d, 0d)).Using<(double, double)>(static (a, b) => Math.Abs(a.Item1 - b.Item1) < 0.01 && Math.Abs(a.Item2 - b.Item2) < 0.01));
        }
      }
    });
  }

  [Test]
  public void Given_ColumnsInTwoRows_When_PointedAt_Then_WhatIsSeenIsFound() {
    var chart = Deep(ChartType.Column, null, [9, 9], [4, 2]);
    var operations = Paint(chart).Operations;
    var side = Corners(Faces(operations, ChartRenderer.Darken(_Two, 0.25f)).First());
    var behind = Corners(Faces(operations, _One).First());
    var on = chart.HitTest((side[0].X + side[2].X) / 2, (side[0].Y + side[2].Y) / 2);
    var covered = Bounds(behind);
    Assert.Multiple(() => {
      Assert.That((on.ElementType, on.SeriesIndex, on.PointIndex), Is.EqualTo((ChartHitTestElement.DataPoint, 1, 0)), "the side of a bar is the bar");
      Assert.That(chart.HitTest(covered.X + 4, covered.Y + 4) is { SeriesIndex: 0, PointIndex: 0 }, "the part of the back one that shows");
      Assert.That(chart.Series.SelectMany(static (s, i) => s.Points.Select((_, p) => (i, p))).Except(Found(chart)), Is.Empty);
    });
  }

  private static HashSet<(int, int)> Found(Chart chart) {
    var found = new HashSet<(int, int)>();
    for (var y = 0; y < chart.Height; y += 2)
      for (var x = 0; x < chart.Width; x += 2)
        if (chart.HitTest(x, y) is { ElementType: ChartHitTestElement.DataPoint } hit)
          found.Add((hit.SeriesIndex, hit.PointIndex));
    return found;
  }

  [Test]
  public void Given_AnAxisALabelAndAWall_When_PointedAt_Then_TheyAreFound() {
    var chart = Deep(ChartType.Column, static s => (s.Perspective, s.Inclination) = (10, 0), [9, 7, 8]);
    chart.Series[0].IsValueShownAsLabel = true;
    var texts = Paint(chart).Operations.Where(static o => o.StartsWith("text \"", StringComparison.Ordinal)).ToArray();
    ChartHitTestResult At(string text) {
      var at = texts.First(o => o.StartsWith($"text \"{text}\"", StringComparison.Ordinal)).Split('@')[1].Split(' ')[0].Split(',');
      return chart.HitTest(int.Parse(at[0]) + 3, int.Parse(at[1]) + 5);
    }

    Assert.Multiple(() => {
      Assert.That((At("2").ElementType, At("2").Axis), Is.EqualTo((ChartHitTestElement.AxisLabel, chart.ChartAreas[0].XAxis)).Or.EqualTo((ChartHitTestElement.AxisLabel, chart.ChartAreas[0].YAxis)));
      Assert.That((At("7").ElementType, At("7").PointIndex), Is.EqualTo((ChartHitTestElement.DataPointLabel, 1)));
      var plot = Scene(chart).Plot;
      var wall = Scene(chart).Project(plot.Left + 2, plot.Top + 2, 0);
      Assert.That(chart.HitTest((int)wall.X, (int)wall.Y).ElementType, Is.EqualTo(ChartHitTestElement.PlotArea));
    });
  }

  [TestCase(ChartType.Pie)]
  [TestCase(ChartType.Donut)]
  public void Given_APie_When_Drawn_Then_ItLiesDownWithASideInFront(ChartType type) {
    var chart = Deep(type, null, [3, 5, 4]);
    foreach (var (point, color) in chart.Series[0].Points.Zip([_One, _Two, Color.FromArgb(30, 160, 60)]))
      point.Color = color;
    var operations = Paint(chart).Operations;
    var tops = chart.Series[0].Points.Select(p => Bounds(Corners(Faces(operations, p.Color).Single()))).Aggregate(Rectangle.Union);
    var sides = chart.Series[0].Points.SelectMany(p => Faces(operations, ChartRenderer.Darken(p.Color, 0.2f))).Select(static o => Bounds(Corners(o))).ToArray();
    Assert.Multiple(() => {
      Assert.That(tops.Height, Is.EqualTo(tops.Width * 0.866).Within(4), "turned away by 30 degrees");
      Assert.That(sides.Max(static s => s.Bottom), Is.GreaterThan(tops.Bottom + 5));
      Assert.That(Found(chart), Is.EquivalentTo(new[] { (0, 0), (0, 1), (0, 2) }));
      Assert.That(chart.HitTest(tops.X + tops.Width / 2, sides.Max(static s => s.Bottom) - 2).ElementType, Is.EqualTo(ChartHitTestElement.DataPoint), "its side belongs to the slice");
    });
  }

  // A sample of Microsoft shows its doughnuts at 0 degrees, from the front.
  [TestCase(0, 1.0)]
  [TestCase(60, 0.5)]
  [TestCase(-60, 0.5)]
  public void Given_APie_When_Inclined_Then_ItTurnsAwayFromTheViewer(int inclination, double ratio) {
    var chart = Deep(ChartType.Pie, s => s.Inclination = inclination, [3, 5, 4]);
    foreach (var point in chart.Series[0].Points)
      point.Color = _One;
    var tops = Faces(Paint(chart).Operations, _One).Select(static o => Bounds(Corners(o))).Aggregate(Rectangle.Union);
    Assert.That(tops.Height / (double)tops.Width, Is.EqualTo(ratio).Within(0.03));
  }

  [TestCase(ChartLightStyle.None, 1)]
  [TestCase(ChartLightStyle.Simplistic, 3)]
  [TestCase(ChartLightStyle.Realistic, 3)]
  public void Given_ALight_When_Drawn_Then_SidesHaveTheirShades(ChartLightStyle light, int shades) {
    var chart = Deep(ChartType.Column, s => (s.LightStyle, s.Perspective, s.Rotation) = (light, 5, 40), [5]);
    chart.ChartAreas[0].BackColor = Color.Transparent;
    var fills = Paint(chart).Operations.Where(static o => o.StartsWith("fillpoly", StringComparison.Ordinal)).Select(static o => o.Split(' ')[1]).Distinct();
    Assert.That(fills.Count(), Is.EqualTo(shades));
  }

  [Test]
  public void Given_TransparentWalls_When_Drawn_Then_ThereAreNone() {
    var chart = Deep(ChartType.Column, null, [5]);
    chart.ChartAreas[0].BackColor = Color.Transparent;
    Assert.That(Paint(chart).Operations.Count(static o => o.StartsWith("fillpoly", StringComparison.Ordinal)), Is.EqualTo(3), "the column alone");
  }

  [Test]
  public void Given_APlaceInTheChart_When_Transformed_Then_ItLiesWhereTheAreaShowsIt() {
    var chart = Deep(ChartType.Column, null, [5, 3]);
    Paint(chart);
    var (scene, plot, size) = (Scene(chart), Scene(chart).Plot, new SizeF(chart.Width, chart.Height));
    ChartPoint3D[] points = [new(plot.Left * 100 / size.Width, plot.Bottom * 100 / size.Height, 100), new() { PointF = new(plot.Right * 100 / size.Width, plot.Top * 100 / size.Height), Z = 0 }];
    chart.ChartAreas[0].TransformPoints(points);
    PointF front = scene.Project(plot.Left, plot.Bottom, scene.Depth), back = scene.Project(plot.Right, plot.Top, 0);
    Assert.Multiple(() => {
      Assert.That((double)points[0].X * size.Width / 100, Is.EqualTo(front.X).Within(0.1));
      Assert.That((double)points[0].Y * size.Height / 100, Is.EqualTo(front.Y).Within(0.1));
      Assert.That((double)points[1].X * size.Width / 100, Is.EqualTo(back.X).Within(0.1));

      chart.ChartAreas[0].Area3DStyle.Enable3D = false;
      ChartPoint3D[] flat = [new(10, 20, 30)];
      chart.ChartAreas[0].TransformPoints(flat);
      Assert.That((flat[0].PointF, flat[0].Z), Is.EqualTo((new PointF(10, 20), 30f)));
      Assert.That((chart.ChartAreas[0].GetSeriesDepth(chart.Series[0]), chart.ChartAreas[0].GetSeriesZPosition(chart.Series[0])), Is.EqualTo((0f, 0f)));
    });
  }

  [Test]
  public void Given_AnAnnotationAtAPoint_When_Drawn_Then_ItGoesWhereThePointShows() {
    var chart = Deep(ChartType.Column, null, [5, 3]);
    chart.Annotations.Add(new TextAnnotation { Text = "here", AnchorDataPoint = chart.Series[0].Points[1] });
    Paint(chart);
    var box = chart.Series[0].Geometry.Rects[1];
    Assert.That(Point.Round(chart.Annotations[0].AnchorAt), Is.EqualTo(Scene(chart).Show(chart.Series[0], new(box.X + box.Width / 2, box.Y))));
  }

  [Test]
  public void Given_AZoomedAxis_When_Drawn_Then_NoSolidLeavesTheArea() {
    var chart = Deep(ChartType.Line, null, [1, 9, 2, 8, 3, 7]);
    chart.ChartAreas[0].XAxis.ScaleView.Zoom(2, 4);
    var graphics = Paint(chart);
    var context = chart.ChartAreas[0].Context;
    Assert.Multiple(() => {
      Assert.That(graphics.Operations.Where(o => o.StartsWith("fillpoly", StringComparison.Ordinal)).SelectMany(static o => Corners(o)).All(p => Rectangle.Inflate(context.Bounds, 1, 1).Contains(p)));
      Assert.That(chart.ChartAreas[0].XAxis.Bar?.Bounds ?? Rectangle.Empty, Is.EqualTo(Rectangle.Empty), "no scroll bar");
    });
  }

  [Test]
  public void Given_AnyTypeAndData_When_DrawnWithDepth_Then_ItPaintsAndPaintsTheSameAgain([ValueSource(nameof(AllTypes))] ChartType type) {
    foreach (var rows in new double[][][] { [], [[]], [[0]], [[double.NaN, 1], [2]], [[-3, 4, -5, 0], [1, double.PositiveInfinity]], [[3, 5, 4], [2, 1, 6]] }) {
      var chart = Deep(type, null, rows);
      chart.ShowDataLabels = true;
      var canvas = Realize(chart);
      var first = canvas.RaisePaint().Operations.ToArray();
      Assert.That(canvas.RaisePaint().Operations.ToArray(), Is.EqualTo(first));
      Assert.That(() => chart.HitTest(200, 150), Throws.Nothing);
    }
  }

  private static IEnumerable<ChartType> AllTypes => Enum.GetValues<ChartType>();
}
