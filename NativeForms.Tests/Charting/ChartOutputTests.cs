using System.Drawing;
using System.Linq;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Charts written to picture files and printed, as in DataVisualization (#1098).</summary>
[TestFixture]
internal sealed class ChartOutputTests {
  private Chart _chart = null!;
  private HeadlessBackend _backend = null!;
  private HeadlessCanvasPeer _peer = null!;

  [SetUp]
  public void SetUp() {
    _chart = new Chart { Bounds = new(20, 30, 400, 200), ShowLegend = false, ChartType = ChartType.Column };
    var series = _chart.Series.Add("Sales");
    foreach (var y in (double[])[3, 8, 5, 6])
      series.Points.AddY(y);
    _backend = new HeadlessBackend { PrintSystem = new() };
    var form = new Form { Bounds = new(0, 0, 1100, 800) };
    form.Controls.Add(_chart);
    Application.Run(form, _backend);
    _peer = _backend.Created.OfType<HeadlessCanvasPeer>().Single();
  }

  [TestCase(ChartImageFormat.Png, "89504E47")]
  [TestCase(ChartImageFormat.Jpeg, "FFD8")]
  [TestCase(ChartImageFormat.Bmp, "424D")]
  [TestCase(ChartImageFormat.Tiff, "49492A00")]
  [TestCase(ChartImageFormat.Gif, "474946383961")]
  public void Given_AChart_When_Saved_Then_TheStreamHoldsThatFormatAndThePictureIsReleased(ChartImageFormat format, string start) {
    using var stream = new MemoryStream();

    _chart.SaveImage(stream, format);

    var surface = _backend.LastBitmapSurface!;
    Assert.Multiple(() => {
      Assert.That(Convert.ToHexString(stream.ToArray()), Does.StartWith(start));
      Assert.That((surface.Width, surface.Height), Is.EqualTo((400, 200)));
      Assert.That(surface.IsDisposed);
      Assert.That(stream.CanWrite, "the stream stays the caller's");
    });
  }

  [Test]
  public void Given_AnAnimatedChartUnderThePointer_When_Drawn_Then_ThePictureShowsAllDataWithoutTheHover() {
    using var before = _chart.CreateImage();
    var expected = ((HeadlessBitmapSurface)before).Recording.Operations.ToArray();
    _chart.EnableAnimation = true;
    _chart.Animate();
    var bar = _chart.Series[0].Geometry.Hits[1];
    _peer.RaiseMouseMove(bar.X + bar.Width / 2, bar.Y + bar.Height / 2);

    using var after = _chart.CreateImage();

    Assert.That(_chart.HoveredPoint, Is.Not.Null);
    Assert.That(((HeadlessBitmapSurface)after).Recording.Operations, Is.EqualTo(expected));
  }

  [Test]
  public void Given_AnEncoderOfTheCallers_When_Saved_Then_ItGetsThePictureAndTheStream() {
    using var stream = new MemoryStream();
    Size size = default;

    _chart.SaveImage(stream, (picture, target) => {
      size = new(picture.Width, picture.Height);
      target.WriteByte(42);
    });

    Assert.That((size, stream.ToArray()), Is.EqualTo((new Size(400, 200), new byte[] { 42 })).Using<(Size, byte[])>(static (a, b) => a.Item1 == b.Item1 && a.Item2.SequenceEqual(b.Item2)));
  }

  [TestCase(ChartImageFormat.Tiff, 40)]
  [TestCase(ChartImageFormat.Gif, 16)]
  public void Given_APictureOfScatteredColours_When_EncodedLossless_Then_TheReadersGetItBack(ChartImageFormat format, int side) {
    var pixels = new int[side * side];
    for (var i = 0; i < pixels.Length; ++i)
      pixels[i] = unchecked((int)0xFF000000) | i * 2654435 & 0xFFFFFF;

    Assert.That(this.Decode(ChartImageWriter.Encode(side, side, pixels, format)), Is.EqualTo(pixels));
  }

  [Test]
  public void Given_AGradientOfMoreColoursThanAGifHolds_When_Encoded_Then_NoStepIsVisible() {
    var pixels = new int[60 * 40];
    for (var i = 0; i < pixels.Length; ++i)
      pixels[i] = Color.FromArgb(i / 60 * 6, 128 + i % 60, 255 - i / 60 * 6).ToArgb();

    var decoded = this.Decode(ChartImageWriter.Encode(60, 40, pixels, ChartImageFormat.Gif));

    var worst = decoded.Zip(pixels, static (a, b) => Enumerable.Range(0, 3).Max(c => Math.Abs((a >> c * 8 & 255) - (b >> c * 8 & 255)))).Max();
    Assert.That(worst, Is.LessThanOrEqualTo(8));
  }

  private int[] Decode(byte[] bytes) {
    BackendRegistry.Clear();
    BackendRegistry.Register(_backend);
    try {
      using var image = IImage.FromStream(new MemoryStream(bytes));
      var pixels = new int[image.Width * image.Height];
      Assert.That(image.TryCopyPixels(pixels));
      return pixels;
    } finally {
      BackendRegistry.Clear();
    }
  }

  [Test]
  public void Given_AChart_When_Printed_Then_ItFillsTheMarginsInItsProportionsAndCentred() {
    var document = _chart.Printing.PrintDocument;
    document.DefaultPageSettings.PaperSize = PaperSize.FromKind(PaperKind.Letter);

    var page = document.RenderPreview(_backend).Single();
    var output = new RecordingGraphics();
    page.Render(output, 1, 1);

    // 650 × 900 hundredths of an inch between the margins; 2 : 1 as the chart is.
    Assert.That(output.Operations[0], Is.EqualTo("clip 100,387,650,325"));
  }

  [Test]
  public void Given_AChart_When_PaintedElsewhere_Then_ItIsLaidOutForThatPlaceAndTheWindowKeepsItsLayout() {
    _chart.UpdateLayout();
    var before = _chart.Series[0].Geometry.Hits[1];
    var output = new RecordingGraphics();

    _chart.Printing.PrintPaint(output, new(1000, 500, 800, 600));

    Assert.That(output.Operations[0], Is.EqualTo("clip 1000,500,800,600"));
    Assert.That(output.TextRects.All(static t => t.Bounds.X >= 1000 && t.Bounds.Right <= 1800 && t.Bounds.Y >= 500 && t.Bounds.Bottom <= 1100));
    _chart.UpdateLayout();
    Assert.That(_chart.Series[0].Geometry.Hits[1], Is.EqualTo(before));
  }

  [Test]
  public void Given_ADocumentOfTheApplications_When_Set_Then_TheChartDoesNotDrawOnIt() {
    var own = new PrintDocument(_backend);
    _chart.Printing.PrintDocument = own;

    _chart.Printing.Print(false);

    Assert.That(((HeadlessPrintSystem)_backend.PrintSystem!).Jobs.Single().Pages[0].Output.Operations, Is.Empty);
  }
}
