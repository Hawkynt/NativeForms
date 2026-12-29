using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The accessibility children of a container with <see cref="ContainerChildOrder.WindowsForms"/> (#1165). AppKit paints
/// and reads one list of subviews, and there the last child comes first so that the first one is on top; VoiceOver must
/// still hear them in the order of <see cref="Control.Controls"/>.
/// </summary>
/// <remarks>
/// Such a container's view changes to a subclass of its own with <c>accessibilityChildren</c>. Every other view keeps the
/// canvas class and AppKit's answer. <c>accessibilityHitTest:</c> stays AppKit's, which finds the topmost view.
/// </remarks>
internal static unsafe partial class CocoaChildOrder {
  /// <summary>The view of each such container → its control, until the view's peer goes.</summary>
  private static readonly Dictionary<nint, Control> _containers = [];

  private static nint _class;
  private static nint _canvas;
  private static delegate* unmanaged<nint, nint, nint> _inherited;

  [LibraryImport("/usr/lib/libobjc.A.dylib")]
  private static partial nint object_getClass(nint instance);

  [LibraryImport("/usr/lib/libobjc.A.dylib")]
  private static partial nint object_setClass(nint instance, nint cls);

  [LibraryImport("/System/Library/Frameworks/AppKit.framework/AppKit")]
  private static partial nint NSAccessibilityUnignoredChildren(nint children);

  /// <summary>Has the view of a container report its children in the order of the collection, if the container asks for it.</summary>
  internal static void Follow(nint view, Control? owner) {
    if (view == 0 || owner is not { FirstChildOnTop: true } || !_containers.TryAdd(view, owner))
      return;

    var current = object_getClass(view);
    if (_class == 0)
      Create(current);

    if (_class != 0 && current == _canvas)
      object_setClass(view, _class);
  }

  /// <summary>Whether a class is that of such a container's view, which is a canvas in every other respect.</summary>
  internal static bool IsOrdered(nint cls) => cls != 0 && cls == _class;

  /// <summary>Forgets a container whose peer goes; the view answers as any other from then on.</summary>
  internal static void Forget(nint view) => _containers.Remove(view);

  private static void Create(nint canvas) {
    var created = CocoaRuntime.objc_allocateClassPair(canvas, "NativeFormsOrderedCanvas", 0);
    if (created == 0)
      return;

    var selector = CocoaRuntime.sel_registerName("accessibilityChildren");
    _inherited = (delegate* unmanaged<nint, nint, nint>)CocoaRuntime.class_getMethodImplementation(canvas, selector);
    CocoaRuntime.class_addMethod(created, selector, (nint)(delegate* unmanaged<nint, nint, nint>)&Children, "@@:");
    CocoaRuntime.objc_registerClassPair(created);
    _canvas = canvas;
    _class = created;
  }

  [UnmanagedCallersOnly]
  private static nint Children(nint self, nint selector) {
    try {
      using var held = CocoaLifetime.Hold();
      return _containers.TryGetValue(self, out var owner) && owner.FirstChildOnTop ? InOrder(self, owner) : _inherited(self, selector);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>The peer's own views, such as a group box's frame, then the children's, each replaced by its elements as AppKit does.</summary>
  private static nint InOrder(nint view, Control owner) {
    var subviews = CocoaRuntime.SendPointer(view, CocoaRuntime.sel_registerName("subviews"));
    var count = (int)CocoaRuntime.SendInteger(subviews, CocoaRuntime.sel_registerName("count"));
    var rest = new List<nint>(count);
    for (var i = 0; i < count; ++i)
      if (CocoaRuntime.SendPointer(subviews, CocoaRuntime.sel_registerName("objectAtIndex:"), i) is var subview && !CocoaRuntime.SendBool(subview, CocoaRuntime.sel_registerName("isHidden")))
        rest.Add(subview);

    var shown = new HashSet<nint>(rest);
    var ordered = new List<nint>(rest.Count);
    var children = owner.Controls;
    for (var i = 0; i < children.Count; ++i)
      if (children[i].Peer?.NativeHandle is { } child and not 0 && shown.Remove(child))
        ordered.Add(child);

    var result = CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSMutableArray"), CocoaRuntime.sel_registerName("array"));
    foreach (var subview in rest)
      if (shown.Contains(subview))
        CocoaRuntime.SendVoid(result, CocoaRuntime.sel_registerName("addObject:"), subview);
    foreach (var child in ordered)
      CocoaRuntime.SendVoid(result, CocoaRuntime.sel_registerName("addObject:"), child);

    return NSAccessibilityUnignoredChildren(result);
  }
}
