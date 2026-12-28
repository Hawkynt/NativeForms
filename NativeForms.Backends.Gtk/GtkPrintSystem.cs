using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// Printing on GTK 3: the printers <c>gtk_enumerate_printers</c> lists, <c>GtkPrintUnixDialog</c> and
/// <c>GtkPageSetupUnixDialog</c>, and jobs that run a <c>GtkPrintOperation</c> over the recorded pages,
/// playing each onto the operation's Cairo context through the same <see cref="GtkGraphics"/> the
/// screen paints with.
/// </summary>
/// <remarks>
/// <para>
/// A job collects its pages and runs the operation when it ends: GTK wants the page count before the
/// first page, and the core only knows it once the last <c>PrintPage</c> handler has run. The operation
/// uses the full page in points, so the recording's paper origin is Cairo's; a page unit is 0.72 points,
/// and fonts are drawn at three quarters of their size because Pango lays a point out at 96 per inch on
/// a context whose unit is already the point.
/// </para>
/// <para>
/// <see cref="PrintRange"/> and the page numbers go to the dialog and back; as in WinForms the document
/// decides which pages it prints, so the operation prints every page it is given. Print to file exports
/// a PDF.
/// </para>
/// </remarks>
internal sealed unsafe class GtkPrintSystem : IPrintSystem {
  private const double _PointsPerUnit = 0.72;
  private const double _FontScale = 0.75;
  private const int _CacheMilliseconds = 5000;

  private static List<string>? _enumerating;
  private static string? _enumeratedDefault;

  private (long At, List<string> Printers, string? Default)? _cache;

  /// <inheritdoc/>
  public IReadOnlyList<string> InstalledPrinters => this.Enumerate().Printers;

  /// <inheritdoc/>
  public string? DefaultPrinterName => this.Enumerate().Default;

  /// <inheritdoc/>
  public PaperSize? DefaultPaperSize {
    get {
      var name = Marshal.PtrToStringUTF8(NativeMethods.gtk_paper_size_get_default());
      if (string.IsNullOrEmpty(name))
        return null;

      var size = NativeMethods.gtk_paper_size_new(name);
      try {
        return ToPaper(size);
      } finally {
        NativeMethods.gtk_paper_size_free(size);
      }
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// GTK's dialog cannot hide its page range, so <see cref="PrintDialogFlags.AllowSomePages"/> only
  /// decides whether the incoming range is offered; selection and current page are offered as asked.
  /// The network and help switches have no counterpart.
  /// </remarks>
  public PrinterChoice? ShowPrintDialog(in PrintDialogOptions options) {
    GtkBackend.EnsureReady();
    var printer = options.Printer;
    var dialog = NativeMethods.gtk_print_unix_dialog_new("Print", GtkBackend.ParentOf(options.Owner));
    var settings = CreateSettings(printer, options.Has(PrintDialogFlags.AllowSomePages));
    try {
      NativeMethods.gtk_print_unix_dialog_set_settings(dialog, settings);
      var capabilities = NativeMethods.GTK_PRINT_CAPABILITY_GENERATE_PDF | NativeMethods.GTK_PRINT_CAPABILITY_GENERATE_PS;
      NativeMethods.gtk_print_unix_dialog_set_manual_capabilities(dialog, capabilities);
      NativeMethods.gtk_print_unix_dialog_set_support_selection(dialog, options.Has(PrintDialogFlags.AllowSelection) ? 1 : 0);
      NativeMethods.gtk_print_unix_dialog_set_has_selection(dialog, options.Has(PrintDialogFlags.AllowSelection) ? 1 : 0);
      NativeMethods.gtk_print_unix_dialog_set_current_page(dialog, options.Has(PrintDialogFlags.AllowCurrentPage) ? Math.Max(0, printer.FromPage - 1) : -1);

      if (NativeMethods.gtk_dialog_run(dialog) != NativeMethods.GTK_RESPONSE_OK)
        return null;

      var chosen = NativeMethods.gtk_print_unix_dialog_get_settings(dialog);
      try {
        var selected = NativeMethods.gtk_print_unix_dialog_get_selected_printer(dialog);
        var name = selected != 0 ? Marshal.PtrToStringUTF8(NativeMethods.gtk_printer_get_name(selected)) : Marshal.PtrToStringUTF8(NativeMethods.gtk_print_settings_get_printer(chosen));
        var outputUri = Marshal.PtrToStringUTF8(NativeMethods.gtk_print_settings_get(chosen, "output-uri"));
        var toFile = !string.IsNullOrEmpty(outputUri) && Uri.TryCreate(outputUri, UriKind.Absolute, out var uri) && uri.IsFile;
        var (range, from, to) = ReadRange(chosen, printer);
        return new PrinterChoice {
          PrinterName = name ?? printer.PrinterName ?? "",
          Copies = (short)Math.Clamp(NativeMethods.gtk_print_settings_get_n_copies(chosen), 1, short.MaxValue),
          Collate = NativeMethods.gtk_print_settings_get_collate(chosen) != 0,
          Duplex = FromGtkDuplex(NativeMethods.gtk_print_settings_get_duplex(chosen)),
          PrintRange = range,
          FromPage = from,
          ToPage = to,
          PrintToFile = toFile,
          PrintFileName = toFile ? new Uri(outputUri!).LocalPath : printer.PrintFileName ?? "",
        };
      } finally {
        NativeMethods.g_object_unref(chosen);
      }
    } finally {
      NativeMethods.g_object_unref(settings);
      NativeMethods.gtk_widget_destroy(dialog);
    }
  }

  /// <inheritdoc/>
  /// <remarks>GTK's dialog sets the paper, its orientation and the printer to format for; it has no margins, so they come back as they went in.</remarks>
  public PageSetupChoice? ShowPageSetupDialog(in PageSetupDialogOptions options) {
    GtkBackend.EnsureReady();
    var page = options.Page;
    var dialog = NativeMethods.gtk_page_setup_unix_dialog_new("Page Setup", GtkBackend.ParentOf(options.Owner));
    var setup = CreatePageSetup(page.Landscape, page.PaperRawKind, page.PaperName, page.PaperWidth, page.PaperHeight);
    var settings = CreateSettings(new PrinterChoice { PrinterName = page.PrinterName, Copies = 1 }, false);
    try {
      NativeMethods.gtk_page_setup_unix_dialog_set_page_setup(dialog, setup);
      NativeMethods.gtk_page_setup_unix_dialog_set_print_settings(dialog, settings);
      if (NativeMethods.gtk_dialog_run(dialog) != NativeMethods.GTK_RESPONSE_OK)
        return null;

      var chosen = NativeMethods.gtk_page_setup_unix_dialog_get_page_setup(dialog);
      var chosenSettings = NativeMethods.gtk_page_setup_unix_dialog_get_print_settings(dialog);
      var paper = ToPaper(NativeMethods.gtk_page_setup_get_paper_size(chosen));
      var orientation = NativeMethods.gtk_page_setup_get_orientation(chosen);
      var printer = chosenSettings == 0 ? null : Marshal.PtrToStringUTF8(NativeMethods.gtk_print_settings_get_printer(chosenSettings));
      return page with {
        PaperName = paper?.PaperName ?? page.PaperName,
        PaperWidth = paper?.Width ?? page.PaperWidth,
        PaperHeight = paper?.Height ?? page.PaperHeight,
        PaperRawKind = paper?.RawKind ?? page.PaperRawKind,
        Landscape = orientation is NativeMethods.GTK_PAGE_ORIENTATION_LANDSCAPE or NativeMethods.GTK_PAGE_ORIENTATION_REVERSE_LANDSCAPE,
        PrinterName = printer ?? page.PrinterName ?? "",
      };
    } finally {
      NativeMethods.g_object_unref(settings);
      NativeMethods.g_object_unref(setup);
      NativeMethods.gtk_widget_destroy(dialog);
    }
  }

  /// <inheritdoc/>
  public IPrintJob StartJob(in PrintJobOptions options) => new GtkPrintJob(options);

  /// <summary>The printers, listed at most every few seconds: enumerating waits for every print backend to answer.</summary>
  private (long At, List<string> Printers, string? Default) Enumerate() {
    var now = Environment.TickCount64;
    if (_cache is { } cache && now - cache.At < _CacheMilliseconds)
      return cache;

    GtkBackend.EnsureReady();
    _enumerating = [];
    _enumeratedDefault = null;
    NativeMethods.gtk_enumerate_printers((nint)(delegate* unmanaged[Cdecl]<nint, nint, int>)&OnPrinter, 0, 0, 1);
    var result = (now, _enumerating, _enumeratedDefault);
    _enumerating = null;
    _cache = result;
    return result;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnPrinter(nint printer, nint data) {
    try {
      if (_enumerating is { } list && Marshal.PtrToStringUTF8(NativeMethods.gtk_printer_get_name(printer)) is { Length: > 0 } name) {
        list.Add(name);
        if (NativeMethods.gtk_printer_is_default(printer) != 0)
          _enumeratedDefault = name;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  /// <summary>Print settings for a choice; the caller unrefs them.</summary>
  internal static nint CreateSettings(PrinterChoice choice, bool withRange) {
    var settings = NativeMethods.gtk_print_settings_new();
    if (!string.IsNullOrEmpty(choice.PrinterName))
      NativeMethods.gtk_print_settings_set_printer(settings, choice.PrinterName);

    NativeMethods.gtk_print_settings_set_n_copies(settings, Math.Max(1, (int)choice.Copies));
    NativeMethods.gtk_print_settings_set_collate(settings, choice.Collate ? 1 : 0);
    if (choice.Duplex != Duplex.Default)
      NativeMethods.gtk_print_settings_set_duplex(settings, ToGtkDuplex(choice.Duplex));

    switch (choice.PrintRange) {
      case PrintRange.SomePages when withRange && choice.ToPage >= choice.FromPage && choice.FromPage > 0:
        var range = new NativeMethods.GtkPageRange { Start = choice.FromPage - 1, End = choice.ToPage - 1 };
        NativeMethods.gtk_print_settings_set_print_pages(settings, NativeMethods.GTK_PRINT_PAGES_RANGES);
        NativeMethods.gtk_print_settings_set_page_ranges(settings, &range, 1);
        break;
      case PrintRange.Selection:
        NativeMethods.gtk_print_settings_set_print_pages(settings, NativeMethods.GTK_PRINT_PAGES_SELECTION);
        break;
      case PrintRange.CurrentPage:
        NativeMethods.gtk_print_settings_set_print_pages(settings, NativeMethods.GTK_PRINT_PAGES_CURRENT);
        break;
    }

    return settings;
  }

  /// <summary>A page setup for a layout; the caller unrefs it.</summary>
  internal static nint CreatePageSetup(bool landscape, int rawKind, string? name, int width, int height) {
    var setup = NativeMethods.gtk_page_setup_new();
    NativeMethods.gtk_page_setup_set_orientation(setup, landscape ? NativeMethods.GTK_PAGE_ORIENTATION_LANDSCAPE : NativeMethods.GTK_PAGE_ORIENTATION_PORTRAIT);
    if (width > 0 && height > 0) {
      var size = PwgName((PaperKind)rawKind) is { } pwg
          ? NativeMethods.gtk_paper_size_new(pwg)
          : NativeMethods.gtk_paper_size_new_custom($"custom_{width}x{height}", string.IsNullOrEmpty(name) ? "Custom" : name, width / 100.0, height / 100.0, NativeMethods.GTK_UNIT_INCH);
      NativeMethods.gtk_page_setup_set_paper_size(setup, size);
      NativeMethods.gtk_paper_size_free(size);
    }

    return setup;
  }

  /// <summary>The PWG name GTK knows a standard paper by, or <see langword="null"/> for a custom size.</summary>
  internal static string? PwgName(PaperKind kind) => kind switch {
    PaperKind.Letter => "na_letter",
    PaperKind.Legal => "na_legal",
    PaperKind.Executive => "na_executive",
    PaperKind.Tabloid => "na_ledger",
    PaperKind.A3 => "iso_a3",
    PaperKind.A4 => "iso_a4",
    PaperKind.A5 => "iso_a5",
    PaperKind.A6 => "iso_a6",
    PaperKind.B4 => "jis_b4",
    PaperKind.B5 => "jis_b5",
    PaperKind.Number10Envelope => "na_number-10",
    PaperKind.DLEnvelope => "iso_dl",
    PaperKind.C5Envelope => "iso_c5",
    _ => null,
  };

  /// <summary>
  /// The toolkit's duplex for GTK's. WinForms' <see cref="Duplex.Vertical"/> turns over the long edge of
  /// a portrait page, which CUPS calls <c>DuplexNoTumble</c> and GTK <c>HORIZONTAL</c>; the short edge
  /// is the other way round.
  /// </summary>
  internal static int ToGtkDuplex(Duplex duplex) => duplex switch {
    Duplex.Vertical => NativeMethods.GTK_PRINT_DUPLEX_HORIZONTAL,
    Duplex.Horizontal => NativeMethods.GTK_PRINT_DUPLEX_VERTICAL,
    _ => NativeMethods.GTK_PRINT_DUPLEX_SIMPLEX,
  };

  /// <summary>GTK's duplex for the toolkit's; see <see cref="ToGtkDuplex"/>.</summary>
  internal static Duplex FromGtkDuplex(int duplex) => duplex switch {
    NativeMethods.GTK_PRINT_DUPLEX_HORIZONTAL => Duplex.Vertical,
    NativeMethods.GTK_PRINT_DUPLEX_VERTICAL => Duplex.Horizontal,
    _ => Duplex.Simplex,
  };

  private static (PrintRange Range, int From, int To) ReadRange(nint settings, PrinterChoice fallback) {
    switch (NativeMethods.gtk_print_settings_get_print_pages(settings)) {
      case NativeMethods.GTK_PRINT_PAGES_SELECTION: return (PrintRange.Selection, fallback.FromPage, fallback.ToPage);
      case NativeMethods.GTK_PRINT_PAGES_CURRENT: return (PrintRange.CurrentPage, fallback.FromPage, fallback.ToPage);
      case NativeMethods.GTK_PRINT_PAGES_RANGES:
        var ranges = NativeMethods.gtk_print_settings_get_page_ranges(settings, out var count);
        if (ranges == 0)
          return (PrintRange.AllPages, fallback.FromPage, fallback.ToPage);

        try {
          // The toolkit has one range: from the first page asked for to the last.
          var span = new ReadOnlySpan<NativeMethods.GtkPageRange>((void*)ranges, count);
          int from = int.MaxValue, to = 0;
          foreach (var r in span) {
            from = Math.Min(from, r.Start + 1);
            to = Math.Max(to, r.End + 1);
          }

          return count > 0 ? (PrintRange.SomePages, from, to) : (PrintRange.AllPages, fallback.FromPage, fallback.ToPage);
        } finally {
          NativeMethods.g_free(ranges);
        }
      default: return (PrintRange.AllPages, fallback.FromPage, fallback.ToPage);
    }
  }

  /// <summary>A GTK paper as the toolkit's, in hundredths of an inch; <see langword="null"/> for none.</summary>
  private static PaperSize? ToPaper(nint size) {
    if (size == 0)
      return null;

    var width = (int)Math.Round(NativeMethods.gtk_paper_size_get_width(size, NativeMethods.GTK_UNIT_INCH) * 100);
    var height = (int)Math.Round(NativeMethods.gtk_paper_size_get_height(size, NativeMethods.GTK_UNIT_INCH) * 100);
    if (width <= 0 || height <= 0)
      return null;

    var name = Marshal.PtrToStringUTF8(NativeMethods.gtk_paper_size_get_display_name(size));
    return new PaperSize(string.IsNullOrEmpty(name) ? "Custom" : name, width, height);
  }

  /// <summary>The job: pages are kept until <see cref="End"/>, which runs the operation over them.</summary>
  private sealed class GtkPrintJob(PrintJobOptions options) : IPrintJob {
    private readonly List<PageRecording> _pages = [];
    private GtkGraphics? _graphics;

    public void PrintPage(PageRecording page) {
      ArgumentNullException.ThrowIfNull(page);
      _pages.Add(page);
    }

    public void End(bool cancelled) {
      if (cancelled || _pages.Count == 0)
        return;

      GtkBackend.EnsureReady();
      var operation = NativeMethods.gtk_print_operation_new();
      var settings = CreateSettings(options.Printer, false);
      var page = options.Page;
      var setup = CreatePageSetup(page.Landscape, page.PaperRawKind, page.PaperName, page.PaperWidth, page.PaperHeight);
      var self = GCHandle.Alloc(this);
      try {
        NativeMethods.gtk_print_operation_set_print_settings(operation, settings);
        NativeMethods.gtk_print_operation_set_default_page_setup(operation, setup);
        NativeMethods.gtk_print_operation_set_n_pages(operation, _pages.Count);
        NativeMethods.gtk_print_operation_set_job_name(operation, string.IsNullOrEmpty(options.DocumentName) ? "document" : options.DocumentName);
        NativeMethods.gtk_print_operation_set_use_full_page(operation, 1);
        NativeMethods.gtk_print_operation_set_unit(operation, NativeMethods.GTK_UNIT_POINTS);
        NativeMethods.g_signal_connect_data(operation, "request-page-setup",
            (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, nint, nint, void>)&OnRequestPageSetup, GCHandle.ToIntPtr(self), 0, 0);
        NativeMethods.g_signal_connect_data(operation, "draw-page",
            (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, nint, void>)&OnDrawPage, GCHandle.ToIntPtr(self), 0, 0);

        var action = NativeMethods.GTK_PRINT_OPERATION_ACTION_PRINT;
        if (options.Printer.PrintToFile) {
          var file = string.IsNullOrEmpty(options.Printer.PrintFileName) ? Path.Combine(Environment.CurrentDirectory, "output.pdf") : options.Printer.PrintFileName;
          NativeMethods.gtk_print_operation_set_export_filename(operation, file);
          action = NativeMethods.GTK_PRINT_OPERATION_ACTION_EXPORT;
        }

        var result = NativeMethods.gtk_print_operation_run(operation, action, 0, out var error);
        if (error != 0)
          NativeMethods.g_error_free(error);
        if (result == NativeMethods.GTK_PRINT_OPERATION_RESULT_ERROR)
          throw new InvalidPrinterException($"The printer '{options.Printer.PrinterName}' could not print the document.");
      } finally {
        self.Free();
        NativeMethods.g_object_unref(setup);
        NativeMethods.g_object_unref(settings);
        NativeMethods.g_object_unref(operation);
      }
    }

    public void Dispose() {
      _graphics?.Dispose();
      _graphics = null;
      _pages.Clear();
    }

    private static GtkPrintJob? From(nint data) => data == 0 ? null : GCHandle.FromIntPtr(data).Target as GtkPrintJob;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnRequestPageSetup(nint operation, nint context, int pageNumber, nint setup, nint data) {
      try {
        if (From(data) is not { } job || (uint)pageNumber >= (uint)job._pages.Count)
          return;

        var settings = job._pages[pageNumber].PageSettings;
        var paper = settings.PaperSize;
        var fresh = CreatePageSetup(settings.Landscape, paper.RawKind, paper.PaperName, paper.Width, paper.Height);
        NativeMethods.gtk_page_setup_set_orientation(setup, NativeMethods.gtk_page_setup_get_orientation(fresh));
        NativeMethods.gtk_page_setup_set_paper_size(setup, NativeMethods.gtk_page_setup_get_paper_size(fresh));
        NativeMethods.g_object_unref(fresh);
      } catch (Exception exception) {
        Application.OnNativeCallbackException(exception);
      }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnDrawPage(nint operation, nint context, int pageNumber, nint data) {
      try {
        if (From(data) is not { } job || (uint)pageNumber >= (uint)job._pages.Count)
          return;

        var cr = NativeMethods.gtk_print_context_get_cairo_context(context);
        if (cr == 0)
          return;

        var graphics = job._graphics ??= new GtkGraphics(cr);
        graphics.Bind(cr);
        job._pages[pageNumber].Render(graphics, _PointsPerUnit, _FontScale);
      } catch (Exception exception) {
        Application.OnNativeCallbackException(exception);
      }
    }
  }
}
