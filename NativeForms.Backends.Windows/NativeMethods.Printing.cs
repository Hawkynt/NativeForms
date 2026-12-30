using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Printing: the print and page setup common dialogs (<c>PrintDlgW</c>, <c>PrintDlgExW</c>,
/// <c>PageSetupDlgW</c>), the spooler (<c>winspool.drv</c>) for printers and their <c>DEVMODE</c>, and the
/// GDI print-job calls on a printer device context. Struct layouts use natural (64-bit) alignment, as
/// COMDLG32 does outside 32-bit builds. <c>DEVMODEW</c> is handled as bytes at its documented offsets,
/// because its unions and the driver's private tail make a managed struct the wrong shape.
/// </summary>
internal static partial class NativeMethods {
  // --- PRINTDLG(EX).Flags ---
  internal const uint PD_SELECTION = 0x00000001;
  internal const uint PD_PAGENUMS = 0x00000002;
  internal const uint PD_NOSELECTION = 0x00000004;
  internal const uint PD_NOPAGENUMS = 0x00000008;
  internal const uint PD_COLLATE = 0x00000010;
  internal const uint PD_PRINTTOFILE = 0x00000020;
  internal const uint PD_NOWARNING = 0x00000080;
  internal const uint PD_SHOWHELP = 0x00000800;
  internal const uint PD_USEDEVMODECOPIESANDCOLLATE = 0x00040000;
  internal const uint PD_DISABLEPRINTTOFILE = 0x00080000;
  internal const uint PD_NONETWORKBUTTON = 0x00200000;
  internal const uint PD_CURRENTPAGE = 0x00400000;
  internal const uint PD_NOCURRENTPAGE = 0x00800000;

  /// <summary><c>PRINTDLGEXW.dwResultAction</c>: the user pressed Print.</summary>
  internal const uint PD_RESULT_PRINT = 1;

  /// <summary><c>PRINTDLGEXW.dwResultAction</c>: the user pressed Apply, then Cancel — keep the settings.</summary>
  internal const uint PD_RESULT_APPLY = 2;

  /// <summary><c>PRINTDLGEXW.nStartPage</c>: open on the General page.</summary>
  internal const uint START_PAGE_GENERAL = 0xFFFFFFFF;

  // --- PAGESETUPDLG.Flags ---
  internal const uint PSD_MINMARGINS = 0x00000001;
  internal const uint PSD_MARGINS = 0x00000002;
  internal const uint PSD_INTHOUSANDTHSOFINCHES = 0x00000004;
  internal const uint PSD_INHUNDREDTHSOFMILLIMETERS = 0x00000008;
  internal const uint PSD_DISABLEMARGINS = 0x00000010;
  internal const uint PSD_DISABLEPRINTER = 0x00000020;
  internal const uint PSD_NOWARNING = 0x00000080;
  internal const uint PSD_DISABLEORIENTATION = 0x00000100;
  internal const uint PSD_DISABLEPAPER = 0x00000200;
  internal const uint PSD_SHOWHELP = 0x00000800;
  internal const uint PSD_NONETWORKBUTTON = 0x00200000;

  // --- DEVMODEW: byte offsets and dmFields bits ---
  internal const int DM_OFFSET_SIZE = 68;
  internal const int DM_OFFSET_DRIVEREXTRA = 70;
  internal const int DM_OFFSET_FIELDS = 72;
  internal const int DM_OFFSET_ORIENTATION = 76;
  internal const int DM_OFFSET_PAPERSIZE = 78;
  internal const int DM_OFFSET_PAPERLENGTH = 80;
  internal const int DM_OFFSET_PAPERWIDTH = 82;
  internal const int DM_OFFSET_COPIES = 86;
  internal const int DM_OFFSET_DEFAULTSOURCE = 88;
  internal const int DM_OFFSET_PRINTQUALITY = 90;
  internal const int DM_OFFSET_COLOR = 92;
  internal const int DM_OFFSET_DUPLEX = 94;
  internal const int DM_OFFSET_YRESOLUTION = 96;
  internal const int DM_OFFSET_COLLATE = 100;
  internal const int DM_OFFSET_FORMNAME = 102;
  internal const uint DM_ORIENTATION = 0x00000001;
  internal const uint DM_PAPERSIZE = 0x00000002;
  internal const uint DM_PAPERLENGTH = 0x00000004;
  internal const uint DM_PAPERWIDTH = 0x00000008;
  internal const uint DM_COPIES = 0x00000100;
  internal const uint DM_DEFAULTSOURCE = 0x00000200;
  internal const uint DM_PRINTQUALITY = 0x00000400;
  internal const uint DM_COLOR = 0x00000800;
  internal const uint DM_DUPLEX = 0x00001000;
  internal const uint DM_YRESOLUTION = 0x00002000;
  internal const uint DM_COLLATE = 0x00008000;
  internal const short DMORIENT_PORTRAIT = 1;
  internal const short DMORIENT_LANDSCAPE = 2;

  // --- DeviceCapabilitiesW capabilities ---
  internal const ushort DC_PAPERS = 2;
  internal const ushort DC_PAPERSIZE = 3;
  internal const ushort DC_BINS = 6;
  internal const ushort DC_DUPLEX = 7;
  internal const ushort DC_BINNAMES = 12;
  internal const ushort DC_ENUMRESOLUTIONS = 13;
  internal const ushort DC_PAPERNAMES = 16;
  internal const ushort DC_ORIENTATION = 17;
  internal const ushort DC_COPIES = 18;
  internal const ushort DC_COLORDEVICE = 32;

  /// <summary>The characters of one <c>DC_PAPERNAMES</c> entry.</summary>
  internal const int PaperNameLength = 64;

  /// <summary>The characters of one <c>DC_BINNAMES</c> entry.</summary>
  internal const int BinNameLength = 24;

  /// <summary><c>GetDeviceCaps</c>: the device's technology; <see cref="DT_PLOTTER"/> for a plotter.</summary>
  internal const int TECHNOLOGY = 2;
  internal const int DT_PLOTTER = 0;

  /// <summary><c>DocumentPropertiesW</c>: write the result into the output buffer.</summary>
  internal const uint DM_OUT_BUFFER = 2;

  /// <summary><c>DocumentPropertiesW</c>: merge the input buffer's fields into the driver's defaults.</summary>
  internal const uint DM_IN_BUFFER = 8;

  // --- GetDeviceCaps indices ---
  internal const int PHYSICALWIDTH = 110;
  internal const int PHYSICALHEIGHT = 111;
  internal const int PHYSICALOFFSETX = 112;
  internal const int PHYSICALOFFSETY = 113;

  /// <summary><c>EnumPrintersW</c>: printers on this machine.</summary>
  internal const uint PRINTER_ENUM_LOCAL = 0x00000002;

  /// <summary><c>EnumPrintersW</c>: printers the user connected to.</summary>
  internal const uint PRINTER_ENUM_CONNECTIONS = 0x00000004;

  /// <summary>The classic print dialog's request.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct PRINTDLGW {
    public uint lStructSize;
    public nint hwndOwner;
    public nint hDevMode;
    public nint hDevNames;
    public nint hDC;
    public uint Flags;
    public ushort nFromPage;
    public ushort nToPage;
    public ushort nMinPage;
    public ushort nMaxPage;
    public ushort nCopies;
    public nint hInstance;
    public nint lCustData;
    public nint lpfnPrintHook;
    public nint lpfnSetupHook;
    public nint lpPrintTemplateName;
    public nint lpSetupTemplateName;
    public nint hPrintTemplate;
    public nint hSetupTemplate;
  }

  /// <summary>One page range of the Windows 2000 print dialog.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct PRINTPAGERANGE {
    public uint nFromPage;
    public uint nToPage;
  }

  /// <summary>The Windows 2000 print dialog's request.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct PRINTDLGEXW {
    public uint lStructSize;
    public nint hwndOwner;
    public nint hDevMode;
    public nint hDevNames;
    public nint hDC;
    public uint Flags;
    public uint Flags2;
    public uint ExclusionFlags;
    public uint nPageRanges;
    public uint nMaxPageRanges;
    public nint lpPageRanges;
    public uint nMinPage;
    public uint nMaxPage;
    public uint nCopies;
    public nint hInstance;
    public nint lpPrintTemplateName;
    public nint lpCallback;
    public uint nPropertyPages;
    public nint lphPropertyPages;
    public uint nStartPage;
    public uint dwResultAction;
  }

  /// <summary>A point in the page setup request.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct PSDPOINT {
    public int x;
    public int y;
  }

  /// <summary>A margin rectangle in the page setup request (left, top, right, bottom).</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct PSDRECT {
    public int left;
    public int top;
    public int right;
    public int bottom;
  }

  /// <summary>The page setup dialog's request.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct PAGESETUPDLGW {
    public uint lStructSize;
    public nint hwndOwner;
    public nint hDevMode;
    public nint hDevNames;
    public uint Flags;
    public PSDPOINT ptPaperSize;
    public PSDRECT rtMinMargin;
    public PSDRECT rtMargin;
    public nint hInstance;
    public nint lCustData;
    public nint lpfnPageSetupHook;
    public nint lpfnPagePaintHook;
    public nint lpPageSetupTemplateName;
    public nint hPageSetupTemplate;
  }

  /// <summary>The document a print job starts.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct DOCINFOW {
    public int cbSize;
    public nint lpszDocName;
    public nint lpszOutput;
    public nint lpszDatatype;
    public uint fwType;
  }

  /// <summary>Shows the classic print dialog; <see langword="false"/> on cancel or error.</summary>
  [LibraryImport("comdlg32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool PrintDlgW(ref PRINTDLGW lppd);

  /// <summary>Shows the Windows 2000 print dialog; <c>S_OK</c> with the outcome in <c>dwResultAction</c>.</summary>
  [LibraryImport("comdlg32.dll")]
  internal static partial int PrintDlgExW(ref PRINTDLGEXW lppd);

  /// <summary>Shows the page setup dialog; <see langword="false"/> on cancel or error.</summary>
  [LibraryImport("comdlg32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool PageSetupDlgW(ref PAGESETUPDLGW lppsd);

  /// <summary>The window the calling thread activated last, or 0.</summary>
  [LibraryImport("user32.dll")]
  internal static partial nint GetActiveWindow();

  /// <summary>The desktop window — a valid owner when no window of ours is active.</summary>
  [LibraryImport("user32.dll")]
  internal static partial nint GetDesktopWindow();

  /// <summary>Opens a printer; close it with <see cref="ClosePrinter"/>.</summary>
  [LibraryImport("winspool.drv", StringMarshalling = StringMarshalling.Utf16)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool OpenPrinterW(string pPrinterName, out nint phPrinter, nint pDefault);

  /// <summary>Closes a printer <see cref="OpenPrinterW"/> opened.</summary>
  [LibraryImport("winspool.drv")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool ClosePrinter(nint hPrinter);

  /// <summary>With no buffers, the size of the printer's <c>DEVMODEW</c>; with <see cref="DM_OUT_BUFFER"/>, fills it.</summary>
  [LibraryImport("winspool.drv", StringMarshalling = StringMarshalling.Utf16)]
  internal static unsafe partial int DocumentPropertiesW(nint hWnd, nint hPrinter, string pDeviceName, byte* pDevModeOutput, byte* pDevModeInput, uint fMode);

  /// <summary>The default printer's name into the buffer; <see langword="false"/> with the size needed or when there is none.</summary>
  [LibraryImport("winspool.drv")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static unsafe partial bool GetDefaultPrinterW(char* pszBuffer, ref uint pcchBuffer);

  /// <summary>Lists printers at <paramref name="Level"/> 4 (<c>PRINTER_INFO_4W</c>: name, server, attributes).</summary>
  [LibraryImport("winspool.drv")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static unsafe partial bool EnumPrintersW(uint Flags, nint Name, uint Level, byte* pPrinterEnum, uint cbBuf, out uint pcbNeeded, out uint pcReturned);

  /// <summary>
  /// One capability of a printer's driver: with no output buffer, how many entries it has (or its value, -1 on failure);
  /// with one, fills it.
  /// </summary>
  [LibraryImport("winspool.drv", StringMarshalling = StringMarshalling.Utf16)]
  internal static unsafe partial int DeviceCapabilitiesW(string pDevice, nint pPort, ushort fwCapability, void* pOutput, nint pDevMode);

  /// <summary>An information context for a printer: what a device context answers, without one to draw on.</summary>
  [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial nint CreateICW(string pszDriver, string pszDevice, nint pszPort, nint pdm);

  /// <summary>A device context for a printer, set up as <paramref name="pdm"/> says.</summary>
  [LibraryImport("gdi32.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static unsafe partial nint CreateDCW(string pwszDriver, string pwszDevice, nint pszPort, byte* pdm);

  /// <summary>Changes a printer DC's page setup (orientation, paper) between pages.</summary>
  [LibraryImport("gdi32.dll")]
  internal static unsafe partial nint ResetDCW(nint hdc, byte* lpdm);

  /// <summary>Starts a print job; the job id, or 0 or less on failure.</summary>
  [LibraryImport("gdi32.dll")]
  internal static partial int StartDocW(nint hdc, in DOCINFOW lpdi);

  /// <summary>Starts a page.</summary>
  [LibraryImport("gdi32.dll")]
  internal static partial int StartPage(nint hdc);

  /// <summary>Ends a page.</summary>
  [LibraryImport("gdi32.dll")]
  internal static partial int EndPage(nint hdc);

  /// <summary>Ends a print job and sends it.</summary>
  [LibraryImport("gdi32.dll")]
  internal static partial int EndDoc(nint hdc);

  /// <summary>Throws a print job away.</summary>
  [LibraryImport("gdi32.dll")]
  internal static partial int AbortDoc(nint hdc);
}
