using System.Drawing;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The OLE drop target of a top-level window (PRD §8): an <c>IDropTarget</c> registered with
/// <c>RegisterDragDrop</c>, which OLE calls for the whole hover of any drag over the window —
/// enter, every move, leave or drop — and which forwards each to
/// <see cref="ExternalDropBridge"/>, so managed targets get continuous <see cref="Control.DragOver"/>.
/// </summary>
/// <remarks>
/// <para>
/// The data object is translated once, when the drag enters (<see cref="Win32DroppedData"/>): real
/// paths as a <c>string[]</c>, otherwise virtual files as a <c>VirtualFile[]</c>. A data object with
/// neither is refused for the whole hover. The translation is let go of after the drop has been
/// delivered, or when the drag leaves.
/// </para>
/// <para>
/// Registration needs OLE on the UI thread, i.e. a single-threaded apartment (<c>[STAThread]</c>).
/// Where that is unavailable <see cref="Register"/> declines and the window keeps the shell's
/// <c>WM_DROPFILES</c> drop, which carries only real paths and only the final drop.
/// </para>
/// </remarks>
internal sealed unsafe partial class Win32DropTarget : IWin32ComCallable {
  private static readonly void** _vtable = CreateVtable();

  private readonly IWindowPeer _window;
  private readonly nint _hwnd;
  private Win32DroppedData? _dropped;

  /// <summary>The drop description last written onto the hover's data object; <see cref="DropImageType.Invalid"/> while the drag image helper is not involved.</summary>
  /// <summary>The <c>DROPEFFECT</c> the last enter or move answered, which the drag image helper's drop gets.</summary>
  private uint _effect;

  private (DropImageType Type, string Message, string Insert) _described = (DropImageType.Invalid, string.Empty, string.Empty);

  private Win32DropTarget(IWindowPeer window, nint hwnd) => (_window, _hwnd) = (window, hwnd);

  /// <summary>A new drop target for <paramref name="window"/> (on <paramref name="hwnd"/>) with one reference, owned by the caller.</summary>
  internal static nint Create(IWindowPeer window, nint hwnd = 0) => Win32ComObject.Create(_vtable, new Win32DropTarget(window, hwnd));

  /// <summary>
  /// Registers a drop target for <paramref name="window"/> on <paramref name="hwnd"/>; answers whether
  /// OLE took it. OLE keeps the only reference until the window revokes it.
  /// </summary>
  internal static bool Register(nint hwnd, IWindowPeer window) {
    if (hwnd == 0 || !Win32Ole.EnsureInitialized())
      return false;

    var target = Create(window, hwnd);
    try {
      return NativeMethods.RegisterDragDrop(hwnd, target) >= 0;
    } finally {
      NativeMethods.Release(target);
    }
  }

  /// <inheritdoc/>
  public bool Supports(in Guid iid) => iid == NativeMethods.IID_IDropTarget;

  private static void** CreateVtable() {
    var vtable = Win32ComObject.CreateVtable(7);
    vtable[3] = (delegate* unmanaged[Stdcall]<nint, nint, uint, NativeMethods.POINT, uint*, int>)DragEnterPointer;
    vtable[4] = (delegate* unmanaged[Stdcall]<nint, uint, NativeMethods.POINT, uint*, int>)DragOverPointer;
    vtable[5] = (delegate* unmanaged[Stdcall]<nint, int>)DragLeavePointer;
    vtable[6] = (delegate* unmanaged[Stdcall]<nint, nint, uint, NativeMethods.POINT, uint*, int>)DropPointer;
    return vtable;
  }

  /// <summary><c>IDropTarget::DragEnter</c>: translates the data object and asks the target under the pointer.</summary>
  [UnmanagedCallersOnly]
  private static int DragEnter(nint self, nint dataObject, uint keyState, NativeMethods.POINT point, uint* effect) {
    if (effect == null)
      return NativeMethods.E_INVALIDARG;

    var allowed = Win32FileDragSource.ToEffects(*effect);
    *effect = 0;
    try {
      if (Win32ComObject.Target<Win32DropTarget>(self) is not { } target)
        return NativeMethods.E_UNEXPECTED;

      target.Forget();
      target._dropped = Win32DroppedData.Read(dataObject);
      if (target._dropped is { } dropped) {
        *effect = Win32FileDragSource.ToDropEffect(
            ExternalDropBridge.DragEnter(target._window, dropped.Payload, allowed, new Point(point.x, point.y), (int)keyState));
        target.Describe(point, *effect);
      }

      return NativeMethods.S_OK;
    } catch {
      // An exception must not unwind into OLE's frames.
      return NativeMethods.E_UNEXPECTED;
    }
  }

  /// <summary><c>IDropTarget::DragOver</c>: the enter/over/leave sequence for the target under the pointer.</summary>
  [UnmanagedCallersOnly]
  private static int DragOver(nint self, uint keyState, NativeMethods.POINT point, uint* effect) {
    if (effect == null)
      return NativeMethods.E_INVALIDARG;

    var allowed = Win32FileDragSource.ToEffects(*effect);
    *effect = 0;
    try {
      if (Win32ComObject.Target<Win32DropTarget>(self) is { _dropped: not null } target) {
        *effect = Win32FileDragSource.ToDropEffect(ExternalDropBridge.DragOver(target._window, allowed, new Point(point.x, point.y), (int)keyState));
        target.Describe(point, *effect);
      }

      return NativeMethods.S_OK;
    } catch {
      return NativeMethods.E_UNEXPECTED;
    }
  }

  /// <summary><c>IDropTarget::DragLeave</c>: the target is left and the translation let go of.</summary>
  [UnmanagedCallersOnly]
  private static int DragLeave(nint self) {
    try {
      if (Win32ComObject.Target<Win32DropTarget>(self) is { } target) {
        if (target._dropped is not null) {
          target.Undescribe(drop: false, default, 0);
          ExternalDropBridge.DragLeave(target._window);
        }

        target.Forget();
      }

      return NativeMethods.S_OK;
    } catch {
      return NativeMethods.E_UNEXPECTED;
    }
  }

  /// <summary><c>IDropTarget::Drop</c>: delivers the drop, then lets go of the translation.</summary>
  [UnmanagedCallersOnly]
  private static int Drop(nint self, nint dataObject, uint keyState, NativeMethods.POINT point, uint* effect) {
    if (effect == null)
      return NativeMethods.E_INVALIDARG;

    var allowed = Win32FileDragSource.ToEffects(*effect);
    *effect = 0;
    try {
      if (Win32ComObject.Target<Win32DropTarget>(self) is not { } target)
        return NativeMethods.E_UNEXPECTED;

      try {
        // OLE always enters before it drops; a drop out of nowhere is translated here.
        if (target._dropped is null && Win32DroppedData.Read(dataObject) is { } late) {
          target._dropped = late;
          ExternalDropBridge.DragEnter(target._window, late.Payload, allowed, new Point(point.x, point.y), (int)keyState);
        }

        if (target._dropped is not null) {
          // As Windows Forms does: the drag image ends with the last effect before the handler runs.
          target.Undescribe(drop: true, point, target._effect);
          *effect = Win32FileDragSource.ToDropEffect(ExternalDropBridge.Drop(target._window, allowed, new Point(point.x, point.y), (int)keyState));
        }
      } finally {
        target.Forget();
      }

      return NativeMethods.S_OK;
    } catch {
      return NativeMethods.E_UNEXPECTED;
    }
  }

  /// <summary>
  /// After an enter or a move: writes the drop description a target set onto the data object when it changed, and
  /// has the shell's drag image helper enter or follow the pointer; a target that no longer describes the drop (the
  /// pointer moved to another one) takes the description off and the drag image helper leaves.
  /// </summary>
  private void Describe(NativeMethods.POINT point, uint effect) {
    _effect = effect;
    var type = ExternalDropBridge.GetDropDescription(_window, out var message, out var insert);
    if (type == DropImageType.Invalid) {
      this.Undescribe(drop: false, point, effect);
      return;
    }

    if (_dropped is not { DataObject: not 0 and var dataObject })
      return;

    var entering = _described.Type == DropImageType.Invalid;
    if (_described != (type, message, insert)) {
      _described = (type, message, insert);
      Win32DropDescription.Set(dataObject, type, message, insert);
    }

    if (entering)
      Win32DropDescription.Enter(_hwnd, dataObject, point, effect);
    else
      Win32DropDescription.Over(point, effect);
  }

  /// <summary>Takes a written drop description off the data object and ends the drag image helper, by a drop or a leave.</summary>
  private void Undescribe(bool drop, NativeMethods.POINT point, uint effect) {
    if (_described.Type == DropImageType.Invalid)
      return;

    _described = (DropImageType.Invalid, string.Empty, string.Empty);
    if (_dropped is not { DataObject: not 0 and var dataObject })
      return;

    Win32DropDescription.Clear(dataObject);
    if (drop)
      Win32DropDescription.Drop(dataObject, point, effect);
    else
      Win32DropDescription.Leave();
  }

  /// <summary>Lets go of the translated data object, ending the virtual files' access to it.</summary>
  private void Forget() {
    var dropped = _dropped;
    _dropped = null;
    dropped?.Release();
  }
}
