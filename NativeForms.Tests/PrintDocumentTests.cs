using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#353: PrintDocument's event sequence, page geometry, recordings and print jobs.</summary>
[TestFixture]
internal sealed class PrintDocumentTests {
  private static readonly Font _font = new("Sans", 10);

  /// <summary>A document of <paramref name="pages"/> pages, each drawing "Page n" and a box at its margins.</summary>
  internal static PrintDocument Pages(HeadlessBackend backend, int pages, List<string>? log = null) {
    var document = new PrintDocument(backend) { DocumentName = "Report" };
    document.DefaultPageSettings.PaperSize = PaperSize.FromKind(PaperKind.Letter);
    var page = 0;
    document.BeginPrint += (_, e) => {
      page = 0;
      log?.Add($"begin {e.PrintAction}");
    };
    document.QueryPageSettings += (_, _) => log?.Add("query");
    document.PrintPage += (_, e) => {
      ++page;
      log?.Add($"page {page}");
      e.Graphics.DrawRectangle(Color.Black, e.MarginBounds);
      e.Graphics.DrawText($"Page {page}", _font, Color.Black, e.MarginBounds);
      e.HasMorePages = page < pages;
    };
    document.EndPrint += (_, e) => log?.Add($"end {e.Cancel}");
    return document;
  }

  [Test]
  public void Given_ADocumentOfTwoPages_When_Printed_Then_TheEventsRunInWinFormsOrder() {
    var backend = new HeadlessBackend { PrintSystem = new() };
    var log = new List<string>();

    Pages(backend, 2, log).Print();

    Assert.That(log, Is.EqualTo(new[] { "begin PrintToPrinter", "query", "page 1", "query", "page 2", "end False" }));
  }

  [Test]
  public void Given_ADocumentOfTwoPages_When_Printed_Then_TheJobGetsBothPagesAndIsSent() {
    var system = new HeadlessPrintSystem();
    var backend = new HeadlessBackend { PrintSystem = system };
    var document = Pages(backend, 2);
    document.PrinterSettings.Copies = 3;
    document.PrinterSettings.PrinterName = "Label Printer";

    document.Print();

    var job = system.Jobs.Single();
    Assert.Multiple(() => {
      Assert.That(job.Options.DocumentName, Is.EqualTo("Report"));
      Assert.That(job.Options.Printer.Copies, Is.EqualTo(3));
      Assert.That(job.Options.Printer.PrinterName, Is.EqualTo("Label Printer"));
      Assert.That(job.Pages, Has.Count.EqualTo(2));
      Assert.That(job.Pages[0].Output.Operations, Does.Contain("text \"Page 1\" #FF000000 TopLeft @100,100"));
      Assert.That(job.Pages[1].Output.Operations, Does.Contain("text \"Page 2\" #FF000000 TopLeft @100,100"));
      Assert.That(job.Sent, Is.True);
      Assert.That(job.Disposed, Is.True);
    });
  }

  [Test]
  public void Given_BeginPrintCancels_When_Printed_Then_NoJobStartsAndEndPrintSaysCancelled() {
    var system = new HeadlessPrintSystem();
    var log = new List<string>();
    var document = Pages(new HeadlessBackend { PrintSystem = system }, 2, log);
    document.BeginPrint += (_, e) => e.Cancel = true;

    document.Print();

    Assert.Multiple(() => {
      Assert.That(system.Jobs, Is.Empty);
      Assert.That(log, Is.EqualTo(new[] { "begin PrintToPrinter", "end True" }));
    });
  }

  [Test]
  public void Given_PrintPageCancelsOnPageTwo_When_Printed_Then_TheJobIsThrownAway() {
    var system = new HeadlessPrintSystem();
    var document = Pages(new HeadlessBackend { PrintSystem = system }, 3);
    var count = 0;
    document.PrintPage += (_, e) => e.Cancel = ++count == 2;

    document.Print();

    var job = system.Jobs.Single();
    Assert.Multiple(() => {
      Assert.That(job.Pages, Has.Count.EqualTo(1));
      Assert.That(job.Sent, Is.False);
    });
  }

  [Test]
  public void Given_AHandlerThrows_When_Printed_Then_TheJobIsThrownAwayAndTheErrorSurfaces() {
    var system = new HeadlessPrintSystem();
    var document = Pages(new HeadlessBackend { PrintSystem = system }, 3);
    var count = 0;
    document.PrintPage += (_, _) => {
      if (++count == 2)
        throw new InvalidOperationException("boom");
    };

    Assert.Throws<InvalidOperationException>(document.Print);
    Assert.Multiple(() => {
      Assert.That(system.Jobs.Single().Sent, Is.False);
      Assert.That(system.Jobs.Single().Disposed, Is.True);
    });
  }

  [Test]
  public void Given_NoPrinting_When_Printed_Then_InvalidPrinterException()
      => Assert.Throws<InvalidPrinterException>(Pages(new HeadlessBackend(), 1).Print);

  [Test]
  public void Given_NoPrinterInstalled_When_Printed_Then_InvalidPrinterException() {
    var system = new HeadlessPrintSystem { DefaultPrinterName = null };
    system.Printers.Clear();

    Assert.Throws<InvalidPrinterException>(Pages(new HeadlessBackend { PrintSystem = system }, 1).Print);
  }

  [Test]
  public void Given_AnUnknownPrinter_When_Printed_Then_InvalidPrinterException() {
    var backend = new HeadlessBackend { PrintSystem = new() };
    var form = new Form();
    backend.RunAction = () => {
      var document = Pages(backend, 1);
      document.PrinterSettings.PrinterName = "Nowhere";
      Assert.Throws<InvalidPrinterException>(document.Print);
    };

    Application.Run(form, backend);
  }

  [Test]
  public void Given_LetterWithInchMargins_Then_ThePageAndMarginBoundsAreInHundredthsOfAnInch() {
    var bounds = new List<(Rectangle Page, Rectangle Margins)>();
    var document = new PrintDocument(new HeadlessBackend { PrintSystem = new() });
    document.DefaultPageSettings.PaperSize = PaperSize.FromKind(PaperKind.Letter);
    var landscape = false;
    document.QueryPageSettings += (_, e) => e.PageSettings.Landscape = landscape;
    document.PrintPage += (_, e) => {
      bounds.Add((e.PageBounds, e.MarginBounds));
      e.HasMorePages = !landscape;
      landscape = true;
    };

    document.Print();

    Assert.Multiple(() => {
      Assert.That(bounds[0].Page, Is.EqualTo(new Rectangle(0, 0, 850, 1100)));
      Assert.That(bounds[0].Margins, Is.EqualTo(new Rectangle(100, 100, 650, 900)));
      Assert.That(bounds[1].Page, Is.EqualTo(new Rectangle(0, 0, 1100, 850)), "QueryPageSettings turned page 2");
      Assert.That(bounds[1].Margins, Is.EqualTo(new Rectangle(100, 100, 900, 650)));
      Assert.That(document.DefaultPageSettings.Landscape, Is.False, "the handler changed a copy");
    });
  }

  [Test]
  public void Given_OriginAtMargins_Then_ZeroZeroIsTheMarginCornerAndDrawingIsClippedToTheMargins() {
    var system = new HeadlessPrintSystem();
    var document = new PrintDocument(new HeadlessBackend { PrintSystem = system }) { OriginAtMargins = true };
    document.DefaultPageSettings.PaperSize = PaperSize.FromKind(PaperKind.Letter);
    document.PrintPage += (_, e) => e.Graphics.FillRectangle(Color.Red, new Rectangle(0, 0, 10, 10));

    document.Print();

    var operations = system.Jobs.Single().Pages.Single().Output.Operations;
    Assert.That(operations, Is.EqualTo(new[] { "clip 100,100,650,900", "fill #FFFF0000 100,100,10,10", "unclip" }));
  }

  [Test]
  public void Given_TheScreenMeasuresText_Then_PrintPageMeasuresItInPageUnits() {
    var size = Size.Empty;
    var document = new PrintDocument(new HeadlessBackend { PrintSystem = new() });
    document.PrintPage += (_, e) => size = e.Graphics.MeasureText("abcd", _font);

    document.Print();

    // 28 × 16 screen pixels at 96 dpi are 29.2 × 16.7 hundredths of an inch.
    Assert.That(size, Is.EqualTo(new Size(30, 17)));
  }

  // #1168: what the WinForms import makes of a handler that draws its page with GDI+.
  [Test]
  public void Given_APageDrawnThroughTheCompatibilityGraphics_Then_TextAndShapesReachTheJobInPageUnits() {
    var system = new HeadlessPrintSystem();
    var document = new PrintDocument(new HeadlessBackend { PrintSystem = system });
    var (direct, wrapped) = (SizeF.Empty, SizeF.Empty);
    document.PrintPage += (_, e) => {
      using var graphics = new Hawkynt.NativeForms.WinForms.Drawing.Graphics(e.Graphics);
      direct = e.Graphics.MeasureText("Two on a page", _font);
      wrapped = graphics.MeasureString("Two on a page", _font);
      graphics.FillRectangle(Hawkynt.NativeForms.WinForms.Drawing.Brushes.Red, new Rectangle(100, 100, 200, 50));
      graphics.DrawString("Two on a page", _font, Hawkynt.NativeForms.WinForms.Drawing.Brushes.Black, e.MarginBounds);
    };

    document.Print();

    var drawn = system.Jobs.Single().Pages.Single().Output.Operations;
    Assert.Multiple(() => {
      Assert.That(wrapped.Height, Is.EqualTo(direct.Height).Within(direct.Height / 4));
      Assert.That(drawn, Has.Some.Contains("Two on a page").And.Some.Contains("FFFF0000 100,100,200,50"), string.Join("\n", drawn));
    });
  }

  [Test]
  public void Given_ARecording_When_Rendered_Then_EdgesThicknessAndFontsScaleAndTheOffsetApplies() {
    var document = new PrintDocument(new HeadlessBackend());
    document.PrintPage += (_, e) => {
      e.Graphics.PushClip(new Rectangle(0, 0, 400, 400));
      e.Graphics.DrawRectangle(Color.Black, new Rectangle(100, 100, 50, 50), 2);
      e.Graphics.DrawText("Hi", _font, Color.Black, new Rectangle(10, 10, 100, 20));
      e.Graphics.DrawPolyline(Color.Black, [new(0, 0), new(10, 10)]);
    };
    var page = document.RenderPreview(null).Single();
    var output = new RecordingGraphics();

    page.Render(output, 2, 1.5, 10, 20);

    Assert.Multiple(() => {
      Assert.That(output.Operations, Does.Contain("rect #FF000000 210,220,100,100"));
      Assert.That(output.Operations, Does.Contain("text \"Hi\" #FF000000 TopLeft @30,40"));
      Assert.That(output.TextDraws.Single().Font.SizeInPoints, Is.EqualTo(15f));
      Assert.That(output.Operations[0], Is.EqualTo("clip 10,20,800,800"));
      Assert.That(output.Operations[^1], Is.EqualTo("unclip"), "the clip the handler left open is closed");
    });
  }

  [Test]
  public void Given_TurnedTextAndPathsOnAPage_When_Rendered_Then_TheyStayTurnedAndWhole() {
    var document = new PrintDocument(new HeadlessBackend()) { OriginAtMargins = true };
    document.DefaultPageSettings.Margins = new(100, 100, 50, 100);
    document.PrintPage += (_, e) => {
      var g = e.Graphics;
      g.DrawText("Up", _font, Color.Black, new(0, 0, 40, 20), ContentAlignment.MiddleCenter, TextTrimming.None, new(0, -1, 1, 0, 10, 60));
      g.DrawTextRotated("Side", _font, Color.Black, new(0, 0, 20, 40), true);
      g.PushClip([new(0, 0), new(10, 0), new(0, 10)], [3]);
      g.FillPath(Color.Red, [new(0, 0), new(10, 0), new(0, 10), new(1, 1), new(2, 1), new(1, 2)], [3, 3]);
      g.FillPath(new PixelPattern([1, 2, 3, 4], 2, 2, System.Numerics.Matrix3x2.Identity), [new(0, 0), new(10, 0), new(0, 10)], [3]);
    };
    var page = document.RenderPreview(null).Single();
    var output = new RecordingGraphics();

    page.Render(output, 2, 2, 7, 9);

    // The margins' corner lies at 100, 50 of the page: 207, 109 of the target. The turned box starts at 10, 60 of it.
    var (corner, up) = (System.Numerics.Vector2.Transform(new(207, 109), Matrix(output, "\"Up\"")), output.Operations.Single(static o => o.Contains("\"Up\"")));
    Assert.Multiple(() => {
      Assert.That((corner.X, corner.Y), Is.EqualTo((227f, 229f)), up);
      Assert.That(output.Operations, Does.Contain("vtext \"Side\" #FF000000 cw @207,109,40,80"));
      Assert.That(output.Operations, Does.Contain("clippath 207,109 227,109 207,129 Alternate"));
      Assert.That(output.Operations, Does.Contain("fillpath #FFFF0000 207,109 227,109 207,129 | 209,111 211,111 209,113 Alternate"));
      Assert.That(output.Operations, Has.One.StartsWith("fillpattern 2x2 Tile 2,0,0,2,207,109 207,109 227,109 207,129"));
      Assert.That(output.Operations[^1], Is.EqualTo("unclip"));
    });

    static System.Numerics.Matrix3x2 Matrix(RecordingGraphics g, string text) {
      var m = Array.ConvertAll(g.Operations.Single(o => o.Contains(text)).Split(' ')[^1].Split(','), static v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture));
      return new(m[0], m[1], m[2], m[3], m[4], m[5]);
    }
  }

  [Test]
  public void Given_ARecording_When_RenderedAgain_Then_ItAllocatesNothing() {
    var document = new PrintDocument(new HeadlessBackend());
    document.PrintPage += (_, e) => {
      for (var i = 0; i < 50; ++i) {
        e.Graphics.FillRectangle(Color.Gray, new Rectangle(i, i, 10, 10));
        e.Graphics.DrawText("Line", _font, Color.Black, new Rectangle(0, i * 20, 300, 20));
        e.Graphics.DrawPolygon(Color.Black, [new(0, 0), new(10, 0), new(10, 10)]);
      }
    };
    var page = document.RenderPreview(null).Single();
    var target = new NullGraphics();
    page.Render(target, 0.5, 0.5);

    var allocated = AllocationMeter.Measure(() => page.Render(target, 0.5, 0.5), 1, warmups: 0);

    Assert.That(allocated, Is.Zero);
  }

  [Test]
  public void Given_PaperAndMargins_Then_TheyCarryWinFormsDefaultsAndCopyIndependently() {
    var settings = new PageSettings { PaperSize = PaperSize.FromKind(PaperKind.A4) };
    var copy = settings.Clone();
    copy.Margins.Left = 50;
    copy.PaperSize.Width = 100;

    Assert.Multiple(() => {
      Assert.That(new Margins(), Is.EqualTo(new Margins(100, 100, 100, 100)));
      Assert.That(settings.PaperSize.Width, Is.EqualTo(827));
      Assert.That(settings.PaperSize.Kind, Is.EqualTo(PaperKind.A4));
      Assert.That(settings.Margins.Left, Is.EqualTo(100));
      Assert.That(new PaperSize("Mine", 827, 1169).Kind, Is.EqualTo(PaperKind.A4), "standard dimensions are recognised");
      Assert.That(new PaperSize("Mine", 500, 500).Kind, Is.EqualTo(PaperKind.Custom));
      Assert.Throws<ArgumentOutOfRangeException>(() => _ = new Margins(-1, 0, 0, 0));
      Assert.Throws<ArgumentOutOfRangeException>(() => new PrinterSettings().Copies = 0);
      Assert.That(new PrinterSettings().MaximumPage, Is.EqualTo(9999));
      Assert.That(new PrintDocument().DocumentName, Is.EqualTo("document"));
    });
  }

  [Test]
  public void Given_ThePrintingSystem_Then_PrinterSettingsReportItsPrinters() {
    var backend = new HeadlessBackend { PrintSystem = new() };
    var form = new Form();
    IReadOnlyList<string>? printers = null;
    string? name = null;
    bool valid = false, unknownValid = true;
    backend.RunAction = () => {
      printers = PrinterSettings.InstalledPrinters;
      var settings = new PrinterSettings();
      name = settings.PrinterName;
      valid = settings.IsValid;
      unknownValid = new PrinterSettings { PrinterName = "Nowhere" }.IsValid;
    };

    Application.Run(form, backend);

    Assert.Multiple(() => {
      Assert.That(printers, Is.EqualTo(new[] { "Office Laser", "Label Printer" }));
      Assert.That(name, Is.EqualTo("Office Laser"));
      Assert.That(valid, Is.True);
      Assert.That(unknownValid, Is.False);
    });
  }
}
