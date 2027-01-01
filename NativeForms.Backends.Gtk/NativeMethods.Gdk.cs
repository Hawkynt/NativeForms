using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// GDK entry points, event masks, key symbols and the minimal <c>GdkEvent*</c> struct layouts the
/// canvas peer reads in its input callbacks. Only the leading fields up to the ones actually used are
/// declared; the sequential layout (with natural alignment) mirrors the C structs on 64-bit systems.
/// </summary>
internal static partial class NativeMethods {
  private const string Gdk = "libgdk-3.so.0";

  /// <summary>Raises a GDK window above its siblings — an MDI child brought to the front.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_window_raise(nint window);

  // --- GdkEventMask bits (subset the canvas subscribes to) ------------------------------------

  internal const int GDK_POINTER_MOTION_MASK = 1 << 2;
  internal const int GDK_BUTTON_PRESS_MASK = 1 << 8;
  internal const int GDK_BUTTON_RELEASE_MASK = 1 << 9;
  internal const int GDK_KEY_PRESS_MASK = 1 << 10;
  internal const int GDK_KEY_RELEASE_MASK = 1 << 11;
  internal const int GDK_LEAVE_NOTIFY_MASK = 1 << 13;
  internal const int GDK_FOCUS_CHANGE_MASK = 1 << 14;
  internal const int GDK_SCROLL_MASK = 1 << 21;

  /// <summary>The <c>GdkEventType</c> value for a single button press (double/triple presses differ),
  /// so a context-menu handler fires once per right-click rather than again on the compound event.</summary>
  internal const int GDK_BUTTON_PRESS = 4;

  /// <summary>Selects the axis-valuator ("smooth") form of the wheel, which is what XI2 and
  /// Wayland deliver for a real mouse; without it GDK only offers the legacy discrete events.</summary>
  internal const int GDK_SMOOTH_SCROLL_MASK = 1 << 23;

  // --- GdkScrollDirection ---------------------------------------------------------------------

  internal const int GDK_SCROLL_UP = 0;
  internal const int GDK_SCROLL_DOWN = 1;

  /// <summary>The wheel reported as a continuous delta rather than a direction; the amount lives in
  /// <see cref="GdkEventScroll.DeltaY"/> instead.</summary>
  internal const int GDK_SCROLL_SMOOTH = 4;

  // --- GdkModifierType bits -------------------------------------------------------------------

  internal const uint GDK_SHIFT_MASK = 1 << 0;
  internal const uint GDK_CONTROL_MASK = 1 << 2;
  internal const uint GDK_MOD1_MASK = 1 << 3;

  // --- GDK key symbols (gdkkeysyms.h) ---------------------------------------------------------

  internal const uint GDK_KEY_BackSpace = 0xff08;
  internal const uint GDK_KEY_Tab = 0xff09;
  internal const uint GDK_KEY_ISO_Left_Tab = 0xfe20;
  internal const uint GDK_KEY_Return = 0xff0d;
  internal const uint GDK_KEY_KP_Enter = 0xff8d;
  internal const uint GDK_KEY_Escape = 0xff1b;
  internal const uint GDK_KEY_space = 0x020;
  internal const uint GDK_KEY_Page_Up = 0xff55;
  internal const uint GDK_KEY_Page_Down = 0xff56;
  internal const uint GDK_KEY_End = 0xff57;
  internal const uint GDK_KEY_Home = 0xff50;
  internal const uint GDK_KEY_Left = 0xff51;
  internal const uint GDK_KEY_Up = 0xff52;
  internal const uint GDK_KEY_Right = 0xff53;
  internal const uint GDK_KEY_Down = 0xff54;
  internal const uint GDK_KEY_Insert = 0xff63;
  internal const uint GDK_KEY_Delete = 0xffff;

  /// <summary>The function keys run contiguously from <c>F1</c>, so the whole block maps as a range.</summary>
  internal const uint GDK_KEY_F1 = 0xffbe;
  internal const uint GDK_KEY_Shift_L = 0xffe1;
  internal const uint GDK_KEY_Shift_R = 0xffe2;
  internal const uint GDK_KEY_Control_L = 0xffe3;
  internal const uint GDK_KEY_Control_R = 0xffe4;
  internal const uint GDK_KEY_Alt_L = 0xffe9;
  internal const uint GDK_KEY_Alt_R = 0xffea;

  /// <summary>The last function key this toolkit names; <see cref="Keys.F12"/> is its counterpart.</summary>
  internal const uint GDK_KEY_F12 = 0xffc9;
  internal const uint GDK_KEY_asterisk = 0x02a;
  internal const uint GDK_KEY_plus = 0x02b;
  internal const uint GDK_KEY_minus = 0x02d;
  internal const uint GDK_KEY_KP_Multiply = 0xffaa;
  internal const uint GDK_KEY_KP_Add = 0xffab;
  internal const uint GDK_KEY_KP_Subtract = 0xffad;
  internal const uint GDK_KEY_KP_Divide = 0xffaf;

  // --- GdkSeatCapabilities --------------------------------------------------------------------

  /// <summary>All pointing devices — pointer, touch and tablet stylus (the popup's grab scope).</summary>
  internal const int GDK_SEAT_CAPABILITY_ALL_POINTING = 0x7;

  /// <summary>Maps a GDK key symbol to its Unicode code point, or 0 when it has none.</summary>
  [LibraryImport(Gdk)]
  internal static partial uint gdk_keyval_to_unicode(uint keyval);

  /// <summary>Returns the default <c>GdkDisplay</c>.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_display_get_default();

  /// <summary>Returns the <c>GdkKeymap</c> of a display; owned by GDK, never freed.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_keymap_get_for_display(nint display);

  /// <summary>
  /// Translates a hardware keycode under a given modifier state and group into the key symbol it
  /// produces. Returns nonzero on success.
  /// </summary>
  [LibraryImport(Gdk)]
  internal static partial int gdk_keymap_translate_keyboard_state(
      nint keymap,
      uint hardwareKeycode,
      uint state,
      int group,
      out uint keyval,
      out int effectiveGroup,
      out int level,
      out uint consumedModifiers);

  /// <summary>
  /// Creates a cursor from a CSS cursor name ("pointer", "text", "ew-resize" …), or returns 0 for
  /// an unknown name. The returned reference is owned by the caller; this backend caches one per
  /// name for the process lifetime instead of unreffing.
  /// </summary>
  [LibraryImport(Gdk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint gdk_cursor_new_from_name(nint display, string name);

  /// <summary>Creates a cursor from a pixbuf with the hotspot at (<paramref name="x"/>,
  /// <paramref name="y"/>). The returned reference is owned by the caller.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_cursor_new_from_pixbuf(nint display, nint pixbuf, int x, int y);

  /// <summary>Creates a cursor from a Cairo surface, honouring its device scale, with the hotspot at
  /// (<paramref name="x"/>, <paramref name="y"/>) in the surface's units. Owned by the caller.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_cursor_new_from_surface(nint display, nint surface, double x, double y);

  /// <summary>The integer scale factor of a <c>GdkWindow</c>: 2 on a 2× monitor.</summary>
  [LibraryImport(Gdk)]
  internal static partial int gdk_window_get_scale_factor(nint window);

  /// <summary>Sets (or, with 0, clears) the cursor shown while the pointer is over a <c>GdkWindow</c>.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_window_set_cursor(nint window, nint cursor);

  /// <summary>Returns the default <c>GdkSeat</c> (the user's pointer/keyboard pair) of a display.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_display_get_default_seat(nint display);

  /// <summary>
  /// Grabs the seat's devices for <paramref name="window"/>. With <paramref name="ownerEvents"/> on,
  /// events over the application's own windows are delivered normally while everything else is
  /// routed to the grab window — the mechanism behind the popup's light dismiss. Returns
  /// <c>GDK_GRAB_SUCCESS</c> (0) when the grab is taken.
  /// </summary>
  [LibraryImport(Gdk)]
  internal static partial int gdk_seat_grab(
      nint seat,
      nint window,
      int capabilities,
      int ownerEvents,
      nint cursor,
      nint @event,
      nint prepareFunc,
      nint prepareFuncData);

  /// <summary>Returns the seat's master pointer device, or 0 when the seat has none.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_seat_get_pointer(nint seat);

  /// <summary>Reads a device's position in root-window (screen) coordinates.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_device_get_position(nint device, out nint screen, out int x, out int y);

  /// <summary>Moves a device's pointer to a position on <paramref name="screen"/>; Wayland compositors ignore it.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_device_warp(nint device, nint screen, int x, int y);

  /// <summary>Reads a device's position relative to <paramref name="window"/> and the modifier/button
  /// mask it holds (<c>GDK_BUTTON1_MASK</c> …). Returns the child window under the device, or 0.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_window_get_device_position(nint window, nint device, out int x, out int y, out uint mask);

  /// <summary>Releases the grab taken by <see cref="gdk_seat_grab"/>.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_seat_ungrab(nint seat);

  /// <summary>Retrieves a window's origin (its top-left corner) in root-window (screen) coordinates.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_window_get_origin(nint window, out int x, out int y);

  /// <summary>Copies a <c>GdkEvent</c> so it can be dispatched again; the caller owns the copy and
  /// frees it with <see cref="gdk_event_free"/>.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_event_copy(nint @event);

  // --- Monitors -------------------------------------------------------------------------------

  /// <summary>Returns the display's primary <c>GdkMonitor</c>, or 0 when none is marked primary.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_display_get_primary_monitor(nint display);

  /// <summary>Returns the display's <paramref name="monitorNum"/>-th <c>GdkMonitor</c>.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_display_get_monitor(nint display, int monitorNum);

  /// <summary>Reads a monitor's geometry in application pixels.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_monitor_get_geometry(nint monitor, out GdkRectangle geometry);

  /// <summary>Reads the Cairo context's clip extents as an integer rectangle; returns 0 when the
  /// clip is unbounded (the rectangle then spans the whole surface).</summary>
  [LibraryImport(Gdk)]
  internal static partial int gdk_cairo_get_clip_rectangle(nint cr, out GdkRectangle rect);

  /// <summary>Reads the state flags (<c>GDK_WINDOW_STATE_*</c>) the window manager has announced for a toplevel.</summary>
  [LibraryImport(Gdk)]
  internal static partial int gdk_window_get_state(nint window);

  // --- GdkWindowState bits --------------------------------------------------------------------

  /// <summary>The window is minimized (iconified).</summary>
  internal const int GDK_WINDOW_STATE_ICONIFIED = 1 << 1;

  /// <summary>The window is maximized.</summary>
  internal const int GDK_WINDOW_STATE_MAXIMIZED = 1 << 2;

  // --- GdkPixbuf (the window-icon pipeline) ---------------------------------------------------

  private const string GdkPixbuf = "libgdk_pixbuf-2.0.so.0";

  /// <summary>Value of <c>GDK_COLORSPACE_RGB</c> — the only colorspace GdkPixbuf supports.</summary>
  internal const int GDK_COLORSPACE_RGB = 0;

  /// <summary>Allocates an uninitialized pixbuf owning its own pixel buffer.</summary>
  [LibraryImport(GdkPixbuf)]
  internal static partial nint gdk_pixbuf_new(int colorspace, int hasAlpha, int bitsPerSample, int width, int height);

  /// <summary>Returns the pixbuf's pixel buffer (rows of R,G,B,A bytes, straight alpha).</summary>
  [LibraryImport(GdkPixbuf)]
  internal static partial nint gdk_pixbuf_get_pixels(nint pixbuf);

  /// <summary>Returns the byte distance between the starts of consecutive pixbuf rows.</summary>
  [LibraryImport(GdkPixbuf)]
  internal static partial int gdk_pixbuf_get_rowstride(nint pixbuf);

  /// <summary>Returns how many channels (3 = RGB, 4 = RGBA) each pixel carries.</summary>
  [LibraryImport(GdkPixbuf)]
  internal static partial int gdk_pixbuf_get_n_channels(nint pixbuf);

  /// <summary>The root window of the default screen — the whole desktop, for the eyedropper.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_get_default_root_window();

  /// <summary>Grabs a rectangle of a window's on-screen contents into a new pixbuf, or 0 when it cannot
  /// (a compositor that forbids reading other surfaces). The caller unrefs the result.</summary>
  [LibraryImport(Gdk)]
  internal static partial nint gdk_pixbuf_get_from_window(nint window, int x, int y, int width, int height);

  // --- Clipboard ------------------------------------------------------------------------------

  /// <summary>Interns an atom by name; <c>"CLIPBOARD"</c> names the desktop clipboard selection.</summary>
  [LibraryImport(Gdk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial nint gdk_atom_intern(string atomName, int onlyIfExists);

  /// <summary>Returns the (display-owned) clipboard object for the given selection atom.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_clipboard_get(nint selection);

  /// <summary>Places UTF-8 text on the clipboard; -1 length means zero-terminated.</summary>
  [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)]
  internal static partial void gtk_clipboard_set_text(nint clipboard, string text, int len);

  /// <summary>Reads the clipboard's text, waiting for the owner's reply: a heap UTF-8 string to
  /// free with <see cref="g_free"/>, or 0 when the clipboard holds no text.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_clipboard_wait_for_text(nint clipboard);
}

/// <summary>A GDK rectangle — also a widget's <c>GtkAllocation</c>: integer position and size.</summary>
[StructLayout(LayoutKind.Sequential)]
internal partial struct GdkRectangle {
  /// <summary>The x-coordinate of the left edge.</summary>
  public int X;

  /// <summary>The y-coordinate of the top edge.</summary>
  public int Y;

  /// <summary>The width.</summary>
  public int Width;

  /// <summary>The height.</summary>
  public int Height;
}

/// <summary>The four RGBA components a GDK color carries, each a double in the 0..1 range.</summary>
[StructLayout(LayoutKind.Sequential)]
internal partial struct GdkRGBA {
  /// <summary>Red component (0..1).</summary>
  public double Red;

  /// <summary>Green component (0..1).</summary>
  public double Green;

  /// <summary>Blue component (0..1).</summary>
  public double Blue;

  /// <summary>Alpha component (0..1).</summary>
  public double Alpha;
}

/// <summary>
/// The leading fields of <c>GdkEventButton</c> — enough to read the button and pointer position of a
/// press/release. Layout matches the C struct up to <see cref="Button"/> on 64-bit platforms.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal partial struct GdkEventButton {
  /// <summary>The <c>GdkEventType</c> discriminator.</summary>
  public int Type;

  /// <summary>The event window (<c>GdkWindow*</c>).</summary>
  public nint Window;

  /// <summary>Whether the event was synthesized.</summary>
  public sbyte SendEvent;

  /// <summary>Event time in milliseconds.</summary>
  public uint Time;

  /// <summary>Pointer x in widget coordinates.</summary>
  public double X;

  /// <summary>Pointer y in widget coordinates.</summary>
  public double Y;

  /// <summary>Device axis values (<c>gdouble*</c>).</summary>
  public nint Axes;

  /// <summary>Modifier state (<c>GdkModifierType</c>).</summary>
  public uint State;

  /// <summary>The button number (1 = left, 2 = middle, 3 = right).</summary>
  public uint Button;

  /// <summary>The device that produced the event (<c>GdkDevice*</c>).</summary>
  public nint Device;

  /// <summary>Pointer x in root (screen) coordinates — the only space shared across windows.</summary>
  public double XRoot;

  /// <summary>Pointer y in root (screen) coordinates — the only space shared across windows.</summary>
  public double YRoot;
}

/// <summary>The leading fields of <c>GdkEventMotion</c> — enough to read the pointer position.</summary>
[StructLayout(LayoutKind.Sequential)]
internal partial struct GdkEventMotion {
  /// <summary>The <c>GdkEventType</c> discriminator.</summary>
  public int Type;

  /// <summary>The event window (<c>GdkWindow*</c>).</summary>
  public nint Window;

  /// <summary>Whether the event was synthesized.</summary>
  public sbyte SendEvent;

  /// <summary>Event time in milliseconds.</summary>
  public uint Time;

  /// <summary>Pointer x in widget coordinates.</summary>
  public double X;

  /// <summary>Pointer y in widget coordinates.</summary>
  public double Y;

  /// <summary>Device axis values (<c>gdouble*</c>).</summary>
  public nint Axes;

  /// <summary>Modifier state (<c>GdkModifierType</c>).</summary>
  public uint State;

  /// <summary>Whether this is a hint motion event (<c>gint16</c>); padded to the device pointer.</summary>
  public short IsHint;

  /// <summary>The device that produced the event (<c>GdkDevice*</c>).</summary>
  public nint Device;

  /// <summary>Pointer x in root (screen) coordinates — the only space shared across windows.</summary>
  public double XRoot;

  /// <summary>Pointer y in root (screen) coordinates — the only space shared across windows.</summary>
  public double YRoot;
}

/// <summary>The leading fields of <c>GdkEventScroll</c> — enough to read position and direction.</summary>
[StructLayout(LayoutKind.Sequential)]
internal partial struct GdkEventScroll {
  /// <summary>The <c>GdkEventType</c> discriminator.</summary>
  public int Type;

  /// <summary>The event window (<c>GdkWindow*</c>).</summary>
  public nint Window;

  /// <summary>Whether the event was synthesized.</summary>
  public sbyte SendEvent;

  /// <summary>Event time in milliseconds.</summary>
  public uint Time;

  /// <summary>Pointer x in widget coordinates.</summary>
  public double X;

  /// <summary>Pointer y in widget coordinates.</summary>
  public double Y;

  /// <summary>Modifier state (<c>GdkModifierType</c>).</summary>
  public uint State;

  /// <summary>The scroll direction (<c>GdkScrollDirection</c>).</summary>
  public int Direction;

  /// <summary>The source device (<c>GdkDevice*</c>).</summary>
  public nint Device;

  /// <summary>Pointer x in root-window (screen) coordinates.</summary>
  public double XRoot;

  /// <summary>Pointer y in root-window (screen) coordinates.</summary>
  public double YRoot;

  /// <summary>Horizontal scroll amount; only meaningful for <see cref="NativeMethods.GDK_SCROLL_SMOOTH"/>.</summary>
  public double DeltaX;

  /// <summary>Vertical scroll amount, positive downwards; only meaningful for
  /// <see cref="NativeMethods.GDK_SCROLL_SMOOTH"/>.</summary>
  public double DeltaY;
}

/// <summary>The fields of <c>GdkEventConfigure</c> — a top-level window's new position and size.</summary>
[StructLayout(LayoutKind.Sequential)]
internal partial struct GdkEventConfigure {
  /// <summary>The <c>GdkEventType</c> discriminator.</summary>
  public int Type;

  /// <summary>The event window (<c>GdkWindow*</c>).</summary>
  public nint Window;

  /// <summary>Whether the event was synthesized.</summary>
  public sbyte SendEvent;

  /// <summary>New x-position in root-window (screen) coordinates.</summary>
  public int X;

  /// <summary>New y-position in root-window (screen) coordinates.</summary>
  public int Y;

  /// <summary>New client width in pixels.</summary>
  public int Width;

  /// <summary>New client height in pixels.</summary>
  public int Height;
}

/// <summary>The fields of <c>GdkEventWindowState</c> — which <c>GDK_WINDOW_STATE_*</c> bits flipped.</summary>
[StructLayout(LayoutKind.Sequential)]
internal partial struct GdkEventWindowState {
  /// <summary>The <c>GdkEventType</c> discriminator.</summary>
  public int Type;

  /// <summary>The event window (<c>GdkWindow*</c>).</summary>
  public nint Window;

  /// <summary>Whether the event was synthesized.</summary>
  public sbyte SendEvent;

  /// <summary>The state bits that changed in this event.</summary>
  public int ChangedMask;

  /// <summary>The complete state after the change.</summary>
  public int NewWindowState;
}

/// <summary>
/// <c>GdkEventKey</c> up to the keyboard group: the modifiers, the key symbol, and the physical key
/// it came from. The trailing <c>is_modifier</c> bit-field is never read, so it is left off.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal partial struct GdkEventKey {
  /// <summary>The <c>GdkEventType</c> discriminator.</summary>
  public int Type;

  /// <summary>The event window (<c>GdkWindow*</c>).</summary>
  public nint Window;

  /// <summary>Whether the event was synthesized.</summary>
  public sbyte SendEvent;

  /// <summary>Event time in milliseconds.</summary>
  public uint Time;

  /// <summary>Modifier state (<c>GdkModifierType</c>).</summary>
  public uint State;

  /// <summary>The key symbol (<c>GDK_KEY_*</c>).</summary>
  public uint KeyVal;

  /// <summary>Deprecated length of <see cref="String"/>.</summary>
  public int Length;

  /// <summary>Deprecated text of the key (<c>gchar*</c>).</summary>
  public nint String;

  /// <summary>The raw code of the physical key.</summary>
  public ushort HardwareKeycode;

  /// <summary>The keyboard group (layout) the key was pressed in.</summary>
  public byte Group;
}
