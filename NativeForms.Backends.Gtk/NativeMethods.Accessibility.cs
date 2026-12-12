using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>The GType, ATK and GSignal entry points the accessibility bridge (<see cref="GtkAccessibility"/>) needs.</summary>
internal static unsafe partial class NativeMethods {
  /// <summary><c>GTypeInfo</c>: how a GType subclass is laid out and initialised (72 bytes on LP64).</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal struct GTypeInfo {
    public ushort ClassSize;
    public nint BaseInit;
    public nint BaseFinalize;
    public nint ClassInit;
    public nint ClassFinalize;
    public nint ClassData;
    public ushort InstanceSize;
    public ushort PreAllocations;
    public nint InstanceInit;
    public nint ValueTable;
  }

  /// <summary><c>GTypeQuery</c>: a type's class and instance sizes.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal struct GTypeQuery {
    public nuint Type;
    public nint TypeName;
    public uint ClassSize;
    public uint InstanceSize;
  }

  /// <summary><c>GInterfaceInfo</c>: how a type implements an interface.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal struct GInterfaceInfo {
    public nint InterfaceInit;
    public nint InterfaceFinalize;
    public nint InterfaceData;
  }

  [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nuint g_type_register_static(nuint parent, string name, GTypeInfo* info, int flags);

  [LibraryImport(GObject)]
  internal static partial void g_type_query(nuint type, GTypeQuery* query);

  [LibraryImport(GObject)]
  internal static partial void g_type_add_interface_static(nuint instanceType, nuint interfaceType, GInterfaceInfo* info);

  [LibraryImport(GObject)]
  internal static partial nint g_object_new_with_properties(nuint type, uint count, nint names, nint values);

  [LibraryImport(GObject)]
  internal static partial nint g_object_ref(nint instance);

  [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial void g_object_notify(nint instance, string property);

  [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial uint g_signal_lookup(string name, nuint type);

  [LibraryImport(GObject)]
  internal static partial void g_signal_emitv(GValue* instanceAndParams, uint signal, uint detail, GValue* returnValue);

  [LibraryImport(GObject)]
  internal static partial void g_value_set_object(ref GValue value, nint instance);

  [LibraryImport(GObject)]
  internal static partial void g_value_set_pointer(ref GValue value, nint pointer);

  [LibraryImport(Gtk)]
  internal static partial nuint gtk_fixed_get_type();

  [LibraryImport(Gtk)]
  internal static partial nuint gtk_container_accessible_get_type();

  [LibraryImport(Gtk)]
  internal static partial void gtk_widget_class_set_accessible_type(nint widgetClass, nuint accessibleType);

  [LibraryImport(Gtk)]
  internal static partial nint gtk_accessible_get_widget(nint accessible);

  [LibraryImport(Atk)]
  internal static partial nuint atk_object_get_type();

  [LibraryImport(Atk)]
  internal static partial nuint atk_component_get_type();

  [LibraryImport(Atk)]
  internal static partial nuint atk_action_get_type();

  [LibraryImport(Atk)]
  internal static partial void atk_object_set_parent(nint accessible, nint parent);

  [LibraryImport(Atk)]
  internal static partial void atk_object_notify_state_change(nint accessible, ulong state, int value);

  [LibraryImport(Atk)]
  internal static partial nint atk_state_set_new();

  [LibraryImport(Atk)]
  internal static partial int atk_state_set_add_state(nint set, int type);
}
