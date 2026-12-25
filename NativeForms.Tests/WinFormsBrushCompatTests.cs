using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#572: GDI+'s hatch, texture and path-gradient brushes, filled through <see cref="PixelPattern"/>s.</summary>
[TestFixture]
internal sealed class WinFormsBrushCompatTests {
  private static (RecordingGraphics Recorder, G.Graphics Graphics) Surface() {
    var recorder = new RecordingGraphics();
    return (recorder, new G.Graphics(recorder));
  }

  private static readonly int _Fore = Color.Red.ToArgb();
  private static readonly int _Back = Color.White.ToArgb();

  /// <summary>The 8 × 8 tile of a hatch, as the surface was handed it.</summary>
  private static int[] Tile(G.HatchStyle style) {
    var (recorder, g) = Surface();
    using var brush = new G.HatchBrush(style, Color.Red, Color.White);
    g.FillRectangle(brush, 0, 0, 8, 8);
    return recorder.FilledPatterns.Single().Argb;
  }

  /// <summary>The tile as eight rows of 'X' for the foreground and '.' for the background.</summary>
  private static string[] Picture(int[] tile) {
    var rows = new string[8];
    for (var y = 0; y < 8; ++y)
      rows[y] = string.Concat(Enumerable.Range(0, 8).Select(x => tile[(y * 8) + x] == _Fore ? 'X' : tile[(y * 8) + x] == _Back ? '.' : '+'));
    return rows;
  }

  [Test]
  public void Given_AHorizontalHatch_Then_TheTopRowOfEachTileIsTheLine() {
    Assert.That(Picture(Tile(G.HatchStyle.Horizontal)), Is.EqualTo(new[] {
      "XXXXXXXX", "........", "........", "........", "........", "........", "........", "........",
    }));
  }

  [Test]
  public void Given_AVerticalHatchAndACross_Then_TheLeftColumnAndTheTopRowAreTheLines() {
    Assert.Multiple(() => {
      Assert.That(Picture(Tile(G.HatchStyle.Vertical)), Is.All.EqualTo("X......."));
      Assert.That(Picture(Tile(G.HatchStyle.Cross)), Is.EqualTo(new[] {
        "XXXXXXXX", "X.......", "X.......", "X.......", "X.......", "X.......", "X.......", "X.......",
      }));
      Assert.That(Tile(G.HatchStyle.LargeGrid), Is.EqualTo(Tile(G.HatchStyle.Cross)));
    });
  }

  [Test]
  public void Given_APercentHatch_Then_ItCoversThatShareOfTheTile() {
    Assert.Multiple(() => {
      Assert.That(Tile(G.HatchStyle.Percent50).Count(p => p == _Fore), Is.EqualTo(32));
      Assert.That(Tile(G.HatchStyle.Percent25).Count(p => p == _Fore), Is.EqualTo(16));
      Assert.That(Tile(G.HatchStyle.Percent05).Count(p => p == _Fore), Is.EqualTo(2));
      Assert.That(Picture(Tile(G.HatchStyle.SmallCheckerBoard))[0], Is.EqualTo("X..XX..X"));
    });
  }

  [Test]
  public void Given_AForwardDiagonal_Then_ItRunsTopLeftToBottomRightAndIsAntiAliased() {
    var tile = Tile(G.HatchStyle.ForwardDiagonal);
    var line = Color.FromArgb(tile[0]);
    var beside = Color.FromArgb(tile[1]);

    Assert.Multiple(() => {
      for (var i = 0; i < 8; ++i)
        Assert.That(tile[(i * 8) + i], Is.EqualTo(tile[0]), $"the diagonal at {i}");
      Assert.That(line.G, Is.EqualTo(22), "√2 − ½ of red over white");
      Assert.That(beside.G, Is.EqualTo(191), "a quarter of red beside the line");
      Assert.That(tile[4], Is.EqualTo(_Back), "away from the line");
    });
  }

  [Test]
  public void Given_EveryHatchStyle_Then_EachHasItsOwnTile() {
    var tiles = Enum.GetValues<G.HatchStyle>().Distinct().Select(s => string.Join(",", Tile(s))).ToList();

    Assert.Multiple(() => {
      Assert.That(tiles, Has.Count.EqualTo(53));
      Assert.That(tiles.Distinct().Count(), Is.EqualTo(53));
    });
  }

  [Test]
  public void Given_AStyleOutOfRange_Then_TheBrushIsRefused() {
    Assert.Throws<ArgumentException>(() => _ = new G.HatchBrush((G.HatchStyle)53, Color.Red));
  }

  [Test]
  public void Given_AHatchUnderATransform_Then_ItStaysOnTheDeviceGridFromTheRenderingOrigin() {
    var (recorder, g) = Surface();
    using var brush = new G.HatchBrush(G.HatchStyle.Cross, Color.Red);
    g.ScaleTransform(2, 2);
    g.RenderingOrigin = new Point(3, 5);

    g.FillRectangle(brush, 1, 1, 4, 4);

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Is.EqualTo(new[] { "fillpattern 8x8 Tile 1,0,0,1,3,5 2,2 10,2 10,10 2,10 Winding" }));
      Assert.That(brush.BackgroundColor, Is.EqualTo(Color.Black), "the default background");
    });
  }

  [Test]
  public void Given_AHatchBrush_Then_EveryFillingCallFillsWithThePattern() {
    var (recorder, g) = Surface();
    using var brush = new G.HatchBrush(G.HatchStyle.Weave, Color.Red);
    using var path = new G.GraphicsPath();
    path.AddRectangle(new RectangleF(0, 0, 5, 5));
    path.AddRectangle(new RectangleF(1, 1, 2, 2));

    g.FillEllipse(brush, 0, 0, 10, 10);
    g.FillPolygon(brush, [new PointF(0, 0), new PointF(5, 0), new PointF(5, 5)]);
    g.FillPie(brush, 0, 0, 10, 10, 0, 90);
    g.FillPath(brush, path);
    g.FillRegion(brush, new G.Region(new Rectangle(0, 0, 3, 3)));

    Assert.Multiple(() => {
      Assert.That(recorder.Operations, Has.Count.EqualTo(5));
      Assert.That(recorder.Operations, Is.All.StartWith("fillpattern 8x8 Tile "));
      Assert.That(recorder.Operations[3], Does.Contain(" | ").And.EndWith("Alternate"), "a path keeps its figures and its rule");
    });
  }

  // ---- texture ----------------------------------------------------------------------------------

  private sealed class Picture3x2 : IImage {
    public static readonly int[] Pixels = [1, 2, 3, 4, 5, 6];
    public int Width => 3;
    public int Height => 2;
    public void Dispose() { }
    public bool TryCopyPixels(Span<int> argb) {
      Pixels.CopyTo(argb);
      return true;
    }
  }

  private sealed class Opaque(int width, int height) : IImage {
    public int Width => width;
    public int Height => height;
    public void Dispose() { }
  }

  [Test]
  public void Given_ATextureBrush_Then_ItFillsWithTheImagesPixelsUnderItsAndTheWorldsTransform() {
    var (recorder, g) = Surface();
    using var brush = new G.TextureBrush(new Picture3x2(), G.WrapMode.TileFlipY);
    brush.TranslateTransform(2, 0);
    g.TranslateTransform(10, 20);

    g.FillRectangle(brush, 0, 0, 6, 4);

    Assert.Multiple(() => {
      var (argb, width, height, transform, wrap) = recorder.FilledPatterns.Single();
      Assert.That((argb, width, height, wrap), Is.EqualTo((Picture3x2.Pixels, 3, 2, PatternWrap.TileFlipY)));
      Assert.That(transform, Is.EqualTo(Matrix3x2.CreateTranslation(12, 20)), "the brush's offset, then the world's");
      Assert.That(brush.Transform.Elements, Is.EqualTo(new[] { 1f, 0, 0, 1, 2, 0 }));
    });
  }

  [Test]
  public void Given_ATextureOfPartOfAnImage_Then_OnlyThatPartIsRepeated() {
    var (recorder, g) = Surface();
    using var brush = new G.TextureBrush(new Picture3x2(), new Rectangle(1, 0, 2, 2));

    g.FillRectangle(brush, 0, 0, 4, 4);

    Assert.Multiple(() => {
      Assert.That(recorder.FilledPatterns.Single().Argb, Is.EqualTo(new[] { 2, 3, 5, 6 }));
      Assert.Throws<ArgumentOutOfRangeException>(() => _ = new G.TextureBrush(new Picture3x2(), new Rectangle(2, 0, 2, 2)));
    });
  }

  [Test]
  public void Given_ATextureOfAnImageWithoutPixels_Then_NothingIsFilled() {
    var (recorder, g) = Surface();
    using var brush = new G.TextureBrush(new Opaque(4, 4));

    g.FillRectangle(brush, 0, 0, 4, 4);

    Assert.That(recorder.Operations, Is.Empty);
  }

  // ---- path gradient ----------------------------------------------------------------------------

  /// <summary>A square of 20 × 20 from the origin, white in the centre, black on the boundary.</summary>
  private static G.PathGradientBrush Square() => new([new PointF(0, 0), new PointF(20, 0), new PointF(20, 20), new PointF(0, 20)]) {
    CenterColor = Color.White,
    SurroundColors = [Color.Black],
  };

  private static int Pixel((int[] Argb, int Width, int Height, Matrix3x2 Transform, PatternWrap Wrap) pattern, int x, int y)
      => pattern.Argb[((y - (int)pattern.Transform.M32) * pattern.Width) + x - (int)pattern.Transform.M31];

  [Test]
  public void Given_APathGradient_Then_ItRunsFromTheCentreColourToTheSurroundColour() {
    var (recorder, g) = Surface();
    using var brush = Square();

    g.FillRectangle(brush, 0, 0, 20, 20);

    var pattern = recorder.FilledPatterns.Single();
    Assert.Multiple(() => {
      Assert.That((pattern.Width, pattern.Height, pattern.Wrap), Is.EqualTo((20, 20, PatternWrap.Clamp)));
      Assert.That(Color.FromArgb(Pixel(pattern, 10, 10)).R, Is.GreaterThan(240), "the centre");
      Assert.That(Color.FromArgb(Pixel(pattern, 0, 10)).R, Is.LessThan(20), "the boundary");
      Assert.That(Color.FromArgb(Pixel(pattern, 5, 10)).R, Is.InRange(115, 140), "halfway");
      Assert.That(brush.CenterPoint, Is.EqualTo(new PointF(10, 10)), "the mean of the points");
      Assert.That(brush.Rectangle, Is.EqualTo(new RectangleF(0, 0, 20, 20)));
    });
  }

  [Test]
  public void Given_SurroundColoursPerPoint_Then_TheBoundaryBlendsBetweenNeighbours() {
    var (recorder, g) = Surface();
    using var brush = Square();
    brush.SurroundColors = [Color.Red, Color.Blue, Color.Blue, Color.Red];

    g.FillRectangle(brush, 0, 0, 20, 20);

    var pattern = recorder.FilledPatterns.Single();
    var top = Color.FromArgb(Pixel(pattern, 10, 0));
    Assert.Multiple(() => {
      Assert.That(Color.FromArgb(Pixel(pattern, 1, 0)).R, Is.GreaterThan(200), "red at the first point");
      Assert.That(Color.FromArgb(Pixel(pattern, 18, 0)).B, Is.GreaterThan(200), "blue at the second");
      Assert.That((top.R, top.B), Is.EqualTo((top.R, top.B)).And.Matches<(byte R, byte B)>(c => Math.Abs(c.R - c.B) < 40), "a mix between");
      Assert.Throws<ArgumentException>(() => brush.SurroundColors = [Color.Red, Color.Red, Color.Red, Color.Red, Color.Red]);
    });
  }

  [Test]
  public void Given_ABlend_Then_ItShapesTheFallOff() {
    var (recorder, g) = Surface();
    using var brush = Square();
    brush.Blend = new G.Blend(2) { Factors = [0, 0], Positions = [0, 1] };

    g.FillRectangle(brush, 0, 0, 20, 20);

    Assert.That(Color.FromArgb(Pixel(recorder.FilledPatterns.Single(), 10, 10)).R, Is.LessThan(5), "no centre colour anywhere");
  }

  [Test]
  public void Given_InterpolationColours_Then_TheyReplaceTheCentreAndSurroundColours() {
    var (recorder, g) = Surface();
    using var brush = Square();
    brush.InterpolationColors = new G.ColorBlend(3) { Colors = [Color.Red, Color.Lime, Color.Blue], Positions = [0, 0.5f, 1] };

    g.FillRectangle(brush, 0, 0, 20, 20);

    var pattern = recorder.FilledPatterns.Single();
    Assert.Multiple(() => {
      Assert.That(Color.FromArgb(Pixel(pattern, 0, 10)).R, Is.GreaterThan(200), "red at the boundary");
      Assert.That(Color.FromArgb(Pixel(pattern, 5, 10)).G, Is.GreaterThan(200), "green halfway");
      Assert.That(Color.FromArgb(Pixel(pattern, 10, 10)).B, Is.GreaterThan(200), "blue at the centre");
    });
  }

  [Test]
  public void Given_FocusScales_Then_TheCentreColourCoversThatShare() {
    var (recorder, g) = Surface();
    using var brush = Square();
    brush.FocusScales = new PointF(0.5f, 0.5f);

    g.FillRectangle(brush, 0, 0, 20, 20);

    Assert.That(Color.FromArgb(Pixel(recorder.FilledPatterns.Single(), 7, 10)).R, Is.GreaterThan(240), "inside half the path is all centre colour");
  }

  [Test]
  public void Given_TheBellAndTriangleShapes_Then_TheyPeakAtTheFocus() {
    using var brush = Square();

    brush.SetBlendTriangularShape(0.25f, 0.8f);
    var triangle = brush.Blend!;
    brush.SetSigmaBellShape(0.5f);
    var bell = brush.Blend!;

    Assert.Multiple(() => {
      Assert.That(triangle.Positions, Is.EqualTo(new[] { 0, 0.25f, 1 }));
      Assert.That(triangle.Factors, Is.EqualTo(new[] { 0, 0.8f, 0 }));
      Assert.That(bell.Positions, Has.Length.EqualTo(33));
      Assert.That(bell.Factors[16], Is.EqualTo(1f));
      Assert.That(bell.Factors[0], Is.Zero);
      Assert.That(bell.Factors[8], Is.EqualTo(0.5f).Within(0.01f), "half way up the bell at half the focus");
      Assert.That(bell.Factors[4], Is.EqualTo(bell.Factors[28]).Within(1e-6f), "symmetric");
    });
  }

  [Test]
  public void Given_TheBellShape_Then_ItFollowsTheNormalDistributionToTwoStandardDeviations() {
    using var brush = Square();

    brush.SetSigmaBellShape(0.5f);

    // Factor 4 of 33 sits one standard deviation below the peak: (erf(-1/√2) - erf(-√2)) / (2 erf(√2)).
    Assert.That(brush.Blend!.Factors[4], Is.EqualTo(0.142384).Within(1e-5));
  }

  [Test]
  public void Given_APathGradientUnderATransform_Then_ItIsComputedInDevicePixels() {
    var (recorder, g) = Surface();
    using var brush = Square();
    g.TranslateTransform(100, 50);

    g.FillRectangle(brush, 0, 0, 20, 20);

    var pattern = recorder.FilledPatterns.Single();
    Assert.Multiple(() => {
      Assert.That(pattern.Transform, Is.EqualTo(Matrix3x2.CreateTranslation(100, 50)));
      Assert.That(Color.FromArgb(Pixel(pattern, 110, 60)).R, Is.GreaterThan(240));
    });
  }

  [Test]
  public void Given_WarmRepaintsWithPatternBrushes_Then_NothingIsAllocated() {
    var surface = new NullGraphics();
    using var hatch = new G.HatchBrush(G.HatchStyle.Trellis, Color.Red);
    using var texture = new G.TextureBrush(new Picture3x2());
    using var gradient = Square();

    var g = new G.Graphics(surface);

    void Paint() {
      g.FillRectangle(hatch, 0, 0, 30, 30);
      g.FillEllipse(texture, 0, 0, 30, 30);
      g.FillRectangle(gradient, 0, 0, 20, 20);
    }

    Paint();
    Paint();
    var before = GC.GetAllocatedBytesForCurrentThread();
    Paint();

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }
}
