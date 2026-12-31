using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Backends;

/// <summary>
/// A platform's printing: its printers, its print and page setup dialogs, and print jobs. Reached through
/// <see cref="IPlatformBackend.Printing"/>, which is <see langword="null"/> where the platform has none.
/// </summary>
/// <remarks>
/// The core runs a <see cref="PrintDocument"/>'s events and records every page the
/// <see cref="PrintDocument.PrintPage"/> handlers draw (<see cref="PageRecording"/>); a job only plays the
/// recordings onto the printer's own drawing surface. That is what makes a printed page the page the
/// preview shows, and keeps the native side down to a device context, a print operation or a PDF context.
/// </remarks>
public interface IPrintSystem {
  /// <summary>The printers the platform knows, by name.</summary>
  IReadOnlyList<string> InstalledPrinters { get; }

  /// <summary>The platform's default printer, or <see langword="null"/> when there is none.</summary>
  string? DefaultPrinterName { get; }

  /// <summary>The default printer's paper, or <see langword="null"/> to use the region's (Letter or A4).</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  PaperSize? DefaultPaperSize => null;
#else
  PaperSize? DefaultPaperSize { get; }
#endif

  /// <summary>What the named printer can do, or <see langword="null"/> where the platform does not tell.</summary>
#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  PrinterCapabilities? GetCapabilities(string printerName) => null;
#else
  PrinterCapabilities? GetCapabilities(string printerName);
#endif

  /// <summary>
  /// Shows the platform's print dialog, application-modal. Returns what the user chose, or
  /// <see langword="null"/> when they cancelled.
  /// </summary>
  PrinterChoice? ShowPrintDialog(in PrintDialogOptions options);

  /// <summary>
  /// Shows the platform's page setup dialog, application-modal. Returns the chosen page, or
  /// <see langword="null"/> when the user cancelled.
  /// </summary>
  PageSetupChoice? ShowPageSetupDialog(in PageSetupDialogOptions options);

  /// <summary>Starts a print job on the chosen printer; the pages follow through <see cref="IPrintJob.PrintPage"/>.</summary>
  /// <exception cref="InvalidPrinterException">The printer cannot be opened.</exception>
  IPrintJob StartJob(in PrintJobOptions options);
}

/// <summary>What a printer can do, as its driver reports it: what <see cref="PrinterSettings"/> answers for it.</summary>
public sealed class PrinterCapabilities {
  /// <summary>Whether it prints on both sides.</summary>
  public bool CanDuplex { get; init; }

  /// <summary>Whether it is a plotter, which draws vectors and no raster images.</summary>
  public bool IsPlotter { get; init; }

  /// <summary>How many degrees landscape turns the page: 90, 270, or 0 where it has no landscape.</summary>
  public int LandscapeAngle { get; init; } = 90;

  /// <summary>The most copies it prints of one job.</summary>
  public int MaximumCopies { get; init; } = 1;

  /// <summary>Whether it prints in colour.</summary>
  public bool SupportsColor { get; init; } = true;

  /// <summary>The papers it takes.</summary>
  public IReadOnlyList<PaperSize> PaperSizes { get; init; } = [];

  /// <summary>Its trays and feeds.</summary>
  public IReadOnlyList<PaperSource> PaperSources { get; init; } = [];

  /// <summary>Its resolutions in dots per inch (<see cref="PrinterResolutionKind.Custom"/>); the quality levels come first by themselves.</summary>
  public IReadOnlyList<PrinterResolution> Resolutions { get; init; } = [];

  /// <summary>The tray it takes paper from unless told otherwise, or <see langword="null"/> for the first of <see cref="PaperSources"/>.</summary>
  public PaperSource? DefaultPaperSource { get; init; }

  /// <summary>The resolution it prints at unless told otherwise, or <see langword="null"/> for its high quality.</summary>
  public PrinterResolution? DefaultResolution { get; init; }
}

/// <summary>One document on its way to a printer: pages in order, then <see cref="End"/>.</summary>
public interface IPrintJob : IDisposable {
  /// <summary>Prints one page; <see cref="PageRecording.Render"/> draws it onto the printer's surface.</summary>
  void PrintPage(PageRecording page);

  /// <summary>Finishes the job: sends it, or throws it away when <paramref name="cancelled"/>.</summary>
  void End(bool cancelled);
}

/// <summary>A printer and how to print on it — the marshalled form of <see cref="PrinterSettings"/>.</summary>
public readonly struct PrinterChoice {
  /// <summary>The printer, by name; empty for the default printer.</summary>
  public string PrinterName { get; init; }

  /// <summary>How many copies.</summary>
  public short Copies { get; init; }

  /// <summary>Whether copies are collated.</summary>
  public bool Collate { get; init; }

  /// <summary>Both sides, and how.</summary>
  public Duplex Duplex { get; init; }

  /// <summary>Which pages.</summary>
  public PrintRange PrintRange { get; init; }

  /// <summary>The first page under <see cref="PrintRange.SomePages"/>.</summary>
  public int FromPage { get; init; }

  /// <summary>The last page under <see cref="PrintRange.SomePages"/>.</summary>
  public int ToPage { get; init; }

  /// <summary>Whether the output goes to <see cref="PrintFileName"/>.</summary>
  public bool PrintToFile { get; init; }

  /// <summary>The file <see cref="PrintToFile"/> writes; empty to ask.</summary>
  public string PrintFileName { get; init; }

  /// <summary>The settings' current values.</summary>
  public static PrinterChoice From(PrinterSettings settings) {
    ArgumentNullException.ThrowIfNull(settings);
    return new() {
      PrinterName = settings.PrinterName,
      Copies = settings.Copies,
      Collate = settings.Collate,
      Duplex = settings.Duplex,
      PrintRange = settings.PrintRange,
      FromPage = settings.FromPage,
      ToPage = settings.ToPage,
      PrintToFile = settings.PrintToFile,
      PrintFileName = settings.PrintFileName,
    };
  }

  /// <summary>Writes the choice into <paramref name="settings"/>.</summary>
  public void ApplyTo(PrinterSettings settings) {
    ArgumentNullException.ThrowIfNull(settings);
    settings.PrinterName = this.PrinterName;
    settings.Copies = Math.Max((short)1, this.Copies);
    settings.Collate = this.Collate;
    settings.Duplex = this.Duplex;
    settings.PrintRange = this.PrintRange;
    settings.FromPage = Math.Max(0, this.FromPage);
    settings.ToPage = Math.Max(0, this.ToPage);
    settings.PrintToFile = this.PrintToFile;
    settings.PrintFileName = this.PrintFileName ?? "";
  }
}

/// <summary>A page layout — the marshalled form of <see cref="PageSettings"/>; lengths in hundredths of an inch.</summary>
public readonly struct PageSetupChoice {
  /// <summary>The paper's name.</summary>
  public string PaperName { get; init; }

  /// <summary>The paper's portrait width.</summary>
  public int PaperWidth { get; init; }

  /// <summary>The paper's portrait height.</summary>
  public int PaperHeight { get; init; }

  /// <summary>The paper's number as a Windows driver knows it (<see cref="PaperSize.RawKind"/>); 0 for a custom size.</summary>
  public int PaperRawKind { get; init; }

  /// <summary>Whether the page lies across the paper.</summary>
  public bool Landscape { get; init; }

  /// <summary>The left margin.</summary>
  public int MarginLeft { get; init; }

  /// <summary>The right margin.</summary>
  public int MarginRight { get; init; }

  /// <summary>The top margin.</summary>
  public int MarginTop { get; init; }

  /// <summary>The bottom margin.</summary>
  public int MarginBottom { get; init; }

  /// <summary>The printer, by name, where the dialog lets the user pick one; otherwise empty.</summary>
  public string PrinterName { get; init; }

  /// <summary>The tray (<see cref="PaperSource.RawKind"/>) the application chose; 0 leaves the printer's.</summary>
  public int PaperSourceRawKind { get; init; }

  /// <summary>
  /// The resolution the application chose: dots per inch across, or a negative <see cref="PrinterResolutionKind"/>
  /// quality level; 0 leaves the printer's.
  /// </summary>
  public int ResolutionX { get; init; }

  /// <summary>The vertical dots per inch of a resolution <see cref="ResolutionX"/> gives in dots per inch; otherwise 0.</summary>
  public int ResolutionY { get; init; }

  /// <summary>The settings' current values.</summary>
  public static PageSetupChoice From(PageSettings settings) {
    ArgumentNullException.ThrowIfNull(settings);
    var paper = settings.PaperSize;
    var margins = settings.Margins;
    return new() {
      PaperName = paper.PaperName,
      PaperWidth = paper.Width,
      PaperHeight = paper.Height,
      PaperRawKind = paper.RawKind,
      Landscape = settings.Landscape,
      MarginLeft = margins.Left,
      MarginRight = margins.Right,
      MarginTop = margins.Top,
      MarginBottom = margins.Bottom,
      PrinterName = settings.PrinterSettings.PrinterName,
      PaperSourceRawKind = settings.ChosenPaperSource?.RawKind ?? 0,
      ResolutionX = settings.ChosenResolution is { } resolution ? resolution.Kind == PrinterResolutionKind.Custom ? resolution.X : (int)resolution.Kind : 0,
      ResolutionY = settings.ChosenResolution is { Kind: PrinterResolutionKind.Custom } custom ? custom.Y : 0,
    };
  }

  /// <summary>Writes the choice into <paramref name="settings"/>; the printer only when one is named.</summary>
  public void ApplyTo(PageSettings settings) {
    ArgumentNullException.ThrowIfNull(settings);
    if (this.PaperWidth > 0 && this.PaperHeight > 0)
      settings.PaperSize = new PaperSize(string.IsNullOrEmpty(this.PaperName) ? "Custom" : this.PaperName, this.PaperWidth, this.PaperHeight) {
        RawKind = PaperSize.Match(this.PaperWidth, this.PaperHeight) is var kind and not PaperKind.Custom ? (int)kind : this.PaperRawKind,
      };

    settings.Landscape = this.Landscape;
    settings.Margins = new Margins(Math.Max(0, this.MarginLeft), Math.Max(0, this.MarginRight), Math.Max(0, this.MarginTop), Math.Max(0, this.MarginBottom));
    if (!string.IsNullOrEmpty(this.PrinterName))
      settings.PrinterSettings.PrinterName = this.PrinterName;
  }
}

/// <summary>The behaviour switches of a print dialog (<see cref="PrintDialogOptions.Flags"/>).</summary>
[Flags]
public enum PrintDialogFlags {
  /// <summary>Nothing set.</summary>
  None = 0,

  /// <summary>The user may pick a page range.</summary>
  AllowSomePages = 1 << 0,

  /// <summary>The user may print the selection.</summary>
  AllowSelection = 1 << 1,

  /// <summary>The user may print the current page.</summary>
  AllowCurrentPage = 1 << 2,

  /// <summary>The dialog offers printing to a file.</summary>
  AllowPrintToFile = 1 << 3,

  /// <summary>The dialog offers network printers.</summary>
  ShowNetwork = 1 << 4,

  /// <summary>The dialog shows a Help button (<see cref="PrintDialogOptions.HelpRequested"/>).</summary>
  ShowHelp = 1 << 5,

  /// <summary>The Windows 2000-and-later dialog, not the classic one, where the platform has both.</summary>
  UseEXDialog = 1 << 6,
}

/// <summary>Everything a backend needs to show the print dialog — the marshalled form of <see cref="PrintDialog"/>.</summary>
public readonly struct PrintDialogOptions {
  /// <summary>The printer and settings preselected.</summary>
  public PrinterChoice Printer { get; init; }

  /// <summary>The lowest page number the range accepts.</summary>
  public int MinimumPage { get; init; }

  /// <summary>The highest page number the range accepts.</summary>
  public int MaximumPage { get; init; }

  /// <summary>The behaviour switches.</summary>
  public PrintDialogFlags Flags { get; init; }

  /// <summary>Called when the user presses the Help button <see cref="PrintDialogFlags.ShowHelp"/> asked for.</summary>
  public Action? HelpRequested { get; init; }

  /// <summary>The window the dialog opens over and blocks, or <see langword="null"/> for none (<see cref="CommonDialog.ShowDialog(IWin32Window?)"/>).</summary>
  public IWindowPeer? Owner { get; init; }

  /// <summary>Whether <paramref name="flag"/> is set in <see cref="Flags"/>.</summary>
  public bool Has(PrintDialogFlags flag) => (this.Flags & flag) == flag;
}

/// <summary>The behaviour switches of a page setup dialog (<see cref="PageSetupDialogOptions.Flags"/>).</summary>
[Flags]
public enum PageSetupDialogFlags {
  /// <summary>Nothing set.</summary>
  None = 0,

  /// <summary>The user may change the margins.</summary>
  AllowMargins = 1 << 0,

  /// <summary>The user may change the orientation.</summary>
  AllowOrientation = 1 << 1,

  /// <summary>The user may change the paper.</summary>
  AllowPaper = 1 << 2,

  /// <summary>The user may pick another printer.</summary>
  AllowPrinter = 1 << 3,

  /// <summary>The dialog shows millimetres where the user's region measures in them.</summary>
  EnableMetric = 1 << 4,

  /// <summary>The printer list offers network printers.</summary>
  ShowNetwork = 1 << 5,

  /// <summary>The dialog shows a Help button (<see cref="PageSetupDialogOptions.HelpRequested"/>).</summary>
  ShowHelp = 1 << 6,
}

/// <summary>Everything a backend needs to show the page setup dialog — the marshalled form of <see cref="PageSetupDialog"/>.</summary>
public readonly struct PageSetupDialogOptions {
  /// <summary>The page preselected.</summary>
  public PageSetupChoice Page { get; init; }

  /// <summary>The smallest left margin the user may set, in hundredths of an inch.</summary>
  public int MinMarginLeft { get; init; }

  /// <summary>The smallest right margin.</summary>
  public int MinMarginRight { get; init; }

  /// <summary>The smallest top margin.</summary>
  public int MinMarginTop { get; init; }

  /// <summary>The smallest bottom margin.</summary>
  public int MinMarginBottom { get; init; }

  /// <summary>The behaviour switches.</summary>
  public PageSetupDialogFlags Flags { get; init; }

  /// <summary>Called when the user presses the Help button <see cref="PageSetupDialogFlags.ShowHelp"/> asked for.</summary>
  public Action? HelpRequested { get; init; }

  /// <summary>The window the dialog opens over and blocks, or <see langword="null"/> for none (<see cref="CommonDialog.ShowDialog(IWin32Window?)"/>).</summary>
  public IWindowPeer? Owner { get; init; }

  /// <summary>Whether <paramref name="flag"/> is set in <see cref="Flags"/>.</summary>
  public bool Has(PageSetupDialogFlags flag) => (this.Flags & flag) == flag;
}

/// <summary>What a print job is started with.</summary>
public readonly struct PrintJobOptions {
  /// <summary>The name the printer queue shows.</summary>
  public string DocumentName { get; init; }

  /// <summary>The printer and how to print.</summary>
  public PrinterChoice Printer { get; init; }

  /// <summary>The page every page starts as; each <see cref="PageRecording"/> carries its own.</summary>
  public PageSetupChoice Page { get; init; }
}
