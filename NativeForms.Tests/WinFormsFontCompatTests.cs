using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;
#endif
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: the members of GDI+'s <c>Font</c> the toolkit's font descriptor does not carry, from the compatibility package.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class WinFormsFontCompatTests {
  [SetUp]
  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  [Test]
  public void Given_AFont_Then_ItsNameSizeUnitAndStyleFlagsReadAsInGdiPlus() {
    var font = new Font("Segoe UI", 9.75f, FontStyle.Bold | FontStyle.Underline);

    Assert.Multiple(() => {
      Assert.That(font.Name, Is.EqualTo("Segoe UI"));
      Assert.That(font.Size, Is.EqualTo(9.75f));
      Assert.That(font.Unit, Is.EqualTo(G.GraphicsUnit.Point), "a NativeForms font is sized in points");
      Assert.That(font.Bold, Is.True);
      Assert.That(font.Italic, Is.False);
      Assert.That(font.Underline, Is.True);
      Assert.That(font.Strikeout, Is.False);
      Assert.That(font.OriginalFontName, Is.EqualTo("Segoe UI"));
      Assert.That(font.IsSystemFont, Is.False);
      Assert.That(font.SystemFontName, Is.Empty);
      Assert.That(font.GdiCharSet, Is.EqualTo((byte)1), "DEFAULT_CHARSET, as GDI+ answers for a font made without one");
      Assert.That(font.GdiVerticalFont, Is.False);
    });
  }

  [Test]
  public void Given_ABackend_When_TheHeightIsRead_Then_ItIsTheLineTheBackendMeasuresIn96DpiPixels() {
    var backend = new HeadlessBackend { TextMeasure = (_, f) => new(10, (int)Math.Round(f.SizeInPoints * 2)), DpiScale = 2 };
    BackendRegistry.Register(backend);
    var font = new Font("Sans", 9f);

    Assert.Multiple(() => {
      Assert.That(font.Height, Is.EqualTo(9), "18 device pixels at twice 96 DPI");
      Assert.That(font.GetHeight(), Is.EqualTo(9f));
      Assert.That(font.GetHeight(192f), Is.EqualTo(18f), "a line in pixels at the given DPI");
      Assert.That(font.GetHeight(new G.Graphics(new RecordingGraphics())), Is.EqualTo(9f), "at the surface's DPI");
    });
  }

  [Test]
  public void Given_AFractionalLine_When_TheHeightIsRead_Then_ItRoundsUpAsInGdiPlus() {
    BackendRegistry.Register(new HeadlessBackend { TextMeasure = (_, _) => new(10, 31), DpiScale = 2 });

    Assert.That(new Font("Sans", 9f).Height, Is.EqualTo(16), "15.5 pixels round up, as GDI+'s Height is the ceiling of GetHeight");
  }

  [Test]
  public void Given_NoBackend_When_TheHeightIsRead_Then_ItIsEstimatedFromThePointSize() {
    var font = new Font("Sans", 9f);

    Assert.Multiple(() => {
      Assert.That(font.GetHeight(), Is.EqualTo(9f * 96 / 72 * 1.2f).Within(0.001f), "the usual line spacing of 1.2 em");
      Assert.That(font.Height, Is.EqualTo(15));
    });
  }

  [Test]
  public void Given_AFont_When_ClonedOrDisposed_Then_ItStaysTheSameImmutableFont() {
    var font = new Font("Sans", 9f, FontStyle.Italic);

    font.Dispose();

    Assert.Multiple(() => {
      Assert.That(font.Clone(), Is.EqualTo(font));
      Assert.That(font.Name, Is.EqualTo("Sans"), "a disposed font still reads, as nothing native was released");
    });
  }

  [Test]
  public void Given_AFamily_Then_ItNamesTheFontsFamilyAndBuildsFonts() {
    var family = new G.FontFamily("Segoe UI");

    var font = new Font(family, 9f, FontStyle.Bold);

    Assert.Multiple(() => {
      Assert.That(font.Family, Is.EqualTo("Segoe UI"), "a family converts to its name");
      Assert.That(font.FontFamily, Is.EqualTo(family));
      Assert.That(font.FontFamily.Name, Is.EqualTo("Segoe UI"));
      Assert.That(family.GetName(0), Is.EqualTo("Segoe UI"));
      Assert.That(family.IsStyleAvailable(FontStyle.Italic), Is.True);
      Assert.That(family.ToString(), Is.EqualTo("[FontFamily: Name=Segoe UI]"));
      Assert.That(new G.FontFamily("segoe ui").GetHashCode(), Is.EqualTo(family.GetHashCode()), "names compare without case");
      Assert.Throws<ArgumentException>(() => _ = new G.FontFamily(""));
    });
  }

  [Test]
  public void Given_TheGenericFamilies_Then_TheyAreThePlatformsFaces() {
    Assert.Multiple(() => {
      Assert.That(G.FontFamily.GenericSansSerif.Name, Is.EqualTo(OperatingSystem.IsWindows() ? "Microsoft Sans Serif" : OperatingSystem.IsMacOS() ? "Helvetica" : "Sans"));
      Assert.That(G.FontFamily.GenericSerif, Is.EqualTo(new G.FontFamily(G.GenericFontFamilies.Serif)));
      Assert.That(G.FontFamily.GenericMonospace.Name, Is.EqualTo(OperatingSystem.IsWindows() ? "Courier New" : OperatingSystem.IsMacOS() ? "Courier" : "Monospace"));
    });
  }

  [Test]
  public void Given_AFamily_Then_ItsMetricsAreInDesignUnitsOfAnEmOf2048() {
    BackendRegistry.Register(new HeadlessBackend { TextMeasure = (_, f) => new(10, (int)Math.Round(f.SizeInPoints * 96 / 72 * 1.25)) });
    var family = new G.FontFamily("Sans");

    Assert.Multiple(() => {
      Assert.That(family.GetEmHeight(FontStyle.Regular), Is.EqualTo(2048));
      Assert.That(family.GetLineSpacing(FontStyle.Regular), Is.EqualTo(2560), "a line of 1.25 em");
    });
  }
}
