using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// Publishes the children of an owner-drawn control's <see cref="AccessibleObject"/> — a grid's rows and
/// cells, a tree's nodes, a list's items — as ATK objects under the canvas widget's own, which GTK's
/// AT-SPI bridge carries to Orca.
/// </summary>
/// <remarks>
/// <para>
/// Two GTypes are registered at run time, with <c>[UnmanagedCallersOnly]</c> function pointers written
/// into their class structures as vfuncs: the canvas widget's (a <c>GtkFixed</c> subclass whose class
/// names our accessible type) and that accessible (a <c>GtkContainerAccessible</c> subclass adding the
/// control's element children after the native child widgets and its states to the widget's own). A
/// third, an <c>AtkObject</c> subclass implementing <c>AtkComponent</c> and <c>AtkAction</c>, stands for
/// each element. The class and interface offsets are LP64 GLib/ATK ABI.
/// </para>
/// <para>
/// Nothing is allocated until a client asks: the widget's accessible itself is made by GTK on the first
/// request, and an element's ATK object when the canvas's accessible is asked for that child. The objects
/// are kept (so a client sees the same one every time) until the control's items change or its peer goes.
/// </para>
/// <para>
/// The child widgets are GTK's to report, in the order it stacks them. Only a container with
/// <see cref="ContainerChildOrder.WindowsForms"/> reports them in the order of its <see cref="Control.Controls"/>.
/// </para>
/// </remarks>
internal static unsafe partial class GtkAccessibility {
  // AtkObjectClass vfunc offsets (after GObjectClass, 136 bytes).
  private const int GetNameSlot = 136;
  private const int GetDescriptionSlot = 144;
  private const int GetNChildrenSlot = 160;
  private const int RefChildSlot = 168;
  private const int GetIndexInParentSlot = 176;
  private const int GetRoleSlot = 192;
  private const int RefStateSetSlot = 216;
  private const int InitializeSlot = 272;

  // AtkComponentIface and AtkActionIface vfunc offsets (after GTypeInterface, 16 bytes).
  private const int ComponentRefAtPointSlot = 32;
  private const int ComponentGetExtentsSlot = 40;
  private const int ComponentGrabFocusSlot = 64;
  private const int ActionDoActionSlot = 16;
  private const int ActionGetNActionsSlot = 24;
  private const int ActionGetNameSlot = 40;

  // AtkStateType values.
  private const int StateChecked = 4;
  private const int StateEnabled = 7;
  private const int StateExpandable = 8;
  private const int StateExpanded = 9;
  private const int StateFocusable = 10;
  private const int StateFocused = 11;
  private const int StateMultiSelectable = 16;
  private const int StateSelectable = 20;
  private const int StateSelected = 21;
  private const int StateSensitive = 22;
  private const int StateShowing = 23;
  private const int StateVisible = 28;
  private const int StateIndeterminate = 30;
  private const int StateReadOnly = 42;
  private const int StateCollapsed = 43;
  private const int StateBusy = 3;
  private const int StatePressed = 18;
  private const int StateResizable = 19;
  private const int StateDefault = 36;
  private const int StateAnimated = 37;
  private const int StateVisited = 38;
  private const int StateHasPopup = 40;

  private static nuint _canvasType;
  private static nuint _canvasAccessibleType;
  private static nuint _elementType;

  private static delegate* unmanaged[Cdecl]<nint, int> _parentNChildren;
  private static delegate* unmanaged[Cdecl]<nint, int, nint> _parentRefChild;
  private static delegate* unmanaged[Cdecl]<nint, nint> _parentRefStateSet;
  private static delegate* unmanaged[Cdecl]<nint, nint> _parentGetDescription;

  /// <summary>Canvas widget → the control it realizes.</summary>
  private static readonly Dictionary<nint, Control> _owners = [];

  /// <summary>Element ATK object → the element it stands for.</summary>
  private static readonly Dictionary<nint, AccessibleObject> _elements = [];

  /// <summary>Strings handed to ATK as <c>const gchar*</c>, kept until the next answer replaces them.</summary>
  private static readonly Dictionary<(nint, int), nint> _strings = [];

  /// <summary>The <see cref="_strings"/> slot of a canvas's help, keyed by its widget.</summary>
  private const int HelpSlot = 3;

  /// <summary>The ATK object of an element, as <see cref="AccessibleObject.PlatformData"/> holds it.</summary>
  private sealed class Element(nint handle) {
    public nint Handle { get; } = handle;
  }

  /// <summary>Creates a canvas widget: a <c>GtkFixed</c> whose accessible publishes the control's elements.</summary>
  public static nint CreateCanvasWidget() {
    EnsureTypes();
    return NativeMethods.g_object_new_with_properties(_canvasType, 0, 0, 0);
  }

  /// <summary>Remembers which control a canvas widget realizes; costs one dictionary entry.</summary>
  public static void Attach(nint widget, Control owner) {
    if (widget != 0)
      _owners[widget] = owner;
  }

  /// <summary>Forgets a canvas widget and releases its control's element objects.</summary>
  public static void Detach(nint widget, Control? owner) {
    _owners.Remove(widget);
    FreeStrings(widget);
    if (owner is not null)
      ReleaseElements(owner);
  }

  /// <summary>Raises a change of one of a control's elements to ATK.</summary>
  public static void Notify(nint widget, AccessibleEvent kind, AccessibleObject element) {
    if (widget == 0 || !_owners.TryGetValue(widget, out var owner))
      return;

    var root = owner.AccessibilityObject;
    var isRoot = ReferenceEquals(element, root);
    var canvas = NativeMethods.gtk_widget_get_accessible(widget);
    if (canvas == 0)
      return;

    if (kind == AccessibleEvent.Reorder) {
      ReleaseElements(owner);
      return;
    }

    // An element no client has asked for yet has no ATK object, and nobody to tell.
    var target = isRoot ? canvas : element.PlatformData is Element made ? made.Handle : 0;
    if (target == 0)
      return;

    var state = element.State;
    switch (kind) {
      case AccessibleEvent.Focus:
        if (!isRoot)
          EmitPointerSignal(canvas, "active-descendant-changed", target);

        NativeMethods.atk_object_notify_state_change(target, StateFocused, 1);
        break;
      case AccessibleEvent.Selection or AccessibleEvent.SelectionAdd or AccessibleEvent.SelectionRemove:
        NativeMethods.atk_object_notify_state_change(target, StateSelected, (state & AccessibleStates.Selected) != 0 ? 1 : 0);
        break;
      case AccessibleEvent.SelectionWithin:
        EmitSignal(target, "selection-changed");
        break;
      case AccessibleEvent.Show or AccessibleEvent.Hide:
        NativeMethods.atk_object_notify_state_change(target, StateVisible, kind == AccessibleEvent.Show ? 1 : 0);
        NativeMethods.atk_object_notify_state_change(target, StateShowing, kind == AccessibleEvent.Show && (state & AccessibleStates.Offscreen) == 0 ? 1 : 0);
        break;
      case AccessibleEvent.DescriptionChange when !isRoot:
        NativeMethods.g_object_notify(target, "accessible-description");
        break;
      case AccessibleEvent.ParentChange when !isRoot:
        NativeMethods.g_object_notify(target, "accessible-parent");
        break;
      case AccessibleEvent.StateChange:
        NativeMethods.atk_object_notify_state_change(target, StateChecked, (state & AccessibleStates.Checked) != 0 ? 1 : 0);
        NativeMethods.atk_object_notify_state_change(target, StateIndeterminate, (state & AccessibleStates.Mixed) != 0 ? 1 : 0);
        if ((state & (AccessibleStates.Expanded | AccessibleStates.Collapsed)) != 0)
          NativeMethods.atk_object_notify_state_change(target, StateExpanded, (state & AccessibleStates.Expanded) != 0 ? 1 : 0);

        break;
      case AccessibleEvent.NameChange when !isRoot:
        NativeMethods.g_object_notify(target, "accessible-name");
        break;
      case AccessibleEvent.ValueChange:
        NativeMethods.g_object_notify(target, "accessible-value");
        break;
    }
  }

  /// <summary>The ATK object of an element, made (and kept) on first use; 0 when it has no owner on a canvas.</summary>
  private static nint ElementOf(AccessibleObject element) {
    if (element.PlatformData is Element made)
      return made.Handle;

    var parent = element.Parent;
    if (parent is null || element.Owner?.Peer is not GtkControlPeer peer || peer.WidgetHandle == 0)
      return 0;

    var parentAtk = parent.IsControlRoot
        ? NativeMethods.gtk_widget_get_accessible(peer.WidgetHandle)
        : ElementOf(parent);
    if (parentAtk == 0)
      return 0;

    var handle = NativeMethods.g_object_new_with_properties(_elementType, 0, 0, 0);
    if (handle == 0)
      return 0;

    NativeMethods.atk_object_set_parent(handle, parentAtk);
    element.PlatformData = new Element(handle);
    _elements[handle] = element;
    return handle;
  }

  private static void ReleaseElements(Control owner) {
    List<nint>? released = null;
    foreach (var (handle, element) in _elements)
      if (ReferenceEquals(element.Owner, owner))
        (released ??= []).Add(handle);

    if (released is null)
      return;

    foreach (var handle in released) {
      _elements.Remove(handle, out var element);
      element!.PlatformData = null;
      FreeStrings(handle);
      NativeMethods.g_object_unref(handle);
    }
  }

  // --- Types ----------------------------------------------------------------------------------

  private static void EnsureTypes() {
    if (_canvasType != 0)
      return;

    // The accessible first: the canvas class names it when its class is initialised.
    _canvasAccessibleType = Register(NativeMethods.gtk_container_accessible_get_type(), "NativeFormsCanvasAccessible",
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&CanvasAccessibleClassInit);
    var hit = new NativeMethods.GInterfaceInfo { InterfaceInit = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&CanvasComponentInit };
    NativeMethods.g_type_add_interface_static(_canvasAccessibleType, NativeMethods.atk_component_get_type(), &hit);
    _canvasType = Register(NativeMethods.gtk_fixed_get_type(), "NativeFormsCanvas",
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&CanvasClassInit);
    _elementType = Register(NativeMethods.atk_object_get_type(), "NativeFormsAccessibleElement",
        (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&ElementClassInit);

    var component = new NativeMethods.GInterfaceInfo { InterfaceInit = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&ComponentInit };
    NativeMethods.g_type_add_interface_static(_elementType, NativeMethods.atk_component_get_type(), &component);
    var action = new NativeMethods.GInterfaceInfo { InterfaceInit = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&ActionInit };
    NativeMethods.g_type_add_interface_static(_elementType, NativeMethods.atk_action_get_type(), &action);
  }

  private static nuint Register(nuint parent, string name, nint classInit) {
    NativeMethods.GTypeQuery query;
    NativeMethods.g_type_query(parent, &query);
    var info = new NativeMethods.GTypeInfo {
      ClassSize = (ushort)query.ClassSize,
      ClassInit = classInit,
      InstanceSize = (ushort)query.InstanceSize,
    };
    return NativeMethods.g_type_register_static(parent, name, &info, 0);
  }

  private static void Write(nint klass, int offset, nint function) => *(nint*)(klass + offset) = function;

  private static nint Read(nint klass, int offset) => *(nint*)(klass + offset);

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void CanvasClassInit(nint klass, nint data) {
    try {
      NativeMethods.gtk_widget_class_set_accessible_type(klass, _canvasAccessibleType);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void CanvasAccessibleClassInit(nint klass, nint data) {
    try {
      // The class starts as a copy of its parent's, so the parent's vfuncs are still in place to chain to.
      _parentNChildren = (delegate* unmanaged[Cdecl]<nint, int>)Read(klass, GetNChildrenSlot);
      _parentRefChild = (delegate* unmanaged[Cdecl]<nint, int, nint>)Read(klass, RefChildSlot);
      _parentRefStateSet = (delegate* unmanaged[Cdecl]<nint, nint>)Read(klass, RefStateSetSlot);
      _parentGetDescription = (delegate* unmanaged[Cdecl]<nint, nint>)Read(klass, GetDescriptionSlot);
      Write(klass, GetNChildrenSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int>)&CanvasNChildren);
      Write(klass, RefChildSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int, nint>)&CanvasRefChild);
      Write(klass, RefStateSetSlot, (nint)(delegate* unmanaged[Cdecl]<nint, nint>)&CanvasRefStateSet);
      Write(klass, GetDescriptionSlot, (nint)(delegate* unmanaged[Cdecl]<nint, nint>)&CanvasDescription);
      OverrideChildOrder(klass);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void ElementClassInit(nint klass, nint data) {
    try {
      Write(klass, GetNameSlot, (nint)(delegate* unmanaged[Cdecl]<nint, nint>)&ElementName);
      Write(klass, GetDescriptionSlot, (nint)(delegate* unmanaged[Cdecl]<nint, nint>)&ElementDescription);
      Write(klass, GetNChildrenSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int>)&ElementNChildren);
      Write(klass, RefChildSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int, nint>)&ElementRefChild);
      Write(klass, GetIndexInParentSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int>)&ElementIndexInParent);
      Write(klass, GetRoleSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int>)&ElementRole);
      Write(klass, RefStateSetSlot, (nint)(delegate* unmanaged[Cdecl]<nint, nint>)&ElementRefStateSet);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void ComponentInit(nint iface, nint data) {
    try {
      Write(iface, ComponentGetExtentsSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int*, int*, int*, int*, int, void>)&ElementExtents);
      Write(iface, ComponentGrabFocusSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int>)&ElementGrabFocus);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void ActionInit(nint iface, nint data) {
    try {
      Write(iface, ActionDoActionSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int, int>)&ElementDoAction);
      Write(iface, ActionGetNActionsSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int>)&ElementNActions);
      Write(iface, ActionGetNameSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int, nint>)&ElementActionName);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  // --- The canvas's accessible ----------------------------------------------------------------

  private static AccessibleObject? RootOf(nint canvasAccessible) {
    var widget = NativeMethods.gtk_accessible_get_widget(canvasAccessible);
    return widget != 0 && _owners.TryGetValue(widget, out var owner) ? owner.AccessibilityObject : null;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int CanvasNChildren(nint accessible) {
    try {
      var widgets = _parentNChildren(accessible);
      try {
        return widgets + (RootOf(accessible)?.GetChildCount() ?? 0);
      } catch {
        return widgets;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint CanvasRefChild(nint accessible, int index) {
    try {
      var widgets = _parentNChildren(accessible);
      if (index < widgets)
        return Ordered(accessible, out var widget, out var owner)
            ? RefOrderedChild(widget, owner, index)
            : _parentRefChild(accessible, index);

      try {
        return RootOf(accessible)?.GetChild(index - widgets) is { } child && ElementOf(child) is var handle && handle != 0
            ? NativeMethods.g_object_ref(handle)
            : 0;
      } catch {
        return 0;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint CanvasRefStateSet(nint accessible) {
    try {
      var set = _parentRefStateSet(accessible);
      try {
        if (set != 0 && RootOf(accessible) is { } root)
          AddStates(set, root.State, element: false);
      } catch {
        // The widget's own states stand.
      }

      return set;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  /// <summary>
  /// The canvas's description: the one the control set (<see cref="Control.AccessibleDescription"/>), else
  /// its help (<see cref="Control.QueryAccessibilityHelp"/>) — ATK has no help text of its own, and Orca
  /// reads the description where UI Automation reads the help.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint CanvasDescription(nint accessible) {
    try {
      var own = _parentGetDescription is null ? 0 : _parentGetDescription(accessible);
      if (own != 0 && Marshal.ReadByte(own) != 0)
        return own;

      var widget = NativeMethods.gtk_accessible_get_widget(accessible);
      if (widget == 0)
        return own;

      string? help;
      try {
        help = RootOf(accessible)?.Help;
      } catch {
        help = null;
      }

      return string.IsNullOrEmpty(help) ? own : KeepString(widget, HelpSlot, help);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  // --- The elements ---------------------------------------------------------------------------

  private static AccessibleObject? ElementFor(nint handle) => _elements.GetValueOrDefault(handle);

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint ElementName(nint handle) {
    try {
      return KeepString(handle, 0, Guard(handle, static e => e.Name));
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint ElementDescription(nint handle) {
    try {
      return KeepString(handle, 1, Guard(handle, static e => string.IsNullOrEmpty(e.Description) ? e.Help : e.Description));
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int ElementNChildren(nint handle) {
    try {
      return Guard(handle, static e => e.GetChildCount());
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint ElementRefChild(nint handle, int index) {
    try {
      var child = Guard(handle, e => e.GetChild(index));
      var made = child is null ? 0 : ElementOf(child);
      return made == 0 ? 0 : NativeMethods.g_object_ref(made);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int ElementIndexInParent(nint handle) {
    try {
      var element = ElementFor(handle);
      if (element is null)
        return -1;

      try {
        var index = element.IndexInParent;

        // Under the canvas, the element children follow the native child widgets.
        if (index >= 0 && element.Parent is { IsControlRoot: true } && element.Owner?.Peer is GtkControlPeer peer)
          index += _parentNChildren(NativeMethods.gtk_widget_get_accessible(peer.WidgetHandle));

        return index;
      } catch {
        return -1;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return -1;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int ElementRole(nint handle) {
    try {
      return Guard(handle, static e => GtkControlPeer.AtkRoleOf(e.Role));
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint ElementRefStateSet(nint handle) {
    try {
      var set = NativeMethods.atk_state_set_new();
      if (ElementFor(handle) is { } element)
        try {
          AddStates(set, element.State, element: true);
        } catch {
          // An element whose control is gone reports no states.
        }

      return set;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void ElementExtents(nint handle, int* x, int* y, int* width, int* height, int coordinates) {
    try {
      *x = *y = *width = *height = 0;
      if (ElementFor(handle) is not { } element || element.Owner?.Peer is not GtkControlPeer peer)
        return;

      try {
        // The element's bounds are on screen already (as Windows Forms has them); ATK may want them relative.
        var bounds = element.Bounds;
        if (bounds.IsEmpty)
          return;

        var (left, top) = (0, 0);
        switch (coordinates) {
          case 1: { // ATK_XY_WINDOW: relative to the toplevel's window
              var toplevel = NativeMethods.gtk_widget_get_window(NativeMethods.gtk_widget_get_toplevel(peer.WidgetHandle));
              if (toplevel != 0) {
                NativeMethods.gdk_window_get_origin(toplevel, out var windowLeft, out var windowTop);
                (left, top) = (-windowLeft, -windowTop);
              }

              break;
            }
          case 2: { // ATK_XY_PARENT: relative to the parent element, or to the canvas under the control's own
              if (element.Parent is { IsControlRoot: false } inner) {
                var parent = inner.Bounds;
                (left, top) = (-parent.X, -parent.Y);
              } else {
                var canvas = peer.PointToScreen(System.Drawing.Point.Empty);
                (left, top) = (-canvas.X, -canvas.Y);
              }

              break;
            }
        }

        *x = left + bounds.X;
        *y = top + bounds.Y;
        *width = bounds.Width;
        *height = bounds.Height;
      } catch {
        *x = *y = *width = *height = 0;
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int ElementGrabFocus(nint handle) {
    try {
      return Guard(handle, static e => {
        e.Focus();
        return 1;
      });
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int ElementNActions(nint handle) {
    try {
      return Guard(handle, static e => e.DefaultAction is null ? 0 : 1);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int ElementDoAction(nint handle, int index) {
    try {
      return index != 0 ? 0 : Guard(handle, static e => {
        if (e.DefaultAction is null)
          return 0;

        e.DoDefaultAction();
        return 1;
      });
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint ElementActionName(nint handle, int index) {
    try {
      return index != 0 ? 0 : KeepString(handle, 2, Guard(handle, static e => e.DefaultAction));
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  /// <summary>Runs a query against an element, answering the default when it is gone or throws.</summary>
  private static T? Guard<T>(nint handle, Func<AccessibleObject, T> query) {
    if (ElementFor(handle) is not { } element)
      return default;

    try {
      return query(element);
    } catch {
      return default;
    }
  }

  /// <summary>
  /// Hands ATK a <c>const gchar*</c> it does not free: the UTF-8 copy is kept per element and slot until
  /// the next answer for that slot replaces it, or the element goes.
  /// </summary>
  private static nint KeepString(nint handle, int slot, string? text) {
    if (_strings.Remove((handle, slot), out var previous))
      Marshal.FreeCoTaskMem(previous);

    if (text is null)
      return 0;

    var copy = Marshal.StringToCoTaskMemUTF8(text);
    _strings[(handle, slot)] = copy;
    return copy;
  }

  private static void FreeStrings(nint handle) {
    for (var slot = 0; slot <= HelpSlot; ++slot)
      if (_strings.Remove((handle, slot), out var text))
        Marshal.FreeCoTaskMem(text);
  }

  /// <summary>Adds the ATK states matching <paramref name="state"/>; an element also gets the baseline a widget has.</summary>
  internal static void AddStates(nint set, AccessibleStates state, bool element) {
    if (element) {
      if ((state & AccessibleStates.Unavailable) == 0) {
        NativeMethods.atk_state_set_add_state(set, StateEnabled);
        NativeMethods.atk_state_set_add_state(set, StateSensitive);
      }

      if ((state & AccessibleStates.Invisible) == 0) {
        NativeMethods.atk_state_set_add_state(set, StateVisible);
        if ((state & AccessibleStates.Offscreen) == 0)
          NativeMethods.atk_state_set_add_state(set, StateShowing);
      }

      if ((state & AccessibleStates.Focusable) != 0)
        NativeMethods.atk_state_set_add_state(set, StateFocusable);

      if ((state & AccessibleStates.Focused) != 0)
        NativeMethods.atk_state_set_add_state(set, StateFocused);
    }

    if ((state & AccessibleStates.Selectable) != 0)
      NativeMethods.atk_state_set_add_state(set, StateSelectable);

    if ((state & AccessibleStates.Selected) != 0)
      NativeMethods.atk_state_set_add_state(set, StateSelected);

    if ((state & AccessibleStates.Checked) != 0)
      NativeMethods.atk_state_set_add_state(set, StateChecked);

    if ((state & AccessibleStates.Mixed) != 0)
      NativeMethods.atk_state_set_add_state(set, StateIndeterminate);

    if ((state & AccessibleStates.ReadOnly) != 0)
      NativeMethods.atk_state_set_add_state(set, StateReadOnly);

    if ((state & AccessibleStates.MultiSelectable) != 0)
      NativeMethods.atk_state_set_add_state(set, StateMultiSelectable);

    AddState(set, state, AccessibleStates.Pressed, StatePressed);
    AddState(set, state, AccessibleStates.Busy, StateBusy);
    AddState(set, state, AccessibleStates.Default, StateDefault);
    AddState(set, state, AccessibleStates.Animated, StateAnimated);
    AddState(set, state, AccessibleStates.Sizeable, StateResizable);
    AddState(set, state, AccessibleStates.Traversed, StateVisited);
    AddState(set, state, AccessibleStates.HasPopup, StateHasPopup);

    if ((state & AccessibleStates.Expanded) != 0) {
      NativeMethods.atk_state_set_add_state(set, StateExpandable);
      NativeMethods.atk_state_set_add_state(set, StateExpanded);
    } else if ((state & AccessibleStates.Collapsed) != 0) {
      NativeMethods.atk_state_set_add_state(set, StateExpandable);
      NativeMethods.atk_state_set_add_state(set, StateCollapsed);
    }
  }

  /// <summary>Adds the ATK state <paramref name="atk"/> when <paramref name="state"/> has <paramref name="flag"/>.</summary>
  private static void AddState(nint set, AccessibleStates state, AccessibleStates flag, int atk) {
    if ((state & flag) != 0)
      NativeMethods.atk_state_set_add_state(set, atk);
  }

  /// <summary>
  /// Announces <paramref name="text"/> as the new content of a live region on <paramref name="widget"/>:
  /// ATK's <c>notification</c> signal with its politeness (ATK 2.50), else <c>announcement</c> (ATK 2.46),
  /// which AT-SPI carries to Orca. An older ATK has neither, and nothing is said.
  /// </summary>
  public static void Announce(nint widget, string text, AutomationLiveSetting setting) {
    if (widget == 0 || setting == AutomationLiveSetting.Off)
      return;

    var accessible = NativeMethods.gtk_widget_get_accessible(widget);
    if (accessible == 0)
      return;

    var type = **(nuint**)accessible; // G_OBJECT_TYPE
    var politeness = setting == AutomationLiveSetting.Assertive ? 2 : 1; // ATK_LIVE_ASSERTIVE, ATK_LIVE_POLITE
    var id = NativeMethods.g_signal_lookup("notification", type);
    var withPoliteness = id != 0;
    if (!withPoliteness)
      id = NativeMethods.g_signal_lookup("announcement", type);
    if (id == 0)
      return;

    var values = stackalloc NativeMethods.GValue[3];
    values[0] = default;
    values[1] = default;
    values[2] = default;
    NativeMethods.g_value_init(ref values[0], 20 << 2); // G_TYPE_OBJECT
    NativeMethods.g_value_set_object(ref values[0], accessible);
    NativeMethods.g_value_init(ref values[1], 16 << 2); // G_TYPE_STRING
    NativeMethods.g_value_set_string(ref values[1], text);
    if (withPoliteness) {
      NativeMethods.g_value_init(ref values[2], 6 << 2); // G_TYPE_INT
      NativeMethods.g_value_set_int(ref values[2], politeness);
    }

    NativeMethods.g_signal_emitv(values, id, 0, null);
    NativeMethods.g_value_unset(ref values[0]);
    NativeMethods.g_value_unset(ref values[1]);
    if (withPoliteness)
      NativeMethods.g_value_unset(ref values[2]);
  }

  /// <summary>Emits an ATK signal without arguments, when the object's type has it (<c>selection-changed</c> needs <c>AtkSelection</c>).</summary>
  private static void EmitSignal(nint instance, string signal) {
    var type = **(nuint**)instance; // G_OBJECT_TYPE
    var id = NativeMethods.g_signal_lookup(signal, type);
    if (id == 0)
      return;

    var values = stackalloc NativeMethods.GValue[1];
    values[0] = default;
    NativeMethods.g_value_init(ref values[0], 20 << 2); // G_TYPE_OBJECT
    NativeMethods.g_value_set_object(ref values[0], instance);
    NativeMethods.g_signal_emitv(values, id, 0, null);
    NativeMethods.g_value_unset(ref values[0]);
  }

  /// <summary>Emits an ATK signal taking one pointer, through <c>g_signal_emitv</c> (no C varargs).</summary>
  private static void EmitPointerSignal(nint instance, string signal, nint argument) {
    var type = **(nuint**)instance; // G_OBJECT_TYPE: the class pointer comes first, the class starts with its GType
    var id = NativeMethods.g_signal_lookup(signal, type);
    if (id == 0)
      return;

    var values = stackalloc NativeMethods.GValue[2];
    values[0] = default;
    values[1] = default;
    NativeMethods.g_value_init(ref values[0], 20 << 2); // G_TYPE_OBJECT
    NativeMethods.g_value_set_object(ref values[0], instance);
    NativeMethods.g_value_init(ref values[1], 17 << 2); // G_TYPE_POINTER
    NativeMethods.g_value_set_pointer(ref values[1], argument);
    NativeMethods.g_signal_emitv(values, id, 0, null);
    NativeMethods.g_value_unset(ref values[0]);
    NativeMethods.g_value_unset(ref values[1]);
  }
}
