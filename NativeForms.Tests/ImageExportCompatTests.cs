using System.Drawing;
using System.IO;
using System.Linq;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Charting;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>ToImage and SaveAsImage of the imported charts and diagrams (#557).</summary>
[TestFixture]
[NonParallelizable]
internal sealed class ImageExportCompatTests {
  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static Chart Chart() {
    var chart = new Chart { Bounds = new(5, 6, 200, 100), ChartType = ChartType.Column, BackColor = Color.Beige };
    chart.AddSeries("A", (0, 3), (1, 4));
    return chart;
  }

  [Test]
  public void ToImage_paints_the_chart_over_its_background_in_its_own_size() {
    var image = (HeadlessBitmapSurface)Chart().ToImage();
    Assert.Multiple(() => {
      Assert.That((image.Width, image.Height), Is.EqualTo((200, 100)));
      Assert.That(image.Recording.Operations[0], Is.EqualTo($"fill #{Color.Beige.ToArgb():X8} 0,0,200,100"));
      Assert.That(image.Recording.Operations, Has.Count.GreaterThan(5));
    });
  }

  [Test]
  public void Another_size_lays_out_anew_and_leaves_the_control_as_it_was() {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var chart = Chart();
    chart.Dock = DockStyle.Fill;
    form.Controls.Add(chart);
    var before = chart.Bounds;
    var image = (HeadlessBitmapSurface)chart.ToImage(640, 0);
    Assert.Multiple(() => {
      Assert.That((image.Width, image.Height), Is.EqualTo((640, before.Height)));
      Assert.That(image.Recording.Operations.Where(static o => o.StartsWith("text", StringComparison.Ordinal)).Select(static o => int.Parse(o.Split(' ').First(static p => p.Contains(',')).TrimStart('@').Split(',')[0], System.Globalization.CultureInfo.InvariantCulture)).Max(), Is.GreaterThan(before.Width));
      Assert.That(chart.Bounds, Is.EqualTo(before));
    });
  }

  [Test]
  public void SaveAsImage_writes_a_PNG_unless_told_otherwise() {
    var folder = Directory.CreateTempSubdirectory("nf-export");
    try {
      var path = Path.Combine(folder.FullName, "diagram.dat");
      var diagram = new DiagramControl { Bounds = new(0, 0, 60, 40) };
      diagram.SaveAsImage(path);
      var png = File.ReadAllBytes(path);
      diagram.SaveAsImage(path, ImageFormat.Bmp);
      Assert.Multiple(() => {
        Assert.That(png[..4], Is.EqualTo(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }));
        Assert.That(File.ReadAllBytes(path)[..2], Is.EqualTo("BM"u8.ToArray()));
      });
    } finally {
      folder.Delete(recursive: true);
    }
  }
}
