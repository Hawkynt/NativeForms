using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Hawkynt.NativeForms.WinForms.Drawing;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #768: GDI+'s encoders with their settings, frames and property items, against files GDI+ 10.0.26100 wrote of the same
/// pixels on Windows Server 2025 (<c>Fixtures/GdiPlus/codecs.txt</c>). JPEG, GIF, TIFF and BMP agree byte for byte;
/// a PNG does up to its compressed data.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsCodecTests {
  private const int Black = unchecked((int)0xFF000000);
  private static readonly int _Lime = Color.Lime.ToArgb();

  private static readonly Dictionary<string, List<string[]>> Capture = Read();

  private static Dictionary<string, List<string[]>> Read() {
    var sections = new Dictionary<string, List<string[]>>();
    List<string[]> current = [];
    foreach (var line in File.ReadLines(Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "GdiPlus", "codecs.txt")))
      if (line.StartsWith("## ", StringComparison.Ordinal))
        sections[line[3..]] = current = [];
      else if (!line.StartsWith('#'))
        current.Add(line.Split(' '));
    return sections;
  }

  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend());
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  // ---- the pictures of the capture ------------------------------------------------------------------

  private static IImage Memory(int[] pixels, int width) => BackendRegistry.Resolve().CreateImage(width, pixels.Length / width, pixels);

  private static IImage Memory(int width, int height, Func<int, int, int> pixel) {
    var pixels = new int[width * height];
    for (var i = 0; i < pixels.Length; ++i)
      pixels[i] = pixel(i % width, i / width);
    return Memory(pixels, width);
  }

  private static IImage Opaque() => Memory(16, 16, static (x, y) => Black | (x * 16 << 16) | (y * 16 << 8) | 0x40);
  private static IImage Alpha() => Memory(16, 16, static (x, _) => (x * 16 << 24) | 0x3060C0);

  private static ImageCodecInfo Codec(G.ImageFormat format) => ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == format.Guid);

  private static byte[] Saved(IImage image, G.ImageFormat format, params EncoderParameter[] settings) {
    using var stream = new MemoryStream();
    if (settings.Length == 0)
      image.Save(stream, format);
    else
      image.Save(stream, Codec(format), new(settings.Length) { Param = settings });
    return stream.ToArray();
  }

  private static IImage Loaded(byte[] file) => IImage.FromStream(new MemoryStream(file));
  private static byte[] Bytes(string hex) => Convert.FromHexString(hex);
  private static int[] Pixels(IImage image) => ImageStore.Source(image);

  private static G.ImageFormat Format(string name) => name switch {
    "Png" => G.ImageFormat.Png, "Bmp" => G.ImageFormat.Bmp, "Gif" => G.ImageFormat.Gif, "Tiff" => G.ImageFormat.Tiff, _ => G.ImageFormat.Jpeg,
  };

  /// <summary>The image as the capture describes one.</summary>
  private static string Says(IImage image) => $"{image.PixelFormat} flags={image.Flags} raw={image.RawFormat} dims="
    + string.Join(",", image.FrameDimensionsList.Select(d => $"{d}x{image.GetFrameCount(new(d))}")) + $" pal={image.Palette.Entries.Length} props="
    + string.Join(";", image.PropertyItems.Select(static p => $"{p.Id:x}:{p.Type}:{p.Len}:{Convert.ToHexString(p.Value!, 0, Math.Min(64, p.Len)).ToLowerInvariant()}"));

  // ---- against GDI+'s files -------------------------------------------------------------------------

  [Test]
  public void Given_APicture_When_SavedAsJpegGifOrTiff_Then_TheFileIsGdiPlusOwn() {
    foreach (var line in Capture["saved"]) {
      var file = Saved(line[1] == "alpha" ? Alpha() : Opaque(), Format(line[0]));

      Assert.That(Convert.ToHexString(file).ToLowerInvariant(), Is.EqualTo(line[2]), $"{line[0]} {line[1]}");
    }
  }

  [Test]
  public void Given_AJpegQuality_Then_TheQuantizationTablesAreGdiPlusOwn() {
    foreach (var line in Capture["quality"]) {
      var file = Saved(Opaque(), G.ImageFormat.Jpeg, new EncoderParameter(Encoder.Quality, long.Parse(line[0], CultureInfo.InvariantCulture)));

      Assert.That(Convert.ToHexString(file, 20, line[1].Length / 2).ToLowerInvariant(), Is.EqualTo(line[1]), $"quality {line[0]}");
    }
  }

  [Test]
  public void Given_ATiffCompressionAndDepth_Then_TheFileIsGdiPlusOwn() {
    foreach (var line in Capture["tiff"]) {
      var compression = new EncoderParameter(Encoder.Compression, (long)Enum.Parse<EncoderValue>(line[0]));
      EncoderParameter[] settings = line[1] == "0" ? [compression] : [compression, new(Encoder.ColorDepth, long.Parse(line[1], CultureInfo.InvariantCulture))];

      var file = Saved(Opaque(), G.ImageFormat.Tiff, settings);

      Assert.That(Convert.ToHexString(file).ToLowerInvariant(), Is.EqualTo(line[2]), $"{line[0]} {line[1]}");
    }
  }

  [Test]
  public void Given_APixelFormat_When_Saved_Then_TheFileKeepsItAsGdiPlusDoes() {
    using var source = Memory(13, 5, static (x, y) => (x == 3 && y == 2 ? 0x40000000 : Black) | (x * 20 << 16) | (y * 60 << 8) | (x * y * 4));
    foreach (var line in Capture["formats"]) {
      using var image = source.Clone(new Rectangle(0, 0, 13, 5), Enum.Parse<PixelFormat>(line[0]));

      var file = Saved(image, Format(line[1]));

      if (line[0] == "Format1bppIndexed" && line[1] == "Tiff")
        // GDI+ leaves what it finds in the bits behind a row's last pixel, which changes the compressed data.
        Assert.That(Pixels(Loaded(file)), Is.EqualTo(Pixels(Loaded(Bytes(line[2])))));
      else
        Assert.That(Convert.ToHexString(file).ToLowerInvariant(), Is.EqualTo(line[2]), $"{line[0]} {line[1]}");
    }
  }

  private static PropertyItem Item(int id, short type, params byte[] value) => new() { Id = id, Type = type, Len = value.Length, Value = value };

  private static readonly PropertyItem[] _Items = [
    Item(0x10E, 2, "Desc\0"u8.ToArray()), Item(0x10F, 2, "Maker\0"u8.ToArray()), Item(0x112, 3, 6, 0), Item(0x11A, 5, 72, 0, 0, 0, 1, 0, 0, 0),
    Item(0x132, 2, "2020:01:02 03:04:05\0"u8.ToArray()), Item(0x9003, 2, "2019:01:02 03:04:05\0"u8.ToArray()), Item(0x829A, 5, 1, 0, 0, 0, 125, 0, 0, 0),
    Item(0x9204, 10, 255, 255, 255, 255, 3, 0, 0, 0), Item(0x9000, 7, "0220"u8.ToArray()), Item(0x9286, 7, "ASCII\0\0\0Hi"u8.ToArray()),
    Item(0x8827, 3, 100, 0, 200, 0), Item(0xA002, 4, 16, 0, 0, 0), Item(1, 2, "N\0"u8.ToArray()),
    Item(2, 5, 48, 0, 0, 0, 1, 0, 0, 0, 30, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0), Item(0x9C9B, 1, 65, 0, 66, 0, 0, 0),
    Item(0xC001, 2, "Own\0"u8.ToArray()), Item(0x5100, 4, 7, 0, 0, 0), Item(0x5101, 3, 2, 0), Item(0x13B, 2, "Me\0"u8.ToArray()),
    Item(0x8298, 2, "Copy\0"u8.ToArray()), Item(0x131, 2, "Soft\0"u8.ToArray())];

  [Test]
  public void Given_PropertyItems_When_SavedAndLoaded_Then_EachFormatKeepsThoseGdiPlusKeeps() {
    foreach (var line in Capture["items"]) {
      using var image = line[0] == "MemoryBMP" ? Opaque() : Loaded(Saved(Opaque(), Format(line[0])));
      foreach (var item in _Items)
        image.SetPropertyItem(item);

      var file = Saved(image, Format(line[1]));

      if (line.Length == 3)
        Assert.That(Convert.ToHexString(file).ToLowerInvariant(), Is.EqualTo(line[2]), $"{line[0]} {line[1]}");
      else {
        // An Exif directory may lie elsewhere in its segment and a PNG be compressed otherwise; both say the same.
        Assert.That(Says(Loaded(file)), Is.EqualTo(string.Join(' ', line[3..])), $"{line[0]} {line[1]}");
        Assert.That(Says(Loaded(Bytes(line[2]))), Is.EqualTo(string.Join(' ', line[3..])), $"GDI+'s {line[1]}");
      }
    }
  }

  [Test]
  public void Given_AMultiFrameTiff_When_PagesAreAdded_Then_TheFileIsGdiPlusOwnAndEachPageCanBeSelected() {
    using var first = Opaque();
    using var other = Memory(5, 9, static (_, _) => _Lime);
    using var stream = new MemoryStream();
    using var settings = new EncoderParameters(1);

    settings.Param[0] = new(Encoder.SaveFlag, (long)EncoderValue.MultiFrame);
    first.Save(stream, Codec(G.ImageFormat.Tiff), settings);
    settings.Param[0] = new(Encoder.SaveFlag, (long)EncoderValue.FrameDimensionPage);
    first.SaveAdd(other, settings);
    first.SaveAdd(settings);
    settings.Param[0] = new(Encoder.SaveFlag, (long)EncoderValue.Flush);
    first.SaveAdd(settings);

    using var pages = Loaded(stream.ToArray());
    Assert.Multiple(() => {
      Assert.That(Convert.ToHexString(stream.ToArray()).ToLowerInvariant(), Is.EqualTo(Capture["pages"][0][0]));
      Assert.That(pages.GetFrameCount(FrameDimension.Page), Is.EqualTo(3));
      Assert.That(Pixels(pages), Is.EqualTo(Pixels(first)));

      Assert.That(pages.SelectActiveFrame(FrameDimension.Page, 1), Is.Zero);
      Assert.That((pages.Width, pages.Height), Is.EqualTo((5, 9)), "the page gives the image its size");
      Assert.That(Pixels(pages), Has.All.EqualTo(_Lime));
      Assert.That(pages.GetPixel(4, 8).ToArgb(), Is.EqualTo(_Lime));
      Assert.That(Pixels(((HeadlessBitmapSurface)Bitmaps.Create(pages)).Recording.DrawnImages.Single()), Has.All.EqualTo(_Lime), "and is what gets drawn");

      Assert.That(() => pages.SelectActiveFrame(FrameDimension.Page, 3), Throws.InstanceOf<ExternalException>());
      Assert.That(() => pages.GetFrameCount(FrameDimension.Time), Throws.InstanceOf<ExternalException>());
      Assert.That(() => first.SaveAdd(settings), Throws.InstanceOf<ExternalException>(), "nothing is open after a flush");
      Assert.That(() => first.SaveAdd(null!, settings), Throws.ArgumentNullException.With.Property("ParamName").EqualTo("image"));
    });
  }

  [Test]
  public void Given_FramesWithDelays_When_AddedToAGif_Then_ItIsGdiPlusOwnAnimation() {
    using var red = Memory(4, 4, static (_, _) => Color.Red.ToArgb());
    using var green = Memory(4, 4, static (x, _) => x == 0 ? 0 : _Lime);
    using var blue = Memory(4, 4, static (_, _) => Color.Blue.ToArgb());
    red.SetPropertyItem(Item(0x5100, 4, 7, 0, 0, 0, 8, 0, 0, 0, 9, 0, 0, 0));
    red.SetPropertyItem(Item(0x5101, 3, 2, 0));
    using var stream = new MemoryStream();
    using var settings = new EncoderParameters(1);

    settings.Param[0] = new(Encoder.SaveFlag, (long)EncoderValue.MultiFrame);
    red.Save(stream, Codec(G.ImageFormat.Gif), settings);
    settings.Param[0] = new(Encoder.SaveFlag, (long)EncoderValue.FrameDimensionTime);
    red.SaveAdd(green, settings);
    red.SaveAdd(blue, settings);
    settings.Param[0] = new(Encoder.SaveFlag, (long)EncoderValue.Flush);
    red.SaveAdd(settings);

    var file = stream.ToArray();
    using var animated = Loaded(file);
    Assert.Multiple(() => {
      Assert.That(Convert.ToHexString(file).ToLowerInvariant(), Is.EqualTo(Capture["times"][0][0]));
      Assert.That(animated.GetFrameCount(FrameDimension.Time), Is.EqualTo(3));
      Assert.That(animated.GetPropertyItem(0x5100)!.Value, Is.EqualTo(new byte[] { 7, 0, 0, 0, 8, 0, 0, 0, 9, 0, 0, 0 }));
      Assert.That(Pixels(animated), Has.All.EqualTo(Color.Red.ToArgb()), "the first frame until another is selected");
      animated.SelectActiveFrame(FrameDimension.Time, 2);
      Assert.That(Pixels(animated), Has.All.EqualTo(Color.Blue.ToArgb()));
      Assert.That(Pixels(((HeadlessBitmapSurface)Bitmaps.Create(animated)).Recording.DrawnImages.Single()), Has.All.EqualTo(Color.Blue.ToArgb()));
      Assert.That(Saved(animated, G.ImageFormat.Gif), Is.EqualTo(file), "an animation is written back as it is");
    });
  }

  [Test]
  public void Given_AJpeg_When_TurnedWhileSaved_Then_ItsCoefficientsMoveWithoutLossAsGdiPlusMovesThem() {
    foreach (var line in Capture["turned"]) {
      if (line[0].Contains('x')) {
        var size = line[0].Split('x').Select(int.Parse).ToArray();
        using var picture = Memory(size[0], size[1], static (x, y) => Black | (x * 7 % 256 << 16) | (y * 11 << 8) | (x * y % 256));
        Assert.That(Convert.ToHexString(Saved(picture, G.ImageFormat.Jpeg)).ToLowerInvariant(), Is.EqualTo(line[1]), $"{line[0]} pixels");
        continue;
      }

      using var jpeg = Loaded(Bytes(Capture["turned"][0][1]));

      var file = Saved(jpeg, G.ImageFormat.Jpeg, new EncoderParameter(Encoder.Transformation, (long)Enum.Parse<EncoderValue>(line[0])));

      Assert.That(Convert.ToHexString(file).ToLowerInvariant(), Is.EqualTo(line[1]), line[0]);
    }
  }

  [Test]
  public void Given_AJpegWhoseSidesFillNoWholeBlocks_When_Turned_Then_ItsPixelsAreTurned() {
    using var picture = Memory(20, 12, static (x, y) => Black | (x < 10 ? 0xF0 << 16 : 0xF0) | (y < 6 ? 0xF000 : 0));
    using var jpeg = Loaded(Saved(picture, G.ImageFormat.Jpeg));

    using var turned = Loaded(Saved(jpeg, G.ImageFormat.Jpeg, new EncoderParameter(Encoder.Transformation, (long)EncoderValue.TransformRotate90)));

    Assert.Multiple(() => {
      Assert.That((turned.Width, turned.Height), Is.EqualTo((12, 20)));
      Assert.That(turned.GetPixel(1, 1), Is.EqualTo(Color.FromArgb(0xF0, 0, 0)).Using<Color>(static (a, b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < 24 ? 0 : 1));
      Assert.That(turned.GetPixel(10, 18), Is.EqualTo(Color.FromArgb(0, 0xF0, 0xF0)).Using<Color>(static (a, b) => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < 24 ? 0 : 1));
    });
  }

  [Test]
  public void Given_ALoadedJpeg_When_OnlyItsItemsChange_Then_SavingKeepsItsPixels() {
    var file = Saved(Opaque(), G.ImageFormat.Jpeg, new EncoderParameter(Encoder.Quality, 30L));
    using var jpeg = Loaded(file);

    var same = Saved(jpeg, G.ImageFormat.Jpeg);
    jpeg.SetPropertyItem(Item(0x112, 3, 6, 0));
    using var turned = Loaded(Saved(jpeg, G.ImageFormat.Jpeg));

    Assert.Multiple(() => {
      Assert.That(same, Is.EqualTo(file));
      Assert.That(Pixels(turned), Is.EqualTo(Pixels(jpeg)));
      Assert.That(turned.GetPropertyItem(0x112)!.Value, Is.EqualTo(new byte[] { 6, 0 }));
    });
  }

  /// <summary>The two-pixel PNGs of the capture: colour type, depth, row, palette, transparency.</summary>
  private static byte[] Png(byte type, byte depth, byte[] row, byte[]? palette, byte[]? transparency) {
    using var png = new MemoryStream();
    png.Write([0x89, 0x50, 0x4E, 0x47, 13, 10, 26, 10]);
    ImageEncoder.Chunk(png, "IHDR"u8, [0, 0, 0, 2, 0, 0, 0, 1, depth, type, 0, 0, 0]);
    if (palette is not null)
      ImageEncoder.Chunk(png, "PLTE"u8, palette);
    if (transparency is not null)
      ImageEncoder.Chunk(png, "tRNS"u8, transparency);
    using var data = new MemoryStream();
    using (var z = new System.IO.Compression.ZLibStream(data, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
      z.Write([0, .. row]);
    ImageEncoder.Chunk(png, "IDAT"u8, data.ToArray());
    ImageEncoder.Chunk(png, "IEND"u8, []);
    return png.ToArray();
  }

  [Test]
  public void Given_PngsOfEveryKind_When_Loaded_Then_FormatFlagsAndPaletteAreGdiPlusOwn() {
    byte[] three = [1, 2, 3, 4, 5, 6];
    var files = new Dictionary<string, byte[]> {
      ["gray1"] = Png(0, 1, [0x40], null, null), ["gray2"] = Png(0, 2, [0x60], null, null), ["gray4"] = Png(0, 4, [0x3C], null, null),
      ["gray8"] = Png(0, 8, [10, 200], null, null), ["gray8t"] = Png(0, 8, [10, 200], null, [0, 10]), ["gray16"] = Png(0, 16, [1, 2, 3, 4], null, null),
      ["ga8"] = Png(4, 8, [1, 2, 3, 4], null, null), ["rgb8"] = Png(2, 8, three, null, null), ["rgb8t"] = Png(2, 8, three, null, [0, 1, 0, 2, 0, 3]),
      ["pal1"] = Png(3, 1, [0x40], three, null), ["pal2"] = Png(3, 2, [0x60], [1, 2, 3, 4, 5, 6, 7, 8, 9], null), ["pal8"] = Png(3, 8, [0, 1], three, null),
      ["pal8t"] = Png(3, 8, [0, 1], three, [0]), ["pal8h"] = Png(3, 8, [0, 1], three, [128]),
    };
    foreach (var line in Capture["loaded"]) {
      using var image = Loaded(files[line[0]]);
      var palette = image.Palette;
      var says = Says(image) + (palette.Entries.Length > 0 ? $" {palette.Flags} {palette.Entries.Length} {string.Concat(palette.Entries.Select(static e => e.ToArgb().ToString("x8", CultureInfo.InvariantCulture)))}" : "");

      Assert.That(says, Is.EqualTo(string.Join(' ', line[1..^1])), line[0]);
    }
  }

  // ---- the rules around them ------------------------------------------------------------------------

  [Test]
  public void Given_SettingsAnEncoderDoesNotTake_Then_SavingThrowsAsGdiPlusDoes() {
    using var image = Opaque();
    Assert.Multiple(() => {
      Assert.That(() => Saved(image, G.ImageFormat.Jpeg, new EncoderParameter(Encoder.Quality, (byte)30)), Throws.ArgumentException);
      Assert.That(() => Saved(image, G.ImageFormat.Jpeg, new EncoderParameter(Encoder.Transformation, (long)EncoderValue.TransformRotate90)), Throws.ArgumentException, "not loaded from a JPEG");
      Assert.That(() => Saved(image, G.ImageFormat.Tiff, new EncoderParameter(Encoder.Compression, 99L)), Throws.ArgumentException);
      Assert.That(() => Saved(image, G.ImageFormat.Tiff, new EncoderParameter(Encoder.ColorDepth, 7L)), Throws.ArgumentException);
      Assert.That(() => image.GetEncoderParameterList(Codec(G.ImageFormat.Bmp).Clsid), Throws.InstanceOf<NotImplementedException>());
      Assert.That(() => image.GetEncoderParameterList(Guid.Empty), Throws.InstanceOf<FileNotFoundException>());
      Assert.That(image.GetEncoderParameterList(Codec(G.ImageFormat.Tiff).Clsid)!.Param.Select(static p => p.Encoder.Guid), Does.Contain(Encoder.Compression.Guid));
    });
  }

  [Test]
  public void Given_ItemsOfAnImage_Then_TheyAreReadSetAndRemovedAsInGdiPlus() {
    using var memory = Opaque();
    using var jpeg = Loaded(Saved(memory, G.ImageFormat.Jpeg));
    Assert.Multiple(() => {
      Assert.That(memory.PropertyIdList, Is.Empty);
      Assert.That(() => memory.RemovePropertyItem(0x10E), Throws.InstanceOf<ExternalException>());
      Assert.That(() => memory.GetPropertyItem(0x10E), Throws.ArgumentException);
      Assert.That(jpeg.PropertyIdList, Is.EqualTo(new[] { 0x5091, 0x5090 }));
      Assert.That(() => jpeg.RemovePropertyItem(0x10E), Throws.ArgumentException);

      jpeg.SetPropertyItem(Item(0x10E, 2, "a\0"u8.ToArray()));
      jpeg.GetPropertyItem(0x10E)!.Value![0] = 0;
      Assert.That(jpeg.GetPropertyItem(0x10E)!.Value, Is.EqualTo("a\0"u8.ToArray()), "items are copies");
      jpeg.RemovePropertyItem(0x10E);
      Assert.That(jpeg.PropertyIdList, Has.Length.EqualTo(2));
    });
  }

  [Test]
  public void Given_ALoadedImage_When_ClonedOrTurned_Then_ItsItemsGoWithItAndItsFormatOnlyWithAClone() {
    using var jpeg = Loaded(Saved(Opaque(), G.ImageFormat.Jpeg));
    jpeg.SetPropertyItem(Item(0x112, 3, 6, 0));

    using var clone = jpeg.Clone();
    using var turned = jpeg.RotateFlipped(RotateFlipType.Rotate90FlipNone);
    using var part = jpeg.Clone(new Rectangle(0, 0, 8, 8), PixelFormat.Format24bppRgb);

    Assert.Multiple(() => {
      Assert.That((clone.RawFormat, clone.PropertyIdList), Is.EqualTo((G.ImageFormat.Jpeg, jpeg.PropertyIdList)));
      Assert.That((turned.RawFormat, turned.PropertyIdList), Is.EqualTo((G.ImageFormat.MemoryBmp, jpeg.PropertyIdList)));
      Assert.That((part.RawFormat, part.PropertyIdList), Is.EqualTo((G.ImageFormat.MemoryBmp, Array.Empty<int>())));
    });
  }

  [Test]
  public void Given_AnExifThumbnail_Then_ItsBytesAreAnItem() {
    var thumbnail = Saved(Memory(2, 2, static (_, _) => _Lime), G.ImageFormat.Jpeg);
    // Little-endian: an empty first directory whose next one names the thumbnail behind it.
    byte[] tiff = [.. "II*\0"u8, 8, 0, 0, 0, 0, 0, 14, 0, 0, 0,
      2, 0, 1, 2, 4, 0, 1, 0, 0, 0, 44, 0, 0, 0, 2, 2, 4, 0, 1, 0, 0, 0, (byte)thumbnail.Length, (byte)(thumbnail.Length >> 8), 0, 0, 0, 0, 0, 0, .. thumbnail];
    var picture = Saved(Opaque(), G.ImageFormat.Jpeg);
    byte[] exif = [0xFF, 0xE1, (byte)((tiff.Length + 8) >> 8), (byte)(tiff.Length + 8), .. "Exif\0\0"u8, .. tiff];

    using var image = Loaded([.. picture[..2], .. exif, .. picture[2..]]);

    Assert.That(image.GetPropertyItem(0x501B)!.Value, Is.EqualTo(thumbnail));
  }

  [Test]
  public void Given_SaveAsCmyk_Then_TheTiffHasFourInksAndLoadsInItsColours() {
    using var image = Memory([Color.Red.ToArgb(), Color.White.ToArgb(), Black, Color.FromArgb(255, 64, 128, 32).ToArgb()], 2);

    using var back = Loaded(Saved(image, G.ImageFormat.Tiff, new EncoderParameter(Encoder.SaveAsCmyk, 1L)));

    Assert.Multiple(() => {
      Assert.That(back.GetPropertyItem(262)!.Value, Is.EqualTo(new byte[] { 5, 0 }), "photometric interpretation: separated");
      Assert.That(Pixels(back), Is.EqualTo(Pixels(image)));
    });
  }

  [Test]
  public void Given_ALoadedIndexedImage_When_ItsPaletteChanges_Then_TheNewImageHasTheColours() {
    using var gray = Opaque().WithFormat(PixelFormat.Format8bppIndexed);
    using var loaded = Loaded(Saved(gray, G.ImageFormat.Png));
    var palette = loaded.Palette;
    palette.Entries[ImageStore.Of(loaded)!.Indices![0]] = Color.Red;

    using var recoloured = loaded.WithPalette(palette);

    Assert.Multiple(() => {
      Assert.That(loaded.PixelFormat, Is.EqualTo(PixelFormat.Format8bppIndexed));
      Assert.That(Pixels(loaded), Is.EqualTo(Pixels(gray)));
      Assert.That(recoloured.GetPixel(0, 0).ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
      Assert.That(recoloured.RawFormat, Is.EqualTo(G.ImageFormat.Png));
    });
  }

  // ---- the fax codings, which GDI+'s small captures do not exhaust ----------------------------------

  [Test]
  public void Given_RunsOfEveryLength_When_FaxedAndRead_Then_TheyAreTheSame() {
    const int Width = 2700;
    var random = new Random(768);
    var pixels = new byte[Width * 60];
    for (var y = 0; y < 60; ++y)
      for (var (x, ink) = (0, (byte)(y & 1)); x < Width; ink ^= 1) {
        var run = Math.Min(Width - x, y < 40 ? (y * 65) + random.Next(66) : random.Next(1, 9));
        pixels.AsSpan((y * Width) + x, run).Fill(ink);
        x += run;
      }

    foreach (var (coding, data) in new[] { (Fax.Coding.Group3, Fax.EncodeGroup3(pixels, Width)), (Fax.Coding.Group4, Fax.EncodeGroup4(pixels, Width)) }) {
      var back = new byte[pixels.Length];
      Fax.Decode(data, back, Width, coding);

      Assert.That(back, Is.EqualTo(pixels), coding.ToString());
    }
  }

  [Test]
  public void Given_DamagedFiles_When_Loaded_Then_TheyLoadOrAreRefusedAsNoImage() {
    var random = new Random(768);
    var files = Capture["tiff"].Select(static l => l[2]).Concat(Capture["items"].Select(static l => l[2])).Select(Bytes).ToArray();
    foreach (var file in files)
      for (var round = 0; round < 12; ++round) {
        var damaged = round % 3 == 0 ? file[..random.Next(8, file.Length)] : file.ToArray();
        for (var i = round % 3; i > 0; --i)
          damaged[random.Next(4, damaged.Length)] = (byte)random.Next(256);
        try {
          using var image = Loaded(damaged);
          _ = image.PropertyItems;
          _ = Pixels(image);
        } catch (ArgumentException) {
          // GDI+'s "Parameter is not valid."
        }
      }
  }
}
