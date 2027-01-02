using System.Buffers.Binary;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Text;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Charting;

/// <summary>Charts written as enhanced metafiles: the records of [MS-EMF] and what they hold (#1098).</summary>
[TestFixture]
internal sealed class ChartMetafileTests {
  private static Size Measure(string text, Font font) => new(text.Length * 7, 16);

  /// <summary>The records of a file as their types and data; checks the sizes, the header and the end.</summary>
  private static List<(int Type, byte[] Data)> Records(byte[] file) {
    var records = new List<(int, byte[])>();
    for (var at = 0; at < file.Length;) {
      var (type, size) = (Int(file, at), Int(file, at + 4));
      Assert.That((size % 4, size >= 8, at + size <= file.Length), Is.EqualTo((0, true, true)), $"record {records.Count} of type {type}");
      records.Add((type, file[at..(at + size)]));
      at += size;
    }

    Assert.Multiple(() => {
      Assert.That((Int(file, 0), Int(file, 4), Encoding.ASCII.GetString(file, 40, 4), Int(file, 44)), Is.EqualTo((1, 108, " EMF", 0x10000)));
      Assert.That((Int(file, 48), Int(file, 52)), Is.EqualTo((file.Length, records.Count)));
      Assert.That((records[^1].Item1, Int(file, file.Length - 4)), Is.EqualTo((14, 20)));
      Assert.That((int)BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(56)), Is.EqualTo(1 + records.Count(static r => r.Item1 is 39 or 82 or 95)), "handles, with the one that is reserved");
      Assert.That(records.Count(static r => r.Item1 == 33), Is.EqualTo(records.Count(static r => r.Item1 == 34)), "every context saved comes back");
    });
    return records;
  }

  private static int Int(byte[] data, int at) => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at));

  private static List<(int Type, byte[] Data)> Draw(Action<IGraphics> draw) {
    var graphics = new MetafileGraphics(new(200, 100), Color.White, Measure);
    var before = Records(new MetafileGraphics(new(200, 100), Color.White, Measure).ToArray()).Count - 1;
    draw(graphics);
    return Records(graphics.ToArray())[before..^1];
  }

  [Test]
  public void Given_AChart_When_SavedAsMetafile_Then_ItsTextsAreTexts() {
    var chart = new Chart { Bounds = new(20, 30, 400, 200), ShowLegend = false, ChartType = ChartType.Column };
    chart.Titles.Add(new ChartTitle("Units sold"));
    var series = chart.Series.Add("Sales");
    foreach (var y in (double[])[3, 8, 5, 6])
      series.Points.AddY(y);
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 1100, 800) };
    form.Controls.Add(chart);
    Application.Run(form, backend);
    using var stream = new MemoryStream();

    chart.SaveImage(stream, ChartImageFormat.Emf);

    var file = stream.ToArray();
    var texts = Records(file).Where(static r => r.Type == 84).Select(static r => Encoding.Unicode.GetString(r.Data, Int(r.Data, 48), Int(r.Data, 44) * 2)).ToArray();
    Assert.Multiple(() => {
      Assert.That(texts, Does.Contain("Units sold").And.Contain("1").And.Contain("4"));
      Assert.That((Int(file, 16), Int(file, 20)), Is.EqualTo((399, 199)), "the size in pixels");
      Assert.That((Int(file, 32), Int(file, 36)), Is.EqualTo((10583, 5292)), "the size in hundredths of a millimetre at 96 dpi");
    });
  }

  [Test]
  public void Given_AnOpaqueArea_When_Filled_Then_ABrushAndAPolygonInSixteenths() {
    var records = Draw(static g => {
      g.FillRectangle(Color.FromArgb(1, 2, 3), new(10, 20, 30, 40));
      g.FillRectangle(Color.FromArgb(1, 2, 3), new(0, 0, 1, 1));
    });
    Assert.That(records.Select(static r => r.Type), Is.EqualTo(new[] { 39, 37, 3, 3 }), "one brush for both");
    Assert.That(Int(records[0].Data, 16), Is.EqualTo(0x030201), "red lies lowest");
    Assert.That((Int(records[2].Data, 28), Int(records[2].Data, 32), Int(records[2].Data, 44), Int(records[2].Data, 48)), Is.EqualTo((160, 320, 640, 960)));
  }

  [Test]
  public void Given_ATranslucentShape_When_Filled_Then_OnePixelIsBlendedThroughItsClip() {
    var records = Draw(static g => g.FillEllipse(Color.FromArgb(128, 255, 0, 0), new(10, 10, 20, 20)));
    Assert.That(records.Select(static r => r.Type), Is.EqualTo(new[] { 33, 59, 42, 60, 67, 114, 34 }));
    var blend = records[5].Data;
    Assert.That((Int(blend, 24), Int(blend, 28), Int(blend, 32), Int(blend, 36), Int(blend, 40), (uint)Int(blend, blend.Length - 4)), Is.EqualTo((160, 160, 320, 320, 0x01FF0000, 0x80800000)), "premultiplied, with an alpha of its own");
  }

  [Test]
  public void Given_ATranslucentLine_When_Drawn_Then_ItIsBlendedOverWhatLiesBelow() {
    var records = Draw(static g => g.DrawPolyline(Color.FromArgb(128, 255, 0, 0), [new(10, 10), new(20, 10), new(20, 30)], 2));
    Assert.That(records.Select(static r => r.Type), Is.EqualTo(new[] { 19, 33, 59, 8, 60, 67, 114, 34 }));
    var area = records[3].Data;
    Assert.Multiple(() => {
      Assert.That((Int(area, 24), Int(area, 28)), Is.EqualTo((2, 8)), "a box for each part");
      Assert.That(Enumerable.Range(0, 4).Select(i => (Int(area, 40 + i * 8), Int(area, 44 + i * 8))), Is.EquivalentTo(new[] { (144, 144), (336, 144), (336, 176), (144, 176) }));
    });
  }

  [Test]
  public void Given_APatternInARectangle_When_Filled_Then_NoClipPathIsNeeded() {
    var records = Draw(static g => g.FillPath(new PixelPattern([unchecked((int)0xFFFF0000), 0], 2, 1, Matrix3x2.Identity), [new(0, 0), new(4, 0), new(4, 2), new(0, 2)], [4]));
    Assert.That(records.Select(static r => r.Type), Is.EqualTo(new[] { 114 }));
  }

  [Test]
  public void Given_ADashedLine_When_Drawn_Then_ThePenHasItsPatternAndTheLineRunsThroughTheMiddleOfThePixels() {
    var records = Draw(static g => g.DrawLine(Color.Black, 5, 6, 50, 6, 1, DashStyle.DashDot));
    Assert.That(records.Select(static r => r.Type), Is.EqualTo(new[] { 95, 37, 4 }));
    Assert.That(Enumerable.Range(0, 5).Select(i => Int(records[0].Data, 48 + i * 4)), Is.EqualTo(new[] { 4, 48, 16, 16, 16 }));
    Assert.That((Int(records[2].Data, 28), Int(records[2].Data, 32)), Is.EqualTo((88, 104)));
  }

  [Test]
  public void Given_ATurnedText_When_Drawn_Then_ItsFontIsTurned() {
    var records = Draw(static g => g.DrawTextRotated("Units", new Font("Sans", 9, FontStyle.Bold), Color.Black, new(10, 10, 16, 80), clockwise: false));
    var font = records.Single(static r => r.Type == 82).Data;
    var text = records.Single(static r => r.Type == 84).Data;
    Assert.Multiple(() => {
      Assert.That((Int(font, 4), Int(font, 12), Int(font, 20), Int(font, 28)), Is.EqualTo((332, -192, 900, 700)));
      Assert.That(Int(text, 36) / 16, Is.InRange(9, 11), "it starts at the left");
      Assert.That(Int(text, 40) / 16, Is.InRange(66, 69), "and at the bottom of its line");
      Assert.That(Int(text, 72), Is.EqualTo(76 + 12), "the advances follow the padded text");
      Assert.That(Int(text, 88), Is.EqualTo(7 * 16));
    });
  }

  [Test]
  public void Given_NestedClips_When_TheyEnd_Then_BrushesArePickedAnew() {
    var records = Draw(static g => {
      g.FillRectangle(Color.Red, new(0, 0, 9, 9));
      g.PushClip(new(1, 1, 5, 5));
      g.FillRectangle(Color.Blue, new(0, 0, 9, 9));
      g.PopClip();
      g.FillRectangle(Color.Blue, new(0, 0, 9, 9));
    });
    Assert.That(records.Select(static r => r.Type), Is.EqualTo(new[] { 39, 37, 3, 33, 30, 39, 37, 3, 34, 37, 3 }));
  }

  [Test]
  public void Given_AnImageAndAPattern_When_Drawn_Then_TheirPixelsAreBlended() {
    int[] pixels = [unchecked((int)0xFFFF0000), 0];
    var image = new HeadlessBackend().CreateImage(2, 1, pixels);
    var records = Draw(g => {
      g.DrawImage(image, new(10, 10, 20, 10));
      g.FillPath(new PixelPattern(pixels, 2, 1, Matrix3x2.Identity), [new(0, 0), new(4, 0), new(4, 2)], [3]);
    });
    Assert.That(records.Select(static r => r.Type), Is.EqualTo(new[] { 114, 33, 59, 8, 60, 67, 114, 34 }));
    Assert.That((Int(records[0].Data, 100), Int(records[0].Data, 104), Int(records[6].Data, 100), Int(records[6].Data, 104)), Is.EqualTo((2, 1, 4, 2)));
  }
}
