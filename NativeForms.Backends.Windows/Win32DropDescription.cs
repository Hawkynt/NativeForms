using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The drop description of an OLE drag over a window (#764, PRD §8): what a target sets through
/// <see cref="DragEventArgs.DropImageType"/>, <see cref="DragEventArgs.Message"/> and
/// <see cref="DragEventArgs.MessageReplacementToken"/>, written onto the drag's data object as
/// <c>CFSTR_DROPDESCRIPTION</c>, and the shell's drag image shown over the window through the
/// <c>IDropTargetHelper</c> of <c>CLSID_DragDropHelper</c>, which draws the description under it.
/// </summary>
/// <remarks>
/// Converted from the MIT-licensed Windows Forms runtime (dotnet/winforms, <c>DropTarget</c> and
/// <c>DragDropHelper</c>; see THIRD-PARTY-NOTICE.WinForms.txt): the helper is only involved once a target set a
/// description, the description is written when it changes, and leaving or dropping clears it. Every call is
/// best-effort: a helper that cannot be created (no shell, no STA) leaves the drag as it was.
/// </remarks>
internal static unsafe class Win32DropDescription {
  /// <summary><c>CFSTR_DROPDESCRIPTION</c>.</summary>
  private const string DropDescriptionFormat = "DropDescription";

  /// <summary><c>CFSTR_INDRAGLOOP</c>: the data object keeps the shell's private formats while set.</summary>
  private const string InDragLoopFormat = "InShellDragLoop";

  /// <summary>The shell's private format that makes the drag image show the description's text.</summary>
  private const string IsShowingTextFormat = "IsShowingText";

  /// <summary><c>MAX_PATH</c>: the length of each of <c>DROPDESCRIPTION</c>'s two strings, terminator included.</summary>
  private const int MaxPath = 260;

  /// <summary>The size of <c>DROPDESCRIPTION</c>: the image type and two <c>WCHAR[MAX_PATH]</c>.</summary>
  internal const int Size = sizeof(int) + 2 * MaxPath * sizeof(char);

  private static readonly Guid CLSID_DragDropHelper = new("4657278a-411b-11d2-839a-00c04fd918d0");
  private static readonly Guid IID_IDropTargetHelper = new("4657278b-411b-11d2-839a-00c04fd918d0");

  /// <summary>
  /// The bytes of a <c>DROPDESCRIPTION</c>: the image type, then each string cut to <c>MAX_PATH - 1</c> characters
  /// (Windows Forms throws beyond that; a drag must not) and zero-terminated.
  /// </summary>
  internal static byte[] Encode(DropImageType type, string message, string insert) {
    var bytes = new byte[Size];
    MemoryMarshal.Cast<byte, int>(bytes.AsSpan())[0] = (int)type;
    Copy(message, bytes.AsSpan(sizeof(int), MaxPath * sizeof(char)));
    Copy(insert, bytes.AsSpan(sizeof(int) + MaxPath * sizeof(char), MaxPath * sizeof(char)));
    return bytes;

    static void Copy(string text, Span<byte> into)
        => MemoryMarshal.AsBytes(text.AsSpan(0, Math.Min(text.Length, MaxPath - 1))).CopyTo(into);
  }

  /// <summary>Writes the description onto <paramref name="dataObject"/>, with the flags that make the drag image show it.</summary>
  internal static void Set(nint dataObject, DropImageType type, string message, string insert) {
    SetGlobal(dataObject, InDragLoopFormat, BitConverter.GetBytes(1));
    SetGlobal(dataObject, DropDescriptionFormat, Encode(type, message, insert));
    SetGlobal(dataObject, IsShowingTextFormat, BitConverter.GetBytes(1));
  }

  /// <summary>Writes the shell's <c>BOOL</c> flag <paramref name="format"/> (such as <c>InShellDragLoop</c>) onto <paramref name="dataObject"/>.</summary>
  internal static void SetFlag(nint dataObject, string format, bool value) => SetGlobal(dataObject, format, BitConverter.GetBytes(value ? 1 : 0));

  /// <summary>A new instance of the shell's drag-and-drop helper behind <paramref name="iid"/>, or 0 where the shell offers none.</summary>
  internal static nint CreateHelper(in Guid iid)
      => OperatingSystem.IsWindows()
         && NativeMethods.CoCreateInstance(CLSID_DragDropHelper, 0, NativeMethods.CLSCTX_INPROC_SERVER, iid, out var helper) >= 0
          ? helper
          : 0;

  /// <summary>Takes the description off <paramref name="dataObject"/> again (<c>DROPIMAGE_INVALID</c>).</summary>
  internal static void Clear(nint dataObject) => SetGlobal(dataObject, DropDescriptionFormat, Encode(DropImageType.Invalid, string.Empty, string.Empty));

  /// <summary><c>IDropTargetHelper::DragEnter</c>: the shell's drag image appears over <paramref name="hwnd"/>.</summary>
  internal static void Enter(nint hwnd, nint dataObject, NativeMethods.POINT point, uint effect) {
    if (Helper() is not (not 0 and var helper))
      return;

    try {
      ((delegate* unmanaged[Stdcall]<nint, nint, nint, NativeMethods.POINT*, uint, int>)Slot(helper, 3))(helper, hwnd, dataObject, &point, effect);
    } finally {
      NativeMethods.Release(helper);
    }
  }

  /// <summary><c>IDropTargetHelper::DragOver</c>: the drag image follows the pointer and redraws the description.</summary>
  internal static void Over(NativeMethods.POINT point, uint effect) {
    if (Helper() is not (not 0 and var helper))
      return;

    try {
      ((delegate* unmanaged[Stdcall]<nint, NativeMethods.POINT*, uint, int>)Slot(helper, 5))(helper, &point, effect);
    } finally {
      NativeMethods.Release(helper);
    }
  }

  /// <summary><c>IDropTargetHelper::DragLeave</c>: the drag image leaves the window.</summary>
  internal static void Leave() {
    if (Helper() is not (not 0 and var helper))
      return;

    try {
      ((delegate* unmanaged[Stdcall]<nint, int>)Slot(helper, 4))(helper);
    } finally {
      NativeMethods.Release(helper);
    }
  }

  /// <summary><c>IDropTargetHelper::Drop</c>: the drag image ends with the drop.</summary>
  internal static void Drop(nint dataObject, NativeMethods.POINT point, uint effect) {
    if (Helper() is not (not 0 and var helper))
      return;

    try {
      ((delegate* unmanaged[Stdcall]<nint, nint, NativeMethods.POINT*, uint, int>)Slot(helper, 6))(helper, dataObject, &point, effect);
    } finally {
      NativeMethods.Release(helper);
    }
  }

  /// <summary>A new <c>IDropTargetHelper</c>, or 0 where the shell offers none.</summary>
  private static nint Helper() => CreateHelper(IID_IDropTargetHelper);

  /// <summary>Stores <paramref name="bytes"/> under <paramref name="format"/> through <c>IDataObject::SetData</c>, which takes the memory.</summary>
  private static void SetGlobal(nint dataObject, string format, byte[] bytes) {
    if (dataObject == 0)
      return;

    var global = NativeMethods.GlobalAlloc(NativeMethods.GHND, (nuint)bytes.Length);
    if (global == 0)
      return;

    var target = NativeMethods.GlobalLock(global);
    if (target == 0) {
      NativeMethods.GlobalFree(global);
      return;
    }

    bytes.CopyTo(new Span<byte>((void*)target, bytes.Length));
    NativeMethods.GlobalUnlock(global);
    var formatEtc = new NativeMethods.FORMATETC {
      cfFormat = (ushort)NativeMethods.RegisterClipboardFormatW(format),
      dwAspect = NativeMethods.DVASPECT_CONTENT,
      lindex = -1,
      tymed = NativeMethods.TYMED_HGLOBAL,
    };
    var medium = new NativeMethods.STGMEDIUM { tymed = NativeMethods.TYMED_HGLOBAL, handle = global };
    if (((delegate* unmanaged[Stdcall]<nint, NativeMethods.FORMATETC*, NativeMethods.STGMEDIUM*, int, int>)Slot(dataObject, 7))(dataObject, &formatEtc, &medium, 1) < 0)
      NativeMethods.GlobalFree(global);
  }

  internal static void* Slot(nint instance, int slot) => ((void**)*(void**)instance)[slot];
}
