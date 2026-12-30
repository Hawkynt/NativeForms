using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Tests.Fakes;

/// <summary>
/// A display- and printer-free <see cref="IPrintSystem"/>: scripted dialog answers, and jobs that play
/// every page onto a <see cref="RecordingGraphics"/> at one device unit per page unit.
/// </summary>
internal sealed class HeadlessPrintSystem : IPrintSystem {
  public List<string> Printers { get; } = ["Office Laser", "Label Printer"];

  public IReadOnlyList<string> InstalledPrinters => this.Printers;

  public string? DefaultPrinterName { get; set; } = "Office Laser";

  public PaperSize? DefaultPaperSize { get; set; } = PaperSize.FromKind(PaperKind.Letter);

  /// <summary>What each printer can do, by name; a printer not in it reports nothing.</summary>
  public Dictionary<string, PrinterCapabilities> Capabilities { get; } = [];

  public PrinterCapabilities? GetCapabilities(string printerName) => this.Capabilities.GetValueOrDefault(printerName);

  /// <summary>The options of every print dialog shown.</summary>
  public List<PrintDialogOptions> PrintDialogs { get; } = [];

  /// <summary>The answer of the next print dialog; <see langword="null"/> cancels. Unset, the dialog confirms what it was given.</summary>
  public Func<PrintDialogOptions, PrinterChoice?> PrintDialogAnswer { get; set; } = static o => o.Printer;

  /// <summary>The options of every page setup dialog shown.</summary>
  public List<PageSetupDialogOptions> PageSetupDialogs { get; } = [];

  /// <summary>The answer of the next page setup dialog; <see langword="null"/> cancels.</summary>
  public Func<PageSetupDialogOptions, PageSetupChoice?> PageSetupAnswer { get; set; } = static o => o.Page;

  /// <summary>Every job started, finished or not.</summary>
  public List<HeadlessPrintJob> Jobs { get; } = [];

  public PrinterChoice? ShowPrintDialog(in PrintDialogOptions options) {
    this.PrintDialogs.Add(options);
    return this.PrintDialogAnswer(options);
  }

  public PageSetupChoice? ShowPageSetupDialog(in PageSetupDialogOptions options) {
    this.PageSetupDialogs.Add(options);
    return this.PageSetupAnswer(options);
  }

  public IPrintJob StartJob(in PrintJobOptions options) {
    var job = new HeadlessPrintJob(options);
    this.Jobs.Add(job);
    return job;
  }
}

/// <summary>A job that keeps what it was asked to print.</summary>
internal sealed class HeadlessPrintJob(PrintJobOptions options) : IPrintJob {
  public PrintJobOptions Options { get; } = options;

  /// <summary>Each page as it was printed, played at scale 1.</summary>
  public List<(PageRecording Page, RecordingGraphics Output)> Pages { get; } = [];

  /// <summary>Whether the job was sent (<see langword="true"/>), thrown away (<see langword="false"/>) or neither yet.</summary>
  public bool? Sent { get; private set; }

  public bool Disposed { get; private set; }

  public void PrintPage(PageRecording page) {
    var output = new RecordingGraphics();
    page.Render(output, 1, 1);
    this.Pages.Add((page, output));
  }

  public void End(bool cancelled) => this.Sent = !cancelled;

  public void Dispose() => this.Disposed = true;
}
