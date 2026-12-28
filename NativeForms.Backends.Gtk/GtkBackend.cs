using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The Linux platform backend. Realizes NativeForms controls as native GTK 3 widgets and drives the
/// GTK main loop. Reflection-free and AOT-safe: every native call is a source-generated P/Invoke and
/// every signal callback is an unmanaged function pointer.
/// </summary>
public sealed partial class GtkBackend : IPlatformBackend {
  private static readonly object _initGate = new();
  private static bool _initialized;

  /// <summary>The most recently constructed backend — the instance the static settings callback
  /// notifies when the desktop theme changes (an app runs exactly one backend).</summary>
  private static GtkBackend? _current;

  private GtkTheme? _theme;
  private GtkPrintSystem? _printing;

  /// <summary>Registers this instance as the receiver of desktop theme-change notifications.</summary>
  public GtkBackend() => _current = this;

  /// <summary>Initializes GTK for the parts that run outside a window (printing).</summary>
  internal static void EnsureReady() => EnsureInitialized();

  /// <inheritdoc/>
  public IPrintSystem? Printing => _printing ??= new GtkPrintSystem();

  /// <summary>Calls <c>gtk_init</c> exactly once, before any widget is created or the loop runs,
  /// and hooks the <c>GtkSettings</c> notifications that announce a desktop theme change.</summary>
  private static void EnsureInitialized() {
    if (_initialized)
      return;

    lock (_initGate) {
      if (_initialized)
        return;

      GtkSessionManager.AutostartId = Environment.GetEnvironmentVariable("DESKTOP_AUTOSTART_ID");
      NativeMethods.gtk_init(0, 0);
      NormalizeFontDpi();
      HookThemeNotifications();
      HookMessageFilters();
      _initialized = true;
    }
  }

  /// <summary>
  /// Whether GTK runs on an X11 display rather than, say, a Wayland compositor. GDK picks Wayland whenever
  /// <c>WAYLAND_DISPLAY</c> is set, whatever <c>DISPLAY</c> says, and a Wayland compositor neither reports
  /// nor honours a top-level window's position.
  /// </summary>
  internal static bool IsX11 {
    get {
      EnsureInitialized();
      return IsX11Display(NativeMethods.gdk_display_get_default());
    }
  }

  /// <summary>Whether <paramref name="display"/> is an X11 display (its type is <c>GdkX11Display</c>).</summary>
  internal static unsafe bool IsX11Display(nint display) {
    if (display == 0)
      return false;

    // G_OBJECT_TYPE_NAME: the instance's class pointer comes first, and the class starts with its GType.
    var type = *(nuint*)*(nint*)display;
    return Marshal.PtrToStringUTF8(NativeMethods.g_type_name(type)) == "GdkX11Display";
  }

  private static nint _measureContext;

  /// <summary>
  /// The reused Pango context for text measurement, built once from the default Cairo font map.
  /// Kept for the process lifetime (the default font map is stable across theme changes, which alter
  /// resolved colours and fonts, not the map itself), so measurement never rebuilds a font-map
  /// context. Created lazily on the UI thread the first time text is measured.
  /// </summary>
  private static nint MeasureContext()
      => _measureContext != 0
          ? _measureContext
          : _measureContext = NativeMethods.pango_font_map_create_context(NativeMethods.pango_cairo_font_map_get_default());

  /// <summary><c>gtk-xft-dpi</c> value that renders native text at 96 DPI (in 1/1024 point units).</summary>
  private const int _baselineFontDpi = 96 * 1024;

  /// <summary>
  /// Pins native widgets to 96-DPI text so they match the owner-drawn controls. Owner-drawn text is
  /// laid out through the default PangoCairo font map, whose resolution is a fixed 96 DPI, while
  /// native GTK widgets follow the desktop's <c>gtk-xft-dpi</c> — which on a HiDPI display is far
  /// higher (163 DPI on a 4K screen), so a native control's caption comes out visibly larger than the
  /// label beside it. The toolkit lays out in device pixels at 96 DPI (100% scaling; DPI-aware
  /// coordinate scaling is tracked in <c>docs/PRD.md</c> §4), so the honest, consistent baseline is to
  /// render every widget at that same resolution rather than let the two surfaces diverge.
  /// </summary>
  private static void NormalizeFontDpi() {
    var settings = NativeMethods.gtk_settings_get_default();
    if (settings != 0)
      NativeMethods.g_object_set_int(settings, "gtk-xft-dpi", _baselineFontDpi, 0);
  }

  /// <summary>
  /// Subscribes to <c>notify::gtk-theme-name</c> and <c>notify::gtk-application-prefer-dark-theme</c>
  /// on the default <c>GtkSettings</c>, so a theme or dark-mode switch invalidates the cached theme
  /// and repaints every owner-drawn control.
  /// </summary>
  private static void HookThemeNotifications() {
    var settings = NativeMethods.gtk_settings_get_default();
    if (settings == 0)
      return;

    unsafe {
      var handler = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnSettingsChanged;
      NativeMethods.g_signal_connect_data(settings, "notify::gtk-theme-name", handler, 0, 0, 0);
      NativeMethods.g_signal_connect_data(settings, "notify::gtk-application-prefer-dark-theme", handler, 0, 0, 0);

      // A scaling change is the same kind of event: every metric the toolkit measures in pixels
      // comes from the theme and is derived from the DPI, so the cached snapshot goes stale exactly
      // as it does for a colour change. gtk-xft-dpi covers a fractional text-scale change, and the
      // monitor's scale-factor covers the integer one GTK applies to whole widgets.
      NativeMethods.g_signal_connect_data(settings, "notify::gtk-xft-dpi", handler, 0, 0, 0);

      if (NativeMethods.gdk_display_get_default() is var display && display != 0
          && NativeMethods.gdk_display_get_primary_monitor(display) is var monitor && monitor != 0)
        NativeMethods.g_signal_connect_data(monitor, "notify::scale-factor", handler, 0, 0, 0);
    }
  }

  /// <summary>Native <c>notify::…</c> handler: <c>void (GObject*, GParamSpec*, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnSettingsChanged(nint settings, nint pspec, nint userData) {
    try {
      var backend = _current;
      if (backend is null)
        return;

      backend._theme = null;
      backend.ThemeChanged?.Invoke(backend, EventArgs.Empty);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <inheritdoc />
  public string Name => "Gtk";

  /// <inheritdoc />
  public bool IsSupported => OperatingSystem.IsLinux();

  /// <inheritdoc />
  // The cache is dropped when GtkSettings announces a theme change, so the next read snapshots
  // fresh style-context values.
  public ITheme Theme {
    get {
      EnsureInitialized();
      return _theme ??= new GtkTheme();
    }
  }

  /// <inheritdoc />
  public event EventHandler? ThemeChanged;

  /// <inheritdoc />
  /// <remarks>
  /// Always 1. GTK lays out and paints in logical pixels and maps them onto the screen itself: under
  /// a scale factor of 2 every widget's allocation, every event coordinate and every Cairo context a
  /// widget draws on is already in logical units, with a device scale of 2 on the surface below. A
  /// toolkit length is one of those units, so reporting the monitor's factor here scaled every
  /// <see cref="Control.LogicalToDevice(int)"/> length a second time — a ribbon's 32-pixel icon box
  /// became 64 units, 128 screen pixels, and the icon was stretched four times over. What a paint needs
  /// to know about the screen's pixels is <see cref="Drawing.IGraphics.DeviceScale"/>.
  /// </remarks>
  public double GetDpiScale() => 1.0;

  /// <inheritdoc />
  /// <remarks>GTK has a real check button, so this backend accepts the promotion (PRD §12).</remarks>
  /// <inheritdoc />
  /// <remarks>
  /// <c>gtk_button_set_image</c> puts the image beside the label and honours the position, so the
  /// widget renders the whole face and there is nothing for the owner-drawn half to add.
  /// </remarks>
  public bool ButtonRendersImageWithText => true;

  public ICheckBoxPeer? CreateCheckBox() {
    EnsureInitialized();
    return new GtkCheckBoxPeer();
  }

  /// <inheritdoc />
  /// <remarks>GTK has a real radio button, so this backend accepts the promotion (PRD §12).</remarks>
  public IRadioButtonPeer? CreateRadioButton() {
    EnsureInitialized();
    return new GtkRadioButtonPeer();
  }

  /// <inheritdoc />
  /// <remarks>GTK has a real link button, so this backend accepts the promotion (PRD §12).</remarks>
  public ILinkLabelPeer? CreateLinkLabel() {
    EnsureInitialized();
    return new GtkLinkLabelPeer();
  }

  /// <inheritdoc />
  /// <remarks>GTK has a real scrollbar, so this backend accepts the promotion (PRD §12).</remarks>
  public IScrollBarPeer? CreateScrollBar(bool vertical) {
    EnsureInitialized();
    return new GtkScrollBarPeer(vertical);
  }

  /// <inheritdoc />
  /// <remarks>GTK has a real drop-down list, so this backend accepts the promotion (PRD §12).</remarks>
  public IComboBoxPeer? CreateComboBox() {
    EnsureInitialized();
    return new GtkComboBoxPeer();
  }

  /// <inheritdoc />
  /// <remarks>GTK has a real tree view, so this backend accepts the promotion (PRD §12).</remarks>
  public IListBoxPeer? CreateListBox() {
    EnsureInitialized();
    return new GtkListBoxPeer();
  }

  /// <inheritdoc />
  /// <remarks>GTK has a real frame, so this backend accepts the promotion (PRD §12).</remarks>
  public IGroupBoxPeer? CreateGroupBox() {
    EnsureInitialized();
    return new GtkGroupBoxPeer();
  }

  /// <inheritdoc />
  /// <remarks>GTK has a real progress bar, so this backend accepts the promotion (PRD §12).</remarks>
  public IProgressBarPeer? CreateProgressBar() {
    EnsureInitialized();
    return new GtkProgressBarPeer();
  }

  /// <inheritdoc />
  /// <remarks>True when WebKitGTK (<c>libwebkit2gtk-4.1</c> or <c>-4.0</c>) is installed (#134); looked up once, on first ask.</remarks>
  public bool IsWebViewAvailable => GtkWebKit.IsAvailable;

  /// <inheritdoc />
  /// <remarks>WebKitGTK's own <c>webkit_get_major/minor/micro_version</c>.</remarks>
  public string? WebViewVersion => GtkWebKit.Version;

  /// <inheritdoc />
  public IWebViewPeer? CreateWebView() {
    if (!GtkWebKit.IsAvailable)
      return null;

    EnsureInitialized();
    return new GtkWebViewPeer();
  }

  /// <inheritdoc />
  /// <remarks>GTK has a real scale, so this backend accepts the promotion (PRD §12).</remarks>
  public ITrackBarPeer? CreateTrackBar(bool vertical) {
    EnsureInitialized();
    return new GtkTrackBarPeer(vertical);
  }

  /// <inheritdoc />
  public ICanvasPeer CreateCanvas() {
    EnsureInitialized();
    return new GtkCanvasPeer();
  }

  /// <inheritdoc />
  public IPopupPeer CreatePopup(IWindowPeer? owner) {
    EnsureInitialized();
    return new GtkPopupPeer(owner is GtkWindowPeer window ? window.WidgetHandle : 0);
  }

  /// <inheritdoc />
  public IImage CreateImage(int width, int height, ReadOnlySpan<int> argb) {
    EnsureInitialized();
    return new GtkImage(width, height, argb);
  }

  /// <inheritdoc />
  public IBitmapSurface CreateBitmapSurface(int width, int height, Color background) {
    EnsureInitialized();
    return new GtkBitmapSurface(width, height, background);
  }

  /// <inheritdoc />
  /// <inheritdoc/>
  /// <remarks>An X display reached over SSH (<c>SSH_CONNECTION</c>/<c>SSH_CLIENT</c> set) or over the network
  /// (a host in <c>DISPLAY</c>) counts as remote; a local X or Wayland session does not.</remarks>
  public bool? IsRemoteSession => DetectRemoteSession(Environment.GetEnvironmentVariable);

  /// <summary>The remote-session heuristic over an environment lookup, testable without a session.</summary>
  internal static bool DetectRemoteSession(Func<string, string?> environment) {
    if (!string.IsNullOrEmpty(environment("SSH_CONNECTION")) || !string.IsNullOrEmpty(environment("SSH_CLIENT")))
      return true;

    // Wayland is always local; DISPLAY is ignored when GTK talks Wayland.
    if (!string.IsNullOrEmpty(environment("WAYLAND_DISPLAY")))
      return false;

    // "host:0" or "host:0.0" names a network display; ":0", "unix:0" and a socket path are local.
    var display = environment("DISPLAY");
    if (string.IsNullOrEmpty(display) || display[0] == '/')
      return false;

    var colon = display.LastIndexOf(':');
    if (colon <= 0)
      return false;

    var host = display[..colon];
    return host is not ("unix" or "localhost" or "127.0.0.1" or "::1") && !host.StartsWith('/');
  }

  /// <inheritdoc/>
  /// <remarks>Lite mode draws shapes without anti-aliasing. GTK 3 already double-buffers every draw, so
  /// there is no extra buffer of the toolkit's own to drop.</remarks>
  public void SetLiteRendering(bool lite) => GtkGraphics.Lite = lite;

  /// <inheritdoc/>
  public void Beep() {
    var display = NativeMethods.gdk_display_get_default();
    if (display != 0)
      NativeMethods.gdk_display_beep(display);
  }

  public bool? ClientAreaAnimation {
    get {
      EnsureInitialized();
      var settings = NativeMethods.gtk_settings_get_default();
      return settings == 0 ? null : NativeMethods.g_object_get_bool(settings, "gtk-enable-animations");
    }
  }

  /// <inheritdoc />
  public Point? GetCursorPosition() {
    EnsureInitialized();
    var display = NativeMethods.gdk_display_get_default();
    var seat = display == 0 ? 0 : NativeMethods.gdk_display_get_default_seat(display);
    var pointer = seat == 0 ? 0 : NativeMethods.gdk_seat_get_pointer(seat);
    if (pointer == 0)
      return null;

    NativeMethods.gdk_device_get_position(pointer, out _, out var x, out var y);
    return new Point(x, y);
  }

  /// <inheritdoc />
  /// <remarks><c>gdk_device_warp</c> on the pointer's screen; a Wayland compositor does not let a client move the pointer.</remarks>
  public bool SetCursorPosition(Point screen) {
    EnsureInitialized();
    var display = NativeMethods.gdk_display_get_default();
    var seat = display == 0 ? 0 : NativeMethods.gdk_display_get_default_seat(display);
    var pointer = seat == 0 ? 0 : NativeMethods.gdk_seat_get_pointer(seat);
    if (pointer == 0)
      return false;

    NativeMethods.gdk_device_get_position(pointer, out var on, out _, out _);
    if (on == 0)
      return false;

    NativeMethods.gdk_device_warp(pointer, on, screen.X, screen.Y);
    return true;
  }

  /// <inheritdoc/>
  public Color SampleScreenPixel(Point screen) {
    EnsureInitialized();
    var root = NativeMethods.gdk_get_default_root_window();
    if (root == 0)
      return Color.Empty;

    // Grabbing a 1×1 rectangle of the root window reads the desktop pixel under the point. A
    // compositor that forbids reading other surfaces (Wayland) returns 0, so the eyedropper is a
    // no-op there — screen sampling is an X11/Win32 capability.
    var pixbuf = NativeMethods.gdk_pixbuf_get_from_window(root, screen.X, screen.Y, 1, 1);
    if (pixbuf == 0)
      return Color.Empty;

    try {
      var pixels = NativeMethods.gdk_pixbuf_get_pixels(pixbuf);
      if (pixels == 0)
        return Color.Empty;

      var r = Marshal.ReadByte(pixels, 0);
      var g = Marshal.ReadByte(pixels, 1);
      var b = Marshal.ReadByte(pixels, 2);
      return Color.FromArgb(255, r, g, b);
    } finally {
      NativeMethods.g_object_unref(pixbuf);
    }
  }

  /// <inheritdoc />
  public ITimerPeer CreateTimer() {
    EnsureInitialized();
    return new GtkTimerPeer();
  }

  /// <inheritdoc />
  /// <remarks>
  /// The peer has no tray icon: <c>GtkStatusIcon</c> has been deprecated since GTK 3.14 and is absent from
  /// many desktops, and the replacement (the StatusNotifier D-Bus protocol) is a separate integration
  /// tracked in <c>docs/PRD.md</c> §7.7, so showing the icon throws rather than add one no shell will show.
  /// Its balloon tips are desktop notifications, which need no tray (<see cref="GtkNotifyIconPeer"/>).
  /// </remarks>
  public INotifyIconPeer CreateNotifyIcon() => new GtkNotifyIconPeer();

  /// <inheritdoc />
  public Size GetScreenSize() {
    EnsureInitialized();
    var display = NativeMethods.gdk_display_get_default();
    if (display == 0)
      return Size.Empty;

    // The primary monitor when the desktop marks one, otherwise the first.
    var monitor = NativeMethods.gdk_display_get_primary_monitor(display);
    if (monitor == 0)
      monitor = NativeMethods.gdk_display_get_monitor(display, 0);

    if (monitor == 0)
      return Size.Empty;

    NativeMethods.gdk_monitor_get_geometry(monitor, out var geometry);
    return new(geometry.Width, geometry.Height);
  }

  /// <inheritdoc />
  public Size MeasureText(string text, Font font) {
    if (string.IsNullOrEmpty(text))
      return Size.Empty;

    EnsureInitialized();

    // A layout on a context from the default font map measures identically to the per-paint
    // PangoCairo layout, but needs no Cairo surface — so it works before anything is realized.
    // The context is created once and reused: it is stateless for measuring (text and font live on
    // the layout), and building a fresh font-map context per call dominated cold-start text
    // measurement (autosize labels, tab widths) — all on the single UI thread, so no lock is due.
    var layout = NativeMethods.pango_layout_new(MeasureContext());
    try {
      GtkGraphics.ConfigureLayout(layout, text, font);
      var (width, height) = GtkGraphics.LayoutSize(layout);
      return new Size(width, height);
    } finally {
      NativeMethods.g_object_unref(layout);
    }
  }

  /// <inheritdoc />
  public unsafe byte[]? GetFontTable(Font font, string tag) {
    if (tag.Length != 4)
      return null;

    EnsureInitialized();
    var description = GtkGraphics.CreateFontDescription(font);
    var loaded = NativeMethods.pango_font_map_load_font(NativeMethods.pango_cairo_font_map_get_default(), MeasureContext(), description);
    NativeMethods.pango_font_description_free(description);
    if (loaded == 0)
      return null;

    try {
      var shaper = NativeMethods.pango_font_get_hb_font(loaded);
      if (shaper == 0)
        return null;

      var name = (uint)(tag[0] << 24 | tag[1] << 16 | tag[2] << 8 | tag[3]);
      var blob = NativeMethods.hb_face_reference_table(NativeMethods.hb_font_get_face(shaper), name);
      try {
        var data = NativeMethods.hb_blob_get_data(blob, out var length);
        return data == 0 || length == 0 ? null : new ReadOnlySpan<byte>((void*)data, (int)length).ToArray();
      } finally {
        NativeMethods.hb_blob_destroy(blob);
      }
    } finally {
      NativeMethods.g_object_unref(loaded);
    }
  }

  /// <inheritdoc />
  public IWindowPeer CreateWindow() {
    EnsureInitialized();
    return new GtkWindowPeer();
  }

  /// <inheritdoc />
  public IButtonPeer CreateButton() {
    EnsureInitialized();
    return new GtkButtonPeer();
  }

  /// <inheritdoc />
  public ILabelPeer CreateLabel() {
    EnsureInitialized();
    return new GtkLabelPeer();
  }

  /// <inheritdoc />
  public ITextBoxPeer CreateTextBox() {
    EnsureInitialized();
    return new GtkTextBoxPeer();
  }

  /// <inheritdoc />
  public IRichTextBoxPeer CreateRichTextBox() {
    EnsureInitialized();
    return new GtkRichTextBoxPeer();
  }

  /// <inheritdoc />
  public void SetClipboardText(string text) {
    ArgumentNullException.ThrowIfNull(text);
    EnsureInitialized();
    var clipboard = NativeMethods.gtk_clipboard_get(NativeMethods.gdk_atom_intern("CLIPBOARD", 0));
    NativeMethods.gtk_clipboard_set_text(clipboard, text, -1);
  }

  /// <inheritdoc />
  /// <remarks>
  /// <c>gtk_show_uri_on_window</c>, which goes through the desktop portal inside a sandbox and through
  /// GIO's default handlers outside one — the same route <c>xdg-open</c> takes, without a process.
  /// </remarks>
  public bool OpenUri(string uri) {
    ArgumentNullException.ThrowIfNull(uri);
    EnsureInitialized();
    if (NativeMethods.gtk_show_uri_on_window(0, uri, 0, out var error) != 0)
      return true;

    if (error != 0)
      NativeMethods.g_error_free(error);

    return false;
  }

  /// <inheritdoc />
  /// <remarks>
  /// logind's <c>Suspend</c> or <c>Hibernate</c> on <c>org.freedesktop.login1</c> over the system bus, interactive so
  /// polkit may ask the user. <paramref name="force"/> and <paramref name="disableWakeEvent"/> have no logind
  /// counterpart and are ignored. False without a system bus or logind, or when the request is refused.
  /// </remarks>
  public unsafe bool SetSuspendState(bool hibernate, bool force, bool disableWakeEvent) {
    var bus = NativeMethods.g_bus_get_sync(NativeMethods.G_BUS_TYPE_SYSTEM, 0, out var error);
    if (bus == 0) {
      if (error != 0)
        NativeMethods.g_error_free(error);

      return false;
    }

    try {
      var interactive = NativeMethods.g_variant_new_boolean(true);
      var parameters = NativeMethods.g_variant_new_tuple(&interactive, 1);
      var reply = NativeMethods.g_dbus_connection_call_sync(bus, "org.freedesktop.login1", "/org/freedesktop/login1",
          "org.freedesktop.login1.Manager", hibernate ? "Hibernate" : "Suspend", parameters, 0, 0, -1, 0, out error);
      if (reply == 0) {
        if (error != 0)
          NativeMethods.g_error_free(error);

        return false;
      }

      NativeMethods.g_variant_unref(reply);
      return true;
    } finally {
      NativeMethods.g_object_unref(bus);
    }
  }

  /// <inheritdoc />
  public string? GetClipboardText() {
    EnsureInitialized();
    var clipboard = NativeMethods.gtk_clipboard_get(NativeMethods.gdk_atom_intern("CLIPBOARD", 0));
    var ptr = NativeMethods.gtk_clipboard_wait_for_text(clipboard);
    if (ptr == 0)
      return null;

    var text = System.Runtime.InteropServices.Marshal.PtrToStringUTF8(ptr);
    NativeMethods.g_free(ptr);
    return text;
  }

  /// <inheritdoc />
  /// <remarks>
  /// Queues through <c>g_idle_add_full</c>, which is thread-safe by GLib contract, so posting works
  /// from any thread. The action travels as a normal <see cref="GCHandle"/> threaded through
  /// <c>user_data</c> — the same state-recovery pattern every signal handler uses — and the
  /// <see cref="UnmanagedCallersOnlyAttribute"/> callback frees it after the single invocation.
  /// </remarks>
  public void Post(Action action) {
    ArgumentNullException.ThrowIfNull(action);
    EnsureInitialized();
    var handle = GCHandle.Alloc(action);
    unsafe {
      var callback = (nint)(delegate* unmanaged[Cdecl]<nint, int>)&OnIdle;
      NativeMethods.g_idle_add_full(NativeMethods.G_PRIORITY_DEFAULT, callback, GCHandle.ToIntPtr(handle), 0);
    }
  }

  /// <summary>
  /// Native <c>GSourceFunc</c> handler shaped as <c>gboolean (gpointer user_data)</c>; recovers the
  /// posted action from <paramref name="userData"/>, frees the handle, runs the action once and
  /// returns 0 (<c>G_SOURCE_REMOVE</c>) so the idle source retires.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnIdle(nint userData) {
    try {
      if (userData == 0)
        return 0;

      var handle = GCHandle.FromIntPtr(userData);
      var action = handle.Target as Action;
      handle.Free();
      action?.Invoke();
      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <inheritdoc />
  public void Run(IWindowPeer? mainWindow) {
    EnsureInitialized();
    _quitting = false;
    GtkSessionManager.Start();
    try {
      NativeMethods.gtk_main();
    } finally {
      GtkSessionManager.Stop();
    }
  }

  /// <summary>Whether <see cref="Quit"/> ended the loop <see cref="Run"/> is in.</summary>
  private static bool _quitting;

  /// <inheritdoc />
  /// <remarks><c>gtk_main_quit</c> ends the innermost loop only; a modal dialog's passes it on (<see cref="PassQuitOn"/>).</remarks>
  public void Quit() {
    _quitting = true;
    NativeMethods.gtk_main_quit();
  }

  /// <summary>Ends the loop around the modal one that just ended, when it was the application that quit: Win32 posts <c>WM_QUIT</c> again.</summary>
  internal static void PassQuitOn() {
    if (_quitting && NativeMethods.gtk_main_level() > 0)
      NativeMethods.gtk_main_quit();
  }
}
