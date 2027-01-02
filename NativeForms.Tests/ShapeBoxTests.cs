using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="ShapeBox"/> draws rectangles, ellipses and paths with fills, gradients and outlines as WPF does (#488).</summary>
[TestFixture]
internal sealed class ShapeBoxTests {
  /// <summary>Paints a shape; its pixels are those of the last pattern, by the place in the control.</summary>
  private static (RecordingGraphics Graphics, Func<int, int, Color> Pixel) Paint(ShapeBox shape) {
    var g = new RecordingGraphics();
    shape.DrawTo(g);
    if (g.FilledPatterns.Count == 0)
      return (g, static (_, _) => throw new InvalidOperationException("no pixels"));

    var (argb, width, height, place, _) = g.FilledPatterns[^1];
    return (g, (x, y) => {
      var (column, row) = (x - (int)place.M31, y - (int)place.M32);
      return column < 0 || row < 0 || column >= width || row >= height ? Color.Empty : Color.FromArgb(argb[(row * width) + column]);
    });
  }

  private static ShapeBox Path(string data, int width = 20, int height = 20) => new() { Kind = ShapeKind.Path, Data = data, Size = new(width, height), FillColor = Color.Blue };

  [Test]
  public void Given_AnEllipseWithAnOutline_When_Painted_Then_ThePlatformDrawsItFilledAndOutlined() {
    var (g, _) = Paint(new() { Kind = ShapeKind.Ellipse, Size = new(40, 40), FillColor = Color.Red, StrokeColor = Color.Black });

    Assert.That(g.Operations.Skip(g.Operations.FindIndex(static o => o.Contains("#FFFF0000", StringComparison.Ordinal))).Take(2).Select(static o => o.Replace("  ", " ", StringComparison.Ordinal)),
      Is.EqualTo(new[] { "fillellipse #FFFF0000 0,0,40,40", "ellipse #FF000000 0,0,40,40" }));
  }

  [Test]
  public void Given_ATriangle_When_Painted_Then_ThePixelsInsideHaveItsColourAndThoseOutsideNone() {
    var (_, pixel) = Paint(Path("M0,0 L20,20 L0,20 Z"));

    using (Assert.EnterMultipleScope()) {
      Assert.That(pixel(2, 15), Is.EqualTo(Color.FromArgb(255, 0, 0, 255)));
      Assert.That(pixel(15, 2).A, Is.Zero);
      Assert.That(pixel(10, 10).A, Is.InRange(125, 130), "half of a pixel on the diagonal");
    }
  }

  [Test]
  public void Given_ARectangleBetweenPixels_When_Painted_Then_ItsEdgesAreAsStrongAsTheyCover() {
    var (_, pixel) = Paint(Path("M1.5,2.25 H5 V6 H1.5 Z"));

    using (Assert.EnterMultipleScope()) {
      Assert.That(pixel(3, 4).A, Is.EqualTo(255));
      Assert.That(pixel(1, 4).A, Is.EqualTo(128));
      Assert.That(pixel(3, 2).A, Is.EqualTo(191));
      Assert.That(pixel(5, 4).A, Is.Zero);
    }
  }

  [TestCase("M0,0 H12 V12 H0 Z M4,4 H8 V8 H4 Z", 0)]
  [TestCase("F1 M0,0 H12 V12 H0 Z M4,4 H8 V8 H4 Z", 255)]
  [TestCase("F1 M0,0 H12 V12 H0 Z M4,4 V8 H8 V4 Z", 0)]
  public void Given_AFigureInAnother_When_Painted_Then_TheFillRuleDecidesWhetherItIsAHole(string data, int alpha)
    => Assert.That(Paint(Path(data)).Pixel(6, 6).A, Is.EqualTo(alpha));

  [TestCase("M0,10 A10,10 0 0 1 20,10 Z", 10, 2, 10, 15, TestName = "An arc clockwise goes over the top")]
  [TestCase("M0,10 A10,10 0 0 0 20,10 Z", 10, 17, 10, 4, TestName = "An arc the other way goes below")]
  [TestCase("M10,10 L10,0 A10,10 0 1 1 0,10 Z", 15, 15, 3, 3, TestName = "A large arc takes the long way")]
  [TestCase("M0,10 A1,1 0 0 1 20,10 Z", 10, 2, 10, 15, TestName = "Radii that are too small grow")]
  [TestCase("M0,0 C0,20 20,20 20,0 Z", 10, 12, 10, 18, TestName = "A cubic curve bulges to three quarters")]
  [TestCase("M0,0 Q10,20 20,0 Z", 10, 8, 10, 12, TestName = "A quadratic curve bulges to half")]
  public void Given_ACurve_When_Painted_Then_ItIsWhereWpfHasIt(string data, int insideX, int insideY, int outsideX, int outsideY) {
    var (_, pixel) = Paint(Path(data));

    using (Assert.EnterMultipleScope()) {
      Assert.That(pixel(insideX, insideY).A, Is.EqualTo(255));
      Assert.That(pixel(outsideX, outsideY).A, Is.Zero);
    }
  }

  [Test]
  public void Given_APathThatIsNone_When_Set_Then_ItIsRefusedAndTheOldOneStays() {
    var shape = Path("M0,0 H5");

    using (Assert.EnterMultipleScope()) {
      Assert.Throws<ArgumentException>(() => shape.Data = "M0,0 X5");
      Assert.That(shape.Data, Is.EqualTo("M0,0 H5"));
      Assert.Throws<ArgumentOutOfRangeException>(() => shape.StrokeThickness = -1);
      Assert.Throws<ArgumentOutOfRangeException>(() => shape.DashPattern = [1, float.NaN]);
    }
  }

  private static ShapeBox Line(string data, float thickness = 4) => new() { Kind = ShapeKind.Path, Data = data, Size = new(40, 40), StrokeColor = Color.Black, StrokeThickness = thickness };

  [TestCase(StrokeCap.Flat, 0, 0, 0)]
  [TestCase(StrokeCap.Square, 255, 255, 0)]
  [TestCase(StrokeCap.Round, 255, 28, 0)]
  [TestCase(StrokeCap.Triangle, 255, 0, 0)]
  public void Given_ALine_When_Painted_Then_ItsEndsAreAsTheCapSays(StrokeCap cap, int middle, int corner, int beyond) {
    var shape = Line("M10,10 H30", 8);
    shape.StrokeCap = cap;
    var (_, pixel) = Paint(shape);

    using (Assert.EnterMultipleScope()) {
      Assert.That(pixel(20, 7).A, Is.EqualTo(255));
      Assert.That(pixel(20, 5).A, Is.Zero);
      Assert.That(pixel(31, 9).A, Is.EqualTo(middle).Within(20));
      Assert.That(pixel(32, 6).A, Is.EqualTo(corner).Within(10));
      Assert.That(pixel(34, 9).A, Is.EqualTo(beyond));
    }
  }

  [TestCase(StrokeJoin.Miter, 255)]
  [TestCase(StrokeJoin.Bevel, 0)]
  [TestCase(StrokeJoin.Round, 0)]
  public void Given_ACorner_When_Painted_Then_ItIsAsTheJoinSays(StrokeJoin join, int corner) {
    var shape = Line("M10,30 V10 H30", 8);
    shape.StrokeJoin = join;
    var (_, pixel) = Paint(shape);

    using (Assert.EnterMultipleScope()) {
      Assert.That(pixel(6, 6).A, Is.EqualTo(corner).Within(30));
      Assert.That(pixel(8, 9).A, Is.EqualTo(255).Within(1));
      Assert.That(pixel(6, 20).A, Is.EqualTo(255));
      Assert.That(pixel(20, 6).A, Is.EqualTo(255));
    }
  }

  [Test]
  public void Given_AVerySharpCorner_When_Painted_Then_ItsTipIsCutOff() => Assert.That(Paint(Line("M0,20 L30,20.5 L0,21", 2)).Pixel(34, 20).A, Is.Zero);

  [Test]
  public void Given_ADashPattern_When_Painted_Then_DashesAndGapsFollowInMultiplesOfTheThickness() {
    var shape = Line("M0,10 H40");
    shape.DashPattern = [2, 1];
    var (_, pixel) = Paint(shape);

    Assert.That(Enumerable.Range(0, 36).Select(x => pixel(x, 10).A == 255 ? '#' : '.'), Is.EqualTo("########....########....########...."));
  }

  [Test]
  public void Given_AnOddDashPattern_When_Painted_Then_ItSwapsEachTimeRoundAndGoesOnAroundTheCorner() {
    var shape = Line("M0,2 H10 V40", 2);
    shape.DashPattern = [3];
    var (_, pixel) = Paint(shape);

    using (Assert.EnterMultipleScope()) {
      Assert.That(Enumerable.Range(0, 9).Select(x => pixel(x, 2).A == 255 ? '#' : '.'), Is.EqualTo("######..."));
      Assert.That(Enumerable.Range(4, 16).Select(y => pixel(10, y).A == 255 ? '#' : '.'), Is.EqualTo("######......####"));
    }
  }

  [TestCase(Stretch.None, "0,0,10,5")]
  [TestCase(Stretch.Fill, "0,0,40,40")]
  [TestCase(Stretch.Uniform, "0,10,40,20")]
  [TestCase(Stretch.UniformToFill, "0,0,40,40")]
  public void Given_AStretch_When_Painted_Then_ThePathFillsTheControlAsItSays(Stretch stretch, string expected) {
    var shape = Path("M0,0 H10 V5 H0 Z", 40, 40);
    shape.Stretch = stretch;
    var (argb, width, height, place, _) = Paint(shape).Graphics.FilledPatterns.Single();

    using (Assert.EnterMultipleScope()) {
      Assert.That($"{place.M31},{place.M32},{width},{height}", Is.EqualTo(expected));
      Assert.That(argb, Has.All.EqualTo(Color.Blue.ToArgb()));
    }
  }

  [Test]
  public void Given_AnOrigin_When_Painted_Then_ThatPointIsAtTheCorner() {
    var shape = Path("M100,50 H105 V55 H100 Z", 8, 8);
    shape.Origin = new(99, 48);
    var (_, pixel) = Paint(shape);

    Assert.That((pixel(0, 2).A, pixel(1, 2).A, pixel(1, 1).A, pixel(5, 6).A, pixel(6, 6).A), Is.EqualTo(((byte)0, (byte)255, (byte)0, (byte)255, (byte)0)));
  }

  private static ShapeBox Filled(GradientFill fill, int width = 100, int height = 100) => new() { Size = new(width, height), Fill = fill };

  [Test]
  public void Given_ALinearGradient_When_Painted_Then_ItHasItsStops() {
    var (_, pixel) = Paint(Filled(new LinearGradientFill(new(0, 0), new(1, 0), new(Color.Red, 0), new(Color.Lime, 0.5f), new(Color.Blue, 1))));

    using (Assert.EnterMultipleScope()) {
      foreach (var (x, red, green, blue) in ((int, int, int, int)[])[(0, 252, 3, 0), (25, 125, 130, 0), (50, 0, 252, 3), (99, 0, 3, 252)]) {
        var colour = pixel(x, 50);
        Assert.That(new[] { (int)colour.R, colour.G, colour.B }, Is.EqualTo(new[] { red, green, blue }).Within(1), $"at {x}");
      }
    }
  }

  [Test]
  public void Given_ADiagonalGradientInAWideShape_When_Painted_Then_ItsBandsArePerpendicularToItsLine() {
    var (_, pixel) = Paint(Filled(new LinearGradientFill(new(0, 0), new(1, 1), new(Color.Black, 0), new(Color.White, 1)), 200, 100));

    // (100, 50) is the middle; along (1, -2) from there nothing changes.
    Assert.That(new[] { pixel(100, 50).R, pixel(120, 10).R, pixel(80, 90).R }, Is.All.InRange(127, 130));
  }

  [TestCase(GradientSpread.Pad, 255, 255)]
  [TestCase(GradientSpread.Repeat, 127, 127)]
  [TestCase(GradientSpread.Reflect, 127, 127)]
  public void Given_AShortGradient_When_Painted_Then_TheSpreadFillsTheRest(GradientSpread spread, int there, int further) {
    var (_, pixel) = Paint(Filled(new LinearGradientFill(new(0, 0), new(0.2f, 0), new(Color.Black, 0), new(Color.White, 1)) { Spread = spread }));

    using (Assert.EnterMultipleScope()) {
      Assert.That(pixel(30, 0).R, Is.EqualTo(there).Within(8));
      Assert.That(pixel(50, 0).R, Is.EqualTo(further).Within(8));
      Assert.That(pixel(25, 0).R, Is.EqualTo(spread switch { GradientSpread.Pad => 255, GradientSpread.Repeat => 70, _ => 185 }).Within(8));
    }
  }

  [Test]
  public void Given_ARadialGradient_When_Painted_Then_ItGoesFromItsOriginToItsEllipse() {
    var even = Paint(Filled(new RadialGradientFill(new(0.5f, 0.5f), new(0.5f, 0.5f), 0.5f, 0.5f, new(Color.Black, 0), new(Color.White, 1)))).Pixel;
    var moved = Paint(Filled(new RadialGradientFill(new(0.5f, 0.5f), new(0.25f, 0.5f), 0.5f, 0.5f, new(Color.Black, 0), new(Color.White, 1)))).Pixel;

    using (Assert.EnterMultipleScope()) {
      Assert.That(even(50, 50).R, Is.LessThan(6));
      Assert.That(even(74, 50).R, Is.EqualTo(126).Within(3));
      Assert.That(even(1, 1).R, Is.EqualTo(255));
      Assert.That(moved(25, 50).R, Is.LessThan(12));
      Assert.That(moved(12, 50).R, Is.EqualTo(127).Within(6), "half the way to the near edge");
      Assert.That(moved(62, 50).R, Is.EqualTo(127).Within(6), "half the way to the far edge");
    }
  }

  [Test]
  public void Given_TwoStopsInOnePlace_When_Painted_Then_TheEdgeIsHard() {
    var (_, pixel) = Paint(Filled(new LinearGradientFill(new(0, 0), new(1, 0), new(Color.Red, 0), new(Color.Red, 0.5f), new(Color.Blue, 0.5f), new(Color.Blue, 1))));

    Assert.That((pixel(49, 0), pixel(50, 0)), Is.EqualTo((Color.FromArgb(255, 0, 0), Color.FromArgb(0, 0, 255))));
  }

  [Test]
  public void Given_AnOutlineOverAFill_When_Painted_Then_ItLiesInsideTheControlOverTheFill() {
    var (_, pixel) = Paint(new() { Size = new(30, 30), FillColor = Color.Blue, StrokeColor = Color.Red, StrokeThickness = 2.5f });

    using (Assert.EnterMultipleScope()) {
      Assert.That(pixel(0, 15), Is.EqualTo(Color.FromArgb(255, 0, 0)));
      Assert.That(pixel(1, 15), Is.EqualTo(Color.FromArgb(255, 0, 0)));
      Assert.That(pixel(2, 15), Is.EqualTo(Color.FromArgb(128, 0, 127)).Or.EqualTo(Color.FromArgb(127, 0, 128)));
      Assert.That(pixel(3, 15), Is.EqualTo(Color.FromArgb(0, 0, 255)));
    }
  }

  private static (Form Form, HeadlessCanvasPeer[] Canvases) Show(params ShapeBox[] shapes) {
    var backend = new HeadlessBackend();
    var form = new Form { ClientSize = new(200, 200) };
    form.Controls.AddRange(shapes);
    Application.Run(form, backend);
    return (form, backend.Created.OfType<HeadlessCanvasPeer>().ToArray());
  }

  [Test]
  public void Given_AShapeOverAnother_When_Painted_Then_TheLowerOneShowsAroundTheUpperOne() {
    var low = new ShapeBox { Bounds = new(10, 10, 50, 50), FillColor = Color.Blue };
    var high = new ShapeBox { Bounds = new(30, 20, 50, 50), Kind = ShapeKind.Ellipse, FillColor = Color.Red };
    var (_, canvases) = Show(low, high);

    using (Assert.EnterMultipleScope()) {
      var upper = canvases[1].RaisePaint().Operations.Where(static o => o.StartsWith("fill", StringComparison.Ordinal)).Skip(1);
      Assert.That(upper, Is.EqualTo(new[] { "fill #FF0000FF -20,-10,50,50", "fillellipse #FFFF0000 0,0,50,50" }));
      Assert.That(canvases[0].RaisePaint().Operations, Has.None.Contain("#FFFF0000"), "what lies over it is not its to draw");

      high.BackColor = Color.White;
      Assert.That(canvases[1].RaisePaint().Operations, Has.None.Contain("#FF0000FF"), "its own background hides it");
    }
  }

  [Test]
  public void Given_AShapeUnderAnother_When_ItChangesMovesOrHides_Then_TheUpperOneRepaints() {
    var low = new ShapeBox { Bounds = new(10, 10, 50, 50), FillColor = Color.Blue };
    var high = new ShapeBox { Bounds = new(30, 20, 50, 50), FillColor = Color.Red };
    var (form, canvases) = Show(low, high);

    foreach (var change in (Action[])[() => low.FillColor = Color.Green, () => low.Left = 20, () => low.Visible = false, () => form.Controls.Remove(low)]) {
      var before = canvases[1].InvalidateCount;
      change();
      Assert.That(canvases[1].InvalidateCount, Is.GreaterThan(before));
    }
  }

  [Test]
  public void Given_APathWithAGradient_When_RepaintedOnAPlainSurface_Then_NothingIsAllocated() {
    var shape = Path("M0,10 A10,10 0 0 1 20,10 C20,20 0,20 0,10 Z");
    shape.Fill = new LinearGradientFill(new(0, 0), new(1, 1), new(Color.Red, 0), new(Color.Blue, 1));
    (shape.StrokeColor, shape.StrokeJoin, shape.DashPattern) = (Color.Black, StrokeJoin.Round, [2, 1]);

    var g = new NullGraphics();
    shape.DrawTo(g);
    shape.DrawTo(g);
    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 100; ++i)
      shape.DrawTo(g);

    // DrawTo itself makes the arguments of the paint.
    Assert.That((GC.GetAllocatedBytesForCurrentThread() - before) / 100, Is.LessThan(200));
  }
}
