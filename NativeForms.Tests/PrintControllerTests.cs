using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Printing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#767: PrintDocument runs through a PrintController — standard, preview, an application's own, or one with a status window.</summary>
[TestFixture]
internal sealed class PrintControllerTests {
  /// <summary>A controller that logs its calls and may hand the handlers a surface of its own.</summary>
  private sealed class LoggingController(List<string> log, IGraphics? surface = null) : PrintController {
    public override void OnStartPrint(PrintDocument document, PrintEventArgs e) => log.Add($"start {e.PrintAction}");

    public override IGraphics? OnStartPage(PrintDocument document, PrintPageEventArgs e) {
      log.Add("start page");
      return surface;
    }

    public override void OnEndPage(PrintDocument document, PrintPageEventArgs e) => log.Add("end page");

    public override void OnEndPrint(PrintDocument document, PrintEventArgs e) => log.Add($"end print {e.Cancel}");
  }

  [Test]
  public void Given_ADocument_Then_ItPrintsThroughAStandardController() {
    var document = new PrintDocument();

    Assert.That(document.PrintController, Is.InstanceOf<StandardPrintController>().And.SameAs(document.PrintController));
  }

  [Test]
  public void Given_AControllerOfItsOwn_When_Printed_Then_ItIsCalledInWinFormsOrderAndItsSurfaceIsDrawnOn() {
    var log = new List<string>();
    var surface = new RecordingGraphics();
    var document = PrintDocumentTests.Pages(new HeadlessBackend(), 2, log);
    document.PrintController = new LoggingController(log, surface);

    document.Print();

    Assert.Multiple(() => {
      Assert.That(log, Is.EqualTo(new[] {
        "begin PrintToPrinter", "start PrintToPrinter",
        "query", "start page", "page 1", "end page",
        "query", "start page", "page 2", "end page",
        "end False", "end print False",
      }));
      Assert.That(surface.Operations, Has.Some.Contains("\"Page 2\""), "the handlers drew on the controller's surface");
    });
  }

  [Test]
  public void Given_AHandlerThrows_When_Printed_Then_TheControllerHearsACancelledRun() {
    var log = new List<string>();
    var document = new PrintDocument(new HeadlessBackend()) { PrintController = new LoggingController(log) };
    document.PrintPage += static (_, _) => throw new InvalidOperationException("boom");

    Assert.Throws<InvalidOperationException>(document.Print);
    Assert.That(log[^1], Is.EqualTo("end print True"));
  }

  [Test]
  public void Given_BeginPrintCancelled_When_Printed_Then_TheControllerIsNotStarted() {
    var log = new List<string>();
    var document = new PrintDocument(new HeadlessBackend()) { PrintController = new LoggingController(log) };
    document.BeginPrint += static (_, e) => e.Cancel = true;

    document.Print();

    Assert.That(log, Is.Empty);
  }

  [Test]
  public void Given_APreviewController_When_Printed_Then_ItKeepsThePagesWithoutAPrinter() {
    var log = new List<string>();
    var backend = new HeadlessBackend();
    var document = PrintDocumentTests.Pages(backend, 2, log);
    var preview = new PreviewPrintController { UseAntiAlias = true };
    document.PrintController = preview;

    document.Print();
    var pages = preview.GetPreviewPageInfo();

    Assert.Multiple(() => {
      Assert.That(preview.IsPreview, Is.True);
      Assert.That(preview.UseAntiAlias, Is.True);
      Assert.That(log[0], Is.EqualTo("begin PrintToPreview"));
      Assert.That(pages, Has.Length.EqualTo(2));
      Assert.That(pages[0].PhysicalSize, Is.EqualTo(new Size(850, 1100)));
      var image = (HeadlessBitmapSurface)pages[1].Image;
      Assert.That((image.Width, image.Height), Is.EqualTo((816, 1056)), "a hundredth of an inch at 96 pixels per inch");
      Assert.That(image.Background, Is.EqualTo(Color.White));
      Assert.That(image.Recording!.Operations, Has.Some.Contains("\"Page 2\""));
      Assert.That(pages[1].Image, Is.SameAs(image), "drawn once");
    });
  }

  [Test]
  public void Given_APreviewControllerRunTwice_Then_OnlyTheLastRunsPagesAreKept() {
    var document = PrintDocumentTests.Pages(new HeadlessBackend(), 2);
    var preview = new PreviewPrintController();
    document.PrintController = preview;

    document.Print();
    document.Print();

    Assert.That(preview.GetPreviewPageInfo(), Has.Length.EqualTo(2));
  }

  [Test]
  public void Given_APageMadeFromAnImage_Then_ItKeepsImageAndSize() {
    var image = new HeadlessBackend().CreateImage(2, 3, new int[6]);

    var info = new PreviewPageInfo(image, new Size(850, 1100));

    Assert.That((info.Image, info.PhysicalSize), Is.EqualTo((image, new Size(850, 1100))));
  }

  [Test]
  public void Given_AStatusDialogOverAPreview_When_Printed_Then_ItShowsEachPageAndClosesAfterwards() {
    var backend = new HeadlessBackend();
    var preview = new PreviewPrintController();
    var status = new PrintControllerWithStatusDialog(preview, "Exporting");
    var seen = new List<string>();
    string? title = null;
    var visible = false;
    backend.RunAction = () => {
      var document = PrintDocumentTests.Pages(backend, 2);
      document.DocumentName = "Report";
      document.PrintController = status;
      document.PrintPage += (_, _) => {
        seen.Add(status.Dialog!.Status);
        title = status.Dialog.Text;
        visible = status.Dialog.Visible;
      };
      document.Print();
    };

    Application.Run(new Form(), backend);

    Assert.Multiple(() => {
      Assert.That(status.IsPreview, Is.True);
      Assert.That(seen, Is.EqualTo(new[] { "Printing page 1 of 'Report'", "Printing page 2 of 'Report'" }));
      Assert.That(title, Is.EqualTo("Exporting"));
      Assert.That(visible, Is.True);
      Assert.That(status.Dialog, Is.Null, "closed after the run");
      Assert.That(preview.GetPreviewPageInfo(), Has.Length.EqualTo(2), "the pages went to the controller it shows");
    });
  }

  [Test]
  public void Given_AStatusDialog_When_CancelIsPressed_Then_TheRunStopsAtThePageUnderWay() {
    var backend = new HeadlessBackend { PrintSystem = new() };
    var status = new PrintControllerWithStatusDialog(new StandardPrintController());
    var pages = 0;
    var cancelled = false;
    string? text = null;
    backend.RunAction = () => {
      var document = PrintDocumentTests.Pages(backend, 5);
      document.PrintController = status;
      document.PrintPage += (_, _) => {
        if (++pages == 2) {
          status.Dialog!.Cancel();
          text = status.Dialog.Status;
        }
      };
      document.EndPrint += (_, e) => cancelled = e.Cancel;
      document.Print();
    };

    Application.Run(new Form(), backend);

    Assert.Multiple(() => {
      Assert.That(pages, Is.EqualTo(2));
      Assert.That(cancelled, Is.True);
      Assert.That(text, Is.EqualTo("Cancelling..."));
      Assert.That(backend.PrintSystem!.Jobs.Single().Sent, Is.False, "the job is thrown away");
    });
  }

  [Test]
  public void Given_AStatusDialogOutsideAnApplication_When_Printed_Then_NoWindowShowsAndThePagesStillGo() {
    var system = new HeadlessPrintSystem();
    var document = PrintDocumentTests.Pages(new HeadlessBackend { PrintSystem = system }, 2);
    var status = new PrintControllerWithStatusDialog(new StandardPrintController());
    document.PrintController = status;
    var shown = false;
    document.PrintPage += (_, _) => shown |= status.Dialog is not null;

    document.Print();

    Assert.Multiple(() => {
      Assert.That(shown, Is.False);
      Assert.That(system.Jobs.Single().Pages, Has.Count.EqualTo(2));
    });
  }
}
