using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Printing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#353: PrintDialog and PageSetupDialog against the fake printing system.</summary>
[TestFixture]
internal sealed class PrintDialogTests {
  [Test]
  public void Given_ThePrintDialogCancelled_Then_NothingIsPrintedAndShowDialogReturnsCancel() {
    var system = new HeadlessPrintSystem { PrintDialogAnswer = static _ => null };
    var backend = new HeadlessBackend { PrintSystem = system };
    var document = PrintDocumentTests.Pages(backend, 2);
    var dialog = new PrintDialog(backend) { Document = document };

    var result = dialog.ShowDialog();
    if (result == DialogResult.OK)
      document.Print();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.Cancel));
      Assert.That(system.Jobs, Is.Empty);
      Assert.That(document.PrinterSettings.Copies, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_ThePrintDialogConfirmed_Then_TheChoiceIsWrittenIntoTheDocumentsSettings() {
    var system = new HeadlessPrintSystem {
      PrintDialogAnswer = static o => o.Printer with { PrinterName = "Label Printer", Copies = 2, Collate = true, PrintRange = PrintRange.SomePages, FromPage = 2, ToPage = 3, Duplex = Duplex.Vertical },
    };
    var backend = new HeadlessBackend { PrintSystem = system };
    var document = new PrintDocument(backend);
    var dialog = new PrintDialog(backend) { Document = document, AllowSomePages = true };

    var result = dialog.ShowDialog();

    var settings = document.PrinterSettings;
    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(settings.PrinterName, Is.EqualTo("Label Printer"));
      Assert.That(settings.Copies, Is.EqualTo(2));
      Assert.That(settings.Collate, Is.True);
      Assert.That(settings.PrintRange, Is.EqualTo(PrintRange.SomePages));
      Assert.That((settings.FromPage, settings.ToPage), Is.EqualTo((2, 3)));
      Assert.That(settings.Duplex, Is.EqualTo(Duplex.Vertical));
      Assert.That(dialog.PrinterSettings, Is.SameAs(settings));
    });
  }

  [Test]
  public void Given_ThePrintDialogsDefaults_Then_TheyAreWinFormsAndReachTheBackend() {
    var system = new HeadlessPrintSystem();
    var backend = new HeadlessBackend { PrintSystem = system };
    var dialog = new PrintDialog(backend);

    Assert.Multiple(() => {
      Assert.That(dialog.AllowPrintToFile, Is.True);
      Assert.That(dialog.ShowNetwork, Is.True);
      Assert.That(dialog.AllowSomePages, Is.False);
      Assert.That(dialog.AllowSelection, Is.False);
      Assert.That(dialog.AllowCurrentPage, Is.False);
      Assert.That(dialog.ShowHelp, Is.False);
      Assert.That(dialog.UseEXDialog, Is.False);
      Assert.That(dialog.PrintToFile, Is.False);
    });

    dialog.AllowCurrentPage = true;
    dialog.ShowHelp = true;
    dialog.ShowDialog();

    var options = system.PrintDialogs.Single();
    Assert.Multiple(() => {
      Assert.That(options.Flags, Is.EqualTo(PrintDialogFlags.AllowPrintToFile | PrintDialogFlags.ShowNetwork | PrintDialogFlags.AllowCurrentPage | PrintDialogFlags.ShowHelp));
      Assert.That(options.HelpRequested, Is.Not.Null);
      Assert.That(options.MaximumPage, Is.EqualTo(9999));
    });
  }

  [Test]
  public void Given_NoPrinting_Then_ThePrintDialogReturnsCancel()
      => Assert.That(new PrintDialog(new HeadlessBackend()).ShowDialog(), Is.EqualTo(DialogResult.Cancel));

  [Test]
  public void Given_PageSetupConfirmed_Then_PaperOrientationAndMarginsReachTheDocument() {
    var system = new HeadlessPrintSystem {
      PageSetupAnswer = static o => o.Page with { PaperName = "A4", PaperWidth = 827, PaperHeight = 1169, Landscape = true, MarginLeft = 50, MarginTop = 25 },
    };
    var backend = new HeadlessBackend { PrintSystem = system };
    var document = new PrintDocument(backend);
    document.DefaultPageSettings.PaperSize = PaperSize.FromKind(PaperKind.Letter);
    var dialog = new PageSetupDialog(backend) { Document = document };

    var result = dialog.ShowDialog();

    var page = document.DefaultPageSettings;
    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.OK));
      Assert.That(system.PageSetupDialogs.Single().Page.PaperWidth, Is.EqualTo(850), "the dialog opened on the document's page");
      Assert.That(page.PaperSize.Kind, Is.EqualTo(PaperKind.A4));
      Assert.That(page.Landscape, Is.True);
      Assert.That(page.Margins, Is.EqualTo(new Margins(50, 100, 25, 100)));
    });
  }

  [Test]
  public void Given_MinMargins_Then_TheChosenMarginsAreKeptAboveThem() {
    var system = new HeadlessPrintSystem { PageSetupAnswer = static o => o.Page with { MarginLeft = 10, MarginRight = 10, MarginTop = 10, MarginBottom = 10 } };
    var backend = new HeadlessBackend { PrintSystem = system };
    var page = new PageSettings { PaperSize = PaperSize.FromKind(PaperKind.Letter) };
    var dialog = new PageSetupDialog(backend) { PageSettings = page, MinMargins = new Margins(25, 25, 50, 50) };

    dialog.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(page.Margins, Is.EqualTo(new Margins(25, 25, 50, 50)));
      Assert.That(system.PageSetupDialogs.Single().MinMarginTop, Is.EqualTo(50));
    });
  }

  [Test]
  public void Given_PageSetupCancelled_Then_ThePageIsUnchanged() {
    var backend = new HeadlessBackend { PrintSystem = new() { PageSetupAnswer = static _ => null } };
    var page = new PageSettings { PaperSize = PaperSize.FromKind(PaperKind.Letter) };

    var result = new PageSetupDialog(backend) { PageSettings = page }.ShowDialog();

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(DialogResult.Cancel));
      Assert.That(page.Landscape, Is.False);
      Assert.That(page.Margins, Is.EqualTo(new Margins()));
    });
  }

  [Test]
  public void Given_PageSetupWithNothingToEdit_Then_ShowDialogThrows()
      => Assert.Throws<ArgumentException>(() => new PageSetupDialog(new HeadlessBackend { PrintSystem = new() }).ShowDialog());

  [Test]
  public void Given_PageSetupDefaults_Then_TheyAreWinForms() {
    var dialog = new PageSetupDialog();

    Assert.Multiple(() => {
      Assert.That(dialog.AllowMargins, Is.True);
      Assert.That(dialog.AllowOrientation, Is.True);
      Assert.That(dialog.AllowPaper, Is.True);
      Assert.That(dialog.AllowPrinter, Is.True);
      Assert.That(dialog.ShowNetwork, Is.True);
      Assert.That(dialog.EnableMetric, Is.False);
      Assert.That(dialog.ShowHelp, Is.False);
      Assert.That(dialog.MinMargins, Is.Null);
    });
  }
}
