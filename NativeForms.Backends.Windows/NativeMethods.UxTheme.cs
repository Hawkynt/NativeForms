using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The visual-styles surface (<c>uxtheme.dll</c>) and the classic frame-control drawing the backend
/// falls back to when visual styles are off. Source-generated P/Invoke over blittable handles only.
/// </summary>
internal static unsafe partial class NativeMethods {
  /// <summary>Opens the visual style's data for a window class list; 0 when none applies.</summary>
  [LibraryImport("uxtheme.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial nint OpenThemeData(nint hwnd, string pszClassList);

  /// <summary>
  /// <see cref="OpenThemeData"/> at an explicit DPI, so parts come in the size that DPI wants rather
  /// than the system's. Windows 10 1703 and later.
  /// </summary>
  [LibraryImport("uxtheme.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial nint OpenThemeDataForDpi(nint hwnd, string pszClassList, uint dpi);

  /// <summary>Releases a handle from <see cref="OpenThemeData"/>.</summary>
  [LibraryImport("uxtheme.dll")]
  internal static partial int CloseThemeData(nint hTheme);

  /// <summary>Draws a part of a visual style into a rectangle.</summary>
  [LibraryImport("uxtheme.dll")]
  internal static partial int DrawThemeBackground(nint hTheme, nint hdc, int iPartId, int iStateId, RECT* pRect, RECT* pClipRect);

  /// <summary>The size a part wants to be drawn at.</summary>
  [LibraryImport("uxtheme.dll")]
  internal static partial int GetThemePartSize(nint hTheme, nint hdc, int iPartId, int iStateId, RECT* prc, int eSize, out SIZE psz);

  /// <summary>Whether the visual style defines a part (state 0: any state).</summary>
  [LibraryImport("uxtheme.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool IsThemePartDefined(nint hTheme, int iPartId, int iStateId);

  /// <summary>Whether the desktop runs a visual style at all.</summary>
  [LibraryImport("uxtheme.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool IsThemeActive();

  /// <summary>Whether this application draws with visual styles.</summary>
  [LibraryImport("uxtheme.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool IsAppThemed();

  /// <summary>Which parts of the application visual styles apply to (<c>STAP_*</c>).</summary>
  [LibraryImport("uxtheme.dll")]
  internal static partial uint GetThemeAppProperties();

  /// <summary>What a control sends with <see cref="NM_CUSTOMDRAW"/> before and after it draws.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct NMCUSTOMDRAW {
    /// <summary>The notification header.</summary>
    public NMHDR hdr;

    /// <summary>What is about to be drawn or has been (<c>CDDS_*</c>).</summary>
    public uint dwDrawStage;

    /// <summary>The device context the control draws on.</summary>
    public nint hdc;

    /// <summary>The rectangle to draw.</summary>
    public RECT rc;

    /// <summary>The item number; unused by a button.</summary>
    public nuint dwItemSpec;

    /// <summary>The state to draw (<c>CDIS_*</c>).</summary>
    public uint uItemState;

    /// <summary>Application data of the item; unused by a button.</summary>
    public nint lItemlParam;
  }

  /// <summary>A control offers its drawing to the parent (<c>WM_NOTIFY</c>, lParam → <see cref="NMCUSTOMDRAW"/>).</summary>
  internal const int NM_CUSTOMDRAW = -12;

  internal const uint CDDS_PREPAINT = 0x1;
  internal const nint CDRF_DODEFAULT = 0x0;
  internal const nint CDRF_SKIPDEFAULT = 0x4;
  internal const uint CDIS_SELECTED = 0x1;
  internal const uint CDIS_FOCUS = 0x10;
  internal const uint CDIS_HOT = 0x40;

  /// <summary>Asks a window to paint its client area into the DC in <c>wParam</c>.</summary>
  internal const uint WM_PRINTCLIENT = 0x0318;

  /// <summary><see cref="GetThemeAppProperties"/>: visual styles apply to controls.</summary>
  internal const uint STAP_ALLOW_CONTROLS = 0x2;

  /// <summary><see cref="GetThemePartSize"/>: the size the part is drawn at.</summary>
  internal const int TS_TRUE = 1;

  /// <summary>Draws a classic (pre-visual-styles) frame control.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool DrawFrameControl(nint hdc, RECT* lprc, uint uType, uint uState);

  /// <summary>Draws a classic 3D edge.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool DrawEdge(nint hdc, RECT* qrc, uint edge, uint grfFlags);

  /// <summary>Resolves an export of a loaded module.</summary>
  [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint GetProcAddress(nint hModule, string lpProcName);

  /// <summary>What a module's <c>DllGetVersion</c> fills in.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct DLLVERSIONINFO {
    /// <summary>The size of this structure, in bytes.</summary>
    public uint cbSize;

    /// <summary>The major version.</summary>
    public uint dwMajorVersion;

    /// <summary>The minor version.</summary>
    public uint dwMinorVersion;

    /// <summary>The build number.</summary>
    public uint dwBuildNumber;

    /// <summary>The platform the module was built for.</summary>
    public uint dwPlatformID;
  }

  // --- DrawFrameControl ---
  internal const uint DFC_SCROLL = 3;
  internal const uint DFC_BUTTON = 4;
  internal const uint DFCS_SCROLLUP = 0x0000;
  internal const uint DFCS_SCROLLDOWN = 0x0001;
  internal const uint DFCS_SCROLLLEFT = 0x0002;
  internal const uint DFCS_SCROLLRIGHT = 0x0003;
  internal const uint DFCS_SCROLLCOMBOBOX = 0x0005;
  internal const uint DFCS_SCROLLSIZEGRIP = 0x0008;
  internal const uint DFCS_BUTTONPUSH = 0x0010;
  internal const uint DFCS_BUTTONCHECK = 0x0000;
  internal const uint DFCS_BUTTONRADIO = 0x0004;
  internal const uint DFCS_BUTTON3STATE = 0x0008;
  internal const uint DFCS_INACTIVE = 0x0100;
  internal const uint DFCS_PUSHED = 0x0200;
  internal const uint DFCS_CHECKED = 0x0400;
  internal const uint DFCS_HOT = 0x1000;

  // --- DrawEdge ---
  internal const uint BDR_RAISEDOUTER = 0x0001;
  internal const uint BDR_SUNKENOUTER = 0x0002;
  internal const uint EDGE_RAISED = 0x0005;
  internal const uint EDGE_ETCHED = 0x0006;
  internal const uint EDGE_SUNKEN = 0x000A;
  internal const uint BF_RECT = 0x000F;
  internal const uint BF_MIDDLE = 0x0800;
  internal const uint BF_SOFT = 0x1000;

  /// <summary>Completes every pending GDI batch, so a DIB section's bits can be read.</summary>
  [LibraryImport("gdi32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool GdiFlush();

  /// <summary>The scroll-bar channel colour of the classic theme.</summary>
  internal const int COLOR_SCROLLBAR = 0;
}
