using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

// The runtime API seams (#471): DoEvents and Idle on the GLib loop, monitors, the GtkSettings metrics, the keyboard
// and pointer state and clipboard images. SendKeys queues real key events (GtkBackend.SendKeys.cs).
public sealed partial class GtkBackend {
  private const int GPriorityDefaultIdle = 200;
  private static Action? _idle;
  private static bool _idleArmed;

  /// <inheritdoc/>
  /// <remarks><c>gtk_main_iteration_do(FALSE)</c> while <c>gtk_events_pending</c>.</remarks>
  public void DoEvents() {
    EnsureInitialized();
    while (GtkRuntimeNative.gtk_events_pending() != 0)
      GtkRuntimeNative.gtk_main_iteration_do(0);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// An idle-priority source, which GLib dispatches only once nothing of higher priority (input, drawing, timers,
  /// posted work) is waiting; after it ran it is armed again a tenth of a second later, so an idle loop wakes ten
  /// times a second at most.
  /// </remarks>
  public bool SetIdleHandler(Action? handler) {
    EnsureInitialized();
    _idle = handler;
    if (handler is not null)
      ArmIdle();
    return true;
  }

  private static unsafe void ArmIdle() {
    if (_idleArmed)
      return;
    _idleArmed = true;
    NativeMethods.g_idle_add_full(GPriorityDefaultIdle, (nint)(delegate* unmanaged[Cdecl]<nint, int>)&OnLoopIdle, 0, 0);
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static unsafe int OnLoopIdle(nint data) {
    try {
      _idleArmed = false;
      if (_idle is not { } idle)
        return 0;

      idle();
      if (_idle is not null)
        NativeMethods.g_timeout_add_full(GPriorityDefaultIdle, 100, (nint)(delegate* unmanaged[Cdecl]<nint, int>)&OnRearmIdle, 0, 0);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
  private static int OnRearmIdle(nint data) {
    try {
      if (_idle is not null)
        ArmIdle();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return 0;
  }

  /// <inheritdoc/>
  /// <remarks>Each <c>GdkMonitor</c>'s geometry and work area in application pixels, the primary flag and the model name.</remarks>
  public IReadOnlyList<ScreenInfo>? GetScreens() {
    EnsureInitialized();
    var display = NativeMethods.gdk_display_get_default();
    if (display == 0)
      return null;

    var count = GtkRuntimeNative.gdk_display_get_n_monitors(display);
    if (count <= 0)
      return null;

    var primary = NativeMethods.gdk_display_get_primary_monitor(display);
    var screens = new List<ScreenInfo>(count);
    for (var i = 0; i < count; ++i) {
      var monitor = NativeMethods.gdk_display_get_monitor(display, i);
      if (monitor == 0)
        continue;
      NativeMethods.gdk_monitor_get_geometry(monitor, out var bounds);
      GtkRuntimeNative.gdk_monitor_get_workarea(monitor, out var work);
      var model = Marshal.PtrToStringUTF8(GtkRuntimeNative.gdk_monitor_get_model(monitor));
      screens.Add(new(new(bounds.X, bounds.Y, bounds.Width, bounds.Height), new(work.X, work.Y, work.Width, work.Height),
        monitor == primary || primary == 0 && i == 0, string.IsNullOrEmpty(model) ? $"DISPLAY{i + 1}" : model));
    }

    return screens.Count > 0 ? screens : null;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The GtkSettings that have a WinForms counterpart: double-click time and distance, the drag threshold, the caret
  /// blink, <c>gtk-enable-animations</c> for the animation switches and <c>gtk-xft-antialias</c> for font smoothing; the
  /// network through GIO's monitor and the power state through the kernel's power supplies (#769).
  /// </remarks>
  public int? GetSystemMetric(SystemMetric metric) {
    var (setting, half) = metric switch {
      SystemMetric.DoubleClickTime => ("gtk-double-click-time", false),
      SystemMetric.DoubleClickWidth or SystemMetric.DoubleClickHeight => ("gtk-double-click-distance", false),
      SystemMetric.DragWidth or SystemMetric.DragHeight => ("gtk-dnd-drag-threshold", false),
      // GTK names the whole on-off cycle, WinForms the time between two toggles.
      SystemMetric.CaretBlinkTime => ("gtk-cursor-blink-time", true),
      _ => (Setting(metric), false),
    };
    if (setting is null)
      return Reported(metric);

    EnsureInitialized();
    var settings = NativeMethods.gtk_settings_get_default();
    if (settings == 0)
      return null;
    NativeMethods.g_object_get_int(settings, setting, out var value, 0);
    // gtk-xft-antialias is -1 while the font configuration decides.
    return value < 0 ? null : half ? value / 2 : value;
  }

  /// <inheritdoc/>
  /// <remarks><c>gdk_keymap_get_modifier_state</c>.</remarks>
  public Keys GetModifierKeys() {
    EnsureInitialized();
    var keymap = NativeMethods.gdk_keymap_get_for_display(NativeMethods.gdk_display_get_default());
    if (keymap == 0)
      return Keys.None;

    var state = GtkRuntimeNative.gdk_keymap_get_modifier_state(keymap);
    return ((state & 1) != 0 ? Keys.Shift : Keys.None) | ((state & 4) != 0 ? Keys.Control : Keys.None) | ((state & 8) != 0 ? Keys.Alt : Keys.None);
  }

  /// <inheritdoc/>
  /// <remarks><c>gdk_keymap_get_caps_lock_state</c>, <c>…num_lock…</c> and <c>…scroll_lock…</c>; GDK keeps no Insert
  /// toggle, so that one is always off.</remarks>
  public bool IsKeyLocked(Keys key) {
    EnsureInitialized();
    var keymap = NativeMethods.gdk_keymap_get_for_display(NativeMethods.gdk_display_get_default());
    if (keymap == 0)
      return false;

    return key switch {
      Keys.CapsLock => GtkRuntimeNative.gdk_keymap_get_caps_lock_state(keymap) != 0,
      Keys.NumLock => GtkRuntimeNative.gdk_keymap_get_num_lock_state(keymap) != 0,
      Keys.Scroll => GtkRuntimeNative.gdk_keymap_get_scroll_lock_state(keymap) != 0,
      _ => false,
    };
  }

  /// <inheritdoc/>
  /// <remarks><c>gdk_device_get_state</c> of the pointer over the root window. The side buttons are not in GDK's mask.</remarks>
  public unsafe MouseButtons GetMouseButtons() {
    EnsureInitialized();
    var display = NativeMethods.gdk_display_get_default();
    var seat = display == 0 ? 0 : NativeMethods.gdk_display_get_default_seat(display);
    var pointer = seat == 0 ? 0 : NativeMethods.gdk_seat_get_pointer(seat);
    var root = NativeMethods.gdk_get_default_root_window();
    if (pointer == 0 || root == 0)
      return MouseButtons.None;

    GtkRuntimeNative.gdk_device_get_state(pointer, root, null, out var mask);
    return ((mask & (1 << 8)) != 0 ? MouseButtons.Left : MouseButtons.None)
           | ((mask & (1 << 9)) != 0 ? MouseButtons.Middle : MouseButtons.None)
           | ((mask & (1 << 10)) != 0 ? MouseButtons.Right : MouseButtons.None);
  }

  private static nint Clipboard() => NativeMethods.gtk_clipboard_get(NativeMethods.gdk_atom_intern("CLIPBOARD", 0));

  /// <inheritdoc/>
  public void ClearClipboard() {
    EnsureInitialized();
    var clipboard = Clipboard();
    GtkRuntimeNative.gtk_clipboard_clear(clipboard);
    // Clearing drops only what this application owns; set empty text so another application's content goes too.
    NativeMethods.gtk_clipboard_set_text(clipboard, "", 0);
  }

  /// <inheritdoc/>
  /// <remarks>The image's Cairo surface as a <c>GdkPixbuf</c> through <c>gtk_clipboard_set_image</c>, which offers every image type GdkPixbuf writes.</remarks>
  public bool SetClipboardImage(IImage image) {
    if (image is not GtkImage source || source.Surface == 0)
      return false;

    EnsureInitialized();
    var pixbuf = GtkRuntimeNative.gdk_pixbuf_get_from_surface(source.Surface, 0, 0, source.Width, source.Height);
    if (pixbuf == 0)
      return false;
    try {
      GtkRuntimeNative.gtk_clipboard_set_image(Clipboard(), pixbuf);
      return true;
    } finally {
      NativeMethods.g_object_unref(pixbuf);
    }
  }

  /// <inheritdoc/>
  /// <remarks>Every part as one <c>gtk_clipboard_set_with_data</c> (see <see cref="GtkClipboard"/>).</remarks>
  public bool? SetClipboardContent(ClipboardContent content) {
    ArgumentNullException.ThrowIfNull(content);
    EnsureInitialized();
    return GtkClipboard.Set(Clipboard(), content);
  }

  /// <inheritdoc/>
  public byte[]? GetClipboardFormat(string format) {
    ArgumentNullException.ThrowIfNull(format);
    EnsureInitialized();
    return GtkClipboard.Get(Clipboard(), format);
  }

  /// <inheritdoc/>
  public string[]? GetClipboardFiles() {
    EnsureInitialized();
    return GtkClipboard.GetFiles(Clipboard());
  }

  /// <inheritdoc/>
  /// <remarks><c>gtk_clipboard_wait_for_image</c>, its RGB or RGBA rows turned into ARGB pixels.</remarks>
  public unsafe IImage? GetClipboardImage() {
    EnsureInitialized();
    var clipboard = Clipboard();
    if (GtkRuntimeNative.gtk_clipboard_wait_is_image_available(clipboard) == 0)
      return null;
    var pixbuf = GtkRuntimeNative.gtk_clipboard_wait_for_image(clipboard);
    if (pixbuf == 0)
      return null;
    try {
      return FromPixbuf(pixbuf);
    } finally {
      NativeMethods.g_object_unref(pixbuf);
    }
  }
}

/// <summary>The GTK, GDK and GdkPixbuf calls of the runtime API seams.</summary>
internal static unsafe partial class GtkRuntimeNative {
  private const string Gtk = "libgtk-3.so.0";
  private const string Gdk = "libgdk-3.so.0";
  private const string GdkPixbuf = "libgdk_pixbuf-2.0.so.0";

  [LibraryImport(Gtk)]
  internal static partial int gtk_events_pending();

  [LibraryImport(Gtk)]
  internal static partial int gtk_main_iteration_do(int blocking);

  [LibraryImport(Gdk)]
  internal static partial int gdk_display_get_n_monitors(nint display);

  [LibraryImport(Gdk)]
  internal static partial void gdk_monitor_get_workarea(nint monitor, out GdkRectangle workarea);

  [LibraryImport(Gdk)]
  internal static partial nint gdk_monitor_get_model(nint monitor);

  [LibraryImport(Gdk)]
  internal static partial uint gdk_keymap_get_modifier_state(nint keymap);

  [LibraryImport(Gdk)]
  internal static partial int gdk_keymap_get_caps_lock_state(nint keymap);

  [LibraryImport(Gdk)]
  internal static partial int gdk_keymap_get_num_lock_state(nint keymap);

  [LibraryImport(Gdk)]
  internal static partial int gdk_keymap_get_scroll_lock_state(nint keymap);

  [LibraryImport(Gdk)]
  internal static partial void gdk_device_get_state(nint device, nint window, double* axes, out uint mask);

  [LibraryImport(Gdk)]
  internal static partial nint gdk_pixbuf_get_from_surface(nint surface, int srcX, int srcY, int width, int height);

  [LibraryImport(Gtk)]
  internal static partial void gtk_clipboard_clear(nint clipboard);

  /// <summary>Sets a widget's text direction; 2 is <c>GTK_TEXT_DIR_RTL</c>.</summary>
  [LibraryImport(Gtk)]
  internal static partial void gtk_widget_set_direction(nint widget, int direction);

  [LibraryImport(Gtk)]
  internal static partial void gtk_window_present(nint window);

  [LibraryImport(Gtk)]
  internal static partial void gtk_clipboard_set_image(nint clipboard, nint pixbuf);

  [LibraryImport(Gtk)]
  internal static partial nint gtk_clipboard_wait_for_image(nint clipboard);

  [LibraryImport(Gtk)]
  internal static partial int gtk_clipboard_wait_is_image_available(nint clipboard);

  [LibraryImport(GdkPixbuf)]
  internal static partial int gdk_pixbuf_get_width(nint pixbuf);

  [LibraryImport(GdkPixbuf)]
  internal static partial int gdk_pixbuf_get_height(nint pixbuf);

  [LibraryImport(GdkPixbuf)]
  internal static partial int gdk_pixbuf_get_n_channels(nint pixbuf);
}
