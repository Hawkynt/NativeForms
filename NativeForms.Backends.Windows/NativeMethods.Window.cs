using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The window-chrome slice of the backend (#455): taskbar and help styles, activation, context help, keyboard
/// language, capture exclusion, the size grip and the DWM frame attributes. Source-generated P/Invoke over
/// blittable values, like the rest.
/// </summary>
internal static partial class NativeMethods {
  /// <summary>The caption shows a help button (only without the minimize and maximize boxes).</summary>
  internal const uint WS_EX_CONTEXTHELP = 0x00000400;

  /// <summary>Sent when the window is activated or deactivated; the low word of wParam is a <c>WA_*</c> value.</summary>
  internal const uint WM_ACTIVATE = 0x0006;

  /// <summary>The <see cref="WM_ACTIVATE"/> state of a window being deactivated.</summary>
  internal const int WA_INACTIVE = 0;

  /// <summary>A command from the window menu or a caption button; wParam's upper 12 bits are an <c>SC_*</c> value.</summary>
  internal const uint WM_SYSCOMMAND = 0x0112;

  /// <summary>The caption's help button: the cursor turns into the help pointer until the next click.</summary>
  internal const int SC_CONTEXTHELP = 0xF180;

  /// <summary>The window menu's Close, the caption's close button, Alt+F4 or the taskbar: the user closes the window.</summary>
  internal const int SC_CLOSE = 0xF060;

  /// <summary>The session wants to end: 1 agrees, 0 refuses.</summary>
  internal const uint WM_QUERYENDSESSION = 0x0011;

  /// <summary>What became of <see cref="WM_QUERYENDSESSION"/>: a non-zero wParam ends the session, 0 calls it off.</summary>
  internal const uint WM_ENDSESSION = 0x0016;

  /// <summary>Help was asked for a window; lParam points at a <see cref="HELPINFO"/>.</summary>
  internal const uint WM_HELP = 0x0053;

  /// <summary>The user asked for another keyboard language; lParam is the <c>HKL</c>, wParam <c>INPUTLANGCHANGE_*</c> flags.</summary>
  internal const uint WM_INPUTLANGCHANGEREQUEST = 0x0050;

  /// <summary>The keyboard language changed; wParam is the character set, lParam the <c>HKL</c>.</summary>
  internal const uint WM_INPUTLANGCHANGE = 0x0051;

  /// <summary>The <see cref="WM_INPUTLANGCHANGEREQUEST"/> flag: the language's character set is the system's.</summary>
  internal const int INPUTLANGCHANGE_SYSCHARSET = 0x0001;

  /// <summary><c>SetWindowPos</c>: hides the window.</summary>
  internal const uint SWP_HIDEWINDOW = 0x0080;

  /// <summary>Shows the window without activating it.</summary>
  internal const int SW_SHOWNA = 8;

  /// <summary>The colour-key argument of <see cref="SetLayeredWindowAttributes"/> is valid.</summary>
  internal const uint LWA_COLORKEY = 0x00000001;

  /// <summary>A scroll-bar control drawn as a size grip.</summary>
  internal const uint SBS_SIZEGRIP = 0x0010;

  /// <summary><see cref="RedrawWindow"/>: paint now, before returning.</summary>
  internal const uint RDW_UPDATENOW = 0x0100;

  /// <summary><see cref="RedrawWindow"/>: include the child windows.</summary>
  internal const uint RDW_ALLCHILDREN = 0x0080;

  /// <summary><see cref="SetWindowDisplayAffinity"/>: captured like any window.</summary>
  internal const uint WDA_NONE = 0x0;

  /// <summary><see cref="SetWindowDisplayAffinity"/>: captured as a black rectangle.</summary>
  internal const uint WDA_MONITOR = 0x1;

  /// <summary><see cref="SetWindowDisplayAffinity"/>: left out of captures (Windows 10 2004).</summary>
  internal const uint WDA_EXCLUDEFROMCAPTURE = 0x11;

  /// <summary><see cref="DwmSetWindowAttribute"/>: the corner rounding (Windows 11).</summary>
  internal const uint DWMWA_WINDOW_CORNER_PREFERENCE = 33;

  /// <summary><see cref="DwmSetWindowAttribute"/>: the border colour, a <c>COLORREF</c> (Windows 11).</summary>
  internal const uint DWMWA_BORDER_COLOR = 34;

  /// <summary><see cref="DwmSetWindowAttribute"/>: the caption colour, a <c>COLORREF</c> (Windows 11).</summary>
  internal const uint DWMWA_CAPTION_COLOR = 35;

  /// <summary><see cref="DwmSetWindowAttribute"/>: the caption text colour, a <c>COLORREF</c> (Windows 11).</summary>
  internal const uint DWMWA_TEXT_COLOR = 36;

  /// <summary>The colour value that gives a DWM colour attribute back to the system.</summary>
  internal const uint DWMWA_COLOR_DEFAULT = 0xFFFFFFFF;

  /// <summary><c>LOCALE_SLOCALIZEDDISPLAYNAME</c>: the locale's full name in the user interface language.</summary>
  internal const uint LOCALE_SLOCALIZEDDISPLAYNAME = 0x00000002;

  /// <summary>What <see cref="WM_HELP"/> carries.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct HELPINFO {
    public uint cbSize;
    public int iContextType;
    public int iCtrlId;
    public nint hItemHandle;
    public nuint dwContextId;
    public POINT MousePos;
  }

  /// <summary>Repaints part of a window, now when <see cref="RDW_UPDATENOW"/> is given.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool RedrawWindow(nint hWnd, nint lprcUpdate, nint hrgnUpdate, uint flags);

  /// <summary>Sets what screen captures see of a top-level window (<c>WDA_*</c>).</summary>
  [LibraryImport("user32.dll", SetLastError = true)]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool SetWindowDisplayAffinity(nint hWnd, uint dwAffinity);

  /// <summary>Sets a DWM attribute of a window; an attribute the system does not know fails harmlessly.</summary>
  [LibraryImport("dwmapi.dll")]
  internal static unsafe partial int DwmSetWindowAttribute(nint hwnd, uint dwAttribute, void* pvAttribute, uint cbAttribute);

  /// <summary>The locale name (<c>de-DE</c>) of an LCID; the result is the length including the terminator, 0 on failure.</summary>
  [LibraryImport("kernel32.dll")]
  internal static unsafe partial int LCIDToLocaleName(uint locale, char* lpName, int cchName, uint dwFlags);

  /// <summary>A piece of information about a locale given by name.</summary>
  [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static unsafe partial int GetLocaleInfoEx(string lpLocaleName, uint lcType, char* lpLCData, int cchData);

  /// <summary>A system metric at a DPI (Windows 10 1607).</summary>
  [LibraryImport("user32.dll")]
  internal static partial int GetSystemMetricsForDpi(int nIndex, uint dpi);
}
