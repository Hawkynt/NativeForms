using System.Security.Cryptography;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The PNG decoder against PngSuite, the official decoder test-suite: every colour type at every bit
/// depth, Adam7, odd sizes, filters, chunk order, gAMA/sBIT/cHRM and friends, and the tRNS images
/// (palette alpha, grey and RGB colour keys at 8 and 16 bits). The expected pixels are libpng's,
/// captured by <c>Fixtures/PngSuite/make-expected.py</c>, because libpng does not run on every CI host.
/// </summary>
[TestFixture]
internal sealed class PngSuiteTests {
  private static string Folder => Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "PngSuite");

  private static IEnumerable<TestCaseData> Expected() {
    foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "PngSuite", "expected.txt"))) {
      if (line.StartsWith('#'))
        continue;

      var parts = line.Split(' ');
      var size = parts[1].Split('x');
      yield return new TestCaseData(parts[0], int.Parse(size[0]), int.Parse(size[1]), parts[2]).SetName($"PngSuite_{parts[0]}");
    }
  }

  [TestCaseSource(nameof(Expected))]
  public void Decodes_like_libpng(string name, int width, int height, string sha256) {
    var decoded = ImageDecoder.DecodePng(File.ReadAllBytes(Path.Combine(Folder, name + ".png")));

    var bytes = new byte[decoded.Argb.Length * 4];
    for (var i = 0; i < decoded.Argb.Length; ++i) {
      var pixel = decoded.Argb[i];
      bytes[i * 4] = (byte)((uint)pixel >> 24);
      bytes[(i * 4) + 1] = (byte)(pixel >> 16);
      bytes[(i * 4) + 2] = (byte)(pixel >> 8);
      bytes[(i * 4) + 3] = (byte)pixel;
    }

    Assert.Multiple(() => {
      Assert.That((decoded.Width, decoded.Height), Is.EqualTo((width, height)));
      Assert.That(Convert.ToHexStringLower(SHA256.HashData(bytes)), Is.EqualTo(sha256), $"{name}: pixels differ from libpng's");
    });
  }

  [Test]
  public void Every_image_in_the_folder_has_an_expectation() {
    var images = Directory.GetFiles(Folder, "*.png").Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal);
    var expected = Expected().Select(c => (string)c.Arguments[0]!).Order(StringComparer.Ordinal);

    Assert.That(images, Is.EqualTo(expected));
  }

  [TestCase("tbbn3p08")]
  [TestCase("tp1n3p08")]
  [TestCase("tm3n3p02")]
  public void A_palette_image_with_tRNS_has_transparent_pixels(string name) {
    var (_, _, argb) = ImageDecoder.DecodePng(File.ReadAllBytes(Path.Combine(Folder, name + ".png")));

    Assert.That(argb.Count(p => (uint)p >> 24 < 0xFF), Is.Positive);
  }
}
