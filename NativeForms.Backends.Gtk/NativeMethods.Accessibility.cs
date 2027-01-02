using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>The GType, ATK and GSignal entry points the accessibility bridge (<see cref="GtkAccessibility"/>) needs.</summary>
internal static unsafe partial class NativeMethods {
  /// <summary><c>GTypeInfo</c>: how a GType subclass is laid out and initialised (72 bytes on LP64).</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct GTypeInfo {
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
  internal partial struct GTypeQuery {
    public nuint Type;
    public nint TypeName;
    public uint ClassSize;
    public uint InstanceSize;
  }

  /// <summary><c>GInterfaceInfo</c>: how a type implements an interface.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct GInterfaceInfo {
    public nint InterfaceInit;
    public nint InterfaceFinalize;
    public nint InterfaceData;
  }

  /// <summary><c>GSignalQuery</c>: a signal's parameters.</summary>
  [StructLayout(LayoutKind.Sequential)]
  internal partial struct GSignalQuery {
    public uint Id;
    public nint Name;
    public nuint Owner;
    public int Flags;
    public nuint ReturnType;
    public uint ParameterCount;
    public nuint* ParameterTypes;
  }

  [LibraryImport(GObject)]
  internal static partial void g_signal_query(uint signal, GSignalQuery* query);

  [LibraryImport(GObject)]
  internal static partial nuint g_type_parent(nuint type);

  [LibraryImport(GObject)]
  internal static partial void g_value_set_uint(ref GValue value, uint number);

  [LibraryImport(GLib, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial uint g_quark_from_string(string text);

  [LibraryImport(GLib)]
  internal static partial void g_list_free(nint list);

  /// <summary>The data of the list's element at the index; 0 past its end.</summary>
  [LibraryImport(GLib)]
  internal static partial nint g_list_nth_data(nint list, uint n);

  [LibraryImport(Gtk)]
  internal static partial nint gtk_container_get_children(nint container);

  [LibraryImport(Gtk)]
  internal static partial nint gtk_widget_get_parent(nint widget);

  [LibraryImport(Gtk)]
  internal static partial int gtk_widget_get_mapped(nint widget);

  [LibraryImport(Atk)]
  internal static partial int atk_component_contains(nint component, int x, int y, int coordinates);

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
