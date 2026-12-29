using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK peer for a top-level window. Wraps a <c>GtkWindow</c> whose sole child is a
/// <c>GtkFixed</c>; child peers are dropped into that <c>GtkFixed</c> by absolute coordinates to
/// mirror Windows Forms' absolute layout.
/// </summary>
internal sealed class GtkWindowPeer : GtkControlPeer, IWindowPeer {
  private readonly nint _fixed;
  private readonly nint _layout;

  /// <summary>Whether a <see cref="RunModal"/> loop currently owns this window.</summary>
  private bool _modal;

  /// <summary>Whether the modal window was closed (hidden); the "destroy" of the eventual dispose
  /// must then neither re-raise <see cref="Closed"/> nor quit the application loop.</summary>
  private bool _modalClosed;
  private bool _quitsOnClose = true;

  /// <summary>Whether GTK emitted the window's "destroy": from then on it is taking the window down.</summary>
  private bool _destroying;

  /// <summary>The user data of this peer's signal handlers.</summary>
  internal nint CallbackData => GCHandle.ToIntPtr(_selfHandle);

  private FormBorderStyle _borderStyle = FormBorderStyle.Sizable;
  private FormWindowState _windowState;

  /// <summary>Whether a state asked for through <see cref="SetWindowState"/> waits for the window manager's
  /// <c>window-state-event</c>; until then the flags the window still carries are the old state's.</summary>
  private bool _statePending;
  private bool _minimizeBox = true;
  private bool _maximizeBox = true;

  /// <summary>The user's move/resize inferred from configure-events and the pointer button (#162).</summary>
  private GtkMoveSizeGesture _gesture;

  /// <summary>The GLib source polling the pointer button while <see cref="_gesture"/> runs, or 0.</summary>
  private uint _gesturePoll;

  /// <summary>
  /// Test seam: answers whether the primary pointer button is held in place of the real pointer, so a
  /// live test can play the window manager's part without a window manager. Null in production.
  /// </summary>
  internal static Func<bool>? PrimaryButtonProbe;

  /// <inheritdoc />
  public event EventHandler<System.ComponentModel.CancelEventArgs>? CloseRequested;

  /// <inheritdoc />
  public event EventHandler? Closed;

  /// <inheritdoc />
  public event EventHandler<Rectangle>? BoundsChangedByUser;

  /// <inheritdoc />
  public event EventHandler<FormWindowState>? WindowStateChanged;

  /// <inheritdoc />
  public event EventHandler? MoveSizeStarted;

  /// <inheritdoc />
  public event EventHandler? MoveSizeEnded;

  /// <inheritdoc />
  public event EventHandler<MouseEventArgs>? MouseWheel;

  /// <inheritdoc />
  public event EventHandler? Activated;

  /// <inheritdoc />
  public event EventHandler? Deactivated;

  /// <inheritdoc />
  public event EventHandler<DpiChangedEventArgs>? DpiChanged;

  /// <summary>The window's scale factor as last seen, so a change can report the old DPI.</summary>
  private int _scale;

  /// <summary>Whether the window drew its first frame; until then <see cref="InvokeWhenPainted"/> waits.</summary>
  private bool _painted;

  /// <summary>What waits for the first frame.</summary>
  private Action? _whenPainted;

  /// <inheritdoc />
  public event EventHandler<UICuesEventArgs>? UICuesChanged;

  /// <inheritdoc />
  private protected override bool WearsTheme => false;

  /// <inheritdoc />
  /// <remarks>GtkWindow's <c>focus-visible</c> and <c>mnemonics-visible</c>.</remarks>
  public UICues UICues {
    get {
      var cues = UICues.None;
      if (NativeMethods.gtk_window_get_focus_visible(_widget) != 0)
        cues |= UICues.ShowFocus;
      if (NativeMethods.gtk_window_get_mnemonics_visible(_widget) != 0)
        cues |= UICues.ShowKeyboard;

      return cues;
    }
  }

  /// <summary>Creates the window and its <c>GtkFixed</c> content area and wires the close signals.</summary>
  internal GtkWindowPeer() {
    _widget = NativeMethods.gtk_window_new(NativeMethods.GTK_WINDOW_TOPLEVEL);
    // The children live in a GtkFixed, as they always have, but that fixed hangs inside a
    // GtkLayout rather than directly in the window.
    //
    // A GtkFixed reports the union of its children's size requests as its own minimum, and a
    // window's minimum becomes the WM_NORMAL_HINTS floor a window manager enforces. Every child
    // sized to fill the form therefore made the window's current size its smallest size — so it
    // could be grown and never shrunk, and each growth ratcheted the floor up again. It read as
    // a window that does not resize at all.
    //
    // GtkLayout is the same fixed-position container with one difference that matters here: it
    // reports a minimum of zero, because it is scrollable and expects to be smaller than its
    // content. That breaks the feedback loop without changing where a single child sits.
    _layout = NativeMethods.gtk_layout_new(0, 0);
    _fixed = GtkAccessibility.CreateCanvasWidget();
    NativeMethods.gtk_layout_put(_layout, _fixed, 0, 0);
    NativeMethods.gtk_container_add(_widget, _layout);

    this.PinSelf();
    unsafe {
      var userData = GCHandle.ToIntPtr(_selfHandle);
      var keyCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnMnemonic;
      NativeMethods.g_signal_connect_data(_widget, "key-press-event", keyCallback, userData, 0, 0);
      var destroyCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, void>)&OnDestroy;
      NativeMethods.g_signal_connect_data(_widget, "destroy", destroyCallback, userData, 0, 0);

      var deleteCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnDeleteEvent;
      NativeMethods.g_signal_connect_data(_widget, "delete-event", deleteCallback, userData, 0, 0);

      var configureCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnConfigureEvent;
      NativeMethods.g_signal_connect_data(_widget, "configure-event", configureCallback, userData, 0, 0);

      var stateCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnWindowStateEvent;
      NativeMethods.g_signal_connect_data(_widget, "window-state-event", stateCallback, userData, 0, 0);

      var focusCuesCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnFocusVisibleChanged;
      NativeMethods.g_signal_connect_data(_widget, "notify::focus-visible", focusCuesCallback, userData, 0, 0);
      var keyboardCuesCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnMnemonicsVisibleChanged;
      NativeMethods.g_signal_connect_data(_widget, "notify::mnemonics-visible", keyboardCuesCallback, userData, 0, 0);

      var dropCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, int, uint, nint, int>)&OnDragDrop;
      NativeMethods.g_signal_connect_data(_widget, "drag-drop", dropCallback, userData, 0, 0);

      var dataCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, int, int, nint, uint, uint, nint, void>)&OnDragDataReceived;
      NativeMethods.g_signal_connect_data(_widget, "drag-data-received", dataCallback, userData, 0, 0);

      var activeCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnIsActiveChanged;
      NativeMethods.g_signal_connect_data(_widget, "notify::is-active", activeCallback, userData, 0, 0);

      var scaleCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, void>)&OnScaleFactorChanged;
      NativeMethods.g_signal_connect_data(_widget, "notify::scale-factor", scaleCallback, userData, 0, 0);

      NativeMethods.gtk_widget_add_events(_widget, NativeMethods.GDK_SCROLL_MASK | NativeMethods.GDK_SMOOTH_SCROLL_MASK);
      var scrollCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnScroll;
      NativeMethods.g_signal_connect_data(_widget, "scroll-event", scrollCallback, userData, 0, 0);

      var drawnCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnDrawn;
      NativeMethods.g_signal_connect_data(_widget, "draw", drawnCallback, userData, 0, NativeMethods.G_CONNECT_AFTER);
    }

    _scale = Math.Max(1, NativeMethods.gtk_widget_get_scale_factor(_widget));

    // GTK owns the motion/highlight defaults; final-drop data and completion stay explicit below
    // so gtk_drag_finish is issued exactly once by this peer.
    NativeMethods.gtk_drag_dest_set(
        _widget,
        NativeMethods.GTK_DEST_DEFAULT_MOTION | NativeMethods.GTK_DEST_DEFAULT_HIGHLIGHT,
        0,
        0,
        NativeMethods.GDK_ACTION_COPY);
    NativeMethods.gtk_drag_dest_add_uri_targets(_widget);
    _uiCues = this.UICues;
  }

  private GtkWheel _wheel;

  /// <summary>
  /// Native "scroll-event": a turn over the client area, or one a widget in it let through, which GTK
  /// hands up to the window with the point still in that widget's coordinates.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
  private static int OnScroll(nint widget, nint eventPtr, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer || peer.MouseWheel is not { } wheel)
        return 0;

      unsafe {
        ref var e = ref System.Runtime.CompilerServices.Unsafe.AsRef<GdkEventScroll>((void*)eventPtr);
        var notches = peer._wheel.Notches(in e);
        if (notches == 0)
          return 0;

        var origin = peer.PointToScreen(Point.Empty);
        for (; notches != 0; notches -= Math.Sign(notches))
          wheel(peer, new(MouseButtons.None, (int)e.XRoot - origin.X, (int)e.YRoot - origin.Y, 120 * Math.Sign(notches), GtkCanvasPeer.ToModifiers(e.State)));
      }

      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "notify::focus-visible": <c>void (GObject*, GParamSpec*, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
  private static void OnFocusVisibleChanged(nint window, nint spec, nint userData) {
    try {
      RaiseUICues(userData, UICues.ChangeFocus);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Native "notify::mnemonics-visible": <c>void (GObject*, GParamSpec*, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(System.Runtime.CompilerServices.CallConvCdecl) })]
  private static void OnMnemonicsVisibleChanged(nint window, nint spec, nint userData) {
    try {
      RaiseUICues(userData, UICues.ChangeKeyboard);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Tells the form a cue changed. GObject notifies on every set, so a set that kept the value tells nothing.</summary>
  private static void RaiseUICues(nint userData, UICues changed) {
    if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer)
      return;

    var shown = peer.UICues;
    var bit = changed == UICues.ChangeFocus ? UICues.ShowFocus : UICues.ShowKeyboard;
    if ((peer._uiCues & bit) == (shown & bit))
      return;

    peer._uiCues = shown;
    try {
      peer.UICuesChanged?.Invoke(peer, new UICuesEventArgs(shown | changed));
    } catch {
      // An exception must not unwind into GTK's C frames.
    }
  }

  /// <summary>The cues last reported, to tell a real change from a repeated set.</summary>
  private UICues _uiCues;

  /// <summary>The window's widget is created eagerly in the constructor; never lazily created.</summary>
  protected override nint CreateWidget() => _widget;

  /// <summary>
  /// A top-level negotiates its size with the window manager rather than with a parent container,
  /// so its allocation is not the toolkit's to force — <see cref="SetBounds"/> resizes the window
  /// and the resulting geometry comes back through "configure-event".
  /// </summary>
  private protected override bool ClampsAllocation => false;

  /// <inheritdoc />
  protected override void ApplyText(string text) => NativeMethods.gtk_window_set_title(_widget, text);

  /// <inheritdoc />
  public override void SetBounds(Rectangle bounds) {
    _bounds = bounds;
    _gesture.RequestedBounds(Environment.TickCount64);
    NativeMethods.gtk_window_set_default_size(_widget, bounds.Width, bounds.Height);
    NativeMethods.gtk_window_resize(_widget, bounds.Width, bounds.Height);
    NativeMethods.gtk_window_move(_widget, bounds.X, bounds.Y);
  }

  /// <inheritdoc />
  public void AddChild(IControlPeer child) {
    if (child is GtkControlPeer peer)
      peer.Realize(_fixed);
  }

  /// <inheritdoc />
  public void RemoveChild(IControlPeer child) { }

  /// <inheritdoc />
  /// <inheritdoc/>
  /// <remarks><c>gtk_window_present</c>; a window manager that refuses focus stealing marks the window urgent instead.</remarks>
  public void Activate() {
    if (this.WidgetHandle != 0)
      GtkRuntimeNative.gtk_window_present(this.WidgetHandle);
  }

  public void Show() {
    NativeMethods.gtk_widget_show(_fixed);
    NativeMethods.gtk_widget_show(_layout);
    NativeMethods.gtk_widget_show(_widget);
  }

  /// <inheritdoc />
  /// <remarks>Mapped with <c>gtk_window_set_focus_on_map(FALSE)</c>, which the window manager honours; later
  /// showings take the focus again.</remarks>
  public void ShowWithoutActivation() {
    NativeMethods.gtk_window_set_focus_on_map(_widget, 0);
    this.Show();
    NativeMethods.gtk_window_set_focus_on_map(_widget, 1);
  }

  /// <inheritdoc />
  public void SetBorderStyle(FormBorderStyle borderStyle) {
    _borderStyle = borderStyle;
    NativeMethods.gtk_window_set_resizable(_widget, Bool(borderStyle == FormBorderStyle.Sizable));
    NativeMethods.gtk_window_set_decorated(_widget, Bool(borderStyle != FormBorderStyle.None));
    this.ApplyTypeHint();
  }

  /// <inheritdoc />
  public void SetWindowState(FormWindowState state) {
    _windowState = state;
    var window = NativeMethods.gtk_widget_get_window(_widget);
    _statePending = window != 0 && StateOf(NativeMethods.gdk_window_get_state(window)) != state;
    switch (state) {
      case FormWindowState.Minimized:
        NativeMethods.gtk_window_iconify(_widget);
        break;
      case FormWindowState.Maximized:
        NativeMethods.gtk_window_deiconify(_widget);
        NativeMethods.gtk_window_maximize(_widget);
        break;
      default:
        NativeMethods.gtk_window_deiconify(_widget);
        NativeMethods.gtk_window_unmaximize(_widget);
        break;
    }
  }

  /// <inheritdoc />
  public void SetMinimizeBox(bool visible) {
    _minimizeBox = visible;
    this.ApplyTypeHint();
  }

  /// <inheritdoc />
  public void SetMaximizeBox(bool visible) {
    _maximizeBox = visible;
    this.ApplyTypeHint();
  }

  /// <inheritdoc />
  public void SetSizeLimits(Size minimum, Size maximum) {
    var flags = 0;
    var geometry = new NativeMethods.GdkGeometry();
    if (minimum.Width > 0 || minimum.Height > 0) {
      flags |= NativeMethods.GDK_HINT_MIN_SIZE;
      geometry.MinWidth = Math.Max(0, minimum.Width);
      geometry.MinHeight = Math.Max(0, minimum.Height);
    }

    if (maximum.Width > 0 || maximum.Height > 0) {
      flags |= NativeMethods.GDK_HINT_MAX_SIZE;
      geometry.MaxWidth = maximum.Width > 0 ? maximum.Width : int.MaxValue;
      geometry.MaxHeight = maximum.Height > 0 ? maximum.Height : int.MaxValue;
    }

    NativeMethods.gtk_window_set_geometry_hints(_widget, 0, in geometry, flags);
  }

  /// <inheritdoc />
  public void SetIcon(int width, int height, ReadOnlySpan<int> argb) {
    var pixbuf = NativeMethods.gdk_pixbuf_new(NativeMethods.GDK_COLORSPACE_RGB, 1, 8, width, height);
    if (pixbuf == 0)
      return;

    unsafe {
      var stride = NativeMethods.gdk_pixbuf_get_rowstride(pixbuf);
      var pixels = (byte*)NativeMethods.gdk_pixbuf_get_pixels(pixbuf);
      for (var y = 0; y < height; ++y) {
        var row = pixels + y * stride;
        for (var x = 0; x < width; ++x) {
          var source = unchecked((uint)argb[y * width + x]);
          row[x * 4] = (byte)((source >> 16) & 0xFF);
          row[x * 4 + 1] = (byte)((source >> 8) & 0xFF);
          row[x * 4 + 2] = (byte)(source & 0xFF);
          row[x * 4 + 3] = (byte)(source >> 24);
        }
      }
    }

    NativeMethods.gtk_window_set_icon(_widget, pixbuf);
    NativeMethods.g_object_unref(pixbuf);
  }

  /// <inheritdoc />
  public void SetTopMost(bool topMost) => NativeMethods.gtk_window_set_keep_above(_widget, Bool(topMost));

  /// <inheritdoc />
  public void SetOwner(IWindowPeer? owner)
      => NativeMethods.gtk_window_set_transient_for(_widget, (owner as GtkWindowPeer)?._widget ?? 0);

  /// <inheritdoc />
  public void SetQuitsOnClose(bool quits) => _quitsOnClose = quits;

  /// <inheritdoc />
  public void SetOpacity(double opacity) => NativeMethods.gtk_widget_set_opacity(_widget, opacity);

  /// <inheritdoc />
  /// <remarks>The window manager draws the caption, so only the close button can be asked away
  /// (<c>gtk_window_set_deletable</c>); the minimize and maximize buttons follow <see cref="SetMinimizeBox"/>.</remarks>
  public void SetControlBox(bool visible) => NativeMethods.gtk_window_set_deletable(_widget, Bool(visible));

  /// <inheritdoc />
  public void SetShowInTaskbar(bool visible) => NativeMethods.gtk_window_set_skip_taskbar_hint(_widget, Bool(!visible));

  /// <inheritdoc />
  public void InvokeWhenPainted(Action action) {
    if (_painted || _widget == 0) {
      action();
      return;
    }

    _whenPainted += action;
  }

  /// <summary>The window's <c>draw</c>, after its children drew: the first one releases what waits for it.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnDrawn(nint widget, nint cairo, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer || peer._painted)
        return 0;

      peer._painted = true;
      var pending = peer._whenPainted;
      peer._whenPainted = null;
      pending?.Invoke();
      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary><c>notify::is-active</c>: the window gained or lost the seat's keyboard focus.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnIsActiveChanged(nint widget, nint paramSpec, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer)
        return;

      if (NativeMethods.gtk_window_is_active(widget) != 0)
        peer.Activated?.Invoke(peer, EventArgs.Empty);
      else
        peer.Deactivated?.Invoke(peer, EventArgs.Empty);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary><c>notify::scale-factor</c>: the window moved to a monitor of another scale. GTK keeps the logical size itself, so there is no rectangle to suggest.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnScaleFactorChanged(nint widget, nint paramSpec, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer)
        return;

      var scale = Math.Max(1, NativeMethods.gtk_widget_get_scale_factor(widget));
      if (scale == peer._scale)
        return;

      var old = peer._scale;
      peer._scale = scale;
      peer.DpiChanged?.Invoke(peer, new DpiChangedEventArgs(96 * old, 96 * scale, Rectangle.Empty));
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  private IImage? _backgroundImage;
  private ImageLayout _backgroundLayout;
  private Rectangle _backgroundArea;
  private bool _backgroundDrawConnected;
  private GtkGraphics? _backgroundGraphics;

  /// <inheritdoc />
  /// <remarks>
  /// Painted by a "draw" handler on the client <c>GtkLayout</c>, connected on the first image: it runs
  /// before the layout's own handler draws the fixed and the children, so they paint on top, and the
  /// window's background colour shows wherever the image is transparent.
  /// </remarks>
  public void SetBackgroundImage(IImage? image, ImageLayout layout) {
    _backgroundImage = image;
    _backgroundLayout = layout;
    if (image is not null && !_backgroundDrawConnected) {
      _backgroundDrawConnected = true;
      unsafe {
        var drawCallback = (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnLayoutDraw;
        NativeMethods.g_signal_connect_data(_layout, "draw", drawCallback, GCHandle.ToIntPtr(_selfHandle), 0, 0);
      }
    }

    NativeMethods.gtk_widget_queue_draw(_layout);
  }

  /// <inheritdoc />
  public void SetBackgroundImageArea(Rectangle area) {
    if (_backgroundArea == area)
      return;

    _backgroundArea = area;
    if (_backgroundImage is not null)
      NativeMethods.gtk_widget_queue_draw(_layout);
  }

  /// <inheritdoc />
  /// <remarks>
  /// A closed form lets this peer go from inside the window's "destroy" signal, with GTK still to take the focus, the
  /// children and the GDK window down. The base frees the handle every callback finds the peer through, so the
  /// handlers go first (#705).
  /// </remarks>
  public override void AttachAccessible(Control owner) {
    base.AttachAccessible(owner);
    GtkAccessibility.AttachContainer(_fixed, owner);
  }

  /// <inheritdoc />
  public override void Dispose() {
    if (_destroying && _widget != 0) {
      var data = this.CallbackData;
      NativeMethods.g_signal_handlers_disconnect_matched(_widget, NativeMethods.G_SIGNAL_MATCH_DATA, 0, 0, 0, 0, data);
      NativeMethods.g_signal_handlers_disconnect_matched(_layout, NativeMethods.G_SIGNAL_MATCH_DATA, 0, 0, 0, 0, data);
    }

    base.Dispose();
    GtkAccessibility.DetachContainer(_fixed);
    _backgroundGraphics?.Dispose();
    _backgroundGraphics = null;
  }

  /// <summary>Native "draw" handler of the client layout: the background image, behind the children.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnLayoutDraw(nint widget, nint cr, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer || peer._backgroundImage is not { } image)
        return 0;

      // A layout is drawn once per GdkWindow it owns; the children sit in the bin window, so that pass is the one.
      if (NativeMethods.gtk_cairo_should_draw_window(cr, NativeMethods.gtk_layout_get_bin_window(widget)) == 0)
        return 0;

      var bounds = new Rectangle(0, 0, NativeMethods.gtk_widget_get_allocated_width(widget), NativeMethods.gtk_widget_get_allocated_height(widget));
      var clip = NativeMethods.gdk_cairo_get_clip_rectangle(cr, out var area) != 0 ? new Rectangle(area.X, area.Y, area.Width, area.Height) : bounds;
      var graphics = peer._backgroundGraphics ??= new GtkGraphics(cr);
      graphics.Bind(cr);
      BackgroundImageRenderer.Paint(graphics, image, peer._backgroundLayout, peer._backgroundArea.IsEmpty ? bounds : peer._backgroundArea, clip);
      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  private void ApplyTypeHint() {
    var hint = _borderStyle switch {
      FormBorderStyle.FixedDialog => NativeMethods.GDK_WINDOW_TYPE_HINT_DIALOG,
      FormBorderStyle.FixedToolWindow => NativeMethods.GDK_WINDOW_TYPE_HINT_UTILITY,
      _ when !_minimizeBox && !_maximizeBox => NativeMethods.GDK_WINDOW_TYPE_HINT_DIALOG,
      _ => NativeMethods.GDK_WINDOW_TYPE_HINT_NORMAL,
    };

    NativeMethods.gtk_window_set_type_hint(_widget, hint);
  }

  /// <inheritdoc />
  public void RunModal(IWindowPeer? owner) {
    NativeMethods.gtk_window_set_modal(_widget, 1);
    if (owner is GtkWindowPeer ownerPeer)
      NativeMethods.gtk_window_set_transient_for(_widget, ownerPeer._widget);

    _modal = true;
    _modalClosed = false;
    try {
      this.Show();
      if (!_modalClosed) {
        NativeMethods.gtk_main();
        GtkBackend.PassQuitOn();
      }
    } finally {
      _modal = false;
    }
  }

  /// <inheritdoc />
  public void Close() {
    if (_widget == 0 || this.IsCloseVetoed())
      return;

    if (_modal)
      this.CloseModal();
    else
      NativeMethods.gtk_widget_destroy(_widget);
  }

  private bool IsCloseVetoed() {
    if (CloseRequested is not { } handler)
      return false;

    var args = new System.ComponentModel.CancelEventArgs();
    handler.Invoke(this, args);
    return args.Cancel;
  }

  private void CloseModal() {
    _modalClosed = true;
    NativeMethods.gtk_widget_hide(_widget);
    this.RaiseClosed();
    NativeMethods.gtk_main_quit();
  }

  private void RaiseClosed() => Closed?.Invoke(this, EventArgs.Empty);

  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnDragDrop(nint widget, nint context, int x, int y, uint time, nint userData) {
    try {
      var target = NativeMethods.gtk_drag_dest_find_target(widget, context, 0);
      if (target == 0)
        return 0;

      NativeMethods.gtk_drag_get_data(widget, context, target, time);
      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static unsafe void OnDragDataReceived(
      nint widget,
      nint context,
      int x,
      int y,
      nint selectionData,
      uint info,
      uint time,
      nint userData) {
    try {
      var success = false;
      nint uris = 0;
      try {
        if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer)
          return;

        uris = NativeMethods.gtk_selection_data_get_uris(selectionData);
        if (uris == 0)
          return;

        var files = new List<string>();
        for (var current = (nint*)uris; *current != 0; ++current) {
          var text = Marshal.PtrToStringUTF8(*current);
          if (text is null || !Uri.TryCreate(text, UriKind.Absolute, out var uri) || !uri.IsFile)
            continue;

          files.Add(uri.LocalPath);
        }

        if (files.Count == 0)
          return;

        var screenPoint = peer.PointToScreen(new Point(x, y));
        success = ExternalDropBridge.Route(peer, files.ToArray(), DragDropEffects.Copy, screenPoint) != DragDropEffects.None;
      } catch {
        success = false;
      } finally {
        if (uris != 0)
          NativeMethods.g_strfreev(uris);

        NativeMethods.gtk_drag_finish(context, Bool(success), 0, time);
      }
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static unsafe int OnMnemonic(nint widget, nint evt, nint userData) {
    try {
      ref var key = ref Unsafe.AsRef<GdkEventKey>((void*)evt);
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer window)
        return 0;

      var modifiers = GtkCanvasPeer.ToModifiers(key.State);

      // F1 is asked of the window before the focused widget sees it: a native button or list keeps its
      // keys to itself, so this is the one place help can be requested for every control.
      if (modifiers == KeyModifiers.None && GtkCanvasPeer.ToKey(in key) == Keys.F1)
        return Form.FromWindowPeer(window)?.ProcessHelpKey() == true ? 1 : 0;

      if (modifiers != KeyModifiers.Alt)
        return 0;
      return Form.FromWindowPeer(window)?.ProcessMnemonic(GtkCanvasPeer.ToKey(in key)) == true ? 1 : 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnDeleteEvent(nint widget, nint evt, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer)
        return 0;

      if (peer.IsCloseVetoed())
        return 1;

      if (!peer._modal)
        return 0;

      peer.CloseModal();
      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    // A closing handler that threw keeps the window open, as it does in Windows Forms.
    return 1;
  }

  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnConfigureEvent(nint widget, nint evt, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer)
        return 0;

      Rectangle bounds;
      unsafe {
        var configure = (GdkEventConfigure*)evt;
        bounds = new(configure->X, configure->Y, configure->Width, configure->Height);
      }

      // A stretched, centred or zoomed background depends on the size, so a resize repaints all of it.
      if (peer._backgroundImage is not null && peer._backgroundLayout is not (ImageLayout.None or ImageLayout.Tile) && bounds.Size != peer._bounds.Size)
        NativeMethods.gtk_widget_queue_draw(peer._layout);

      peer._bounds = bounds;
      // The gesture starts before the change it is inferred from is reported, as WM_ENTERSIZEMOVE
      // precedes the first WM_MOVE on Win32.
      if (peer._gesture.OnConfigure(bounds, IsPrimaryButtonHeld(), Environment.TickCount64)) {
        peer.StartGesturePoll();
        peer.MoveSizeStarted?.Invoke(peer, EventArgs.Empty);
      }

      peer.ReportStateBeforeBounds(widget);
      peer.BoundsChangedByUser?.Invoke(peer, bounds);
      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>
  /// Whether the primary pointer button is held anywhere on the screen. Asked of the root window, so it
  /// also answers while the window manager holds the pointer grab of a window move (X11). A seat without
  /// a pointer reports it released.
  /// </summary>
  private static bool IsPrimaryButtonHeld() {
    if (PrimaryButtonProbe is { } probe)
      return probe();

    var display = NativeMethods.gdk_display_get_default();
    var seat = display == 0 ? 0 : NativeMethods.gdk_display_get_default_seat(display);
    var pointer = seat == 0 ? 0 : NativeMethods.gdk_seat_get_pointer(seat);
    var root = NativeMethods.gdk_get_default_root_window();
    if (pointer == 0 || root == 0)
      return false;

    NativeMethods.gdk_window_get_device_position(root, pointer, out _, out _, out var mask);
    return (mask & NativeMethods.GDK_BUTTON1_MASK) != 0;
  }

  /// <summary>Polls the pointer button for the gesture's release, which the window manager does not report.</summary>
  private void StartGesturePoll() {
    if (_gesturePoll != 0)
      return;

    unsafe {
      var callback = (nint)(delegate* unmanaged[Cdecl]<nint, int>)&OnGesturePoll;
      _gesturePoll = NativeMethods.g_timeout_add_full(
          NativeMethods.G_PRIORITY_DEFAULT, GtkMoveSizeGesture.PollIntervalMs, callback, this.PinSelf(), 0);
    }
  }

  /// <summary>Drops a running gesture and removes its poll, as the window goes away.</summary>
  private void StopGesturePoll() {
    _gesture.Abandon();
    if (_gesturePoll == 0)
      return;

    NativeMethods.g_source_remove(_gesturePoll);
    _gesturePoll = 0;
  }

  /// <summary>
  /// The gesture poll's <c>GSourceFunc</c>: keeps polling (1) while the button is held, and once it is
  /// released raises <see cref="MoveSizeEnded"/> and removes itself (0, <c>G_SOURCE_REMOVE</c>).
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnGesturePoll(nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer)
        return 0;

      var ended = peer._gesture.OnPoll(IsPrimaryButtonHeld());
      if (peer._gesture.IsActive)
        return 1;

      peer._gesturePoll = 0;
      if (ended)
        peer.MoveSizeEnded?.Invoke(peer, EventArgs.Empty);

      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>
  /// Reports a minimize or maximize the window manager has announced by the time it reports the new size, so the
  /// form hears the state change before the bounds and keeps the bounds it had as its restore bounds. Only the
  /// way out of the normal state is reported early, and nothing while a state asked for in code still waits for
  /// <c>window-state-event</c>: until then the flags are the old state's.
  /// </summary>
  private void ReportStateBeforeBounds(nint widget) {
    var window = NativeMethods.gtk_widget_get_window(widget);
    if (window == 0 || _statePending)
      return;

    var flags = NativeMethods.gdk_window_get_state(window);
    var state = StateOf(flags);
    if (state == FormWindowState.Normal || state == _windowState)
      return;

    _windowState = state;
    WindowStateChanged?.Invoke(this, state);
  }

  private static FormWindowState StateOf(int flags)
      => (flags & NativeMethods.GDK_WINDOW_STATE_ICONIFIED) != 0
          ? FormWindowState.Minimized
          : (flags & NativeMethods.GDK_WINDOW_STATE_MAXIMIZED) != 0
              ? FormWindowState.Maximized
              : FormWindowState.Normal;

  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnWindowStateEvent(nint widget, nint evt, nint userData) {
    try {
      if (userData == 0 || GCHandle.FromIntPtr(userData).Target is not GtkWindowPeer peer)
        return 0;

      int newState;
      unsafe {
        newState = ((GdkEventWindowState*)evt)->NewWindowState;
      }

      var state = StateOf(newState);
      peer._statePending = false;

      if (state == peer._windowState)
        return 0;

      peer._windowState = state;
      peer.WindowStateChanged?.Invoke(peer, state);
      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static void OnDestroy(nint widget, nint userData) {
    try {
      if (userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkWindowPeer peer) {
        peer.StopGesturePoll();
        peer._destroying = true;
        if (peer._modalClosed)
          return;

        peer.RaiseClosed();
        if (!peer._quitsOnClose)
          return;
      }

      NativeMethods.gtk_main_quit();
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }
}
