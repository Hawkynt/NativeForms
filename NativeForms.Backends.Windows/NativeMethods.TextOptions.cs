using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The edit and rich-edit options behind the WinForms text-box surface: scroll bars, word wrap, selection
/// hiding, the selection bar, protected text and the scroll, selection and resize notifications.
/// </summary>
internal static partial class NativeMethods {
  /// <summary>A horizontal scroll bar on the window.</summary>
  internal const uint WS_HSCROLL = 0x00100000;

  /// <summary>An EDIT or rich edit keeps showing its selection while it does not have the focus.</summary>
  internal const uint ES_NOHIDESEL = 0x0100;

  /// <summary>A rich edit shows its scroll bars disabled instead of hiding them when there is nothing to scroll.</summary>
  internal const uint ES_DISABLENOSCROLL = 0x2000;

  /// <summary>A rich edit has a selection bar along its left edge (creation style; <see cref="ECO_SELECTIONBAR"/> live).</summary>
  internal const uint ES_SELECTIONBAR = 0x01000000;

  /// <summary>A rich edit does not take part in OLE drag and drop.</summary>
  internal const uint ES_NOOLEDRAGDROP = 0x0008;

  /// <summary>Sets or clears rich edit <c>ECO_*</c> options (wParam: <see cref="ECOOP_OR"/>/<see cref="ECOOP_AND"/>).</summary>
  internal const uint EM_SETOPTIONS = 0x044D;

  /// <summary>Asks a rich edit to send <see cref="EN_REQUESTRESIZE"/> for its current content.</summary>
  internal const uint EM_REQUESTRESIZE = 0x0441;

  /// <summary>Sets the device and line width a rich edit wraps for (lParam: 0 wrap at the window, 1 no wrap, else twips).</summary>
  internal const uint EM_SETTARGETDEVICE = 0x0448;

  /// <summary><see cref="EM_SETOPTIONS"/>: add the given options.</summary>
  internal const nint ECOOP_OR = 2;

  /// <summary><see cref="EM_SETOPTIONS"/>: keep only the given options.</summary>
  internal const nint ECOOP_AND = 3;

  /// <summary>Dragging a selection extends it by words.</summary>
  internal const uint ECO_AUTOWORDSELECTION = 0x00000001;

  /// <summary>The selection bar along the left edge.</summary>
  internal const uint ECO_SELECTIONBAR = 0x01000000;

  /// <summary>The protected effect participates in this format operation.</summary>
  internal const uint CFM_PROTECTED = 0x00000010;

  /// <summary>Protected text: the control asks its parent before changing it (<see cref="EN_PROTECTED"/>).</summary>
  internal const uint CFE_PROTECTED = 0x00000010;

  /// <summary>The paragraph's first-line indent (<see cref="PARAFORMAT2.dxStartIndent"/>) participates, as an absolute value.</summary>
  internal const uint PFM_STARTINDENT = 0x00000001;

  /// <summary>The paragraph's right indent (<see cref="PARAFORMAT2.dxRightIndent"/>) participates.</summary>
  internal const uint PFM_RIGHTINDENT = 0x00000002;

  /// <summary>The paragraph's indent of the lines after the first (<see cref="PARAFORMAT2.dxOffset"/>) participates.</summary>
  internal const uint PFM_OFFSET = 0x00000004;

  /// <summary>The tab stops (<see cref="PARAFORMAT2.cTabCount"/>, <see cref="PARAFORMAT2.rgxTabs"/>) participate.</summary>
  internal const uint PFM_TABSTOPS = 0x00000010;

  /// <summary>Reads the <see cref="PARAFORMAT2"/> of the paragraphs the selection touches.</summary>
  internal const uint EM_GETPARAFORMAT = 0x043D;

  /// <summary>Reads the <see cref="CHARFORMAT2W"/> of a scope; wParam <see cref="SCF_SELECTION"/> reads the selection, whose
  /// <c>dwMask</c> then holds the attributes every selected character shares.</summary>
  internal const uint EM_GETCHARFORMAT = 0x043A;

  /// <summary>The face name (<see cref="CHARFORMAT2W.szFaceName"/>) participates.</summary>
  internal const uint CFM_FACE = 0x20000000;

  /// <summary>The baseline offset (<see cref="CHARFORMAT2W.yOffset"/>) participates.</summary>
  internal const uint CFM_OFFSET = 0x10000000;

  /// <summary>The background color (<see cref="CHARFORMAT2W.crBackColor"/>) participates.</summary>
  internal const uint CFM_BACKCOLOR = 0x04000000;

  /// <summary>Use the window's background instead of <see cref="CHARFORMAT2W.crBackColor"/>.</summary>
  internal const uint CFE_AUTOBACKCOLOR = 0x04000000;

  /// <summary>Send <see cref="EN_HSCROLL"/>/<see cref="EN_VSCROLL"/>.</summary>
  internal const uint ENM_SCROLL = 0x00000004;

  /// <summary>Send <see cref="EN_REQUESTRESIZE"/>.</summary>
  internal const uint ENM_REQUESTRESIZE = 0x00040000;

  /// <summary>Send <see cref="EN_SELCHANGE"/>.</summary>
  internal const uint ENM_SELCHANGE = 0x00080000;

  /// <summary>Send <see cref="EN_PROTECTED"/>.</summary>
  internal const uint ENM_PROTECTED = 0x00200000;

  /// <summary>The user scrolled sideways (<c>WM_COMMAND</c>).</summary>
  internal const int EN_HSCROLL = 0x0601;

  /// <summary>The user scrolled up or down (<c>WM_COMMAND</c>).</summary>
  internal const int EN_VSCROLL = 0x0602;

  /// <summary>The content's extent changed (<see cref="WM_NOTIFY"/>, lParam → <see cref="REQRESIZE"/>).</summary>
  internal const int EN_REQUESTRESIZE = 0x0701;

  /// <summary>The selection changed (<see cref="WM_NOTIFY"/>).</summary>
  internal const int EN_SELCHANGE = 0x0702;

  /// <summary>An edit of protected text is about to happen; a nonzero answer refuses it (<see cref="WM_NOTIFY"/>).</summary>
  internal const int EN_PROTECTED = 0x0704;

  /// <summary>Logical pixels per inch along the screen width (the horizontal DPI).</summary>
  internal const int LOGPIXELSX = 88;

  /// <summary>The default alert sound.</summary>
  internal const uint MB_OK = 0;

  /// <summary>The <see cref="EN_REQUESTRESIZE"/> payload: the rectangle the content needs.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct REQRESIZE {
    /// <summary>The common notification header.</summary>
    public NMHDR nmhdr;

    /// <summary>The content's extent, in client pixels.</summary>
    public RECT rc;
  }

  /// <summary>The <see cref="EN_PROTECTED"/> payload: the message that would change protected text.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct ENPROTECTED {
    /// <summary>The common notification header.</summary>
    public NMHDR nmhdr;

    /// <summary>The message about to change the text (a key, a paste, <c>EM_SETCHARFORMAT</c> …).</summary>
    public uint msg;

    /// <summary>The message's wParam.</summary>
    public nint wParam;

    /// <summary>The message's lParam.</summary>
    public nint lParam;

    /// <summary>The range it would change.</summary>
    public CHARRANGE chrg;
  }

  /// <summary>Plays a system sound.</summary>
  [LibraryImport("user32.dll")]
  [return: MarshalAs(UnmanagedType.Bool)]
  internal static partial bool MessageBeep(uint type);
}
