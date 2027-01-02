using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// Printing on macOS: <c>NSPrinter</c>'s printers, <c>NSPrintPanel</c> and <c>NSPageLayout</c> over an
/// <c>NSPrintInfo</c>, and jobs that play the recorded pages into a PDF context through the same
/// <see cref="CocoaGraphics"/> the screen paints with, then print the PDF with PDFKit's print operation.
/// </summary>
/// <remarks>
/// <para>
/// A PDF context's unit is the point and CoreText draws a point as a point, so a page unit is 0.72
/// units and fonts keep their size. The context is flipped page by page to the toolkit's top-left
/// origin, as the bitmap surface is once.
/// </para>
/// <para>
/// <c>NSPageLayout</c> sets the paper, its orientation and the printer to format for; it has no margin
/// fields, so margins come back as they went in. Print to file writes the PDF to the file. The print
/// panel has no Help button and no network switch, and duplex is the printer's own setting.
/// </para>
/// <para>Both panels are sheets on the owner's window, and application-modal without one.</para>
/// </remarks>
internal sealed partial class CocoaPrintSystem(CocoaBackend backend) : IPrintSystem {
  private const double _PointsPerUnit = 0.72;
  private const nint _ModalOk = 1;

  // NSPrintPanelOptions
  private const nint _ShowsCopies = 1 << 0;
  private const nint _ShowsPageRange = 1 << 1;
  private const nint _ShowsPaperSize = 1 << 2;
  private const nint _ShowsOrientation = 1 << 3;
  private const nint _ShowsPrintSelection = 1 << 5;

  /// <inheritdoc/>
  public IReadOnlyList<string> InstalledPrinters {
    get {
      var names = CocoaRuntime.SendToClass("NSPrinter", "printerNames");
      var result = new List<string>();
      var count = names == 0 ? 0 : CocoaRuntime.SendInteger(names, Sel("count"));
      for (nint i = 0; i < count; ++i)
        result.Add(CocoaNative.ReadString(CocoaRuntime.SendIndex(names, Sel("objectAtIndex:"), i)));

      return result;
    }
  }

  /// <inheritdoc/>
  public string? DefaultPrinterName {
    get {
      var printer = CocoaRuntime.SendToClass("NSPrintInfo", "defaultPrinter");
      return printer == 0 ? null : CocoaNative.ReadString(CocoaRuntime.SendPointer(printer, Sel("name"))) is { Length: > 0 } name ? name : null;
    }
  }

  /// <inheritdoc/>
  public PaperSize? DefaultPaperSize {
    get {
      var info = CocoaRuntime.SendToClass("NSPrintInfo", "sharedPrintInfo");
      if (info == 0)
        return null;

      var size = SendSize(info, Sel("paperSize"));
      var (width, height) = (ToUnits(size.Width), ToUnits(size.Height));
      return width > 0 && height > 0 ? new PaperSize(CocoaNative.ReadString(CocoaRuntime.SendPointer(info, Sel("paperName"))) is { Length: > 0 } n ? n : "Custom", Math.Min(width, height), Math.Max(width, height)) : null;
    }
  }

  /// <inheritdoc/>
  public PrinterChoice? ShowPrintDialog(in PrintDialogOptions options) {
    var printer = options.Printer;
    var info = CreatePrintInfo(printer, null);
    if (info == 0)
      return null;

    try {
      var dictionary = CocoaRuntime.SendPointer(info, Sel("dictionary"));
      if (options.Has(PrintDialogFlags.AllowSomePages) && printer.PrintRange == PrintRange.SomePages && printer.FromPage > 0) {
        Set(dictionary, "NSPrintAllPages", Bool(false));
        Set(dictionary, "NSPrintFirstPage", Number(printer.FromPage));
        Set(dictionary, "NSPrintLastPage", Number(Math.Max(printer.FromPage, printer.ToPage)));
      }

      var panel = CocoaRuntime.SendToClass("NSPrintPanel", "printPanel");
      if (panel == 0)
        return null;

      var panelOptions = _ShowsCopies | _ShowsPaperSize | _ShowsOrientation;
      if (options.Has(PrintDialogFlags.AllowSomePages))
        panelOptions |= _ShowsPageRange;
      if (options.Has(PrintDialogFlags.AllowSelection))
        panelOptions |= _ShowsPrintSelection;
      CocoaRuntime.SendVoid(panel, Sel("setOptions:"), panelOptions);
      if (this.Run(panel, info, options.Owner) != _ModalOk)
        return null;

      var chosen = CocoaRuntime.SendPointer(info, Sel("printer"));
      var allPages = Get(dictionary, "NSPrintAllPages") is var all and not 0 && CocoaRuntime.SendBool(all, Sel("boolValue"));
      var selection = Get(dictionary, "NSPrintSelectionOnly") is var only and not 0 && CocoaRuntime.SendBool(only, Sel("boolValue"));
      var first = Integer(Get(dictionary, "NSPrintFirstPage"), printer.FromPage);
      var last = Integer(Get(dictionary, "NSPrintLastPage"), printer.ToPage);
      return new PrinterChoice {
        PrinterName = chosen == 0 ? printer.PrinterName ?? "" : CocoaNative.ReadString(CocoaRuntime.SendPointer(chosen, Sel("name"))),
        Copies = (short)Math.Clamp(Integer(Get(dictionary, "NSPrintCopies"), printer.Copies), 1, short.MaxValue),
        Collate = Get(dictionary, "NSPrintMustCollate") is var collate and not 0 ? CocoaRuntime.SendBool(collate, Sel("boolValue")) : printer.Collate,
        Duplex = printer.Duplex,
        PrintRange = selection ? PrintRange.Selection : allPages ? PrintRange.AllPages : PrintRange.SomePages,
        FromPage = allPages ? printer.FromPage : first,
        ToPage = allPages ? printer.ToPage : last,
        PrintToFile = printer.PrintToFile,
        PrintFileName = printer.PrintFileName ?? "",
      };
    } finally {
      CocoaRuntime.SendVoid(info, Sel("release"));
    }
  }

  /// <inheritdoc/>
  public PageSetupChoice? ShowPageSetupDialog(in PageSetupDialogOptions options) {
    var page = options.Page;
    var info = CreatePrintInfo(new PrinterChoice { PrinterName = page.PrinterName, Copies = 1 }, page);
    if (info == 0)
      return null;

    try {
      var layout = CocoaRuntime.SendToClass("NSPageLayout", "pageLayout");
      if (layout == 0 || this.Run(layout, info, options.Owner) != _ModalOk)
        return null;

      var size = SendSize(info, Sel("paperSize"));
      var landscape = CocoaRuntime.SendInteger(info, Sel("orientation")) == 1;
      var (width, height) = (ToUnits(size.Width), ToUnits(size.Height));
      if (landscape || width > height)
        (width, height) = (Math.Min(width, height), Math.Max(width, height));

      var printer = CocoaRuntime.SendPointer(info, Sel("printer"));
      var name = CocoaNative.ReadString(CocoaRuntime.SendPointer(info, Sel("paperName")));
      return page with {
        PaperName = name.Length > 0 ? name : page.PaperName,
        PaperWidth = width > 0 ? width : page.PaperWidth,
        PaperHeight = height > 0 ? height : page.PaperHeight,
        PaperRawKind = width > 0 && height > 0 ? (int)PaperSize.Match(width, height) : page.PaperRawKind,
        Landscape = landscape,
        PrinterName = printer == 0 ? page.PrinterName ?? "" : CocoaNative.ReadString(CocoaRuntime.SendPointer(printer, Sel("name"))),
      };
    } finally {
      CocoaRuntime.SendVoid(info, Sel("release"));
    }
  }

  /// <inheritdoc/>
  public IPrintJob StartJob(in PrintJobOptions options) => new CocoaPrintJob(options);

  private nint Run(nint panel, nint info, IWindowPeer? owner)
      => backend.RunPrintSheet(panel, info, CocoaBackend.SheetParent(owner)) ?? CocoaRuntime.SendPointer(panel, Sel("runModalWithPrintInfo:"), info);

  private static nint Sel(string name) => CocoaRuntime.sel_registerName(name);

  private static int ToUnits(double points) => (int)Math.Round(points / _PointsPerUnit);

  /// <summary>A copy of the shared print info set to the choice; release it.</summary>
  internal static nint CreatePrintInfo(PrinterChoice printer, PageSetupChoice? page) {
    var shared = CocoaRuntime.SendToClass("NSPrintInfo", "sharedPrintInfo");
    if (shared == 0)
      return 0;

    var info = CocoaRuntime.SendPointer(shared, Sel("copy"));
    if (!string.IsNullOrEmpty(printer.PrinterName)) {
      var named = CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSPrinter"), Sel("printerWithName:"), CocoaRuntime.NSString(printer.PrinterName));
      if (named != 0)
        CocoaRuntime.SendVoid(info, Sel("setPrinter:"), named);
    }

    var dictionary = CocoaRuntime.SendPointer(info, Sel("dictionary"));
    Set(dictionary, "NSPrintCopies", Number(Math.Max((short)1, printer.Copies)));
    Set(dictionary, "NSPrintMustCollate", Bool(printer.Collate));
    if (page is { } p) {
      if (p.PaperWidth > 0 && p.PaperHeight > 0) {
        var (w, h) = (p.PaperWidth * _PointsPerUnit, p.PaperHeight * _PointsPerUnit);
        CocoaRuntime.SendVoid(info, Sel("setPaperSize:"), p.Landscape ? new CocoaRuntime.CGSize(h, w) : new CocoaRuntime.CGSize(w, h));
      }

      CocoaRuntime.SendVoid(info, Sel("setOrientation:"), p.Landscape ? 1 : 0);
    }

    return info;
  }

  private static void Set(nint dictionary, string key, nint value) {
    var name = CocoaRuntime.Constant(key);
    if (dictionary != 0 && name != 0 && value != 0)
      CocoaRuntime.SendVoid(dictionary, Sel("setObject:forKey:"), value, name);
  }

  private static nint Get(nint dictionary, string key) {
    var name = CocoaRuntime.Constant(key);
    return dictionary == 0 || name == 0 ? 0 : CocoaRuntime.SendPointer(dictionary, Sel("objectForKey:"), name);
  }

  private static nint Number(int value) => CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSNumber"), Sel("numberWithInteger:"), value);

  private static nint Bool(bool value) => CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSNumber"), Sel("numberWithBool:"), value ? 1 : 0);

  private static int Integer(nint number, int fallback) => number == 0 ? fallback : (int)CocoaRuntime.SendInteger(number, Sel("integerValue"));

  /// <summary>A message answering an <c>NSSize</c>: two doubles, returned in registers on both architectures.</summary>
  [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
  internal static partial CocoaRuntime.CGSize SendSize(nint receiver, nint selector);

  [LibraryImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
  internal static unsafe partial nint CGPDFContextCreateWithURL(nint url, CocoaRuntime.CGRect* mediaBox, nint auxiliaryInfo);

  [LibraryImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
  internal static unsafe partial void CGContextBeginPage(nint context, CocoaRuntime.CGRect* mediaBox);

  [LibraryImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
  internal static partial void CGContextEndPage(nint context);

  [LibraryImport("/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics")]
  internal static partial void CGPDFContextClose(nint context);

  [LibraryImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
  internal static unsafe partial nint CFURLCreateFromFileSystemRepresentation(nint allocator, byte* buffer, nint length, [MarshalAs(UnmanagedType.U1)] bool isDirectory);

  /// <summary>
  /// A job writing a PDF in the temporary folder page by page, printed (or copied to the file asked
  /// for) when it ends and deleted after.
  /// </summary>
  private sealed unsafe partial class CocoaPrintJob : IPrintJob {
    private readonly PrintJobOptions _options;
    private readonly string _path;
    private nint _context;
    private CocoaGraphics? _graphics;
    private int _pages;

    internal CocoaPrintJob(PrintJobOptions options) {
      _options = options;
      _path = Path.Combine(Path.GetTempPath(), $"nativeforms-print-{Environment.ProcessId}-{Guid.NewGuid():N}.pdf");
      var bytes = System.Text.Encoding.UTF8.GetBytes(_path);
      nint url;
      fixed (byte* p = bytes)
        url = CFURLCreateFromFileSystemRepresentation(0, p, bytes.Length, false);
      if (url == 0)
        throw new InvalidPrinterException("The print file cannot be created.");

      var page = options.Page;
      var box = new CocoaRuntime.CGRect(0, 0, Math.Max(1, page.PaperWidth) * _PointsPerUnit, Math.Max(1, page.PaperHeight) * _PointsPerUnit);
      _context = CGPDFContextCreateWithURL(url, &box, 0);
      CocoaNative.CFRelease(url);
      if (_context == 0)
        throw new InvalidPrinterException("The print file cannot be created.");
    }

    public void PrintPage(PageRecording page) {
      ArgumentNullException.ThrowIfNull(page);
      var bounds = page.Bounds;
      var box = new CocoaRuntime.CGRect(0, 0, bounds.Width * _PointsPerUnit, bounds.Height * _PointsPerUnit);
      CGContextBeginPage(_context, &box);
      CocoaNative.CGContextSaveGState(_context);
      CocoaNative.CGContextTranslateCTM(_context, 0, box.Height);
      CocoaNative.CGContextScaleCTM(_context, 1, -1);
      page.Render(_graphics ??= new CocoaGraphics(_context), _PointsPerUnit, 1);
      CocoaNative.CGContextRestoreGState(_context);
      CGContextEndPage(_context);
      ++_pages;
    }

    public void End(bool cancelled) {
      if (_context == 0)
        return;

      this.Close();
      if (cancelled || _pages == 0)
        return;

      if (_options.Printer.PrintToFile) {
        var target = string.IsNullOrEmpty(_options.Printer.PrintFileName) ? Path.Combine(Environment.CurrentDirectory, "output.pdf") : _options.Printer.PrintFileName;
        File.Copy(_path, target, overwrite: true);
        return;
      }

      if (!NativeLibrary.TryLoad("/System/Library/Frameworks/PDFKit.framework/PDFKit", out _))
        NativeLibrary.TryLoad("/System/Library/Frameworks/Quartz.framework/Quartz", out _);

      var fileUrl = CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSURL"), Sel("fileURLWithPath:"), CocoaRuntime.NSString(_path));
      var document = CocoaRuntime.Allocate("PDFDocument");
      if (document == 0 || fileUrl == 0)
        throw new InvalidPrinterException("PDFKit is not available to print the document.");

      document = CocoaRuntime.SendPointer(document, Sel("initWithURL:"), fileUrl);
      var info = CreatePrintInfo(_options.Printer, _options.Page);
      try {
        var operation = CocoaRuntime.SendPointer(document, Sel("printOperationForPrintInfo:scalingMode:autoRotate:"), info, 0, 0);
        if (operation == 0)
          throw new InvalidPrinterException("The document could not be handed to the printer.");

        CocoaRuntime.SendVoid(operation, Sel("setShowsPrintPanel:"), false);
        CocoaRuntime.SendVoid(operation, Sel("setJobTitle:"), CocoaRuntime.NSString(string.IsNullOrEmpty(_options.DocumentName) ? "document" : _options.DocumentName));
        if (!CocoaRuntime.SendBool(operation, Sel("runOperation")))
          throw new InvalidPrinterException($"The printer '{_options.Printer.PrinterName}' could not print the document.");
      } finally {
        if (info != 0)
          CocoaRuntime.SendVoid(info, Sel("release"));
        CocoaRuntime.SendVoid(document, Sel("release"));
      }
    }

    public void Dispose() {
      this.Close();
      try {
        File.Delete(_path);
      } catch (IOException) {
      } catch (UnauthorizedAccessException) {
      }
    }

    private void Close() {
      if (_context == 0)
        return;

      _graphics?.Dispose();
      _graphics = null;
      CGPDFContextClose(_context);
      CocoaNative.CGContextRelease(_context);
      _context = 0;
    }
  }
}
