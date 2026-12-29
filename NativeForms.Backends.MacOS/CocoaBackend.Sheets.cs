using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// Dialogs attached to the window that owns them (#746): the alert, the file panels and the print panels as sheets, the
/// shared colour and font panels as child windows.
/// </summary>
/// <remarks>
/// <para>
/// A sheet answers later, through a completion block or a delegate, where <c>ShowDialog</c> has to block. The wait is a
/// modal session on the owner's window, pumped as <see cref="RunModal(CocoaWindowPeer)"/> pumps a form's: the sheet
/// gets its events, the application's other windows get none, and timers and posted work go on.
/// </para>
/// <para>
/// Block and delegate carry a number instead of managed state, and leave the answer under that number in a static map.
/// </para>
/// </remarks>
public sealed unsafe partial class CocoaBackend {
  /// <summary>The C block literal layout (<c>Block_literal_1</c>) followed by one captured number.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct SheetBlock {
    public nint Isa;
    public int Flags;
    public int Reserved;
    public nint Invoke;
    public nint Descriptor;
    public long Captured;
  }

  /// <summary>The C block descriptor (<c>Block_descriptor_1</c>): reserved, and the literal's size.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private struct SheetBlockDescriptor {
    public nuint Reserved;
    public nuint Size;
  }

  /// <summary>The sheets on screen by number: null while one is up, its response once it answered.</summary>
  private static readonly ConcurrentDictionary<long, nint?> _sheets = new();

  private static long _lastSheet;
  private static nint _sheetBlockClass;
  private static SheetBlockDescriptor* _sheetBlockDescriptor;
  private static nint _sheetDelegate;

  /// <summary>
  /// The window a dialog of <paramref name="owner"/> attaches to, or 0 to show it application-modal: without an owner,
  /// and for one that is not on screen, whose sheet nobody could answer.
  /// </summary>
  internal static nint SheetParent(IWindowPeer? owner)
      => owner is CocoaWindowPeer { IsClosed: false, Handle: var window and not 0 } && CocoaRuntime.SendBool(window, CocoaRuntime.sel_registerName("isVisible"))
          ? Innermost(window, static w => CocoaRuntime.SendPointer(w, CocoaRuntime.sel_registerName("attachedSheet")))
          : 0;

  /// <summary>
  /// The last sheet in the chain hanging off <paramref name="window"/>, or the window itself. AppKit queues a second
  /// sheet on one window until the first is gone, so a dialog shown from inside a sheet has to hang off that sheet.
  /// </summary>
  internal static nint Innermost(nint window, Func<nint, nint> sheetOf) {
    while (sheetOf(window) is var sheet and not 0)
      window = sheet;

    return window;
  }

  /// <summary>
  /// Shows <paramref name="dialog"/>, an <c>NSAlert</c> or <c>NSSavePanel</c>, as a sheet and blocks until it answers;
  /// null when it could not become one.
  /// </summary>
  private nint? RunSheet(nint dialog, nint parent) {
    if (parent == 0 || !EnsureSheetBlock())
      return null;

    return this.RunSheet(parent, id => {
      // A stack block: AppKit copies it before the call returns, and the copy carries the number along.
      var block = new SheetBlock {
        Isa = _sheetBlockClass,
        Invoke = (nint)(delegate* unmanaged<nint, nint, void>)&SheetCompleted,
        Descriptor = (nint)_sheetBlockDescriptor,
        Captured = id,
      };
      CocoaRuntime.SendVoid(dialog, CocoaRuntime.sel_registerName("beginSheetModalForWindow:completionHandler:"), parent, (nint)(&block));
    });
  }

  /// <summary>
  /// Shows <paramref name="panel"/>, an <c>NSPrintPanel</c> or <c>NSPageLayout</c>, over <paramref name="printInfo"/> as a
  /// sheet and blocks until it answers; null when it could not become one.
  /// </summary>
  internal nint? RunPrintSheet(nint panel, nint printInfo, nint parent) {
    if (parent == 0 || EnsureSheetDelegate() is not (var receiver and not 0))
      return null;

    return this.RunSheet(parent, id => SendSheet(
        panel,
        CocoaRuntime.sel_registerName("beginSheetWithPrintInfo:modalForWindow:delegate:didEndSelector:contextInfo:"),
        printInfo,
        parent,
        receiver,
        SheetEndedSelector,
        (nint)id));
  }

  /// <summary>Begins a sheet under a new number and waits for the answer left there.</summary>
  /// <remarks>
  /// A sheet still up when the wait is over has lost its owner or the application is quitting: it is taken down and
  /// answers 0, which is Cancel for a panel and no button at all for an alert. One that answered is ordered out here
  /// rather than when AppKit gets to it, so the next dialog of the same owner finds the window free.
  /// </remarks>
  private nint RunSheet(nint parent, Action<long> begin) {
    var id = Interlocked.Increment(ref _lastSheet);
    _sheets[id] = null;
    using var kept = CocoaLifetime.Keep(parent); // a handler may dispose the owner meanwhile
    try {
      begin(id);
      this.RunSession(parent, () => _sheets[id] is not null);
      if (CocoaRuntime.SendPointer(parent, CocoaRuntime.sel_registerName("attachedSheet")) is var sheet and not 0) {
        if (_sheets[id] is null)
          CocoaRuntime.SendVoid(parent, CocoaRuntime.sel_registerName("endSheet:returnCode:"), sheet, 0);

        CocoaRuntime.SendVoid(sheet, CocoaRuntime.sel_registerName("orderOut:"), 0);
      }

      return _sheets[id] ?? 0;
    } finally {
      _sheets.TryRemove(id, out _);
    }
  }

  /// <summary>Records an answer, unless nobody waits for it any more.</summary>
  private static void Answer(long id, nint response) => _sheets.TryUpdate(id, response, null);

  /// <summary>The completion block's body, <c>void (^)(NSModalResponse)</c>, on the main thread.</summary>
  [UnmanagedCallersOnly]
  private static void SheetCompleted(nint block, nint response) {
    try {
      Answer(((SheetBlock*)block)->Captured, response);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>The print panels' <c>didEndSelector</c>; the number travels as the context.</summary>
  [UnmanagedCallersOnly]
  private static void SheetEnded(nint self, nint selector, nint panel, nint response, nint context) {
    try {
      Answer(context, (int)response); // declared int by the older headers, so only the low half is certain
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  private static nint SheetEndedSelector => CocoaRuntime.sel_registerName("nativeFormsSheetDidEnd:returnCode:contextInfo:");

  private static bool EnsureSheetBlock() {
    if (_sheetBlockDescriptor != null)
      return true;

    if (!NativeLibrary.TryLoad("/usr/lib/libSystem.B.dylib", out var system) || !NativeLibrary.TryGetExport(system, "_NSConcreteStackBlock", out _sheetBlockClass))
      return false;

    var descriptor = (SheetBlockDescriptor*)NativeMemory.AllocZeroed((nuint)sizeof(SheetBlockDescriptor));
    descriptor->Size = (nuint)sizeof(SheetBlock);
    _sheetBlockDescriptor = descriptor;
    return true;
  }

  /// <summary>The one object every print sheet reports to, built on first use and kept, or 0.</summary>
  private static nint EnsureSheetDelegate() {
    if (_sheetDelegate != 0 || !CocoaRuntime.Available || CocoaRuntime.objc_getClass("NSObject") is not (var superclass and not 0))
      return _sheetDelegate;

    var created = CocoaRuntime.objc_allocateClassPair(superclass, "NativeFormsSheetDelegate", 0);
    if (created == 0)
      return 0;

    // "v@:@q^v": returns void, takes self, _cmd, the panel, the return code and the context.
    CocoaRuntime.class_addMethod(created, SheetEndedSelector, (nint)(delegate* unmanaged<nint, nint, nint, nint, nint, void>)&SheetEnded, "v@:@q^v");
    CocoaRuntime.objc_registerClassPair(created);
    return _sheetDelegate = CocoaRuntime.SendPointer(CocoaRuntime.SendPointer(created, CocoaRuntime.sel_registerName("alloc")), CocoaRuntime.sel_registerName("init"));
  }

  /// <summary>
  /// Keeps a shared panel above its owner while it is up, moving with it: <c>NSColorPanel</c> and <c>NSFontPanel</c> have
  /// no answer to end a sheet with, so AppKit gives them no sheet.
  /// </summary>
  private static void AttachPanel(nint panel, nint parent) {
    const nint NSWindowAbove = 1;
    if (parent != 0 && parent != panel)
      CocoaRuntime.SendVoid(parent, CocoaRuntime.sel_registerName("addChildWindow:ordered:"), panel, NSWindowAbove);
  }

  /// <summary>Takes the panel off its owner again; ordering it out may have done so already.</summary>
  private static void DetachPanel(nint panel) {
    if (CocoaRuntime.SendPointer(panel, CocoaRuntime.sel_registerName("parentWindow")) is var parent and not 0)
      CocoaRuntime.SendVoid(parent, CocoaRuntime.sel_registerName("removeChildWindow:"), panel);
  }

  [LibraryImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
  private static partial void SendSheet(nint receiver, nint selector, nint printInfo, nint window, nint receiverOfEnd, nint didEnd, nint context);
}
