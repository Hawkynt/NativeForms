using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The children a container with <see cref="ContainerChildOrder.WindowsForms"/> reports (#1165). GTK has one list for
/// painting and reading, and there the last child comes first so that the first one is on top; a screen reader must still
/// hear them in the order of <see cref="Control.Controls"/>.
/// </summary>
/// <remarks>
/// The child at an index, a child's index (GTK looks the child up through its parent) and <c>children-changed</c> all use
/// that order; the child at a point is the topmost one. A container that never asked for the order stays with GTK's functions.
/// </remarks>
internal static unsafe partial class GtkAccessibility {
  private static delegate* unmanaged[Cdecl]<nint, nint, void> _parentInitialize;
  private static delegate* unmanaged[Cdecl]<nint, nint, nint, int> _parentRemove;
  private static delegate* unmanaged[Cdecl]<nint, int, int, int, nint> _parentRefAtPoint;

  /// <summary>The <c>GtkFixed</c> of a window or a group box → its control; a canvas is in <see cref="_owners"/>.</summary>
  private static readonly Dictionary<nint, Control> _containers = [];

  /// <summary>
  /// The container widgets that have an accessible → the child widgets its clients know, in their order; null while they
  /// know GTK's.
  /// </summary>
  private static readonly Dictionary<nint, List<nint>?> _published = [];

  /// <summary>Remembers the control whose children a window's or group box's <c>GtkFixed</c> holds.</summary>
  public static void AttachContainer(nint widget, Control owner) {
    if (widget != 0)
      _containers[widget] = owner;
  }

  /// <summary>Forgets a container; call it once its widget is destroyed, as that still removes the children.</summary>
  public static void DetachContainer(nint widget) {
    _containers.Remove(widget);
    _published.Remove(widget);
  }

  private static void OverrideChildOrder(nint klass) {
    // GtkContainerAccessibleClass adds two functions to its parent's class: add_gtk, which gtk_fixed_put never calls, and remove_gtk.
    NativeMethods.GTypeQuery parent;
    NativeMethods.g_type_query(NativeMethods.g_type_parent(NativeMethods.gtk_container_accessible_get_type()), &parent);
    var remove = (int)parent.ClassSize + sizeof(nint);
    _parentInitialize = (delegate* unmanaged[Cdecl]<nint, nint, void>)Read(klass, InitializeSlot);
    _parentRemove = (delegate* unmanaged[Cdecl]<nint, nint, nint, int>)Read(klass, remove);
    Write(klass, InitializeSlot, (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&CanvasInitialize);
    Write(klass, remove, (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&CanvasRemove);
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void CanvasComponentInit(nint iface, nint data) {
    try {
      _parentRefAtPoint = (delegate* unmanaged[Cdecl]<nint, int, int, int, nint>)Read(iface, ComponentRefAtPointSlot);
      Write(iface, ComponentRefAtPointSlot, (nint)(delegate* unmanaged[Cdecl]<nint, int, int, int, nint>)&CanvasRefAtPoint);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  private static bool Ordered(nint accessible, out nint widget, out Control owner) {
    widget = NativeMethods.gtk_accessible_get_widget(accessible);
    owner = null!;
    return widget != 0 && (_owners.TryGetValue(widget, out owner!) || _containers.TryGetValue(widget, out owner!)) && owner.FirstChildOnTop;
  }

  /// <summary>The child widgets as GTK stacks them, the lowest first.</summary>
  private static List<nint> Stacked(nint container) {
    var result = new List<nint>();
    var list = NativeMethods.gtk_container_get_children(container);
    for (var node = list; node != 0; node = ((nint*)node)[1])
      result.Add(*(nint*)node);

    NativeMethods.g_list_free(list);
    return result;
  }

  /// <summary>The child widgets in the order of the collection, after those of the peer's own, such as a group box's frame.</summary>
  private static List<nint> InOrder(nint container, Control owner) {
    var stacked = Stacked(container);
    if (!owner.FirstChildOnTop)
      return stacked;

    var rest = new HashSet<nint>(stacked);
    var ordered = new List<nint>(stacked.Count);
    var children = owner.Controls;
    for (var i = 0; i < children.Count; ++i)
      if (children[i].Peer is GtkControlPeer { WidgetHandle: var child and not 0 } && rest.Remove(child))
        ordered.Add(child);

    if (rest.Count > 0)
      ordered.InsertRange(0, stacked.FindAll(rest.Contains));
    return ordered;
  }

  private static nint RefOrderedChild(nint container, Control owner, int index) {
    var children = InOrder(container, owner);
    return index >= 0 && index < children.Count && NativeMethods.gtk_widget_get_accessible(children[index]) is var child && child != 0
        ? NativeMethods.g_object_ref(child)
        : 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static void CanvasInitialize(nint accessible, nint widget) {
    try {
      _parentInitialize(accessible, widget);
      if (!(_owners.TryGetValue(widget, out var owner) || _containers.TryGetValue(widget, out owner)))
        return;

      var known = owner.FirstChildOnTop ? InOrder(widget, owner) : null;
      _published[widget] = known;
      if (known is not null)
        foreach (var child in known)
          Adopt(accessible, child);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>
  /// Gives a child its parent explicitly: GTK then finds the child's index by looking through what the parent reports, and
  /// not through its own list. The child holds a reference to the parent until its own widget goes.
  /// </summary>
  private static void Adopt(nint accessible, nint child) {
    if (NativeMethods.gtk_widget_get_accessible(child) is var target and not 0)
      NativeMethods.atk_object_set_parent(target, accessible);
  }

  /// <summary>
  /// Tells the clients of a container about a child widget it has just been given: <c>gtk_fixed_put</c> says nothing, unlike
  /// <c>gtk_container_add</c> (#1205). A child that goes is told by GTK.
  /// </summary>
  public static void ChildAdded(nint container, nint child) {
    if (!_published.TryGetValue(container, out var known))
      return;

    var accessible = NativeMethods.gtk_widget_get_accessible(container);
    var ordered = Ordered(accessible, out _, out var owner);
    if (known is null) {
      if (!ordered) {
        EmitChildrenChanged(accessible, "add", Stacked(container).IndexOf(child), child);
        return;
      }

      known = Stacked(container);
      known.Remove(child);
      _published[container] = known;
    }

    Publish(accessible, known, owner is null ? Stacked(container) : InOrder(container, owner));
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int CanvasRemove(nint container, nint child, nint accessible) {
    try {
      var known = _published.GetValueOrDefault(container);
      var ordered = Ordered(accessible, out _, out var owner);
      if (known is null) {
        var result = _parentRemove(container, child, accessible);
        if (!ordered)
          return result;

        // The order was asked for after the accessible was made: until now the clients knew GTK's.
        _published[container] = known = Stacked(container);
      }

      Publish(accessible, known, owner is null ? Stacked(container) : InOrder(container, owner));
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 1;
  }

  /// <summary>
  /// Tells the clients how to get from the children they know to <paramref name="now"/>, one removal or addition at a time,
  /// so that every index is right for the list they have at that moment. A child that moved is removed and added.
  /// </summary>
  private static void Publish(nint accessible, List<nint> known, List<nint> now) {
    var left = new HashSet<nint>(now);
    for (var i = known.Count - 1; i >= 0; --i)
      if (!left.Contains(known[i]))
        Remove(i);

    for (var i = 0; i < now.Count; ++i) {
      if (i < known.Count && known[i] == now[i])
        continue;

      // One child that went further down is one move, not one for each it passed.
      if (i + 1 < known.Count && known[i + 1] == now[i]) {
        Remove(i);
        continue;
      }

      var from = i < known.Count ? known.IndexOf(now[i], i) : -1;
      if (from >= 0)
        Remove(from);

      known.Insert(i, now[i]);
      Adopt(accessible, now[i]);
      EmitChildrenChanged(accessible, "add", i, now[i]);
    }

    void Remove(int index) {
      var child = known[index];
      known.RemoveAt(index);
      EmitChildrenChanged(accessible, "remove", index, child);
    }
  }

  /// <summary>Emits <c>children-changed</c> as GTK does for its own containers, through <c>g_signal_emitv</c> (no C varargs).</summary>
  private static void EmitChildrenChanged(nint accessible, string detail, int index, nint child) {
    var target = NativeMethods.gtk_widget_get_accessible(child);
    var id = NativeMethods.g_signal_lookup("children-changed", **(nuint**)accessible);
    if (target == 0 || id == 0)
      return;

    NativeMethods.g_object_notify(target, "accessible-parent");
    NativeMethods.GSignalQuery query;
    NativeMethods.g_signal_query(id, &query);
    if (query.ParameterCount != 2)
      return;

    var type = query.ParameterTypes[1] & ~(nuint)1; // without G_SIGNAL_TYPE_STATIC_SCOPE
    var values = stackalloc NativeMethods.GValue[3];
    values[0] = values[1] = values[2] = default;
    NativeMethods.g_value_init(ref values[0], 20 << 2); // G_TYPE_OBJECT
    NativeMethods.g_value_set_object(ref values[0], accessible);
    NativeMethods.g_value_init(ref values[1], 7 << 2); // G_TYPE_UINT
    NativeMethods.g_value_set_uint(ref values[1], (uint)index);
    NativeMethods.g_value_init(ref values[2], type);
    if (type == 17 << 2) // G_TYPE_POINTER; an AtkObject in other ATK versions
      NativeMethods.g_value_set_pointer(ref values[2], target);
    else
      NativeMethods.g_value_set_object(ref values[2], target);

    NativeMethods.g_signal_emitv(values, id, NativeMethods.g_quark_from_string(detail), null);
    for (var i = 0; i < 3; ++i)
      NativeMethods.g_value_unset(ref values[i]);
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static nint CanvasRefAtPoint(nint accessible, int x, int y, int coordinates) {
    try {
      // GTK asks its children from the lowest up, so a covered one, or a group box's frame, would answer for the one on top.
      if (NativeMethods.gtk_accessible_get_widget(accessible) is var widget && widget != 0) {
        var children = Stacked(widget);
        for (var i = children.Count - 1; i >= 0; --i)
          if (NativeMethods.gtk_widget_get_mapped(children[i]) != 0
              && NativeMethods.gtk_widget_get_accessible(children[i]) is var child && child != 0
              && NativeMethods.atk_component_contains(child, x, y, coordinates) != 0)
            return NativeMethods.g_object_ref(child);
      }

      return _parentRefAtPoint(accessible, x, y, coordinates);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }
}
