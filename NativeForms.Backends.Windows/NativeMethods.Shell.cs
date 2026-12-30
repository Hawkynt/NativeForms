using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The shell surface of the backend: the <c>Shell_NotifyIconW</c> entry point, its data structure and
/// the icon-creation helpers the tray peer needs. Kept in a separate partial like the other native
/// surfaces; everything is source-generated P/Invoke over blittable data so the layer stays trim- and
/// AOT-safe.
/// </summary>
internal static unsafe partial class NativeMethods {
  // --- Shell_NotifyIconW messages (dwMessage) ---

  /// <summary>Adds an icon to the status area.</summary>
  internal const uint NIM_ADD = 0x00000000;

  /// <summary>Modifies an icon already in the status area.</summary>
  internal const uint NIM_MODIFY = 0x00000001;

  /// <summary>Removes an icon from the status area.</summary>
  internal const uint NIM_DELETE = 0x00000002;

  // --- NOTIFYICONDATAW.uFlags ---

  /// <summary>The <c>uCallbackMessage</c> member is valid.</summary>
  internal const uint NIF_MESSAGE = 0x00000001;

  /// <summary>The <c>hIcon</c> member is valid.</summary>
  internal const uint NIF_ICON = 0x00000002;

  /// <summary>The <c>szTip</c> member is valid.</summary>
  internal const uint NIF_TIP = 0x00000004;

  /// <summary>The balloon members (<c>szInfo</c>, <c>szInfoTitle</c>, <c>dwInfoFlags</c>, <c>uTimeout</c>) are
  /// valid: the call shows a balloon notification.</summary>
  internal const uint NIF_INFO = 0x00000010;

  // --- NOTIFYICONDATAW.dwInfoFlags ---

  /// <summary>No balloon icon.</summary>
  internal const uint NIIF_NONE = 0x00000000;

  /// <summary>The information icon.</summary>
  internal const uint NIIF_INFO = 0x00000001;

  /// <summary>The warning icon.</summary>
  internal const uint NIIF_WARNING = 0x00000002;

  /// <summary>The error icon.</summary>
  internal const uint NIIF_ERROR = 0x00000003;

  // --- Balloon notifications relayed through the callback message's lParam (legacy version) ---

  /// <summary>The balloon is shown (<c>WM_USER + 2</c>).</summary>
  internal const uint NIN_BALLOONSHOW = 0x0402;

  /// <summary>The balloon went away other than by a timeout or click: closed, or replaced.</summary>
  internal const uint NIN_BALLOONHIDE = 0x0403;

  /// <summary>The balloon timed out or the user closed it.</summary>
  internal const uint NIN_BALLOONTIMEOUT = 0x0404;

  /// <summary>The user clicked the balloon.</summary>
  internal const uint NIN_BALLOONUSERCLICK = 0x0405;

  // --- Miscellaneous ---

  /// <summary>The first message number private to an application; the tray callback uses it.</summary>
  internal const uint WM_APP = 0x8000;

  /// <summary>Left mouse button double-clicked (relayed through the tray callback).</summary>
  internal const uint WM_LBUTTONDBLCLK = 0x0203;

  /// <summary>Passed as the parent HWND to create a message-only window (no display, just a queue).</summary>
  internal const nint HWND_MESSAGE = -3;

  /// <summary>
  /// The tray-icon registration passed to <see cref="Shell_NotifyIconW"/>. Fully blittable — the
  /// hover text lives in the inline <c>szTip</c> buffer — so it crosses the boundary without any
  /// marshalling. The full layout since Windows Vista, which the balloon members need; the shell
  /// reads only what <c>uFlags</c> marks as valid.
  /// </summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct NOTIFYICONDATAW {
    /// <summary>Size of this structure, in bytes.</summary>
    public uint cbSize;

    /// <summary>The message window that receives the callback messages.</summary>
    public nint hWnd;

    /// <summary>The application-defined identifier of the icon within the window.</summary>
    public uint uID;

    /// <summary>Which members are valid (<c>NIF_*</c>).</summary>
    public uint uFlags;

    /// <summary>The application-private message the shell sends for icon interactions.</summary>
    public uint uCallbackMessage;

    /// <summary>The icon handle to show.</summary>
    public nint hIcon;

    /// <summary>The null-terminated hover text.</summary>
    public fixed char szTip[128];

    /// <summary>The icon state (unused).</summary>
    public uint dwState;

    /// <summary>Which state bits are valid (unused).</summary>
    public uint dwStateMask;

    /// <summary>The null-terminated balloon text.</summary>
    public fixed char szInfo[256];

    /// <summary>The balloon timeout in milliseconds, which the shell ignores since Vista (a union with
    /// <c>uVersion</c>).</summary>
    public uint uTimeout;

    /// <summary>The null-terminated balloon title.</summary>
    public fixed char szInfoTitle[64];

    /// <summary>The balloon icon (<c>NIIF_*</c>).</summary>
    public uint dwInfoFlags;

    /// <summary>The icon's identifying GUID (unused: the icon is identified by window and <c>uID</c>).</summary>
    public Guid guidItem;

    /// <summary>A custom balloon icon (unused).</summary>
    public nint hBalloonIcon;
  }

  /// <summary>Describes the bitmaps an icon is built from for <see cref="CreateIconIndirect"/>.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct ICONINFO {
    /// <summary>Non-zero for an icon, zero for a cursor.</summary>
    public int fIcon;

    /// <summary>The cursor hotspot x-coordinate (ignored for icons).</summary>
    public uint xHotspot;

    /// <summary>The cursor hotspot y-coordinate (ignored for icons).</summary>
    public uint yHotspot;

    /// <summary>The AND mask bitmap; for 32bpp color bitmaps an empty monochrome mask suffices.</summary>
    public nint hbmMask;

    /// <summary>The color bitmap carrying the (alpha-capable) pixels.</summary>
    public nint hbmColor;
  }

  /// <summary>Brings the thread that owns the window to the foreground: a tray menu needs it to close
  /// when the user clicks elsewhere.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool SetForegroundWindow(nint hWnd);

  /// <summary>Adds, modifies or removes a status-area icon.</summary>
  [LibraryImport("shell32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool Shell_NotifyIconW(uint dwMessage, in NOTIFYICONDATAW lpData);

  /// <summary>
  /// Performs a verb on a file or URI — here "open", which hands it to whatever is registered for it.
  /// Returns a value greater than 32 on success.
  /// </summary>
  [LibraryImport("shell32.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial nint ShellExecuteW(nint hwnd, string lpOperation, string lpFile, string? lpParameters, string? lpDirectory, int nShowCmd);

  /// <summary><c>SW_SHOWNORMAL</c>: activate and show the window in its normal size and position.</summary>
  internal const int SW_SHOWNORMAL = 1;

  /// <summary>Creates an icon (or cursor) from the bitmaps described by <paramref name="piconinfo"/>.</summary>
  [LibraryImport("user32.dll", SetLastError = true)]
  internal static partial nint CreateIconIndirect(in ICONINFO piconinfo);

  /// <summary>Destroys an icon created with <see cref="CreateIconIndirect"/>.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool DestroyIcon(nint hIcon);

  /// <summary>The system's stock icons for <see cref="LoadIconW"/> (<c>IDI_*</c>, WinUser.h).</summary>
  internal const int IDI_APPLICATION = 32512;
  internal const int IDI_HAND = 32513;
  internal const int IDI_QUESTION = 32514;
  internal const int IDI_EXCLAMATION = 32515;
  internal const int IDI_ASTERISK = 32516;
  internal const int IDI_WINLOGO = 32517;
  internal const int IDI_SHIELD = 32518;

  /// <summary><c>DI_NORMAL</c>: draw an icon with its image and mask.</summary>
  internal const uint DI_NORMAL = 0x0003;

  /// <summary>Loads a shared icon; with a 0 instance <paramref name="lpIconName"/> is an <c>IDI_*</c> stock icon.</summary>
  [LibraryImport("user32.dll", EntryPoint = "LoadIconW")]
  internal static partial nint LoadIconW(nint hInstance, nint lpIconName);

  /// <summary>The icon of a file or of the program its type opens with; the path buffer must hold <c>MAX_PATH</c> characters.</summary>
  [LibraryImport("shell32.dll")]
  internal static partial nint ExtractAssociatedIconW(nint hInst, char* pszIconPath, ushort* piIcon);

  /// <summary>Draws an icon into a device context, scaled to the given size.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool DrawIconEx(nint hdc, int xLeft, int yTop, nint hIcon, int cxWidth, int cyWidth, uint istepIfAniCur, nint hbrFlickerFreeDraw, uint diFlags);

  /// <summary>Creates a device-dependent bitmap; used for the monochrome icon mask.</summary>
  [LibraryImport("gdi32.dll", SetLastError = true)]
  internal static partial nint CreateBitmap(int nWidth, int nHeight, uint nPlanes, uint nBitCount, nint lpBits);
}
