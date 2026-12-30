using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The common-dialog surface: <c>MessageBoxW</c> plus the classic COMDLG32/SHELL32 dialogs
/// (<c>GetOpenFileNameW</c> family, <c>SHBrowseForFolderW</c>, <c>ChooseColorW</c>,
/// <c>ChooseFontW</c>) and their hook procedures. The current-generation file and folder dialogs
/// (<c>IFileDialog</c>) live in <c>NativeMethods.FileDialog.cs</c>; the classic ones stay for the
/// options only they carry (Help, the read-only box) and for <c>AutoUpgradeEnabled</c> off. Struct
/// layouts use natural (64-bit) alignment; COMDLG32's 1-byte packing applies to 32-bit builds only,
/// which .NET no longer targets for NativeAOT.
/// </summary>
internal static partial class NativeMethods {
  // --- Open/save dialog flags (OPENFILENAMEW.Flags) ---

  /// <summary>Asks before overwriting an existing file (save dialogs).</summary>
  internal const uint OFN_OVERWRITEPROMPT = 0x00000002;

  /// <summary>Hides the legacy read-only checkbox.</summary>
  internal const uint OFN_HIDEREADONLY = 0x00000004;

  /// <summary>Lets the user select more than one file (Explorer-style: dir + names, NUL-separated).</summary>
  internal const uint OFN_ALLOWMULTISELECT = 0x00000200;

  /// <summary>The typed path must exist.</summary>
  internal const uint OFN_PATHMUSTEXIST = 0x00000800;

  /// <summary>The typed file must exist (open dialogs).</summary>
  internal const uint OFN_FILEMUSTEXIST = 0x00001000;

  /// <summary>Requests the Explorer-style dialog (required for the multiselect buffer format).</summary>
  internal const uint OFN_EXPLORER = 0x00080000;

  /// <summary>The read-only box is ticked: in, its start state; out, the user's answer.</summary>
  internal const uint OFN_READONLY = 0x00000001;

  /// <summary>Shows the Help button; a hook receives <see cref="CDN_HELP"/>.</summary>
  internal const uint OFN_SHOWHELP = 0x00000010;

  /// <summary>Calls <c>lpfnHook</c> with the dialog's messages and notifications.</summary>
  internal const uint OFN_ENABLEHOOK = 0x00000020;

  /// <summary>Accepts names with characters a path cannot hold.</summary>
  internal const uint OFN_NOVALIDATE = 0x00000100;

  /// <summary>Asks before creating a file that does not exist (save dialogs).</summary>
  internal const uint OFN_CREATEPROMPT = 0x00002000;

  /// <summary>Refuses read-only files and files in write-protected folders.</summary>
  internal const uint OFN_NOREADONLYRETURN = 0x00008000;

  /// <summary>Does not test that the chosen file can be created.</summary>
  internal const uint OFN_NOTESTFILECREATE = 0x00010000;

  /// <summary>Answers a shortcut (<c>.lnk</c>) itself rather than its target.</summary>
  internal const uint OFN_NODEREFERENCELINKS = 0x00100000;

  /// <summary>Lets a hooked Explorer-style dialog be resized.</summary>
  internal const uint OFN_ENABLESIZING = 0x00800000;

  /// <summary>Keeps the chosen file out of the recent documents.</summary>
  internal const uint OFN_DONTADDTORECENT = 0x02000000;

  /// <summary>Lists hidden and system files.</summary>
  internal const uint OFN_FORCESHOWHIDDEN = 0x10000000;

  /// <summary><c>FlagsEx</c>: hides the places bar on the dialog's left.</summary>
  internal const uint OFN_EX_NOPLACESBAR = 0x00000001;

  /// <summary><c>CDN_HELP</c> (<c>CDN_FIRST - 4</c>): the Help button was pressed.</summary>
  internal const int CDN_HELP = -605;

  /// <summary><c>CDN_FILEOK</c> (<c>CDN_FIRST - 5</c>): the user confirmed; a nonzero <see cref="DWLP_MSGRESULT"/> refuses it.</summary>
  internal const int CDN_FILEOK = -606;

  /// <summary>The dialog-procedure result slot of <c>SetWindowLongPtrW</c> (64-bit layout).</summary>
  internal const int DWLP_MSGRESULT = 0;

  /// <summary>Sent to a dialog procedure (and hook) before the dialog is shown.</summary>
  internal const uint WM_INITDIALOG = 0x0110;

  /// <summary>The Help button's control id in every common dialog.</summary>
  internal const int pshHelp = 0x040E;

  /// <summary>The font dialog's Apply button control id.</summary>
  internal const int psh3 = 0x0402;

  /// <summary>The font dialog's colour combo box control id.</summary>
  internal const int cmb4 = 0x0473;

  /// <summary><c>WM_CHOOSEFONT_GETLOGFONT</c>: fills a <see cref="LOGFONTW"/> with the dialog's current choice.</summary>
  internal const uint WM_CHOOSEFONT_GETLOGFONT = 0x0401;

  /// <summary><c>CB_GETITEMDATA</c>: the value stored with a combo box entry (the font dialog's COLORREF).</summary>
  internal const uint CB_GETITEMDATA = 0x0150;

  /// <summary>
  /// The notification an Explorer-style open/save hook receives in <c>WM_NOTIFY</c>: the header, the
  /// dialog's <see cref="OPENFILENAMEW"/>, and (for share violations) a file name.
  /// </summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct OFNOTIFYW {
    /// <summary>The notification header; <c>code</c> is the <c>CDN_*</c> value.</summary>
    public NMHDR hdr;

    /// <summary>The <see cref="OPENFILENAMEW"/> the dialog was opened with.</summary>
    public nint lpOFN;

    /// <summary>The file a share violation is about; unused here.</summary>
    public nint pszFile;
  }

  // --- Folder browser flags (BROWSEINFOW.ulFlags) ---

  /// <summary>Only file-system directories may be picked.</summary>
  internal const uint BIF_RETURNONLYFSDIRS = 0x00000001;

  /// <summary>The resizable modern dialog with drag-drop and a New Folder button.</summary>
  internal const uint BIF_NEWDIALOGSTYLE = 0x00000040;

  /// <summary>Hides the New Folder button of the <see cref="BIF_NEWDIALOGSTYLE"/> browser.</summary>
  internal const uint BIF_NONEWFOLDERBUTTON = 0x00000200;

  /// <summary>The browse callback's message once the browser is up.</summary>
  internal const uint BFFM_INITIALIZED = 1;

  /// <summary>Selects a folder by path (<c>wParam</c> TRUE, <c>lParam</c> the path).</summary>
  internal const uint BFFM_SETSELECTIONW = 0x0467;

  // --- Color dialog flags (CHOOSECOLORW.Flags) ---

  /// <summary>Preselect <c>rgbResult</c>.</summary>
  internal const uint CC_RGBINIT = 0x00000001;

  /// <summary>Open with the custom-color pane already expanded.</summary>
  internal const uint CC_FULLOPEN = 0x00000002;

  /// <summary>Disables the Define Custom Colors button.</summary>
  internal const uint CC_PREVENTFULLOPEN = 0x00000004;

  /// <summary>Shows the Help button.</summary>
  internal const uint CC_SHOWHELP = 0x00000008;

  /// <summary>Calls <c>lpfnHook</c> with the dialog's messages.</summary>
  internal const uint CC_ENABLEHOOK = 0x00000010;

  /// <summary>Offers only solid colours.</summary>
  internal const uint CC_SOLIDCOLOR = 0x00000080;

  /// <summary>Offers every available colour among the basic ones.</summary>
  internal const uint CC_ANYCOLOR = 0x00000100;

  // --- Font dialog flags (CHOOSEFONTW.Flags) ---

  /// <summary>List screen fonts.</summary>
  internal const uint CF_SCREENFONTS = 0x00000001;

  /// <summary>Preselect the font described by <c>lpLogFont</c>.</summary>
  internal const uint CF_INITTOLOGFONTSTRUCT = 0x00000040;

  /// <summary>Show the underline/strikeout/color effects controls.</summary>
  internal const uint CF_EFFECTS = 0x00000100;

  /// <summary>Shows the Help button.</summary>
  internal const uint CF_SHOWHELP = 0x00000004;

  /// <summary>Calls <c>lpfnHook</c> with the dialog's messages.</summary>
  internal const uint CF_ENABLEHOOK = 0x00000008;

  /// <summary>Shows the Apply button; the hook handles it.</summary>
  internal const uint CF_APPLY = 0x00000200;

  /// <summary>Offers only fonts for non-symbol character sets.</summary>
  internal const uint CF_SCRIPTSONLY = 0x00000400;

  /// <summary>Leaves vector fonts out.</summary>
  internal const uint CF_NOVECTORFONTS = 0x00000800;

  /// <summary>Leaves simulated styles out.</summary>
  internal const uint CF_NOSIMULATIONS = 0x00001000;

  /// <summary>Limits the sizes to <c>nSizeMin</c>..<c>nSizeMax</c>.</summary>
  internal const uint CF_LIMITSIZE = 0x00002000;

  /// <summary>Offers only fixed-pitch fonts.</summary>
  internal const uint CF_FIXEDPITCHONLY = 0x00004000;

  /// <summary>Refuses a typed font or style that does not exist.</summary>
  internal const uint CF_FORCEFONTEXIST = 0x00010000;

  /// <summary>Disables the Script combo box.</summary>
  internal const uint CF_NOSCRIPTSEL = 0x00800000;

  /// <summary>Leaves vertical fonts out.</summary>
  internal const uint CF_NOVERTFONTS = 0x01000000;

  /// <summary>
  /// The <c>GetOpenFileNameW</c>/<c>GetSaveFileNameW</c> request. All string fields are raw
  /// pointers we pin ourselves — the filter carries embedded NULs, and the file buffer is in/out —
  /// so the struct stays fully blittable.
  /// </summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct OPENFILENAMEW {
    /// <summary>Size of this structure, in bytes.</summary>
    public uint lStructSize;

    /// <summary>Owner window, or 0.</summary>
    public nint hwndOwner;

    /// <summary>Unused (template instance handle).</summary>
    public nint hInstance;

    /// <summary>Filter pairs as <c>name\0patterns\0…\0\0</c>, or 0 for no filter.</summary>
    public nint lpstrFilter;

    /// <summary>Unused (user-typed custom filter buffer).</summary>
    public nint lpstrCustomFilter;

    /// <summary>Unused (custom filter buffer length).</summary>
    public uint nMaxCustFilter;

    /// <summary>1-based index of the active filter; updated to the user's choice on return.</summary>
    public uint nFilterIndex;

    /// <summary>In: initial file name. Out: the selection (dir + NUL-separated names for multiselect).</summary>
    public nint lpstrFile;

    /// <summary>Capacity of <c>lpstrFile</c> in characters.</summary>
    public uint nMaxFile;

    /// <summary>Unused (file-name-without-path buffer).</summary>
    public nint lpstrFileTitle;

    /// <summary>Unused (its length).</summary>
    public uint nMaxFileTitle;

    /// <summary>Initial directory, or 0 for the system default.</summary>
    public nint lpstrInitialDir;

    /// <summary>Title-bar caption, or 0 for the default.</summary>
    public nint lpstrTitle;

    /// <summary>Behavior flags (<c>OFN_*</c>).</summary>
    public uint Flags;

    /// <summary>Offset of the file name within the returned path.</summary>
    public ushort nFileOffset;

    /// <summary>Offset of the extension within the returned path.</summary>
    public ushort nFileExtension;

    /// <summary>Default extension appended when the user types none; 0, the core adds extensions itself.</summary>
    public nint lpstrDefExt;

    /// <summary>Hook data; unused (the hooks find their state per thread).</summary>
    public nint lCustData;

    /// <summary>The hook procedure (with the <c>*_ENABLEHOOK</c> flag), or 0.</summary>
    public nint lpfnHook;

    /// <summary>Unused (template name).</summary>
    public nint lpTemplateName;

    /// <summary>Reserved.</summary>
    public nint pvReserved;

    /// <summary>Reserved.</summary>
    public uint dwReserved;

    /// <summary>Extended flags (<c>OFN_EX_*</c>).</summary>
    public uint FlagsEx;
  }

  /// <summary>The <c>SHBrowseForFolderW</c> request.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct BROWSEINFOW {
    /// <summary>Owner window, or 0.</summary>
    public nint hwndOwner;

    /// <summary>Root item the browse starts under, or 0 for the desktop.</summary>
    public nint pidlRoot;

    /// <summary>Buffer (MAX_PATH chars) receiving the display name of the chosen folder.</summary>
    public nint pszDisplayName;

    /// <summary>The label shown above the tree, or 0.</summary>
    public nint lpszTitle;

    /// <summary>Behavior flags (<c>BIF_*</c>).</summary>
    public uint ulFlags;

    /// <summary>The browse callback (seeds the start folder), or 0.</summary>
    public nint lpfn;

    /// <summary>What the callback receives: the start folder's NUL-terminated path.</summary>
    public nint lParam;

    /// <summary>Receives the image index of the chosen folder.</summary>
    public int iImage;
  }

  /// <summary>The <c>ChooseColorW</c> request. <c>lpCustColors</c> must point at 16 writable COLORREFs.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct CHOOSECOLORW {
    /// <summary>Size of this structure, in bytes.</summary>
    public uint lStructSize;

    /// <summary>Owner window, or 0.</summary>
    public nint hwndOwner;

    /// <summary>Unused (template instance handle).</summary>
    public nint hInstance;

    /// <summary>In: the preselected color (with <see cref="CC_RGBINIT"/>). Out: the chosen COLORREF (<c>0x00BBGGRR</c>).</summary>
    public uint rgbResult;

    /// <summary>Pointer to the 16 custom-color slots the dialog edits.</summary>
    public nint lpCustColors;

    /// <summary>Behavior flags (<c>CC_*</c>).</summary>
    public uint Flags;

    /// <summary>Hook data; unused (the hooks find their state per thread).</summary>
    public nint lCustData;

    /// <summary>The hook procedure (with the <c>*_ENABLEHOOK</c> flag), or 0.</summary>
    public nint lpfnHook;

    /// <summary>Unused (template name).</summary>
    public nint lpTemplateName;
  }

  /// <summary>The <c>ChooseFontW</c> request. <c>lpLogFont</c> points at a caller-owned in/out <see cref="LOGFONTW"/>.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct CHOOSEFONTW {
    /// <summary>Size of this structure, in bytes.</summary>
    public uint lStructSize;

    /// <summary>Owner window, or 0.</summary>
    public nint hwndOwner;

    /// <summary>Unused (printer DC).</summary>
    public nint hDC;

    /// <summary>Pointer to the in/out <see cref="LOGFONTW"/>.</summary>
    public nint lpLogFont;

    /// <summary>Out: the chosen size in tenths of a point.</summary>
    public int iPointSize;

    /// <summary>Behavior flags (<c>CF_*</c>).</summary>
    public uint Flags;

    /// <summary>In/out text color (with <see cref="CF_EFFECTS"/>), a COLORREF.</summary>
    public uint rgbColors;

    /// <summary>Hook data; unused (the hooks find their state per thread).</summary>
    public nint lCustData;

    /// <summary>The hook procedure (with the <c>*_ENABLEHOOK</c> flag), or 0.</summary>
    public nint lpfnHook;

    /// <summary>Unused (template name).</summary>
    public nint lpTemplateName;

    /// <summary>Unused (template instance handle).</summary>
    public nint hInstance;

    /// <summary>Unused (style name buffer).</summary>
    public nint lpszStyle;

    /// <summary>Out: the chosen font's type (screen/printer/simulated).</summary>
    public ushort nFontType;

    /// <summary>Explicit alignment padding, exactly as in the SDK header.</summary>
    public ushort ___MISSING_ALIGNMENT__;

    /// <summary>Minimum selectable size in points (with <see cref="CF_LIMITSIZE"/>).</summary>
    public int nSizeMin;

    /// <summary>Maximum selectable size in points (with <see cref="CF_LIMITSIZE"/>).</summary>
    public int nSizeMax;
  }

  /// <summary>Shows the classic application-modal message box; returns the pressed button's id (<c>IDOK</c> …) or 0 on failure.</summary>
  [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
  internal static partial int MessageBoxW(nint hWnd, string lpText, string lpCaption, uint uType);

  /// <summary>Activates a window; used to hand focus back to a dialog's owner.</summary>
  [LibraryImport("user32.dll")]
  internal static partial nint SetActiveWindow(nint hWnd);

  /// <summary>Shows the Explorer-style open dialog; returns <see langword="false"/> on cancel or error.</summary>
  [LibraryImport("comdlg32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool GetOpenFileNameW(ref OPENFILENAMEW ofn);

  /// <summary>Shows the Explorer-style save dialog; returns <see langword="false"/> on cancel or error.</summary>
  [LibraryImport("comdlg32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool GetSaveFileNameW(ref OPENFILENAMEW ofn);

  /// <summary>Shows the color picker; returns <see langword="false"/> on cancel or error.</summary>
  [LibraryImport("comdlg32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool ChooseColorW(ref CHOOSECOLORW cc);

  /// <summary>Shows the font picker; returns <see langword="false"/> on cancel or error.</summary>
  [LibraryImport("comdlg32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool ChooseFontW(ref CHOOSEFONTW cf);

  /// <summary>Shows the folder browser; returns a PIDL to free with <see cref="CoTaskMemFree"/>, or 0 on cancel.</summary>
  [LibraryImport("shell32.dll")]
  internal static partial nint SHBrowseForFolderW(ref BROWSEINFOW lpbi);

  /// <summary>Converts a PIDL to a file-system path written into the MAX_PATH buffer.</summary>
  [LibraryImport("shell32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static unsafe partial bool SHGetPathFromIDListW(nint pidl, char* pszPath);

  /// <summary>Frees memory the shell allocated (for example the PIDL from <see cref="SHBrowseForFolderW"/>).</summary>
  [LibraryImport("ole32.dll")]
  internal static partial void CoTaskMemFree(nint pv);

  /// <summary>A control of a dialog by id.</summary>
  [LibraryImport("user32.dll")]
  internal static partial nint GetDlgItem(nint hDlg, int nIDDlgItem);
}
