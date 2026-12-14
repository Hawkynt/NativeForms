using System.Security.Cryptography;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The xBRZ conversion against the implementation it was converted from. That one (Hawkynt's C#
/// Framework Extensions, <c>Xbrz19</c> on its fast path) only builds for Windows targets, so its
/// output for two synthetic images was captured once and is pinned here as SHA-256 hashes of the
/// little-endian pixel bytes; the conversion was also compared with it pixel for pixel on three icon
/// sets. Hand-checked properties cover what a hash cannot explain.
/// </summary>
[TestFixture]
internal sealed class XbrzTests {

  /// <summary>12 × 10, four colours, one of them translucent, laid out so diagonals and corners occur.</summary>
  private static uint[] Pattern() {
    uint[] palette = [0xFF000000, 0xFFFFFFFF, 0xFFFF0000, 0x80336699];
    var pixels = new uint[12 * 10];
    for (var y = 0; y < 10; ++y)
      for (var x = 0; x < 12; ++x)
        pixels[(y * 12) + x] = palette[((x * 7) + (y * 13) + (x * y % 5)) % palette.Length];

    return pixels;
  }

  /// <summary>A 16-pixel disc with a white rim on transparency and a red diagonal through it.</summary>
  private static uint[] Disc() {
    const int n = 16;
    var pixels = new uint[n * n];
    const double c = (n - 1) / 2.0;
    for (var y = 0; y < n; ++y)
      for (var x = 0; x < n; ++x) {
        var d = Math.Sqrt(((x - c) * (x - c)) + ((y - c) * (y - c)));
        pixels[(y * n) + x] = d < (n / 2.0) - 1 ? 0xFF2060C0 : d < n / 2.0 ? 0xFFFFFFFF : 0;
        if (x == y)
          pixels[(y * n) + x] = 0xFFE03020;
      }

    return pixels;
  }

  private static string Hash(uint[] pixels) {
    var bytes = new byte[pixels.Length * 4];
    Buffer.BlockCopy(pixels, 0, bytes, 0, bytes.Length);
    if (!BitConverter.IsLittleEndian)
      for (var i = 0; i < bytes.Length; i += 4)
        Array.Reverse(bytes, i, 4);

    return Convert.ToHexStringLower(SHA256.HashData(bytes));
  }

  [TestCase(2, "07f785f5d5d7d4ca9ca07f2630da60c547b5cbb59a044946315afa5ed91123e5")]
  [TestCase(3, "bd6976485b1300457693813c50a8abeae9fa9ea8303cb1372769720844918f52")]
  [TestCase(4, "1993081cabc24390f49b9ea0403b2276e8527c2ddeb28b64496b95a597db369d")]
  [TestCase(5, "51aa43c1a32ebde7c96681921ab6c084dcbcc22198733b6a0ce1b96a8f1d7c52")]
  [TestCase(6, "efb8dc372edccadd9d1ecfabcf08e162f4bf106c9b88970585adafd950432f6c")]
  public void The_pattern_matches_the_reference(int scale, string expected)
      => Assert.That(Hash(Xbrz.Scale(Pattern(), 12, 10, scale)), Is.EqualTo(expected));

  [TestCase(2, "28bea38d9c99ab067f15a7b894d5061337d9c28b054cc8b811ca775976f7fc00")]
  [TestCase(3, "4cb6ec55aec4f657aac74137a49cedf5efd3832aa7919c349e1a4659054df813")]
  [TestCase(4, "6a8e2b7288354bd5e97d1d67af3bba347356c23387de172ac23da733e21e6678")]
  [TestCase(5, "e2ba5233c6a3e867866abe1d21e8bd84e55da73b3d3dd6b64d7ad571715164ec")]
  [TestCase(6, "73dc26af8215d37c0003a75597857f0402a259a4b315a4143e5c68db6353c02f")]
  public void The_disc_matches_the_reference(int scale, string expected)
      => Assert.That(Hash(Xbrz.Scale(Disc(), 16, 16, scale)), Is.EqualTo(expected));

  [TestCase(2)]
  [TestCase(4)]
  [TestCase(6)]
  public void A_flat_image_stays_flat(int scale) {
    var flat = new uint[5 * 3];
    Array.Fill(flat, 0xFF336699u);

    Assert.That(Xbrz.Scale(flat, 5, 3, scale), Is.All.EqualTo(0xFF336699u));
  }

  [Test]
  public void A_diagonal_edge_is_smoothed_with_blended_pixels_and_a_straight_edge_is_not() {
    const uint ink = 0xFF000000, paper = 0xFFFFFFFF;
    var diagonal = new uint[8 * 8];
    var straight = new uint[8 * 8];
    for (var y = 0; y < 8; ++y)
      for (var x = 0; x < 8; ++x) {
        diagonal[(y * 8) + x] = x >= y ? ink : paper;
        straight[(y * 8) + x] = x >= 4 ? ink : paper;
      }

    Assert.Multiple(() => {
      Assert.That(Xbrz.Scale(diagonal, 8, 8, 4), Has.Some.Not.EqualTo(ink).And.Not.EqualTo(paper));
      Assert.That(Xbrz.Scale(straight, 8, 8, 4), Is.All.EqualTo(ink).Or.EqualTo(paper));
    });
  }

  [Test]
  public void ScaleIcon_blends_towards_transparency_without_darkening() {
    // A red square on transparency: every blended edge pixel must stay red, only less opaque.
    var pixels = new int[8 * 8];
    for (var y = 2; y < 6; ++y)
      for (var x = 2; x < 6; ++x)
        pixels[(y * 8) + x] = unchecked((int)0xFFFF0000);

    var scaled = Xbrz.ScaleIcon(pixels, 8, 8, 3);

    foreach (var pixel in scaled)
      if ((uint)pixel >> 24 != 0)
        Assert.That(pixel & 0x00FFFFFF, Is.EqualTo(0x00FF0000), $"pixel {(uint)pixel:X8}");
  }

  [Test]
  public void Scales_outside_two_to_six_are_refused() {
    Assert.Multiple(() => {
      Assert.Throws<ArgumentOutOfRangeException>(() => Xbrz.Scale(new uint[4], 2, 2, 1));
      Assert.Throws<ArgumentOutOfRangeException>(() => Xbrz.Scale(new uint[4], 2, 2, 7));
      Assert.Throws<ArgumentException>(() => Xbrz.Scale(new uint[3], 2, 2, 2));
    });
  }
}
