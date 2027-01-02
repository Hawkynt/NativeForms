using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #768: GDI+'s palettes, dithers and pixel formats against what GDI+ 10.0.26100 made of the same pixels on Windows
/// Server 2025. <c>Fixtures/GdiPlus/palettes.txt</c> holds the capture; its pixels are the raw bytes of the format.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsPaletteTests {
  private const int Black = unchecked((int)0xFF000000);
  private static readonly int _Red = Color.Red.ToArgb();
  private static readonly int _Lime = Color.Lime.ToArgb();

  private static readonly Dictionary<string, List<string[]>> Capture = Read();

  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static Dictionary<string, List<string[]>> Read() {
    var sections = new Dictionary<string, List<string[]>>();
    List<string[]> current = [];
    var path = Environment.GetEnvironmentVariable("NATIVEFORMS_GDIPLUS_PALETTES") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "GdiPlus", "palettes.txt");
    foreach (var line in File.ReadLines(path))
      if (line.StartsWith("## ", StringComparison.Ordinal))
        sections[line[3..]] = current = [];
      else if (line.Length > 0 && line[0] != '#')
        current.Add(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    return sections;
  }

  private static int[] Colors(string hex) {
    var result = new int[hex.Length / 8];
    for (var i = 0; i < result.Length; ++i)
      result[i] = (int)uint.Parse(hex.AsSpan(i * 8, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    return result;
  }

  private static T Named<T>(string name) where T : struct, Enum => Enum.Parse<T>(name);
  private static string Text(IEnumerable<int> colors) => string.Concat(colors.Select(c => c.ToString("x8", CultureInfo.InvariantCulture)));
  private static string Text(G.ColorPalette palette) => $"{palette.Flags} {palette.Entries.Length} {Text(palette.Entries.Select(e => e.ToArgb()))}";

  private static IImage Image(int index) => BackendRegistry.Resolve().CreateImage(32, 32, Colors(Capture["images"][index][1]));
  private static IImage Small() => BackendRegistry.Resolve().CreateImage(13, 9, Colors(Capture["small"][0][1]));

  /// <summary>The raw bytes of the image in <paramref name="format"/>, as a locked buffer holds them, without padding.</summary>
  private static string Raw(IImage image, G.PixelFormat format, Rectangle? area = null) {
    var rect = area ?? new Rectangle(0, 0, image.Width, image.Height);
    var data = image.LockBits(rect, G.ImageLockMode.ReadOnly, format);
    var row = new byte[((rect.Width * IImage.GetPixelFormatSize(format)) + 7) / 8];
    var result = "";
    for (var y = 0; y < rect.Height; ++y) {
      Marshal.Copy(data.Scan0 + (y * data.Stride), row, 0, row.Length);
      result += Convert.ToHexStringLower(row);
    }

    image.UnlockBits(data);
    return result;
  }

  /// <summary>
  /// Whether the 32-bit pixels the toolkit keeps give back every byte of the format. The premultiplied, the 64-bit and
  /// the alpha in the unused byte of the 32-bit RGB one do not; their bytes are compared as the source is locked.
  /// </summary>
  private static bool Keeps(G.PixelFormat format)
    => format is not (G.PixelFormat.Format32bppRgb or G.PixelFormat.Format32bppPArgb or G.PixelFormat.Format64bppArgb or G.PixelFormat.Format64bppPArgb);

  /// <summary>The rows without the bits after the last pixel, which GDI+ leaves as they were in memory.</summary>
  private static string WithoutSpareBits(string raw, int width, G.PixelFormat format) {
    var bits = IImage.GetPixelFormatSize(format);
    var bytes = Convert.FromHexString(raw);
    var stride = ((width * bits) + 7) / 8;
    for (var at = stride - 1; at < bytes.Length; at += stride)
      bytes[at] &= (byte)(0xFF << ((stride * 8) - (width * bits)));
    return Convert.ToHexStringLower(bytes);
  }

  private static int[] Pixels(IImage image) {
    var result = new int[image.Width * image.Height];
    image.TryCopyPixels(result);
    return result;
  }

  private static void AssertConverted(string what, string expected, Func<IImage> convert, bool colors = false) {
    if (expected == "!") {
      Assert.That(() => convert(), Throws.ArgumentException, what);
      return;
    }

    using var made = convert();
    AssertStarts(what, expected, colors ? Text(Pixels(made)) : Raw(made, made.PixelFormat));
  }

  private static void AssertStarts(string what, string expected, string raw) {
    Assert.That(raw.Length, Is.GreaterThanOrEqualTo(expected.Length), what);
    var same = 0;
    while (same < expected.Length && raw[same] == expected[same])
      ++same;
    Assert.That(same, Is.EqualTo(expected.Length), $"{what}: the first difference in hexadecimal digits");
  }

  [Test]
  public void Given_AFixedPaletteType_Then_ItsFlagsAndColoursAreGdiPluss() => Assert.Multiple(() => {
    foreach (var line in Capture["palettes"])
      if (line[0] == "type")
        Assert.That(Text(new G.ColorPalette(Named<G.PaletteType>(line[1][..line[1].IndexOf('=')]))), Is.EqualTo(string.Join(' ', line[2..])), line[1]);
      else {
        using var bitmap = G.Bitmaps.Create(4, 4, Named<G.PixelFormat>(line[1]));
        Assert.That(Text(bitmap.Palette).TrimEnd(), Is.EqualTo(string.Join(' ', line[2..])), $"a new {line[1]} bitmap");
      }

    Assert.That(() => new G.ColorPalette((G.PaletteType)1), Throws.InstanceOf<System.ComponentModel.InvalidEnumArgumentException>());
    Assert.That(Text(new G.ColorPalette(Color.Red, Color.FromArgb(128, 1, 2, 3))), Is.EqualTo("0 2 ffff000080010203"));
  });

  [Test]
  public void Given_AnImage_When_ItsOptimalPaletteIsMade_Then_ItIsGdiPluss() => Assert.Multiple(() => {
    foreach (var line in Capture["optimal"]) {
      using var image = Image(int.Parse(line[0], CultureInfo.InvariantCulture));
      G.ColorPalette Make() => G.ColorPalette.CreateOptimalPalette(int.Parse(line[1], CultureInfo.InvariantCulture), bool.Parse(line[2]), image);
      if (line[3] == "!")
        Assert.That(Make, Throws.ArgumentException);
      else
        Assert.That(Text(Make()), Is.EqualTo(string.Join(' ', line[3..])), string.Join(' ', line[..3]));
    }
  });

  [Test]
  public void Given_AnImage_When_ItsFormatIsConverted_Then_EveryByteIsGdiPluss() => Assert.Multiple(() => {
    foreach (var line in Capture["convert"]) {
      var what = string.Join(' ', line[..^1]);
      using var image = Image(line[0] == "alpha" ? 3 : int.Parse(line[^2], CultureInfo.InvariantCulture));
      if (line[0] == "direct" && !Keeps(Named<G.PixelFormat>(line[1]))) {
        AssertStarts(what, line[^1], Raw(image, Named<G.PixelFormat>(line[1])));
        continue;
      }

      AssertConverted(what, line[^1], () => line[0] switch {
        "fixed" => image.WithFormat(Named<G.PixelFormat>(line[1]), Named<G.DitherType>(line[3]), Named<G.PaletteType>(line[2]), new(Named<G.PaletteType>(line[2])), 25),
        "custom" => image.WithFormat(G.PixelFormat.Format8bppIndexed, Named<G.DitherType>(line[1]), G.PaletteType.Custom, new(Color.Black, Color.White, Color.Red, Color.Blue, Color.Gray, Color.FromArgb(0, 0, 0, 0)), 50),
        "direct" => image.WithFormat(Named<G.PixelFormat>(line[1]), Named<G.DitherType>(line[2]), alphaThresholdPercent: 25),
        "alpha" => image.WithFormat(G.PixelFormat.Format8bppIndexed, G.DitherType.Solid, G.PaletteType.FixedHalftone256, new(G.PaletteType.FixedHalftone256), float.Parse(line[1], CultureInfo.InvariantCulture)),
        _ => image.WithFormat(Named<G.PixelFormat>(line[1])),
      }, line[0] == "simple");
    }
  });

  [Test]
  public void Given_AnImageOfOddSize_When_ItIsClonedLockedOrConverted_Then_ItsBytesAreGdiPluss() => Assert.Multiple(() => {
    var part = new Rectangle(1, 2, 11, 6);
    foreach (var line in Capture["small"]) {
      using var image = Small();
      switch (line[0]) {
        case "clone": {
          using var clone = image.Clone(part, Named<G.PixelFormat>(line[1]));
          Assert.That(clone.PixelFormat, Is.EqualTo(Named<G.PixelFormat>(line[1])));
          Assert.That(WithoutSpareBits(Keeps(clone.PixelFormat) ? Raw(clone, clone.PixelFormat) : Raw(image, clone.PixelFormat, part), 11, clone.PixelFormat), Is.EqualTo(WithoutSpareBits(line[2], 11, clone.PixelFormat)), $"clone {line[1]}");
          Assert.That(Text(Pixels(clone)), Is.EqualTo(line[3]), $"the clone's colours, {line[1]}");
          break;
        }

        case "lock":
          var data = image.LockBits(part, G.ImageLockMode.ReadOnly, Named<G.PixelFormat>(line[1]));
          Assert.That(data.Stride, Is.EqualTo(int.Parse(line[2], CultureInfo.InvariantCulture)), line[1]);
          image.UnlockBits(data);
          Assert.That(WithoutSpareBits(Raw(image, data.PixelFormat, part), 11, data.PixelFormat), Is.EqualTo(WithoutSpareBits(line[3], 11, data.PixelFormat)), $"lock {line[1]}");
          break;
        case "odd": {
          var format = Named<G.PixelFormat>(line[1]);
          var type = format == G.PixelFormat.Format8bppIndexed ? G.PaletteType.FixedHalftone216 : G.PaletteType.FixedHalftone8;
          IImage Make() => image.WithFormat(format, Named<G.DitherType>(line[2]), type, new(type), 50);
          if (Keeps(format))
            AssertConverted($"odd {line[1]} {line[2]}", line[3], Make);
          else
            Assert.That(Raw(image, format), Is.EqualTo(line[3]), $"odd {line[1]}");
          if (line[3] != "!")
            Assert.That(Text(Pixels(Make())), Is.EqualTo(line[4]), $"the colours, {line[1]} {line[2]}");
          break;
        }

        case "indexed": {
          using var first = image.WithFormat(G.PixelFormat.Format8bppIndexed);
          AssertConverted("indexed to indexed", line[1], () => first.WithFormat(G.PixelFormat.Format8bppIndexed, G.DitherType.Solid, G.PaletteType.FixedHalftone216, new(G.PaletteType.FixedHalftone216)));
          break;
        }
      }
    }
  });

  [Test]
  public void Given_AGreyRamp_When_ItIsConvertedTo64Bits_Then_ItIsLinearAsInGdiPlusAndReadsBack() {
    var ramp = new int[256];
    for (var i = 0; i < 256; ++i)
      ramp[i] = Black | (i * 0x010101);
    using var image = BackendRegistry.Resolve().CreateImage(256, 1, ramp);

    using var wide = image.WithFormat(G.PixelFormat.Format64bppArgb);

    Assert.That(Raw(wide, G.PixelFormat.Format64bppArgb), Is.EqualTo(Capture["ramp"][0][0]));
    Assert.That(Pixels(wide), Is.EqualTo(ramp));
  }

  [Test]
  public void Given_AnIndexedBitmap_When_ItsIndicesAreWritten_Then_ItShowsItsPaletteAndANewPaletteRecoloursIt() {
    using var bitmap = G.Bitmaps.Create(5, 2, G.PixelFormat.Format8bppIndexed);
    var drawn = ((HeadlessBitmapSurface)bitmap).Recording.DrawnImages;

    var data = bitmap.LockBits(new(0, 0, 5, 2), G.ImageLockMode.ReadWrite, bitmap.PixelFormat);
    Marshal.Copy(new byte[] { 0, 1, 2, 16, 200, 0, 0, 0, 40, 41, 255, 9, 10 }, 0, data.Scan0, 13);
    bitmap.UnlockBits(data);
    var before = Text(((HeadlessImage)drawn[^1]).Pixels!);
    bitmap.Palette = new(Color.Red, Color.Lime, Color.Blue);
    var after = Text(((HeadlessImage)drawn[^1]).Pixels!);

    var expected = Capture["small"].Single(l => l[0] == "lock8");
    Assert.Multiple(() => {
      Assert.That(data.Stride, Is.EqualTo(8));
      Assert.That(before, Is.EqualTo(expected[1]));
      Assert.That(after, Is.EqualTo(expected[2]), "an index the palette lacks is black");
      Assert.That(Raw(bitmap, G.PixelFormat.Format8bppIndexed), Is.EqualTo("00010210c82829ff090a"), "the indices stay");
    });
  }

  [Test]
  public void Given_AnIndexedBitmap_When_ItIsWrittenAsArgb_Then_ItKeepsThePalettesNearest() {
    using var bitmap = G.Bitmaps.Create(5, 2, G.PixelFormat.Format8bppIndexed);

    var data = bitmap.LockBits(new(0, 0, 5, 2), G.ImageLockMode.WriteOnly, G.PixelFormat.Format32bppArgb);
    Marshal.Copy(new int[10], 0, data.Scan0, 10);
    Marshal.Copy(Colors(Capture["small"][0][1])[..5], 0, data.Scan0, 5);
    bitmap.UnlockBits(data);

    Assert.That(Raw(bitmap, G.PixelFormat.Format8bppIndexed), Is.EqualTo(Capture["small"].Single(l => l[0] == "lock8argb")[1]));
  }

  [Test]
  public void Given_AnIndexedImage_When_ItIsCopiedTurnedOrCut_Then_ItsIndicesAndPaletteGoAlong() {
    using var source = BackendRegistry.Resolve().CreateImage(2, 1, [_Red, _Lime]);
    using var indexed = source.WithFormat(G.PixelFormat.Format4bppIndexed);

    using var copy = indexed.Clone();
    using var turned = indexed.RotateFlipped(G.RotateFlipType.Rotate90FlipX);
    using var cut = indexed.Clone(new Rectangle(1, 0, 1, 1), G.PixelFormat.Format4bppIndexed);
    using var recoloured = indexed.WithPalette(new(Color.Blue, Color.Gold));

    Assert.Multiple(() => {
      Assert.That(Text(indexed.Palette), Is.EqualTo("0 2 ffff0000ff00ff00"));
      Assert.That((Text(copy.Palette), Raw(copy, copy.PixelFormat)), Is.EqualTo((Text(indexed.Palette), "01")));
      Assert.That((turned.PixelFormat, turned.Width, turned.Height, Raw(turned, turned.PixelFormat)), Is.EqualTo((G.PixelFormat.Format4bppIndexed, 1, 2, "0010")));
      Assert.That((Raw(cut, cut.PixelFormat), Text(Pixels(cut))), Is.EqualTo(("10", "ff00ff00")));
      Assert.That(Text(Pixels(recoloured)), Is.EqualTo("ff0000ffffffd700"));
      Assert.That(Text(Pixels(indexed)), Is.EqualTo("ffff0000ff00ff00"), "the image itself never changes");
    });
  }

  [Test]
  public void Given_AnOffScreenBitmap_When_ItIsConverted_Then_ItChangesInPlaceAndALoadedImageRefuses() {
    using var bitmap = G.Bitmaps.Create(2, 1);
    using var loaded = BackendRegistry.Resolve().CreateImage(2, 1, [_Red, _Lime]);
    using var indexed = loaded.WithFormat(G.PixelFormat.Format8bppIndexed);

    bitmap.ConvertFormat(G.PixelFormat.Format1bppIndexed, G.DitherType.Solid, G.PaletteType.FixedBlackAndWhite, new(G.PaletteType.FixedBlackAndWhite));

    Assert.Multiple(() => {
      Assert.That(bitmap.PixelFormat, Is.EqualTo(G.PixelFormat.Format1bppIndexed));
      Assert.That(bitmap.WithFormat(G.PixelFormat.Format24bppRgb), Is.SameAs(bitmap));
      Assert.That(bitmap.PixelFormat, Is.EqualTo(G.PixelFormat.Format24bppRgb));
      Assert.That(() => loaded.ConvertFormat(G.PixelFormat.Format24bppRgb), Throws.InvalidOperationException);
      Assert.That(() => indexed.Palette = new(Color.Red), Throws.InvalidOperationException);
      Assert.That(() => indexed.Palette = null!, Throws.ArgumentNullException);
      Assert.That(() => loaded.WithFormat(G.PixelFormat.Format8bppIndexed, G.DitherType.Solid), Throws.ArgumentException, "no palette");
      Assert.That(() => loaded.WithFormat(G.PixelFormat.Format1bppIndexed, G.DitherType.Solid, palette: new(Color.Red, Color.Lime, Color.Blue)), Throws.ArgumentException, "too many colours");
      Assert.That(() => G.Bitmaps.Create(1, 1, G.PixelFormat.Format16bppGrayScale), Throws.ArgumentException);
    });
  }

  [Test]
  public void Given_AnIndexedBitmap_When_ItIsDrawnOnOrAPixelIsSet_Then_ItRefusesAsGdiPlusDoes() {
    using var bitmap = G.Bitmaps.Create(5, 2, G.PixelFormat.Format8bppIndexed);

    Assert.Multiple(() => {
      Assert.That(() => G.Graphics.FromImage(bitmap), Throws.ArgumentException);
      Assert.That(() => bitmap.SetPixel(0, 0, Color.Red), Throws.InvalidOperationException);
    });
  }

  [Test]
  public void Given_ImageAttributes_When_APaletteIsAdjusted_Then_ItsEntriesAreRecolouredAsPixels() {
    using var attributes = new G.ImageAttributes();
    var palette = new G.ColorPalette(Color.Red, Color.Gray);
    attributes.SetRemapTable(new G.ColorMap(Color.Red, Color.Blue));

    attributes.GetAdjustedPalette(palette, G.ColorAdjustType.Bitmap);

    Assert.Multiple(() => {
      Assert.That(palette.Entries, Is.EqualTo(new[] { Color.FromArgb(0, 0, 255), Color.FromArgb(128, 128, 128) }));
      Assert.That(() => attributes.GetAdjustedPalette(palette, G.ColorAdjustType.Default), Throws.ArgumentException);
      Assert.That(() => attributes.GetAdjustedPalette(new G.ColorPalette(), G.ColorAdjustType.Bitmap), Throws.ArgumentException);
    });
  }
}
