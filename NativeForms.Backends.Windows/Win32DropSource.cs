namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The <c>IDropSource</c> of a drag handed to OLE (PRD §8, #441): OLE's drag loop asks it whether to go on
/// on every key and button change, and for feedback after every move over a target — the two questions
/// Windows Forms answers with <see cref="Control.QueryContinueDrag"/> and <see cref="Control.GiveFeedback"/>
/// on the drag's source, which is what this does.
/// </summary>
/// <remarks>
/// The default answers are OLE's own (and Windows Forms'): Escape cancels, releasing every mouse button
/// drops, the default drag cursors show the effect. Built like every COM object of this backend, by
/// <see cref="Win32ComObject"/> over a static vtable, so no delegate is marshalled.
/// </remarks>
internal sealed unsafe partial class Win32DropSource : IWin32ComCallable {
  internal static readonly Guid IID_IDropSource = new("00000121-0000-0000-c000-000000000046");

  /// <summary><c>DRAGDROP_S_CANCEL</c>: the drag ends without a drop.</summary>
  internal const int DRAGDROP_S_CANCEL = 0x00040101;

  /// <summary><c>DRAGDROP_S_USEDEFAULTCURSORS</c>: OLE shows its own drag cursor for the effect.</summary>
  internal const int DRAGDROP_S_USEDEFAULTCURSORS = 0x00040102;

  private const uint MK_LBUTTON = 0x0001;
  private const uint MK_RBUTTON = 0x0002;
  private const uint MK_MBUTTON = 0x0010;

  private static readonly void** _vtable = CreateVtable();

  private Win32DropSource() { }

  /// <summary>A new drop source with one reference, owned by the caller.</summary>
  internal static nint Create() => Win32ComObject.Create(_vtable, new Win32DropSource());

  /// <inheritdoc/>
  public bool Supports(in Guid iid) => iid == IID_IDropSource;

  private static void** CreateVtable() {
    var vtable = Win32ComObject.CreateVtable(5);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, int, uint, int>)QueryContinueDragPointer;
    vtable[4] = (delegate* unmanaged[Stdcall]<nint, uint, int>)GiveFeedbackPointer;
    return vtable;
  }

  /// <summary><c>IDropSource::QueryContinueDrag(BOOL fEscapePressed, DWORD grfKeyState)</c>.</summary>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static int QueryContinueDrag(nint self, int escapePressed, uint keyState) {
    var escape = escapePressed != 0;
    var proposed = escape
        ? DragAction.Cancel
        : (keyState & (MK_LBUTTON | MK_RBUTTON | MK_MBUTTON)) == 0 ? DragAction.Drop : DragAction.Continue;

    DragAction action;
    try {
      action = DragDropSession.QueryNativeDrag((int)keyState, escape, proposed);
    } catch {
      action = proposed; // an exception must not unwind into OLE's drag loop
    }

    return action switch {
      DragAction.Drop => NativeMethods.DRAGDROP_S_DROP,
      DragAction.Cancel => DRAGDROP_S_CANCEL,
      _ => NativeMethods.S_OK,
    };
  }

  /// <summary><c>IDropSource::GiveFeedback(DWORD dwEffect)</c>.</summary>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static int GiveFeedback(nint self, uint effect) {
    bool defaults;
    try {
      defaults = DragDropSession.GiveNativeFeedback(Win32FileDragSource.ToEffects(effect));
    } catch {
      defaults = true;
    }

    return defaults ? DRAGDROP_S_USEDEFAULTCURSORS : NativeMethods.S_OK;
  }
}
