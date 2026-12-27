using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.ComponentModel;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// A document to print, as <c>System.Drawing.Printing.PrintDocument</c>: <see cref="Print"/> raises
/// <see cref="BeginPrint"/>, then for every page <see cref="QueryPageSettings"/> and
/// <see cref="PrintPage"/> — until a handler leaves <see cref="PrintPageEventArgs.HasMorePages"/> unset —
/// and finally <see cref="EndPrint"/>.
/// </summary>
/// <remarks>
/// <para>
/// A <see cref="PrintPage"/> handler draws through the same <see cref="IGraphics"/> as a paint handler, so
/// one drawing routine serves the screen, the printer and the preview. Page lengths are hundredths of an
/// inch, as in WinForms; fonts keep their point sizes on paper.
/// </para>
/// <para>
/// Every page is recorded as it is drawn (<see cref="PageRecording"/>) and the recording is what the
/// platform prints — through a printer device context on Windows, a <c>GtkPrintOperation</c> on Linux and
/// a PDF context on macOS — and what <see cref="PrintPreviewControl"/> shows, so preview and paper agree.
/// Measuring text answers in page units, from the screen's text engine.
/// </para>
/// </remarks>
public class PrintDocument : Component {
  private readonly IPlatformBackend? _backend;
  private PrinterSettings? _printerSettings;
  private PageSettings? _defaultPageSettings;
  private string _documentName = "document";
  private PrintController? _printController;

  /// <summary>A document printed on whatever backend the application runs on.</summary>
  public PrintDocument() { }

  /// <summary>A document printed on an explicit backend. Intended for tests.</summary>
  internal PrintDocument(IPlatformBackend backend) {
    ArgumentNullException.ThrowIfNull(backend);
    _backend = backend;
  }

  /// <summary>Raised once before the first page.</summary>
  public event EventHandler<PrintEventArgs>? BeginPrint;

  /// <summary>Raised once after the last page, also when the run was cancelled (<see cref="System.ComponentModel.CancelEventArgs.Cancel"/> then says so).</summary>
  public event EventHandler<PrintEventArgs>? EndPrint;

  /// <summary>Raised before each page with its layout, which a handler may change for that page.</summary>
  public event EventHandler<QueryPageSettingsEventArgs>? QueryPageSettings;

  /// <summary>Raised for each page: draw it on <see cref="PrintPageEventArgs.Graphics"/>.</summary>
  public event EventHandler<PrintPageEventArgs>? PrintPage;

  /// <summary>The name the printer queue and the preview show. Default "document".</summary>
  public string DocumentName {
    get => _documentName;
    set => _documentName = value ?? "";
  }

  /// <summary>
  /// Whether a page's 0, 0 is the top-left corner of its margins instead of the paper's; drawing is then
  /// also clipped to the margins. Default <see langword="false"/>.
  /// </summary>
  public bool OriginAtMargins { get; set; }

  /// <summary>The printer the document goes to, and how.</summary>
  [DesignerBrowsable(false)]
  public PrinterSettings PrinterSettings {
    get => _printerSettings ??= new PrinterSettings();
    set {
      ArgumentNullException.ThrowIfNull(value);
      _printerSettings = value;
    }
  }

  /// <summary>The layout every page starts with; <see cref="QueryPageSettings"/> may change it per page.</summary>
  [DesignerBrowsable(false)]
  public PageSettings DefaultPageSettings {
    get => _defaultPageSettings ??= new PageSettings(this.PrinterSettings);
    set {
      ArgumentNullException.ThrowIfNull(value);
      _defaultPageSettings = value;
    }
  }

  /// <summary>
  /// Where the pages go: a <see cref="StandardPrintController"/>, which prints them, until set. A
  /// <see cref="PreviewPrintController"/> keeps them instead; a <see cref="PrintControllerWithStatusDialog"/> shows
  /// the progress of another.
  /// </summary>
  [DesignerBrowsable(false)]
  public PrintController PrintController {
    get => _printController ??= new StandardPrintController();
    set => _printController = value;
  }

  /// <summary>Runs the document through <see cref="PrintController"/>: on <see cref="PrinterSettings"/>' printer, unless another controller is set.</summary>
  /// <exception cref="InvalidPrinterException">The platform has no printing, no printer is installed, or the named one does not exist.</exception>
  /// <exception cref="InvalidOperationException">No application backend is running.</exception>
  public void Print() {
    var controller = this.PrintController;
    controller.Prepare(this, _backend);
    this.Run(controller, PageUnits.Measurer(_backend ?? Application.Current));
  }

  /// <summary>Raises <see cref="BeginPrint"/>.</summary>
  protected virtual void OnBeginPrint(PrintEventArgs e) => this.BeginPrint?.Invoke(this, e);

  /// <summary>Raises <see cref="EndPrint"/>.</summary>
  protected virtual void OnEndPrint(PrintEventArgs e) => this.EndPrint?.Invoke(this, e);

  /// <summary>Raises <see cref="QueryPageSettings"/>.</summary>
  protected virtual void OnQueryPageSettings(QueryPageSettingsEventArgs e) => this.QueryPageSettings?.Invoke(this, e);

  /// <summary>Raises <see cref="PrintPage"/>.</summary>
  protected virtual void OnPrintPage(PrintPageEventArgs e) => this.PrintPage?.Invoke(this, e);

  /// <inheritdoc/>
  public override string ToString() => $"[PrintDocument {_documentName}]";

  /// <summary>The pages of a preview run, recorded with the given backend's text measurement.</summary>
  internal List<PageRecording> RenderPreview(IPlatformBackend? backend) {
    var preview = new PreviewPrintController();
    preview.Prepare(this, backend ?? _backend);
    this.Run(preview, PageUnits.Measurer(backend ?? _backend ?? Application.Current));
    return preview.Pages;
  }

  /// <summary>
  /// Runs the events for one print run through <paramref name="controller"/>, in Windows Forms' order: <c>BeginPrint</c>,
  /// the controller's start, for each page <c>QueryPageSettings</c>, the controller's page start, <c>PrintPage</c> and its
  /// page end, then <c>EndPrint</c> and the controller's end. Returns whether the run went through without a
  /// handler cancelling it.
  /// </summary>
  internal bool Run(PrintController controller, Func<string, Font, Size> measure) {
    var action = controller.Action(this);
    var begin = new PrintEventArgs(action);
    this.OnBeginPrint(begin);
    var cancelled = begin.Cancel;
    var finished = false;
    var started = false;
    try {
      if (!cancelled) {
        started = true;
        controller.OnStartPrint(this, begin);
        cancelled = begin.Cancel;
      }

      for (var more = !cancelled; more;) {
        var query = new QueryPageSettingsEventArgs(this.DefaultPageSettings.Clone(), action);
        this.OnQueryPageSettings(query);
        if (query.Cancel) {
          cancelled = true;
          break;
        }

        var settings = query.PageSettings;
        var page = new PageRecording(settings);
        var margins = settings.MarginBounds;
        var origin = this.OriginAtMargins ? margins.Location : Point.Empty;
        var recorder = page.CreateRecorder(measure, origin);
        if (this.OriginAtMargins)
          recorder.PushClip(new Rectangle(0, 0, margins.Width, margins.Height));

        var args = new PrintPageEventArgs(recorder, margins, page.Bounds, settings);
        if (controller.OnStartPage(this, args) is { } surface)
          args.Graphics = surface;

        this.OnPrintPage(args);
        recorder.Finish();
        controller.OnEndPage(this, args);
        if (args.Cancel) {
          cancelled = true;
          break;
        }

        controller.Printed(page);
        more = args.HasMorePages;
      }

      finished = true;
    } finally {
      var end = new PrintEventArgs(action) { Cancel = cancelled };
      try {
        this.OnEndPrint(end);
      } finally {
        // As in Windows Forms the controller hears a failed run as a cancelled one.
        end.Cancel |= cancelled || !finished;
        if (started)
          controller.OnEndPrint(this, end);
      }
    }

    return !cancelled;
  }
}

/// <summary>Page units (hundredths of an inch) against the screen's text engine.</summary>
internal static class PageUnits {
  /// <summary>The screen units per inch as the backend draws text: 72 points, each <see cref="IPlatformBackend.TextUnitsPerPoint"/> units.</summary>
  internal static double ScreenUnitsPerInch(IPlatformBackend? backend) {
    var perPoint = backend?.TextUnitsPerPoint ?? 96.0 / 72;
    return 72 * (perPoint > 0 && double.IsFinite(perPoint) ? perPoint : 96.0 / 72);
  }

  /// <summary>The page units (hundredths of an inch) per screen unit.</summary>
  internal static double PerDevicePixel(IPlatformBackend? backend) => 100 / ScreenUnitsPerInch(backend);

  /// <summary>Measures text in page units through the backend; without one, by an estimate from the point size.</summary>
  internal static Func<string, Font, Size> Measurer(IPlatformBackend? backend) {
    var factor = PerDevicePixel(backend);
    if (backend is null)
      return static (text, font) => {
        var height = font.SizeInPoints * 100 / 72 * 1.2;
        return new Size((int)Math.Ceiling(text.Length * height * 0.5), (int)Math.Ceiling(height));
      };

    return (text, font) => {
      var size = backend.MeasureText(text, font);
      return new Size((int)Math.Ceiling(size.Width * factor), (int)Math.Ceiling(size.Height * factor));
    };
  }
}
