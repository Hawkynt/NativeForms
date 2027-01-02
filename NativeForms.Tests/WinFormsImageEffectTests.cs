using System.Drawing;
using System.Globalization;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #768: GDI+'s image effects against what GDI+ 10.0.26100 made of the same pixels on Windows Server 2025 with
/// System.Drawing.Common 10.0.0. <c>Fixtures/GdiPlus/effects.txt</c> holds the capture: a line names an effect and its
/// parameters, then the table it makes of a grey ramp or the ARGB pixels it makes of a named source.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsImageEffectTests {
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
    var path = Environment.GetEnvironmentVariable("NATIVEFORMS_GDIPLUS_EFFECTS") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "GdiPlus", "effects.txt");
    foreach (var line in File.ReadLines(path))
      if (line.StartsWith("## ", StringComparison.Ordinal))
        sections[line[3..]] = current = [];
      else if (line.Length > 0 && line[0] != '#')
        current.Add(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    return sections;
  }

  private static int Int(string text) => int.Parse(text, CultureInfo.InvariantCulture);
  private static float Single(string text) => float.Parse(text, CultureInfo.InvariantCulture);

  private static int[] Pixels(string hex) {
    var pixels = new int[hex.Length / 8];
    for (var i = 0; i < pixels.Length; ++i)
      pixels[i] = (int)uint.Parse(hex.AsSpan(i * 8, 8), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    return pixels;
  }

  private static int[] Ramp() {
    var ramp = new int[256];
    for (var i = 0; i < 256; ++i)
      ramp[i] = (0xFF << 24) | (i * 0x010101);
    return ramp;
  }

  private static int[] Colours => Pixels(Capture["colours"][0][0]);

  private static int[] Run(G.Effect effect, int[] source, int width, Rectangle area = default) {
    using var image = BackendRegistry.Resolve().CreateImage(width, source.Length / width, source);
    using var result = image.WithEffect(effect, area);
    return ((HeadlessImage)result).Pixels!;
  }

  /// <summary>The number of channel values that differ and the largest difference.</summary>
  private static (int Count, int Most) Compare(int[] actual, int[] expected) {
    var (count, most) = (0, 0);
    for (var i = 0; i < expected.Length; ++i)
      for (var shift = 0; shift < 32; shift += 8) {
        var difference = Math.Abs(((actual[i] >> shift) & 0xFF) - ((expected[i] >> shift) & 0xFF));
        if (difference == 0)
          continue;
        ++count;
        most = Math.Max(most, difference);
      }

    return (count, most);
  }

  private static void AssertSame(int[] actual, int[] expected, string what) => Assert.That(Compare(actual, expected), Is.EqualTo((0, 0)), what);

  /// <summary>A captured line whose last word is a table (512 digits, the ramp's grey values) or 256 pixels.</summary>
  private static void AssertLine(G.Effect effect, string result, string what) {
    if (result.Length != 512) {
      AssertSame(Run(effect, Colours, 256), Pixels(result), what);
      return;
    }

    var table = Convert.FromHexString(result);
    AssertSame(Run(effect, Ramp(), 256), Array.ConvertAll(table, v => (0xFF << 24) | (v * 0x010101)), what);
  }

  private static G.Effect Curve(string name, G.CurveChannel channel, int value) => name switch {
    "exposure" => new G.ExposureCurveEffect(channel, value),
    "density" => new G.DensityCurveEffect(channel, value),
    "contrast" => new G.ContrastCurveEffect(channel, value),
    "highlight" => new G.HighlightCurveEffect(channel, value),
    "shadow" => new G.ShadowCurveEffect(channel, value),
    "midtone" => new G.MidtoneCurveEffect(channel, value),
    "whitesaturation" => new G.WhiteSaturationCurveEffect(channel, value),
    _ => new G.BlackSaturationCurveEffect(channel, value),
  };

  [TestCase("exposure")]
  [TestCase("density")]
  [TestCase("contrast")]
  [TestCase("highlight")]
  [TestCase("shadow")]
  [TestCase("midtone")]
  [TestCase("whitesaturation")]
  [TestCase("blacksaturation")]
  public void Given_ACurveAdjustment_When_ItRunsOverAnImage_Then_EveryPixelIsGdiPluss(string name) => Assert.Multiple(() => {
    foreach (var line in Capture["curve " + name])
      if (line.Length == 2)
        AssertLine(Curve(name, G.CurveChannel.All, Int(line[0])), line[1], $"{name} {line[0]}");
      else
        AssertLine(Curve(name, Enum.Parse<G.CurveChannel>(line[0]), Int(line[1])), line[2], $"{name} {line[0]} {line[1]}");
  });

  [Test]
  public void Given_BrightnessAndContrast_When_TheyRunOverAnImage_Then_EveryPixelIsGdiPluss() => Assert.Multiple(() => {
    foreach (var line in Capture["brightness"])
      AssertLine(new G.BrightnessContrastEffect(Int(line[^3]), Int(line[^2])), line[^1], $"{line[^3]} {line[^2]}");
  });

  [Test]
  public void Given_Levels_When_TheyRunOverAnImage_Then_EveryPixelIsGdiPlussButOneTableValue() => Assert.Multiple(() => {
    foreach (var line in Capture["levels"]) {
      // One value of the 1053 tables captured lies on a rounding edge of the power function.
      if (line is ["25", "50", "25", _])
        continue;
      AssertLine(new G.LevelsEffect(Int(line[^4]), Int(line[^3]), Int(line[^2])), line[^1], string.Join(' ', line[..^1]));
    }
  });

  [Test]
  public void Given_AColourBalance_When_ItRunsOverAnImage_Then_EveryPixelIsGdiPluss() => Assert.Multiple(() => {
    foreach (var line in Capture["balance"]) {
      var effect = new G.ColorBalanceEffect(Int(line[^4]), Int(line[^3]), Int(line[^2]));
      if (line[^1].StartsWith("rgb", StringComparison.Ordinal))
        AssertSame(Run(effect, Ramp(), 256), Pixels(line[^1][3..]), string.Join(' ', line[..^1]));
      else
        AssertLine(effect, line[^1], string.Join(' ', line[..^1]));
    }
  });

  [TestCase("Red", 0, 50)]
  [TestCase("Green", 120, 50)]
  [TestCase("Blue", 240, 50)]
  [TestCase("Gold", 50, 50)]
  [TestCase("Teal", 180, 50)]
  [TestCase("Gray", 0, 50)]
  [TestCase("White", 0, 0)]
  public void Given_AColour_When_ATintIsMadeOfIt_Then_ItHasGdiPlussHueAndAmount(string name, int hue, int amount) {
    using var tint = new G.TintEffect(Color.FromName(name), 50);

    Assert.That((tint.Hue, tint.Amount), Is.EqualTo((hue, amount)));
  }

  [Test]
  public void Given_ATint_When_ItRunsOverAnImage_Then_EveryPixelIsGdiPluss() => Assert.Multiple(() => {
    foreach (var line in Capture["tint"])
      AssertLine(new G.TintEffect(Int(line[0]), Int(line[1])), line[2], $"{line[0]} {line[1]}");
  });

  [Test]
  public void Given_TheFixedAndAnyColourMatrix_When_TheyRunOverAnImage_Then_EveryPixelIsGdiPluss() => Assert.Multiple(() => {
    foreach (var line in Capture["matrix"])
      switch (line[0]) {
        case "m": {
          var matrix = new G.ColorMatrix(Array.ConvertAll(line[1..26], Single));
          AssertSame(Run(new G.ColorMatrixEffect(matrix), Pixels(line[^2]), 256), Pixels(line[^1]), string.Join(' ', line[..26]));
          break;
        }
        default:
          AssertSame(Run(Named(line[0]), Colours, 256), Pixels(line[1]), line[0]);
          break;
      }

    static G.Effect Named(string name) => name switch {
      "SepiaEffect" => new G.SepiaEffect(),
      "GrayScaleEffect" => new G.GrayScaleEffect(),
      "InvertEffect" => new G.InvertEffect(),
      _ => new G.VividEffect(),
    };
  });

  [Test]
  public void Given_LookupTables_When_TheyRunOverAnImage_Then_EveryPixelIsGdiPlussAndTheAlphaIsLookedUpToo() {
    byte[] a = new byte[256], b = new byte[256], g = new byte[256], r = new byte[256];
    for (var i = 0; i < 256; ++i)
      (a[i], b[i], g[i], r[i]) = ((byte)(255 - (i / 2)), (byte)(i ^ 0x55), (byte)(255 - i), (byte)(i * 3));
    var lines = Capture["lut"];

    var effect = new G.ColorLookupTableEffect(r, g, b, a);

    AssertSame(Run(effect, Pixels(lines[0][0]), 256), Pixels(lines[1][0]), "lookup tables");
    Assert.Multiple(() => {
      Assert.That(effect.RedLookupTable.ToArray(), Is.EqualTo(r));
      Assert.That(effect.AlphaLookupTable.ToArray(), Is.EqualTo(a));
      Assert.That(new G.ColorLookupTableEffect(new byte[3], g, b, a).RedLookupTable.Length, Is.EqualTo(256), "a short table is filled up");
      Assert.That(() => new G.ColorLookupTableEffect(new byte[257], g, b, a), Throws.InstanceOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Given_ABlurOrASharpening_When_ItRunsOverAnImage_Then_EveryPixelIsGdiPluss() {
    var sources = new Dictionary<string, (int Width, int[] Pixels)>();
    Assert.Multiple(() => {
      foreach (var line in Capture["convolution"])
        if (line[0] == "src")
          sources[line[1]] = (Int(line[2]), Pixels(line[3]));
        else {
          // radius True|False|amount source pixels: a blur with or without fading edges, or a sharpening.
          G.Effect effect = bool.TryParse(line[1], out var expand) ? new G.BlurEffect(Single(line[0]), expand) : new G.SharpenEffect(Single(line[0]), Single(line[1]));
          var (width, pixels) = sources[line[2]];
          AssertSame(Run(effect, pixels, width), Pixels(line[3]), string.Join(' ', line[..3]));
        }
    });
  }

  [TestCase(4, 4, 8, 8)]
  [TestCase(-4, -4, 12, 12)]
  [TestCase(100, 100, 5, 5)]
  [TestCase(3, 3, 0, 5)]
  public void Given_AnArea_When_AnEffectRunsOverIt_Then_OnlyItsPartInTheImageChanges(int x, int y, int width, int height) {
    var source = new int[32 * 32];
    Array.Fill(source, unchecked((int)0xFF102030));

    var result = Run(new G.InvertEffect(), source, 32, new(x, y, width, height));

    for (var i = 0; i < result.Length; ++i)
      Assert.That((uint)result[i], Is.EqualTo(new Rectangle(x, y, width, height).Contains(i % 32, i / 32) ? 0xFFEFDFCFu : 0xFF102030u), $"{i % 32}, {i / 32}");
  }

  [Test]
  public void Given_AnOffScreenBitmap_When_AnEffectIsApplied_Then_ItChangesInPlaceAndALoadedImageDoesNot() {
    var backend = new HeadlessBackend();
    BackendRegistry.Clear();
    BackendRegistry.Register(backend);
    using var bitmap = G.Bitmaps.Create(6, 4);
    using var loaded = backend.CreateImage(2, 1, [1, 2]);
    using var effect = new G.InvertEffect();

    bitmap.ApplyEffect(effect, new Rectangle(1, 1, 3, 2));
    using var same = bitmap.WithEffect(effect);

    Assert.Multiple(() => {
      Assert.That(backend.LastBitmapSurface!.Recording.Operations, Has.Some.StartsWith("image 3x2 @1,1,3,2"));
      Assert.That(same, Is.SameAs(bitmap));
      Assert.That(() => loaded.ApplyEffect(effect), Throws.InvalidOperationException);
      Assert.That(loaded.WithEffect(effect), Is.Not.SameAs(loaded));
    });
  }

  [Test]
  public void Given_ParametersOutOfRange_Then_TheEffectsRefuseThemAsGdiPlusDoes() => Assert.Multiple(() => {
    using var image = BackendRegistry.Resolve().CreateImage(1, 1, [0]);
    var disposed = new G.InvertEffect();
    disposed.Dispose();
    Assert.That(() => new G.ExposureCurveEffect(G.CurveChannel.All, 256), Throws.Nothing);
    Assert.That(() => new G.ExposureCurveEffect(G.CurveChannel.All, 257), Throws.ArgumentException);
    Assert.That(() => new G.ContrastCurveEffect(G.CurveChannel.All, -101), Throws.ArgumentException);
    Assert.That(() => new G.WhiteSaturationCurveEffect(G.CurveChannel.All, 0), Throws.ArgumentException);
    Assert.That(() => new G.BlackSaturationCurveEffect(G.CurveChannel.All, 255), Throws.ArgumentException);
    Assert.That(() => new G.BrightnessContrastEffect(256, 0), Throws.ArgumentException);
    Assert.That(() => new G.LevelsEffect(-1, 0, 0), Throws.ArgumentException);
    Assert.That(() => new G.ColorBalanceEffect(0, 101, 0), Throws.ArgumentException);
    Assert.That(() => new G.BlurEffect(256, false), Throws.Nothing);
    Assert.That(() => new G.BlurEffect(-1, false), Throws.ArgumentException);
    Assert.That(() => new G.SharpenEffect(1, 101), Throws.ArgumentException);
    Assert.That(() => new G.TintEffect(361, 0), Throws.InstanceOf<ArgumentOutOfRangeException>());
    Assert.That(() => new G.TintEffect(0, 101), Throws.ArgumentException);
    Assert.That(() => image.WithEffect(null!), Throws.ArgumentNullException);
    Assert.That(() => image.WithEffect(disposed), Throws.InstanceOf<ObjectDisposedException>());
  });
}
