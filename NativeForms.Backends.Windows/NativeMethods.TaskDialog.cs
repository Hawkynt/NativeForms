using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// ComCtl32 version 6's task dialog (<c>TaskDialogIndirect</c>). Both structures are declared inside
/// <c>pshpack1.h</c> in <c>commctrl.h</c>, so they are packed to one byte on every architecture.
/// </summary>
internal static unsafe partial class NativeMethods {
  internal const int TDF_ENABLE_HYPERLINKS = 0x0001;
  internal const int TDF_USE_HICON_MAIN = 0x0002;
  internal const int TDF_USE_HICON_FOOTER = 0x0004;
  internal const int TDF_ALLOW_DIALOG_CANCELLATION = 0x0008;
  internal const int TDF_USE_COMMAND_LINKS = 0x0010;
  internal const int TDF_EXPAND_FOOTER_AREA = 0x0040;
  internal const int TDF_EXPANDED_BY_DEFAULT = 0x0080;
  internal const int TDF_VERIFICATION_FLAG_CHECKED = 0x0100;
  internal const int TDF_SHOW_PROGRESS_BAR = 0x0200;
  internal const int TDF_SHOW_MARQUEE_PROGRESS_BAR = 0x0400;
  internal const int TDF_POSITION_RELATIVE_TO_WINDOW = 0x1000;
  internal const int TDF_RTL_LAYOUT = 0x2000;
  internal const int TDF_NO_DEFAULT_RADIO_BUTTON = 0x4000;
  internal const int TDF_CAN_BE_MINIMIZED = 0x8000;
  internal const int TDF_SIZE_TO_CONTENT = 0x01000000;

  internal const int TDCBF_OK_BUTTON = 0x0001;
  internal const int TDCBF_YES_BUTTON = 0x0002;
  internal const int TDCBF_NO_BUTTON = 0x0004;
  internal const int TDCBF_CANCEL_BUTTON = 0x0008;
  internal const int TDCBF_RETRY_BUTTON = 0x0010;
  internal const int TDCBF_CLOSE_BUTTON = 0x0020;
  internal const int TDCBF_ABORT_BUTTON = 0x00010000;
  internal const int TDCBF_IGNORE_BUTTON = 0x00020000;
  internal const int TDCBF_TRYAGAIN_BUTTON = 0x00040000;
  internal const int TDCBF_CONTINUE_BUTTON = 0x00080000;
  internal const int TDCBF_HELP_BUTTON = 0x00100000;

  internal const uint TDN_CREATED = 0;
  internal const uint TDN_NAVIGATED = 1;
  internal const uint TDN_BUTTON_CLICKED = 2;
  internal const uint TDN_HYPERLINK_CLICKED = 3;
  internal const uint TDN_DESTROYED = 5;
  internal const uint TDN_RADIO_BUTTON_CLICKED = 6;
  internal const uint TDN_VERIFICATION_CLICKED = 8;
  internal const uint TDN_HELP = 9;
  internal const uint TDN_EXPANDO_BUTTON_CLICKED = 10;

  internal const uint WM_USER = 0x0400;

  internal const uint TDM_NAVIGATE_PAGE = WM_USER + 101;
  internal const uint TDM_CLICK_BUTTON = WM_USER + 102;
  internal const uint TDM_SET_MARQUEE_PROGRESS_BAR = WM_USER + 103;
  internal const uint TDM_SET_PROGRESS_BAR_STATE = WM_USER + 104;
  internal const uint TDM_SET_PROGRESS_BAR_RANGE = WM_USER + 105;
  internal const uint TDM_SET_PROGRESS_BAR_POS = WM_USER + 106;
  internal const uint TDM_SET_PROGRESS_BAR_MARQUEE = WM_USER + 107;
  internal const uint TDM_SET_ELEMENT_TEXT = WM_USER + 108;
  internal const uint TDM_CLICK_RADIO_BUTTON = WM_USER + 110;
  internal const uint TDM_ENABLE_BUTTON = WM_USER + 111;
  internal const uint TDM_ENABLE_RADIO_BUTTON = WM_USER + 112;
  internal const uint TDM_CLICK_VERIFICATION = WM_USER + 113;
  internal const uint TDM_SET_BUTTON_ELEVATION_REQUIRED_STATE = WM_USER + 115;
  internal const uint TDM_UPDATE_ICON = WM_USER + 116;

  internal const int TDE_CONTENT = 0;
  internal const int TDE_EXPANDED_INFORMATION = 1;
  internal const int TDE_FOOTER = 2;
  internal const int TDE_MAIN_INSTRUCTION = 3;

  internal const int TDIE_ICON_MAIN = 0;
  internal const int TDIE_ICON_FOOTER = 1;

  internal const int PBST_NORMAL = 1;
  internal const int PBST_ERROR = 2;
  internal const int PBST_PAUSED = 3;

  [StructLayout(LayoutKind.Sequential, Pack = 1)]
  internal struct TASKDIALOG_BUTTON {
    internal int nButtonID;
    internal char* pszButtonText;
  }

  [StructLayout(LayoutKind.Sequential, Pack = 1)]
  internal struct TASKDIALOGCONFIG {
    internal uint cbSize;
    internal nint hwndParent;
    internal nint hInstance;
    internal int dwFlags;
    internal int dwCommonButtons;
    internal char* pszWindowTitle;
    internal nint mainIcon;
    internal char* pszMainInstruction;
    internal char* pszContent;
    internal uint cButtons;
    internal TASKDIALOG_BUTTON* pButtons;
    internal int nDefaultButton;
    internal uint cRadioButtons;
    internal TASKDIALOG_BUTTON* pRadioButtons;
    internal int nDefaultRadioButton;
    internal char* pszVerificationText;
    internal char* pszExpandedInformation;
    internal char* pszExpandedControlText;
    internal char* pszCollapsedControlText;
    internal nint footerIcon;
    internal char* pszFooter;
    internal delegate* unmanaged<nint, uint, nint, nint, nint, int> pfCallback;
    internal nint lpCallbackData;
    internal uint cxWidth;
  }

  /// <summary>Shows a task dialog and returns when it closes; an <c>HRESULT</c>.</summary>
  [LibraryImport("comctl32.dll")]
  internal static partial int TaskDialogIndirect(TASKDIALOGCONFIG* pTaskConfig, int* pnButton, int* pnRadioButton, int* pfVerificationFlagChecked);

  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool EndDialog(nint hDlg, nint nResult);
}
