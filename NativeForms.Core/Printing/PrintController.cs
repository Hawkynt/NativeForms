using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// Where a <see cref="PrintDocument"/>'s pages go, as <c>System.Drawing.Printing.PrintController</c>:
/// <see cref="PrintDocument.Print"/> calls <see cref="OnStartPrint"/> after <c>BeginPrint</c>, <see cref="OnStartPage"/>
/// and <see cref="OnEndPage"/> around each <c>PrintPage</c>, and <see cref="OnEndPrint"/> after <c>EndPrint</c>.
/// </summary>
/// <remarks>
/// Every page is recorded (<see cref="PageRecording"/>) whatever the controller; <see cref="StandardPrintController"/>
/// sends the recordings to the printer and <see cref="PreviewPrintController"/> keeps them. A controller of an
/// application's own receives the arguments of each page and may hand the handlers another surface to draw on.
/// </remarks>
public abstract class PrintController {
  /// <summary>A controller.</summary>
  protected PrintController() { }

  /// <summary>Whether the run is a preview (<see cref="PrintAction.PrintToPreview"/>). Default <see langword="false"/>.</summary>
  public virtual bool IsPreview => false;

  /// <summary>Called once after <see cref="PrintDocument.BeginPrint"/>; setting <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> prints nothing.</summary>
  public virtual void OnStartPrint(PrintDocument document, PrintEventArgs e) { }

  /// <summary>
  /// Called before each page's <see cref="PrintDocument.PrintPage"/>: returns the surface its handlers draw on, or
  /// <see langword="null"/> for the page's own recording (<see cref="PrintPageEventArgs.Graphics"/>, the default).
  /// </summary>
  public virtual IGraphics? OnStartPage(PrintDocument document, PrintPageEventArgs e) => null;

  /// <summary>Called after each page's <see cref="PrintDocument.PrintPage"/>.</summary>
  public virtual void OnEndPage(PrintDocument document, PrintPageEventArgs e) { }

  /// <summary>Called once after <see cref="PrintDocument.EndPrint"/>, also when the run failed; <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> then says so.</summary>
  public virtual void OnEndPrint(PrintDocument document, PrintEventArgs e) { }

  /// <summary>Where the run goes, for the arguments of its events.</summary>
  internal virtual PrintAction Action(PrintDocument document) => this.IsPreview ? PrintAction.PrintToPreview
    : document.PrinterSettings.PrintToFile ? PrintAction.PrintToFile : PrintAction.PrintToPrinter;

  /// <summary>Checks, before any event, that the run can go where this controller sends it; <paramref name="backend"/> is the document's.</summary>
  internal virtual void Prepare(PrintDocument document, IPlatformBackend? backend) { }

  /// <summary>Receives each page once its handlers drew it and <see cref="OnEndPage"/> ran.</summary>
  internal virtual void Printed(PageRecording page) { }
}

/// <summary>
/// The controller that sends a document to its printer, as <c>System.Drawing.Printing.StandardPrintController</c>:
/// the default <see cref="PrintDocument.PrintController"/>. The job starts with the first page and is sent after
/// the last, or thrown away when the run is cancelled or fails.
/// </summary>
public class StandardPrintController : PrintController {
  private IPrintSystem? _system;
  private PrintJobOptions _options;
  private IPrintJob? _job;

  /// <summary>Checks the platform's printing and the printer: <see cref="InvalidPrinterException"/> before any event when there is none.</summary>
  internal override void Prepare(PrintDocument document, IPlatformBackend? backend) {
    backend ??= Application.Current ?? throw new InvalidOperationException("PrintDocument.Print needs a running backend — call it from inside Application.Run.");
    var system = backend.Printing ?? throw new InvalidPrinterException($"The {backend.Name} backend has no printing.");
    var settings = document.PrinterSettings;
    var printers = system.InstalledPrinters;
    var name = settings.ChosenName ?? system.DefaultPrinterName ?? (printers.Count > 0 ? printers[0] : null);
    if (name is null || !printers.Contains(name))
      throw new InvalidPrinterException(name is null ? "No printer is installed." : $"The printer '{name}' is not available.");

    _system = system;
    _job = null;
    _options = new PrintJobOptions {
      DocumentName = document.DocumentName,
      Printer = PrinterChoice.From(settings) with { PrinterName = name },
      Page = PageSetupChoice.From(document.DefaultPageSettings),
    };
  }

  /// <summary>Starts the job when the first page comes, and prints the page.</summary>
  internal override void Printed(PageRecording page) {
    if (_system is not { } system)
      return;

    _job ??= system.StartJob(in _options);
    _job.PrintPage(page);
  }

  /// <inheritdoc/>
  /// <remarks>Sends the job, or throws it away when <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> is set.</remarks>
  public override void OnEndPrint(PrintDocument document, PrintEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    var job = _job;
    (_job, _system) = (null, null);
    if (job is null)
      return;

    try {
      job.End(cancelled: e.Cancel);
    } finally {
      job.Dispose();
    }
  }
}

/// <summary>
/// The controller that keeps a document's pages instead of printing them, as
/// <c>System.Drawing.Printing.PreviewPrintController</c>: after <see cref="PrintDocument.Print"/>,
/// <see cref="GetPreviewPageInfo"/> hands out each page.
/// </summary>
public class PreviewPrintController : PrintController {
  private readonly List<PageRecording> _pages = [];
  private IPlatformBackend? _backend;

  /// <summary>Always <see langword="true"/>: the run is a preview.</summary>
  public override bool IsPreview => true;

  /// <summary>
  /// Whether the pages are drawn anti-aliased. Kept for code that sets it: every backend draws text and curves
  /// anti-aliased, so it changes nothing. Default <see langword="false"/>.
  /// </summary>
  public virtual bool UseAntiAlias { get; set; }

  /// <summary>The pages of the last run, in order: each as an image at the screen's resolution and its size on paper.</summary>
  public PreviewPageInfo[] GetPreviewPageInfo() {
    var info = new PreviewPageInfo[_pages.Count];
    for (var i = 0; i < info.Length; ++i)
      info[i] = new(_pages[i], _backend);

    return info;
  }

  /// <inheritdoc/>
  /// <remarks>Forgets the pages of the run before.</remarks>
  public override void OnStartPrint(PrintDocument document, PrintEventArgs e) => _pages.Clear();

  /// <summary>The recorded pages of the last run.</summary>
  internal List<PageRecording> Pages => _pages;

  internal override void Prepare(PrintDocument document, IPlatformBackend? backend) {
    _backend = backend ?? Application.Current;
    _pages.Clear();
  }

  internal override void Printed(PageRecording page) => _pages.Add(page);
}

/// <summary>
/// One page of a preview run (<see cref="PreviewPrintController.GetPreviewPageInfo"/>), as
/// <c>System.Drawing.Printing.PreviewPageInfo</c>: its <see cref="Image"/> and its <see cref="PhysicalSize"/> on paper.
/// </summary>
public sealed class PreviewPageInfo {
  private readonly PageRecording? _page;
  private readonly IPlatformBackend? _backend;
  private IImage? _image;

  /// <summary>A page of the given image and size on paper, in hundredths of an inch.</summary>
  public PreviewPageInfo(IImage image, Size physicalSize) {
    ArgumentNullException.ThrowIfNull(image);
    _image = image;
    this.PhysicalSize = physicalSize;
  }

  /// <summary>A recorded page, drawn into an image the first time it is asked for.</summary>
  internal PreviewPageInfo(PageRecording page, IPlatformBackend? backend) {
    _page = page;
    _backend = backend;
    this.PhysicalSize = page.Bounds.Size;
  }

  /// <summary>
  /// The page as it prints, white paper included, at the screen's resolution (a hundredth of an inch is
  /// <c>TextUnitsPerPoint × 0.72</c> pixels); a recorded page is drawn the first time this is read.
  /// </summary>
  /// <exception cref="PlatformNotSupportedException">No backend runs, or it has no off-screen bitmaps.</exception>
  public IImage Image => _image ??= this.Render();

  /// <summary>The page's size on paper, in hundredths of an inch.</summary>
  public Size PhysicalSize { get; }

  /// <summary>The recording the page came from, or <see langword="null"/> for one made from an image.</summary>
  internal PageRecording? Page => _page;

  private IImage Render() {
    var page = _page!;
    var backend = _backend ?? Application.Current ?? throw new PlatformNotSupportedException("Drawing a preview page needs a running backend.");
    var scale = PageUnits.ScreenUnitsPerInch(backend) / 100;
    var width = Math.Max(1, (int)Math.Ceiling(page.Bounds.Width * scale));
    var height = Math.Max(1, (int)Math.Ceiling(page.Bounds.Height * scale));
    IBitmapSurface surface;
    try {
      surface = backend.CreateBitmapSurface(width, height, Color.White);
    } catch (NotSupportedException e) {
      throw new PlatformNotSupportedException(e.Message, e);
    }

    page.Render(surface.Graphics, scale, 1);
    return surface;
  }
}
