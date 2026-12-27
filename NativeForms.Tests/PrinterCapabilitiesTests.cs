using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms;
using Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#767: a printer's capabilities, trays, resolutions and units, as System.Drawing.Printing has them.</summary>
[TestFixture]
internal sealed class PrinterCapabilitiesTests {
  private static readonly PrinterCapabilities _laser = new() {
    CanDuplex = true,
    MaximumCopies = 250,
    LandscapeAngle = 270,
    SupportsColor = false,
    PaperSizes = [PaperSize.FromKind(PaperKind.A4), new PaperSize("Index card", 300, 500)],
    PaperSources = [new PaperSource { RawKind = 7, SourceName = "Auto" }, new PaperSource { RawKind = 260, SourceName = "Tray 3" }],
    Resolutions = [new PrinterResolution { X = 600, Y = 600 }, new PrinterResolution { X = 1200, Y = 600 }],
    DefaultPaperSource = new PaperSource { RawKind = 260, SourceName = "Tray 3" },
  };

  /// <summary>Runs <paramref name="action"/> inside Application.Run on a backend with the headless print system.</summary>
  private static void Run(HeadlessPrintSystem system, Action action) {
    var backend = new HeadlessBackend { PrintSystem = system, RunAction = action };
    Application.Run(new Form(), backend);
  }

  [Test]
  public void Given_APrinterThatReportsItsCapabilities_When_PrinterSettingsAreRead_Then_TheyAreThePrinters() {
    var system = new HeadlessPrintSystem();
    system.Capabilities["Office Laser"] = _laser;
    bool duplex = false, plotter = true, color = true;
    int copies = 0, angle = 0;
    string[] papers = [], sources = [];
    PrinterResolution[] resolutions = [];
    Run(system, () => {
      var settings = new PrinterSettings();
      (duplex, plotter, color, copies, angle) = (settings.CanDuplex, settings.IsPlotter, settings.SupportsColor, settings.MaximumCopies, settings.LandscapeAngle);
      papers = [.. settings.PaperSizes.Select(static p => p.PaperName)];
      sources = [.. settings.PaperSources.Select(static s => $"{s.SourceName}:{s.Kind}")];
      resolutions = [.. settings.PrinterResolutions];
    });

    Assert.Multiple(() => {
      Assert.That((duplex, plotter, color, copies, angle), Is.EqualTo((true, false, false, 250, 270)));
      Assert.That(papers, Is.EqualTo(new[] { "A4", "Index card" }));
      Assert.That(sources, Is.EqualTo(new[] { "Auto:AutomaticFeed", "Tray 3:Custom" }), "a driver's own bin (256 and up) is Custom");
      Assert.That(resolutions.Select(static r => r.Kind), Is.EqualTo(new[] {
        PrinterResolutionKind.High, PrinterResolutionKind.Medium, PrinterResolutionKind.Low, PrinterResolutionKind.Draft,
        PrinterResolutionKind.Custom, PrinterResolutionKind.Custom,
      }), "the four quality levels first, as in WinForms");
      Assert.That(resolutions.Select(static r => r.X), Is.EqualTo(new[] { -4, -3, -2, -1, 600, 1200 }));
    });
  }

  [Test]
  public void Given_APrinterThatReportsNothing_When_PrinterSettingsAreRead_Then_TheyFallBackToTheStandardOnes() {
    var system = new HeadlessPrintSystem();
    PrinterSettings.PaperSizeCollection? papers = null;
    PrinterSettings.PaperSourceCollection? sources = null;
    int copies = 0, resolutions = 0;
    bool color = false;
    Run(system, () => {
      var settings = new PrinterSettings();
      (papers, sources, copies, color, resolutions) = (settings.PaperSizes, settings.PaperSources, settings.MaximumCopies, settings.SupportsColor, settings.PrinterResolutions.Count);
    });

    Assert.Multiple(() => {
      Assert.That(papers!.Select(static p => p.Kind), Does.Contain(PaperKind.A4).And.Contain(PaperKind.Letter));
      Assert.That(sources!.Single().Kind, Is.EqualTo(PaperSourceKind.FormSource));
      Assert.That(copies, Is.EqualTo(999));
      Assert.That(color, Is.True);
      Assert.That(resolutions, Is.EqualTo(4), "only the quality levels");
    });
  }

  [Test]
  public void Given_PageSettingsNotTold_When_TheirTrayAndResolutionAreRead_Then_TheyAreThePrintersDefaults() {
    var system = new HeadlessPrintSystem();
    system.Capabilities["Office Laser"] = _laser;
    PaperSource? source = null;
    PrinterResolution? resolution = null;
    Run(system, () => {
      var page = new PageSettings();
      source = page.PaperSource;
      resolution = page.PrinterResolution;
    });

    Assert.Multiple(() => {
      Assert.That(source!.SourceName, Is.EqualTo("Tray 3"));
      Assert.That(resolution!.Kind, Is.EqualTo(PrinterResolutionKind.High));
    });
  }

  [Test]
  public void Given_ATrayAndAResolutionChosen_When_TheDocumentPrints_Then_TheJobCarriesThem() {
    var system = new HeadlessPrintSystem();
    var backend = new HeadlessBackend { PrintSystem = system };
    var document = PrintDocumentTests.Pages(backend, 1);
    document.DefaultPageSettings.PaperSource = new PaperSource { RawKind = 260, SourceName = "Tray 3" };
    document.DefaultPageSettings.PrinterResolution = new PrinterResolution { X = 300, Y = 150 };
    var draft = new PrintDocument(backend);
    draft.DefaultPageSettings.PrinterResolution = new PrinterResolution { Kind = PrinterResolutionKind.Draft };
    draft.PrintPage += static (_, _) => { };

    document.Print();
    draft.Print();

    Assert.Multiple(() => {
      var page = system.Jobs[0].Options.Page;
      Assert.That((page.PaperSourceRawKind, page.ResolutionX, page.ResolutionY), Is.EqualTo((260, 300, 150)));
      var quality = system.Jobs[1].Options.Page;
      Assert.That((quality.PaperSourceRawKind, quality.ResolutionX, quality.ResolutionY), Is.EqualTo((0, -1, 0)), "a quality level travels as its negative number");
    });
  }

  [Test]
  public void Given_PageSettingsWithATray_When_Cloned_Then_TheCopyChangesIndependently() {
    var page = new PageSettings { PaperSource = new PaperSource { RawKind = 2, SourceName = "Lower" }, PrinterResolution = new PrinterResolution { X = 600, Y = 600 } };

    var copy = page.Clone();
    copy.PaperSource.SourceName = "Changed";
    copy.PrinterResolution.X = 300;

    Assert.That((page.PaperSource.SourceName, page.PrinterResolution.X), Is.EqualTo(("Lower", 600)));
  }

  [Test]
  public void Given_PrinterSettings_When_AMeasurementGraphicsIsMade_Then_ItMeasuresInPageUnitsAndRecordsNothingAnywhere() {
    var settings = new PrinterSettings();
    var font = new Font("Sans", 72);

    var graphics = settings.CreateMeasurementGraphics();
    var size = graphics.MeasureText("W", font);
    graphics.DrawText("W", font, Color.Black, new Rectangle(0, 0, 100, 100));

    Assert.Multiple(() => {
      Assert.That(size.Height, Is.InRange(100, 140), "72 pt is an inch: 100 page units and some leading");
      Assert.That(settings.CreateMeasurementGraphics(true), Is.Not.SameAs(graphics));
      Assert.That(settings.CreateMeasurementGraphics(settings.DefaultPageSettings, true).MeasureText("W", font), Is.EqualTo(size));
    });
  }

  [Test]
  public void Given_TheInstalledPrinters_Then_TheyAreAStringCollection() {
    var system = new HeadlessPrintSystem();
    PrinterSettings.StringCollection? printers = null;
    Run(system, () => printers = PrinterSettings.InstalledPrinters);

    var copy = new string[3];
    printers!.CopyTo(copy, 1);
    var index = printers.Add("Added");

    Assert.Multiple(() => {
      Assert.That(copy, Is.EqualTo(new[] { null, "Office Laser", "Label Printer" }));
      Assert.That(index, Is.EqualTo(2));
      Assert.That(printers[2], Is.EqualTo("Added"));
      Assert.That(printers, Has.Count.EqualTo(3));
    });
  }

  [TestCase(100, PrinterUnit.Display, PrinterUnit.TenthsOfAMillimeter, 254)]
  [TestCase(100, PrinterUnit.Display, PrinterUnit.HundredthsOfAMillimeter, 2540)]
  [TestCase(100, PrinterUnit.Display, PrinterUnit.ThousandthsOfAnInch, 1000)]
  [TestCase(2100, PrinterUnit.TenthsOfAMillimeter, PrinterUnit.Display, 827)]
  [TestCase(5, PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display, 0)]
  [TestCase(15, PrinterUnit.ThousandthsOfAnInch, PrinterUnit.Display, 2)]
  public void Given_ALength_When_Converted_Then_ItIsRoundedHalfToEvenAsWinFormsDoes(int value, PrinterUnit from, PrinterUnit to, int expected)
    => Assert.That(PrinterUnitConvert.Convert(value, from, to), Is.EqualTo(expected));

  [Test]
  public void Given_GeometryAndMargins_When_Converted_Then_EachLengthIsConverted() {
    const PrinterUnit display = PrinterUnit.Display, mm10 = PrinterUnit.TenthsOfAMillimeter;

    Assert.Multiple(() => {
      Assert.That(PrinterUnitConvert.Convert(1.0, display, PrinterUnit.HundredthsOfAMillimeter), Is.EqualTo(25.4).Within(1e-12));
      Assert.That(PrinterUnitConvert.Convert(new Point(100, 50), display, mm10), Is.EqualTo(new Point(254, 127)));
      Assert.That(PrinterUnitConvert.Convert(new Size(850, 1100), display, mm10), Is.EqualTo(new Size(2159, 2794)));
      Assert.That(PrinterUnitConvert.Convert(new Rectangle(10, 20, 30, 40), display, mm10), Is.EqualTo(new Rectangle(25, 51, 76, 102)));
      Assert.That(PrinterUnitConvert.Convert(new Margins(100, 100, 50, 0), display, mm10), Is.EqualTo(new Margins(254, 254, 127, 0)));
    });
  }

  [Test]
  public void Given_PaperKind_Then_ItHasEveryWin32PaperNumber() {
    Assert.Multiple(() => {
      Assert.That((int)PaperKind.A2, Is.EqualTo(66));
      Assert.That((int)PaperKind.InviteEnvelope, Is.EqualTo(47));
      Assert.That((int)PaperKind.LetterExtra, Is.EqualTo(50), "48 and 49 are unused");
      Assert.That((int)PaperKind.PrcEnvelopeNumber10Rotated, Is.EqualTo(118));
      Assert.That(System.Enum.GetValues<PaperKind>(), Has.Length.EqualTo(117));
      Assert.That(new PaperSize("Big", 1654, 2339) { RawKind = 66 }.Kind, Is.EqualTo(PaperKind.A2), "a driver's A2 is named now");
    });
  }

  [Test]
  public void Given_APrinterResolution_Then_ItsKindIsCheckedAndItPrintsAsWinForms() {
    var resolution = new PrinterResolution();

    Assert.Multiple(() => {
      Assert.That(resolution.Kind, Is.EqualTo(PrinterResolutionKind.Custom));
      Assert.That(() => resolution.Kind = (PrinterResolutionKind)(-5), Throws.TypeOf<InvalidEnumArgumentException>());
      Assert.That(new PrinterResolution { X = 600, Y = 300 }.ToString(), Is.EqualTo("[PrinterResolution X=600 Y=300]"));
      Assert.That(new PrinterResolution { Kind = PrinterResolutionKind.Low }.ToString(), Is.EqualTo("[PrinterResolution Low]"));
      Assert.That(new PaperSource().Kind, Is.EqualTo(PaperSourceKind.Custom));
      Assert.That(new PaperSource { RawKind = 4, SourceName = "Manual" }.ToString(), Is.EqualTo("[PaperSource Manual Kind=Manual]"));
    });
  }

  [Test]
  public void Given_AnImageOrAFormat_When_AskedForDirectPrinting_Then_TheAnswerIsNoAsEveryPageIsDrawn() {
    var settings = new PrinterSettings();

    Assert.Multiple(() => {
      Assert.That(settings.IsDirectPrintingSupported(ImageFormat.Jpeg), Is.False);
      Assert.That(settings.IsDirectPrintingSupported(new HeadlessBackend().CreateImage(1, 1, [0])), Is.False);
    });
  }
}
