using System.Drawing;
using System.IO;
using System.Linq;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Images over surfaces, for markers, in legends and as annotations, and patterns of surfaces, as in DataVisualization (#1096, #1098).</summary>
[TestFixture]
internal sealed class ChartImageTests {
  private const int Red = unchecked((int)0xFFFF0000), Blue = unchecked((int)0xFF0000FF);

  private Chart _chart = null!;
  private ChartSeries _series = null!;
  private HeadlessBackend _backend = null!;
  private HeadlessCanvasPeer _peer = null!;
  private HeadlessImage _picture = null!;

  [SetUp]
  public void SetUp() {
    _chart = new Chart { Bounds = new(0, 0, 400, 200), ShowLegend = false };
    _chart.ChartAreas.Add("Main");
    _series = _chart.Series.Add("Sales");
    _series.ChartType = ChartType.Column;
    foreach (var y in (double[])[3, 8, 5])
      _series.Points.AddY(y);
    _backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1100, 800) };
    form.Controls.Add(_chart);
    Application.Run(form, _backend);
    _peer = _backend.Created.OfType<HeadlessCanvasPeer>().Single();
    _picture = new(20, 10, Enumerable.Repeat(Blue, 200).ToArray());
    _picture.Pixels![0] = Red;
    _chart.Images.Add(new NamedImage("Logo", _picture));
  }

  private string[] Images() => [.. _peer.RaisePaint().Operations.Where(static o => o.StartsWith("image "))];

  [TestCase(ChartImageAlignmentStyle.TopLeft, 0, 0)]
  [TestCase(ChartImageAlignmentStyle.Right, 380, 95)]
  [TestCase(ChartImageAlignmentStyle.Bottom, 190, 190)]
  [TestCase(ChartImageAlignmentStyle.Center, 190, 95)]
  public void Given_AnUnscaledImage_When_Painted_Then_ItLiesWhereAligned(ChartImageAlignmentStyle alignment, int x, int y) {
    _chart.BackImage = "Logo";
    _chart.BackImageWrapMode = ChartImageWrapMode.Unscaled;
    _chart.BackImageAlignment = alignment;

    Assert.That(this.Images(), Is.EqualTo(new[] { $"image 20x10 @{x},{y},20,10" }));
  }

  [TestCase(ChartImageWrapMode.Tile, PatternWrap.Tile)]
  [TestCase(ChartImageWrapMode.TileFlipXY, PatternWrap.TileFlipXY)]
  public void Given_ARepeatedImage_When_Painted_Then_ItsPixelsArePatternOfTheSurface(ChartImageWrapMode mode, PatternWrap wrap) {
    _chart.BackImage = "Logo";
    _chart.BackImageWrapMode = mode;

    var pattern = _peer.RaisePaint().FilledPatterns.Single();
    Assert.That((pattern.Width, pattern.Height, pattern.Wrap), Is.EqualTo((20, 10, wrap)));
    Assert.That(pattern.Argb, Is.EqualTo(_picture.Pixels));
  }

  [Test]
  public void Given_EveryKindOfSurface_When_ItHasAnImage_Then_ItIsDrawnOnce() {
    var (title, legend) = (new ChartTitle("Year"), _chart.Legends.Add("Key"));
    _chart.Titles.Add(title);
    var strip = new ChartStripLine { IntervalOffset = 2, StripWidth = 3 };
    _chart.ChartAreas[0].YAxis.StripLines.Add(strip);
    Assert.That(this.Images(), Is.Empty);

    foreach (var element in (ChartSurfaceElement[])[_chart.ChartAreas[0], title, legend])
      (element.BackImage, element.BackImageWrapMode) = ("Logo", ChartImageWrapMode.Scaled);
    (strip.BackImage, strip.BackImageWrapMode) = ("Logo", ChartImageWrapMode.Scaled);

    var plot = _chart.ChartAreas[0].Context.PlotArea;
    var drawn = this.Images();
    Assert.That(drawn, Has.Length.EqualTo(4));
    Assert.That(drawn, Does.Contain($"image 20x10 @{plot.X},{plot.Y},{plot.Width},{plot.Height}"));
    Assert.That(drawn, Does.Contain($"image 20x10 @{legend.Bounds.X},{legend.Bounds.Y},{legend.Bounds.Width},{legend.Bounds.Height}"));
  }

  [Test]
  public void Given_ATransparentColour_When_Painted_Then_ItIsLeftOutOfACopy() {
    _chart.BackImage = "Logo";
    _chart.BackImageWrapMode = ChartImageWrapMode.Scaled;
    _chart.BackImageTransparentColor = Color.Red;

    var drawn = (HeadlessImage)_peer.RaisePaint().DrawnImages.Single();
    Assert.That((drawn.Pixels![0], drawn.Pixels[1], _picture.Pixels![0]), Is.EqualTo((0, Blue, Red)));
  }

  [Test]
  public void Given_APathToAFile_When_Painted_Then_ItIsReadOnceAndAMissingOneDrawsNothing() {
    var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"chart-{Guid.NewGuid():N}.png");
    File.WriteAllBytes(path, ChartImageWriter.Encode(2, 1, [Red, Blue], ChartImageFormat.Png));
    try {
      _chart.BackImage = path;
      _chart.BackImageWrapMode = ChartImageWrapMode.Scaled;
      var first = _peer.RaisePaint().DrawnImages.Single();

      File.Delete(path);
      Assert.That(_peer.RaisePaint().DrawnImages.Single(), Is.SameAs(first));
      Assert.That(((HeadlessImage)first).Pixels, Is.EqualTo(new[] { Red, Blue }));

      _chart.BackImage = path + "x";
      Assert.That(this.Images(), Is.Empty);
    } finally {
      File.Delete(path);
    }
  }

  [Test]
  public void Given_ASeriesAndAPoint_When_TheyHaveImages_Then_ThePointsOwnComesFirst() {
    _chart.Images.Add(new NamedImage("Other", new HeadlessImage(7, 7, new int[49])));
    (_series.BackImage, _series.BackImageWrapMode) = ("Logo", ChartImageWrapMode.Scaled);
    _series.Points[1].BackImage = "Other";

    var drawn = this.Images();
    var bars = _series.Geometry.Rects;
    Assert.That(drawn, Is.EqualTo(new[] { At("20x10", bars[0]), At("7x7", bars[1]), At("20x10", bars[2]) }));

    static string At(string image, Rectangle box) => $"image {image} @{box.X},{box.Y},{box.Width},{box.Height}";
  }

  [Test]
  public void Given_ASlice_When_ItHasAnImage_Then_TheImageIsClippedToIt() {
    _series.ChartType = ChartType.Pie;
    (_series.Points[0].BackImage, _series.Points[0].BackImageWrapMode) = ("Logo", ChartImageWrapMode.Scaled);

    var drawn = _peer.RaisePaint().Operations;
    var at = drawn.FindIndex(static o => o.StartsWith("image 20x10"));
    Assert.That(at, Is.Positive);
    Assert.That(drawn[at - 2], Does.StartWith("clippath"));
  }

  [Test]
  public void Given_AMarkerImage_When_Painted_Then_ItStandsAtThePointAndInTheLegend() {
    _chart.Legends.Add("Key");
    _series.ChartType = ChartType.Line;
    _series.MarkerImage = "Logo";
    _series.ShadowOffset = 2;
    _series.Points[2].MarkerStyle = ChartMarkerStyle.Square;

    var graphics = _peer.RaisePaint();
    var at = _series.Geometry.Markers[0];
    Assert.That(graphics.Operations, Does.Contain($"image 20x10 @{at.X - 10},{at.Y - 5},20,10"));
    Assert.That(graphics.Operations, Does.Contain($"image 20x10 @{at.X - 8},{at.Y - 3},20,10"));
    Assert.That(graphics.DrawnImages, Has.Count.EqualTo(7), "three with their shadows, and the legend's");
    Assert.That(((HeadlessImage)graphics.DrawnImages[0]).Pixels![1], Is.EqualTo(0x7F00003F), "a quarter as bright, half as opaque");
  }

  [Test]
  public void Given_ABubble_When_ItsMarkerIsAnImage_Then_TheImageTakesItsSize() {
    _series.ChartType = ChartType.Bubble;
    _series.MarkerImage = "Logo";

    var drawn = this.Images();
    var box = _series.Geometry.Rects[0];
    Assert.That(drawn[0], Is.EqualTo($"image 20x10 @{box.X},{box.Y},{box.Width},{box.Height}"));
  }

  [Test]
  public void Given_LegendImages_When_Painted_Then_CellsAndItemsShowThem() {
    var legend = _chart.Legends.Add("Key");
    legend.CustomItems.Add(new LegendItem("Total", Color.Green, "Logo"));
    Assert.That(this.Images(), Has.Length.EqualTo(1));

    var row = new LegendItem();
    row.Cells.Add(new LegendCell(LegendCellType.Image, "Logo"));
    row.Cells.Add(new LegendCell(LegendCellType.Image, "Logo") { ImageSize = new(200, 100) });
    legend.CustomItems.Clear();
    legend.CustomItems.Add(row);

    var drawn = this.Images();
    Assert.That(drawn, Has.Length.EqualTo(2));
    Assert.That(drawn[0], Does.EndWith(",20,10"), "its own size");
    Assert.That(drawn[1], Does.Not.EndWith(",20,10"));
  }

  [Test]
  public void Given_AnImageAnnotation_When_LaidOut_Then_ItHasTheSizeOfItsImage() {
    var annotation = new ImageAnnotation { X = 10, Y = 20, Image = "Logo" };
    _chart.Annotations.Add(annotation);
    Assert.That(this.Images(), Is.EqualTo(new[] { "image 20x10 @40,40,20,10" }));

    (annotation.Width, annotation.Height) = (50, 50);
    Assert.That(this.Images(), Is.EqualTo(new[] { "image 20x10 @40,40,200,100" }));
  }

  [Test]
  public void Given_PatternsOfSurfaces_When_Painted_Then_EachIsHatched() {
    var legend = _chart.Legends.Add("Key");
    legend.BackHatchStyle = _chart.ChartAreas[0].BackHatchStyle = _chart.BackHatchStyle = ChartHatchStyle.Cross;
    var strip = new ChartStripLine { IntervalOffset = 2, StripWidth = 3, BackHatchStyle = ChartHatchStyle.Wave };
    _chart.ChartAreas[0].YAxis.StripLines.Add(strip);
    Assert.That(_peer.RaisePaint().FilledPatterns, Has.Count.EqualTo(4));

    _chart.BorderSkin.SkinStyle = ChartBorderSkinStyle.FrameThin1;
    _chart.BorderSkin.BackHatchStyle = ChartHatchStyle.Plaid;
    Assert.That(_peer.RaisePaint().FilledPatterns, Has.Count.EqualTo(5));
  }

  [Test]
  public void Given_KnownImages_When_PaintedAgain_Then_NothingIsAllocatedAndTheyAreReleasedWithTheChart() {
    (_chart.BackImage, _chart.BackImageTransparentColor) = ("Logo", Color.Red);
    _chart.BackImageWrapMode = ChartImageWrapMode.Scaled;
    var made = (HeadlessImage)_peer.RaisePaint().DrawnImages.Single();

    var allocated = AllocationMeter.Measure(() => _chart.Picture("Logo", Color.Red), 100);
    Assert.That(allocated, Is.Zero);

    _chart.FindForm()!.Controls.Remove(_chart);
    _chart.Dispose();
    Assert.That((made.IsDisposed, _picture.IsDisposed), Is.EqualTo((true, false)));
  }
}
