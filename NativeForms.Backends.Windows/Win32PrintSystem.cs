using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Printing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Printing on Win32: the spooler's printers, <c>PrintDlgW</c>/<c>PrintDlgExW</c> and <c>PageSetupDlgW</c>,
/// and jobs that play each <see cref="PageRecording"/> onto a printer device context through the same
/// <see cref="Win32Graphics"/> the screen paints with.
/// </summary>
/// <remarks>
/// A printer's settings travel as its <c>DEVMODEW</c>: the spooler's defaults for the printer, with the
/// copies, collation, duplex, orientation and paper of the choice written over them. The dialogs take
/// and return it in movable global memory, as COMDLG32 wants; the printer comes and goes as a
/// <c>DEVNAMES</c> block. The page's origin is the paper's corner: the job moves the drawing by the
/// printer's unprintable offset (<c>PHYSICALOFFSETX/Y</c>).
/// </remarks>
internal sealed unsafe partial class Win32PrintSystem : IPrintSystem {
  /// <inheritdoc/>
  public IReadOnlyList<string> InstalledPrinters {
    get {
      const uint flags = NativeMethods.PRINTER_ENUM_LOCAL | NativeMethods.PRINTER_ENUM_CONNECTIONS;
      NativeMethods.EnumPrintersW(flags, 0, 4, null, 0, out var needed, out _);
      if (needed == 0)
        return [];

      var buffer = new byte[needed];
      fixed (byte* p = buffer) {
        if (!NativeMethods.EnumPrintersW(flags, 0, 4, p, needed, out _, out var count))
          return [];

        // PRINTER_INFO_4W: pPrinterName, pServerName, Attributes — three pointer-aligned slots.
        var names = new List<string>((int)count);
        for (var i = 0; i < count; ++i) {
          var name = *(char**)(p + (i * 3 * sizeof(nint)));
          if (name is not null)
            names.Add(new string(name));
        }

        return names;
      }
    }
  }

  /// <inheritdoc/>
  public string? DefaultPrinterName {
    get {
      uint size = 0;
      NativeMethods.GetDefaultPrinterW(null, ref size);
      if (size == 0)
        return null;

      var buffer = stackalloc char[(int)size];
      return NativeMethods.GetDefaultPrinterW(buffer, ref size) ? new string(buffer) : null;
    }
  }

  /// <inheritdoc/>
  public PaperSize? DefaultPaperSize {
    get {
      if (this.DefaultPrinterName is not { } name || DevMode(name) is not { } devMode)
        return null;

      var kind = BinaryPrimitives.ReadInt16LittleEndian(devMode.AsSpan(NativeMethods.DM_OFFSET_PAPERSIZE));
      return kind != 0 ? PaperSize.Known((PaperKind)kind) : null;
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Asks the driver through <c>DeviceCapabilitiesW</c>, as Windows Forms does: papers in tenths of a millimetre
  /// (converted to hundredths of an inch), bins, resolutions, duplex, copies, the landscape angle and colour; a
  /// plotter by its information context's <c>TECHNOLOGY</c>; the default bin and resolution from its <c>DEVMODEW</c>.
  /// </remarks>
  public PrinterCapabilities? GetCapabilities(string printerName) {
    if (string.IsNullOrEmpty(printerName) || DevMode(printerName) is not { } devMode)
      return null;

    var span = devMode.AsSpan();
    var fields = BinaryPrimitives.ReadUInt32LittleEndian(span[NativeMethods.DM_OFFSET_FIELDS..]);
    PaperSource? defaultSource = null;
    if ((fields & NativeMethods.DM_DEFAULTSOURCE) != 0) {
      var bin = BinaryPrimitives.ReadInt16LittleEndian(span[NativeMethods.DM_OFFSET_DEFAULTSOURCE..]);
      defaultSource = new(bin, "");
    }

    PrinterResolution? defaultResolution = null;
    if ((fields & NativeMethods.DM_PRINTQUALITY) != 0) {
      var quality = BinaryPrimitives.ReadInt16LittleEndian(span[NativeMethods.DM_OFFSET_PRINTQUALITY..]);
      var y = (fields & NativeMethods.DM_YRESOLUTION) != 0 ? BinaryPrimitives.ReadInt16LittleEndian(span[NativeMethods.DM_OFFSET_YRESOLUTION..]) : quality;
      defaultResolution = quality < 0 ? new((PrinterResolutionKind)Math.Max(quality, (short)-4), quality, -1) : new(PrinterResolutionKind.Custom, quality, y);
    }

    var sources = PaperSources(printerName);
    if (defaultSource is { } chosen)
      foreach (var source in sources)
        if (source.RawKind == chosen.RawKind)
          chosen.SourceName = source.SourceName;

    var angle = NativeMethods.DeviceCapabilitiesW(printerName, 0, NativeMethods.DC_ORIENTATION, null, 0);
    return new() {
      CanDuplex = NativeMethods.DeviceCapabilitiesW(printerName, 0, NativeMethods.DC_DUPLEX, null, 0) == 1,
      MaximumCopies = Math.Max(1, NativeMethods.DeviceCapabilitiesW(printerName, 0, NativeMethods.DC_COPIES, null, 0)),
      LandscapeAngle = angle < 0 ? 0 : angle,
      SupportsColor = NativeMethods.DeviceCapabilitiesW(printerName, 0, NativeMethods.DC_COLORDEVICE, null, 0) == 1,
      IsPlotter = IsPlotter(printerName),
      PaperSizes = PaperSizes(printerName),
      PaperSources = sources,
      Resolutions = Resolutions(printerName),
      DefaultPaperSource = defaultSource,
      DefaultResolution = defaultResolution,
    };
  }

  /// <summary>The printer's papers: <c>DC_PAPERS</c> numbers, <c>DC_PAPERNAMES</c> names and <c>DC_PAPERSIZE</c> dimensions.</summary>
  private static PaperSize[] PaperSizes(string printer) {
    var count = NativeMethods.DeviceCapabilitiesW(printer, 0, NativeMethods.DC_PAPERS, null, 0);
    if (count <= 0)
      return [];

    var kinds = new short[count];
    var names = new char[count * NativeMethods.PaperNameLength];
    var dimensions = new int[count * 2];
    fixed (short* k = kinds)
    fixed (char* n = names)
    fixed (int* d = dimensions) {
      if (NativeMethods.DeviceCapabilitiesW(printer, 0, NativeMethods.DC_PAPERS, k, 0) != count
          || NativeMethods.DeviceCapabilitiesW(printer, 0, NativeMethods.DC_PAPERNAMES, n, 0) != count
          || NativeMethods.DeviceCapabilitiesW(printer, 0, NativeMethods.DC_PAPERSIZE, d, 0) != count)
        return [];
    }

    var sizes = new List<PaperSize>(count);
    for (var i = 0; i < count; ++i) {
      var width = PrinterUnitConvert.Convert(dimensions[2 * i], PrinterUnit.TenthsOfAMillimeter, PrinterUnit.Display);
      var height = PrinterUnitConvert.Convert(dimensions[(2 * i) + 1], PrinterUnit.TenthsOfAMillimeter, PrinterUnit.Display);
      if (width > 0 && height > 0)
        sizes.Add(new(Name(names, i, NativeMethods.PaperNameLength), width, height) { RawKind = (ushort)kinds[i] });
    }

    return [.. sizes];
  }

  /// <summary>The printer's bins: <c>DC_BINS</c> numbers and <c>DC_BINNAMES</c> names.</summary>
  private static PaperSource[] PaperSources(string printer) {
    var count = NativeMethods.DeviceCapabilitiesW(printer, 0, NativeMethods.DC_BINS, null, 0);
    if (count <= 0)
      return [];

    var kinds = new short[count];
    var names = new char[count * NativeMethods.BinNameLength];
    fixed (short* k = kinds)
    fixed (char* n = names) {
      if (NativeMethods.DeviceCapabilitiesW(printer, 0, NativeMethods.DC_BINS, k, 0) != count
          || NativeMethods.DeviceCapabilitiesW(printer, 0, NativeMethods.DC_BINNAMES, n, 0) != count)
        return [];
    }

    var sources = new PaperSource[count];
    for (var i = 0; i < count; ++i)
      sources[i] = new((ushort)kinds[i], Name(names, i, NativeMethods.BinNameLength));

    return sources;
  }

  /// <summary>The printer's resolutions in dots per inch (<c>DC_ENUMRESOLUTIONS</c>: pairs of LONGs, across then down).</summary>
  private static PrinterResolution[] Resolutions(string printer) {
    var count = NativeMethods.DeviceCapabilitiesW(printer, 0, NativeMethods.DC_ENUMRESOLUTIONS, null, 0);
    if (count <= 0)
      return [];

    var pairs = new int[count * 2];
    fixed (int* p = pairs) {
      if (NativeMethods.DeviceCapabilitiesW(printer, 0, NativeMethods.DC_ENUMRESOLUTIONS, p, 0) != count)
        return [];
    }

    var resolutions = new PrinterResolution[count];
    for (var i = 0; i < count; ++i)
      resolutions[i] = new(PrinterResolutionKind.Custom, pairs[2 * i], pairs[(2 * i) + 1]);

    return resolutions;
  }

  /// <summary>Whether the printer's information context says it is a plotter.</summary>
  private static bool IsPlotter(string printer) {
    var ic = NativeMethods.CreateICW("WINSPOOL", printer, 0, 0);
    if (ic == 0)
      return false;

    try {
      return NativeMethods.GetDeviceCaps(ic, NativeMethods.TECHNOLOGY) == NativeMethods.DT_PLOTTER;
    } finally {
      NativeMethods.DeleteDC(ic);
    }
  }

  /// <summary>Entry <paramref name="index"/> of fixed-length, NUL-padded names.</summary>
  private static string Name(char[] names, int index, int length) {
    var entry = names.AsSpan(index * length, length);
    var end = entry.IndexOf('\0');
    return (end < 0 ? entry : entry[..end]).ToString();
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <see cref="PrintDialogFlags.UseEXDialog"/> picks <c>PrintDlgExW</c>, as Windows Forms does; otherwise
  /// the classic <c>PrintDlgW</c>, which has no current-page range. The Help button shows, but COMDLG32
  /// sends its press to the owner window as a registered message, which is not routed back. The dialog runs on
  /// a thread of its own when this one is no STA (<see cref="Win32StaDialog"/>).
  /// </remarks>
  public PrinterChoice? ShowPrintDialog(in PrintDialogOptions options) {
    // The active window is the calling thread's, so the owner is settled here.
    var (request, owner) = (options, Owner(options.Owner));
    return Win32StaDialog.Run(() => this.ShowPrintDialog(in request, owner));
  }

  private PrinterChoice? ShowPrintDialog(in PrintDialogOptions options, nint owner) {
    var printer = options.Printer;
    var name = string.IsNullOrEmpty(printer.PrinterName) ? this.DefaultPrinterName : printer.PrinterName;
    var devMode = name is null ? 0 : ToGlobal(WithChoice(DevMode(name), name, printer, null));
    var devNames = name is null ? 0 : CreateDevNames(name);
    var min = Math.Clamp(options.MinimumPage, 0, ushort.MaxValue);
    var max = Math.Clamp(options.MaximumPage, min, ushort.MaxValue);
    var from = Math.Clamp(printer.FromPage, min, max);
    var to = Math.Clamp(printer.ToPage, from, max);

    var flags = NativeMethods.PD_USEDEVMODECOPIESANDCOLLATE | NativeMethods.PD_NOWARNING;
    if (!options.Has(PrintDialogFlags.AllowSomePages))
      flags |= NativeMethods.PD_NOPAGENUMS;
    if (!options.Has(PrintDialogFlags.AllowSelection))
      flags |= NativeMethods.PD_NOSELECTION;
    if (!options.Has(PrintDialogFlags.AllowPrintToFile))
      flags |= NativeMethods.PD_DISABLEPRINTTOFILE;
    if (printer.PrintToFile)
      flags |= NativeMethods.PD_PRINTTOFILE;
    if (!options.Has(PrintDialogFlags.ShowNetwork))
      flags |= NativeMethods.PD_NONETWORKBUTTON;
    if (options.Has(PrintDialogFlags.ShowHelp))
      flags |= NativeMethods.PD_SHOWHELP;
    flags |= printer.PrintRange switch {
      PrintRange.SomePages => NativeMethods.PD_PAGENUMS,
      PrintRange.Selection => NativeMethods.PD_SELECTION,
      PrintRange.CurrentPage when options.Has(PrintDialogFlags.UseEXDialog) => NativeMethods.PD_CURRENTPAGE,
      _ => 0u,
    };

    uint resultFlags;
    int resultFrom = from, resultTo = to;
    try {
      if (options.Has(PrintDialogFlags.UseEXDialog)) {
        if (!options.Has(PrintDialogFlags.AllowCurrentPage))
          flags |= NativeMethods.PD_NOCURRENTPAGE;

        var range = new NativeMethods.PRINTPAGERANGE { nFromPage = (uint)from, nToPage = (uint)to };
        var ex = new NativeMethods.PRINTDLGEXW {
          lStructSize = (uint)sizeof(NativeMethods.PRINTDLGEXW),
          hwndOwner = owner,
          hDevMode = devMode,
          hDevNames = devNames,
          Flags = flags,
          nPageRanges = options.Has(PrintDialogFlags.AllowSomePages) ? 1u : 0u,
          nMaxPageRanges = 1,
          lpPageRanges = (nint)(&range),
          nMinPage = (uint)min,
          nMaxPage = (uint)max,
          nCopies = 1,
          nStartPage = NativeMethods.START_PAGE_GENERAL,
        };
        var hr = NativeMethods.PrintDlgExW(ref ex);
        (devMode, devNames) = (ex.hDevMode, ex.hDevNames);
        if (hr != 0 || ex.dwResultAction != NativeMethods.PD_RESULT_PRINT)
          return null;

        resultFlags = ex.Flags;
        (resultFrom, resultTo) = ((int)range.nFromPage, (int)range.nToPage);
      } else {
        var pd = new NativeMethods.PRINTDLGW {
          lStructSize = (uint)sizeof(NativeMethods.PRINTDLGW),
          hwndOwner = owner,
          hDevMode = devMode,
          hDevNames = devNames,
          Flags = flags,
          nFromPage = (ushort)from,
          nToPage = (ushort)to,
          nMinPage = (ushort)min,
          nMaxPage = (ushort)max,
          nCopies = 1,
        };
        var ok = NativeMethods.PrintDlgW(ref pd);
        (devMode, devNames) = (pd.hDevMode, pd.hDevNames);
        if (!ok)
          return null;

        resultFlags = pd.Flags;
        (resultFrom, resultTo) = (pd.nFromPage, pd.nToPage);
      }

      var chosenName = ReadDevNames(devNames) ?? name ?? "";
      var (copies, collate, duplex) = ReadPrinting(devMode, printer);
      return new PrinterChoice {
        PrinterName = chosenName,
        Copies = copies,
        Collate = collate,
        Duplex = duplex,
        PrintRange = (resultFlags & NativeMethods.PD_PAGENUMS) != 0 ? PrintRange.SomePages
            : (resultFlags & NativeMethods.PD_SELECTION) != 0 ? PrintRange.Selection
            : (resultFlags & NativeMethods.PD_CURRENTPAGE) != 0 ? PrintRange.CurrentPage
            : PrintRange.AllPages,
        FromPage = resultFrom,
        ToPage = resultTo,
        PrintToFile = (resultFlags & NativeMethods.PD_PRINTTOFILE) != 0,
        PrintFileName = printer.PrintFileName ?? "",
      };
    } finally {
      FreeGlobal(devMode);
      FreeGlobal(devNames);
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Margins travel in thousandths of an inch, or in hundredths of a millimetre where
  /// <see cref="PageSetupDialogFlags.EnableMetric"/> is set and the region measures in them, which is the
  /// unit the dialog then shows. The paper and orientation come back in the printer's <c>DEVMODEW</c>.
  /// The dialog runs on a thread of its own when this one is no STA (<see cref="Win32StaDialog"/>).
  /// </remarks>
  public PageSetupChoice? ShowPageSetupDialog(in PageSetupDialogOptions options) {
    var (request, owner) = (options, Owner(options.Owner));
    return Win32StaDialog.Run(() => this.ShowPageSetupDialog(in request, owner));
  }

  private PageSetupChoice? ShowPageSetupDialog(in PageSetupDialogOptions options, nint owner) {
    var page = options.Page;
    var name = string.IsNullOrEmpty(page.PrinterName) ? this.DefaultPrinterName : page.PrinterName;
    var devMode = name is null ? 0 : ToGlobal(WithChoice(DevMode(name), name, null, page));
    var devNames = name is null ? 0 : CreateDevNames(name);
    var metric = options.Has(PageSetupDialogFlags.EnableMetric) && RegionInfo.CurrentRegion.IsMetric;
    var (toDialog, fromDialog) = metric ? (25.4, 1 / 25.4) : (10.0, 0.1);

    var flags = NativeMethods.PSD_MARGINS | NativeMethods.PSD_NOWARNING
        | (metric ? NativeMethods.PSD_INHUNDREDTHSOFMILLIMETERS : NativeMethods.PSD_INTHOUSANDTHSOFINCHES);
    if (options.MinMarginLeft > 0 || options.MinMarginRight > 0 || options.MinMarginTop > 0 || options.MinMarginBottom > 0)
      flags |= NativeMethods.PSD_MINMARGINS;
    if (!options.Has(PageSetupDialogFlags.AllowMargins))
      flags |= NativeMethods.PSD_DISABLEMARGINS;
    if (!options.Has(PageSetupDialogFlags.AllowOrientation))
      flags |= NativeMethods.PSD_DISABLEORIENTATION;
    if (!options.Has(PageSetupDialogFlags.AllowPaper))
      flags |= NativeMethods.PSD_DISABLEPAPER;
    if (!options.Has(PageSetupDialogFlags.AllowPrinter))
      flags |= NativeMethods.PSD_DISABLEPRINTER;
    if (!options.Has(PageSetupDialogFlags.ShowNetwork))
      flags |= NativeMethods.PSD_NONETWORKBUTTON;
    if (options.Has(PageSetupDialogFlags.ShowHelp))
      flags |= NativeMethods.PSD_SHOWHELP;

    int To(int hundredths) => (int)Math.Round(hundredths * toDialog);
    int From(int value) => (int)Math.Round(value * fromDialog);
    var psd = new NativeMethods.PAGESETUPDLGW {
      lStructSize = (uint)sizeof(NativeMethods.PAGESETUPDLGW),
      hwndOwner = owner,
      hDevMode = devMode,
      hDevNames = devNames,
      Flags = flags,
      rtMinMargin = new() { left = To(options.MinMarginLeft), top = To(options.MinMarginTop), right = To(options.MinMarginRight), bottom = To(options.MinMarginBottom) },
      rtMargin = new() { left = To(page.MarginLeft), top = To(page.MarginTop), right = To(page.MarginRight), bottom = To(page.MarginBottom) },
    };

    try {
      var ok = NativeMethods.PageSetupDlgW(ref psd);
      (devMode, devNames) = (psd.hDevMode, psd.hDevNames);
      if (!ok)
        return null;

      var landscape = page.Landscape;
      var (width, height) = (From(psd.ptPaperSize.x), From(psd.ptPaperSize.y));
      var rawKind = page.PaperRawKind;
      var paperName = page.PaperName;
      var dm = Lock(devMode);
      if (dm is not null) {
        try {
          landscape = BinaryPrimitives.ReadInt16LittleEndian(new ReadOnlySpan<byte>(dm + NativeMethods.DM_OFFSET_ORIENTATION, 2)) == NativeMethods.DMORIENT_LANDSCAPE;
          rawKind = BinaryPrimitives.ReadInt16LittleEndian(new ReadOnlySpan<byte>(dm + NativeMethods.DM_OFFSET_PAPERSIZE, 2));
          paperName = new string((char*)(dm + NativeMethods.DM_OFFSET_FORMNAME)).TrimEnd('\0');
        } finally {
          NativeMethods.GlobalUnlock(devMode);
        }
      }

      if (landscape)
        (width, height) = (height, width);

      return new PageSetupChoice {
        PaperName = string.IsNullOrEmpty(paperName) ? page.PaperName : paperName,
        PaperWidth = width > 0 ? width : page.PaperWidth,
        PaperHeight = height > 0 ? height : page.PaperHeight,
        PaperRawKind = rawKind,
        Landscape = landscape,
        MarginLeft = From(psd.rtMargin.left),
        MarginTop = From(psd.rtMargin.top),
        MarginRight = From(psd.rtMargin.right),
        MarginBottom = From(psd.rtMargin.bottom),
        PrinterName = ReadDevNames(devNames) ?? name ?? "",
      };
    } finally {
      FreeGlobal(devMode);
      FreeGlobal(devNames);
    }
  }

  /// <inheritdoc/>
  public IPrintJob StartJob(in PrintJobOptions options) {
    var name = string.IsNullOrEmpty(options.Printer.PrinterName) ? this.DefaultPrinterName : options.Printer.PrinterName;
    if (name is null || DevMode(name) is not { } devMode)
      throw new InvalidPrinterException(name is null ? "No printer is installed." : $"The printer '{name}' is not available.");

    return new Win32PrintJob(name, WithChoice(devMode, name, options.Printer, options.Page), options);
  }

  /// <summary>
  /// The window a dialog opens over: the owner it was given, else the active window. <c>PrintDlgExW</c> refuses none,
  /// so without either the desktop stands in.
  /// </summary>
  private static nint Owner(IWindowPeer? owner)
      => Win32Backend.OwnerHandle(owner) is var given and not 0 ? given
          : NativeMethods.GetActiveWindow() is var active and not 0 ? active
          : NativeMethods.GetDesktopWindow();

  /// <summary>The printer's default <c>DEVMODEW</c>, or <see langword="null"/> when it cannot be opened.</summary>
  internal static byte[]? DevMode(string printer) {
    if (!NativeMethods.OpenPrinterW(printer, out var handle, 0))
      return null;

    try {
      var size = NativeMethods.DocumentPropertiesW(0, handle, printer, null, null, 0);
      if (size <= 0)
        return null;

      var buffer = new byte[size];
      fixed (byte* p = buffer)
        return NativeMethods.DocumentPropertiesW(0, handle, printer, p, null, NativeMethods.DM_OUT_BUFFER) < 0 ? null : buffer;
    } finally {
      NativeMethods.ClosePrinter(handle);
    }
  }

  /// <summary>
  /// <paramref name="devMode"/> with the choice written over it, merged by the driver so it accepts
  /// it; <see langword="null"/> stays <see langword="null"/>.
  /// </summary>
  internal static byte[]? WithChoice(byte[]? devMode, string printer, PrinterChoice? choice, PageSetupChoice? page) {
    if (devMode is null)
      return null;

    var span = devMode.AsSpan();
    var fields = BinaryPrimitives.ReadUInt32LittleEndian(span[NativeMethods.DM_OFFSET_FIELDS..]);
    if (choice is { } c) {
      BinaryPrimitives.WriteInt16LittleEndian(span[NativeMethods.DM_OFFSET_COPIES..], Math.Max((short)1, c.Copies));
      BinaryPrimitives.WriteInt16LittleEndian(span[NativeMethods.DM_OFFSET_COLLATE..], c.Collate ? (short)1 : (short)0);
      fields |= NativeMethods.DM_COPIES | NativeMethods.DM_COLLATE;
      if (c.Duplex != Duplex.Default) {
        BinaryPrimitives.WriteInt16LittleEndian(span[NativeMethods.DM_OFFSET_DUPLEX..], (short)c.Duplex);
        fields |= NativeMethods.DM_DUPLEX;
      }
    }

    if (page is { } p) {
      fields = WritePage(span, fields, p.Landscape, p.PaperRawKind, p.PaperWidth, p.PaperHeight);
      fields = WriteSourceAndResolution(span, fields, p.PaperSourceRawKind, p.ResolutionX, p.ResolutionY);
    }

    BinaryPrimitives.WriteUInt32LittleEndian(span[NativeMethods.DM_OFFSET_FIELDS..], fields);
    if (!NativeMethods.OpenPrinterW(printer, out var handle, 0))
      return devMode;

    try {
      var merged = new byte[devMode.Length];
      fixed (byte* input = devMode)
      fixed (byte* output = merged)
        return NativeMethods.DocumentPropertiesW(0, handle, printer, output, input, NativeMethods.DM_IN_BUFFER | NativeMethods.DM_OUT_BUFFER) < 0 ? devMode : merged;
    } finally {
      NativeMethods.ClosePrinter(handle);
    }
  }

  /// <summary>Writes orientation and paper; a standard size by its number, any other by its dimensions in tenths of a millimetre.</summary>
  internal static uint WritePage(Span<byte> devMode, uint fields, bool landscape, int rawKind, int width, int height) {
    BinaryPrimitives.WriteInt16LittleEndian(devMode[NativeMethods.DM_OFFSET_ORIENTATION..], landscape ? NativeMethods.DMORIENT_LANDSCAPE : NativeMethods.DMORIENT_PORTRAIT);
    fields |= NativeMethods.DM_ORIENTATION;
    if (rawKind is > 0 and <= short.MaxValue) {
      BinaryPrimitives.WriteInt16LittleEndian(devMode[NativeMethods.DM_OFFSET_PAPERSIZE..], (short)rawKind);
      return (fields | NativeMethods.DM_PAPERSIZE) & ~(NativeMethods.DM_PAPERLENGTH | NativeMethods.DM_PAPERWIDTH);
    }

    if (width <= 0 || height <= 0)
      return fields;

    BinaryPrimitives.WriteInt16LittleEndian(devMode[NativeMethods.DM_OFFSET_PAPERSIZE..], 0);
    BinaryPrimitives.WriteInt16LittleEndian(devMode[NativeMethods.DM_OFFSET_PAPERWIDTH..], (short)Math.Min(short.MaxValue, width * 254 / 100));
    BinaryPrimitives.WriteInt16LittleEndian(devMode[NativeMethods.DM_OFFSET_PAPERLENGTH..], (short)Math.Min(short.MaxValue, height * 254 / 100));
    return (fields | NativeMethods.DM_PAPERWIDTH | NativeMethods.DM_PAPERLENGTH) & ~NativeMethods.DM_PAPERSIZE;
  }

  /// <summary>
  /// Writes the bin and the resolution the application chose (#767): a bin by its number, a quality level as its
  /// negative <c>dmPrintQuality</c>, dots per inch as <c>dmPrintQuality</c> across and <c>dmYResolution</c> down. 0 leaves the driver's.
  /// </summary>
  internal static uint WriteSourceAndResolution(Span<byte> devMode, uint fields, int sourceRawKind, int resolutionX, int resolutionY) {
    if (sourceRawKind is > 0 and <= short.MaxValue) {
      BinaryPrimitives.WriteInt16LittleEndian(devMode[NativeMethods.DM_OFFSET_DEFAULTSOURCE..], (short)sourceRawKind);
      fields |= NativeMethods.DM_DEFAULTSOURCE;
    }

    if (resolutionX is >= -4 and < 0) {
      BinaryPrimitives.WriteInt16LittleEndian(devMode[NativeMethods.DM_OFFSET_PRINTQUALITY..], (short)resolutionX);
      return (fields | NativeMethods.DM_PRINTQUALITY) & ~NativeMethods.DM_YRESOLUTION;
    }

    if (resolutionX is > 0 and <= short.MaxValue && resolutionY is > 0 and <= short.MaxValue) {
      BinaryPrimitives.WriteInt16LittleEndian(devMode[NativeMethods.DM_OFFSET_PRINTQUALITY..], (short)resolutionX);
      BinaryPrimitives.WriteInt16LittleEndian(devMode[NativeMethods.DM_OFFSET_YRESOLUTION..], (short)resolutionY);
      fields |= NativeMethods.DM_PRINTQUALITY | NativeMethods.DM_YRESOLUTION;
    }

    return fields;
  }

  /// <summary>Copies, collation and duplex out of a dialog's <c>DEVMODEW</c>, or <paramref name="fallback"/>'s.</summary>
  private static (short Copies, bool Collate, Duplex Duplex) ReadPrinting(nint devMode, PrinterChoice fallback) {
    var dm = Lock(devMode);
    if (dm is null)
      return (fallback.Copies, fallback.Collate, fallback.Duplex);

    try {
      var fields = *(uint*)(dm + NativeMethods.DM_OFFSET_FIELDS);
      var copies = (fields & NativeMethods.DM_COPIES) != 0 ? *(short*)(dm + NativeMethods.DM_OFFSET_COPIES) : fallback.Copies;
      var collate = (fields & NativeMethods.DM_COLLATE) != 0 ? *(short*)(dm + NativeMethods.DM_OFFSET_COLLATE) == 1 : fallback.Collate;
      var duplex = (fields & NativeMethods.DM_DUPLEX) != 0 ? (Duplex)(*(short*)(dm + NativeMethods.DM_OFFSET_DUPLEX)) : fallback.Duplex;
      return (Math.Max((short)1, copies), collate, System.Enum.IsDefined(duplex) ? duplex : Duplex.Default);
    } finally {
      NativeMethods.GlobalUnlock(devMode);
    }
  }

  /// <summary>A <c>DEVNAMES</c> block naming <paramref name="printer"/>, in movable global memory.</summary>
  private static nint CreateDevNames(string printer) {
    // Four WORD offsets (in characters), then: an empty driver, the device, an empty port.
    var chars = 4 + 1 + printer.Length + 1 + 1;
    var handle = NativeMethods.GlobalAlloc(NativeMethods.GHND, (nuint)(chars * sizeof(char)));
    if (handle == 0)
      return 0;

    var p = (char*)NativeMethods.GlobalLock(handle);
    if (p is null) {
      NativeMethods.GlobalFree(handle);
      return 0;
    }

    var header = (ushort*)p;
    header[0] = 4;
    header[1] = 5;
    header[2] = (ushort)(5 + printer.Length + 1);
    header[3] = 0;
    printer.AsSpan().CopyTo(new Span<char>(p + 5, printer.Length));
    NativeMethods.GlobalUnlock(handle);
    return handle;
  }

  /// <summary>The device name in a <c>DEVNAMES</c> block, or <see langword="null"/>.</summary>
  private static string? ReadDevNames(nint handle) {
    var p = (char*)Lock(handle);
    if (p is null)
      return null;

    try {
      var name = new string(p + ((ushort*)p)[1]);
      return name.Length == 0 ? null : name;
    } finally {
      NativeMethods.GlobalUnlock(handle);
    }
  }

  private static nint ToGlobal(byte[]? bytes) {
    if (bytes is null)
      return 0;

    var handle = NativeMethods.GlobalAlloc(NativeMethods.GHND, (nuint)bytes.Length);
    if (handle == 0)
      return 0;

    var p = (byte*)NativeMethods.GlobalLock(handle);
    if (p is null) {
      NativeMethods.GlobalFree(handle);
      return 0;
    }

    bytes.CopyTo(new Span<byte>(p, bytes.Length));
    NativeMethods.GlobalUnlock(handle);
    return handle;
  }

  private static byte* Lock(nint handle) => handle == 0 ? null : (byte*)NativeMethods.GlobalLock(handle);

  private static void FreeGlobal(nint handle) {
    if (handle != 0)
      NativeMethods.GlobalFree(handle);
  }
}

/// <summary>One document on a printer device context: <c>StartDocW</c>, a <c>StartPage</c>/<c>EndPage</c> per page, <c>EndDoc</c> or <c>AbortDoc</c>.</summary>
internal sealed unsafe partial class Win32PrintJob : IPrintJob {
  private readonly string _printer;
  private readonly byte[] _devMode;
  private nint _hdc;
  private bool _started, _ended;
  private (bool Landscape, int Kind, int Width, int Height) _layout;

  internal Win32PrintJob(string printer, byte[]? devMode, in PrintJobOptions options) {
    _printer = printer;
    _devMode = devMode ?? throw new InvalidPrinterException($"The printer '{printer}' is not available.");
    _layout = (options.Page.Landscape, options.Page.PaperRawKind, options.Page.PaperWidth, options.Page.PaperHeight);
    fixed (byte* dm = _devMode)
      _hdc = NativeMethods.CreateDCW("WINSPOOL", printer, 0, dm);
    if (_hdc == 0)
      throw new InvalidPrinterException($"The printer '{printer}' cannot be opened.");

    var output = options.Printer.PrintToFile ? (string.IsNullOrEmpty(options.Printer.PrintFileName) ? "FILE:" : options.Printer.PrintFileName) : null;
    var nameHandle = GCHandle.Alloc(options.DocumentName ?? "", GCHandleType.Pinned);
    var outputHandle = output is null ? default : GCHandle.Alloc(output, GCHandleType.Pinned);
    try {
      var info = new NativeMethods.DOCINFOW {
        cbSize = sizeof(NativeMethods.DOCINFOW),
        lpszDocName = nameHandle.AddrOfPinnedObject(),
        lpszOutput = output is null ? 0 : outputHandle.AddrOfPinnedObject(),
      };
      _started = NativeMethods.StartDocW(_hdc, in info) > 0;
    } finally {
      nameHandle.Free();
      if (outputHandle.IsAllocated)
        outputHandle.Free();
    }

    if (!_started) {
      NativeMethods.DeleteDC(_hdc);
      _hdc = 0;
      throw new InvalidPrinterException($"The printer '{printer}' refused the document.");
    }
  }

  /// <inheritdoc/>
  public void PrintPage(PageRecording page) {
    ArgumentNullException.ThrowIfNull(page);
    var settings = page.PageSettings;
    var paper = settings.PaperSize;
    var layout = (settings.Landscape, paper.RawKind, paper.Width, paper.Height);
    if (layout != _layout) {
      var fields = BinaryPrimitives.ReadUInt32LittleEndian(_devMode.AsSpan(NativeMethods.DM_OFFSET_FIELDS));
      fields = Win32PrintSystem.WritePage(_devMode, fields, layout.Landscape, layout.RawKind, layout.Width, layout.Height);
      BinaryPrimitives.WriteUInt32LittleEndian(_devMode.AsSpan(NativeMethods.DM_OFFSET_FIELDS), fields);
      fixed (byte* dm = _devMode)
        NativeMethods.ResetDCW(_hdc, dm);
      _layout = layout;
    }

    if (NativeMethods.StartPage(_hdc) <= 0)
      throw new InvalidPrinterException($"The printer '{_printer}' refused a page.");

    var dpiX = NativeMethods.GetDeviceCaps(_hdc, NativeMethods.LOGPIXELSX);
    var dpiY = NativeMethods.GetDeviceCaps(_hdc, NativeMethods.LOGPIXELSY);
    var graphics = new Win32Graphics(_hdc, dpiY);
    page.Render(graphics, (dpiX > 0 ? dpiX : 96) / 100.0, 1,
        -NativeMethods.GetDeviceCaps(_hdc, NativeMethods.PHYSICALOFFSETX), -NativeMethods.GetDeviceCaps(_hdc, NativeMethods.PHYSICALOFFSETY));
    NativeMethods.EndPage(_hdc);
  }

  /// <inheritdoc/>
  public void End(bool cancelled) {
    if (_ended || _hdc == 0)
      return;

    _ended = true;
    if (cancelled)
      NativeMethods.AbortDoc(_hdc);
    else
      NativeMethods.EndDoc(_hdc);
  }

  /// <inheritdoc/>
  public void Dispose() {
    if (_hdc == 0)
      return;

    if (!_ended)
      NativeMethods.AbortDoc(_hdc);

    NativeMethods.DeleteDC(_hdc);
    _hdc = 0;
  }
}
