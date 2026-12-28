using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Gtk;

/// <summary>
/// The GTK peer for an owner-drawn control, wrapping a focusable <c>GtkFixed</c> that is given its
/// own GDK window and marked app-paintable — it emits the same "draw" signal a <c>GtkDrawingArea</c>
/// would, but can additionally host native children at absolute coordinates, which is what makes it
/// an <see cref="IContainerPeer"/>. The widget's "draw" and input signals become the toolkit's
/// paint/mouse/key/focus events, so every custom control renders through <see cref="GtkGraphics"/>
/// and drives the same event surface; our draw handler runs before GTK's default container draw, so
/// the owner-drawn background always ends up underneath the children. Like the other child peers it
/// is realized lazily: the widget, its event mask and its signal handlers are created the first time
/// the owning container drops it into its <c>GtkFixed</c>, and children added before that moment are
/// buffered and placed as soon as the widget exists. <see cref="GtkPopupPeer"/> derives from it,
/// hosting the same canvas widget inside a popup top-level for the light-dismiss surface.
/// </summary>
internal class GtkCanvasPeer : GtkControlPeer, ICanvasPeer, IFileDragSourcePeer, IVirtualFileDragSourcePeer {
  private const int GdkEventMask =
      NativeMethods.GDK_BUTTON_PRESS_MASK
      | NativeMethods.GDK_BUTTON_RELEASE_MASK
      | NativeMethods.GDK_POINTER_MOTION_MASK
      | NativeMethods.GDK_SCROLL_MASK
      | NativeMethods.GDK_SMOOTH_SCROLL_MASK
      | NativeMethods.GDK_KEY_PRESS_MASK
      | NativeMethods.GDK_KEY_RELEASE_MASK
      | NativeMethods.GDK_LEAVE_NOTIFY_MASK
      | NativeMethods.GDK_FOCUS_CHANGE_MASK;

  private bool _focusable = true;

  /// <summary>The canvas already connects motion and leave for its own mouse pipeline and feeds the
  /// pointer channel from there, so the base must not connect a second pair on the same widget.</summary>
  private protected override bool NeedsPointerSignals => false;

  /// <summary>Child peers hosted by this surface. Created on first use so leaf canvases (the
  /// overwhelming majority) pay nothing for the container role.</summary>
  private List<GtkControlPeer>? _children;

  /// <inheritdoc />
  public event EventHandler<PaintEventArgs>? Paint;

  /// <inheritdoc />
  public event EventHandler<MouseEventArgs>? MouseDown;

  /// <inheritdoc />
  public event EventHandler<MouseEventArgs>? MouseUp;

  /// <inheritdoc />
  public event EventHandler<MouseEventArgs>? MouseMove;

  /// <inheritdoc />
  public event EventHandler<MouseEventArgs>? MouseWheel;

  /// <inheritdoc />
  public event EventHandler? MouseLeave;

  /// <inheritdoc />
  public event EventHandler<KeyEventArgs>? KeyDown;

  /// <inheritdoc />
  public event EventHandler<KeyEventArgs>? KeyUp;

  /// <inheritdoc />
  public event EventHandler<KeyPressEventArgs>? KeyPress;

  /// <inheritdoc />
  protected override nint CreateWidget() {
    // A GtkFixed rather than a GtkDrawingArea: same "draw" signal, but it can also host native
    // children. GtkFixed is window-less by default, so give it its own GDK window (before
    // realization) to receive input, and app-paintable so the theme leaves the pixels to us.
    // A GtkFixed subclass whose accessible also publishes the control's element children (rows,
    // cells, nodes, items); see GtkAccessibility.
    var widget = GtkAccessibility.CreateCanvasWidget();
    NativeMethods.gtk_widget_set_has_window(widget, Bool(true));
    NativeMethods.gtk_widget_set_app_paintable(widget, Bool(true));
    return widget;
  }

  /// <inheritdoc />
  protected override void OnWidgetRealized() {
    if (_accessibleOwner is { } owner)
      GtkAccessibility.Attach(_widget, owner);

    NativeMethods.gtk_widget_set_can_focus(_widget, Bool(_focusable));
    NativeMethods.gtk_widget_add_events(_widget, GdkEventMask);

    // Place children that were added while this canvas had no widget of its own yet.
    if (_children is not null)
      foreach (var child in _children)
        child.Realize(_widget);

    var data = this.PinSelf();
    unsafe {
      // The "draw" pair brackets our own painting with a cairo clip so no OnPaint can bleed
      // past the control's rectangle. The allocation clamp that confines the native children
      // is the shared one on GtkControlPeer.
      Connect("draw", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnDraw, data);
      ConnectAfter("draw", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnDrawAfter, data);
      Connect("button-press-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnButtonPress, data);
      Connect("button-release-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnButtonRelease, data);
      Connect("motion-notify-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnMotion, data);
      Connect("scroll-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnScroll, data);
      Connect("leave-notify-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnLeave, data);
      Connect("grab-broken-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnGrabBroken, data);
      Connect("key-press-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnKeyPress, data);
      Connect("key-release-event", (nint)(delegate* unmanaged[Cdecl]<nint, nint, nint, int>)&OnKeyRelease, data);
    }
  }

  /// <summary>Connects one native signal to a Cdecl function pointer with this peer as user data.</summary>
  private void Connect(string signal, nint handler, nint data)
      => NativeMethods.g_signal_connect_data(_widget, signal, handler, data, 0, 0);

  /// <summary>Connects a handler that runs <em>after</em> the class closure — for "draw", after
  /// GTK has drawn the container's children.</summary>
  private void ConnectAfter(string signal, nint handler, nint data)
      => NativeMethods.g_signal_connect_data(_widget, signal, handler, data, 0, NativeMethods.G_CONNECT_AFTER);

  /// <inheritdoc />
  public void AddChild(IControlPeer child) {
    if (child is not GtkControlPeer peer)
      return;

    (_children ??= []).Add(peer);
    if (_widget != 0)
      peer.Realize(_widget);
  }

  /// <inheritdoc />
  /// <remarks>
  /// A GtkFixed paints and hit-tests its children in list order, so the child moves to the end of that list
  /// (held by a reference while it is out) and its own GDK window goes on top of its siblings'.
  /// </remarks>
  public void BringChildToFront(IControlPeer child) {
    if (child is not GtkControlPeer peer || _children is null || !_children.Remove(peer))
      return;

    _children.Add(peer);
    var widget = peer.WidgetHandle;
    if (_widget == 0 || widget == 0)
      return;

    var window = NativeMethods.gtk_widget_get_window(widget);
    if (window != 0 && NativeMethods.gtk_widget_get_has_window(widget) != 0)
      NativeMethods.gdk_window_raise(window);
  }

  /// <inheritdoc />
  public void RemoveChild(IControlPeer child) {
    // Drop the managed entry only; the child peer's own Dispose destroys the widget (which also
    // removes it from this GtkFixed). Leaving the entry would have a canvas re-realization re-add
    // a disposed peer.
    if (child is GtkControlPeer peer)
      _children?.Remove(peer);
  }

  /// <inheritdoc />
  public void Invalidate(Rectangle bounds) {
    if (_widget != 0)
      NativeMethods.gtk_widget_queue_draw_area(_widget, bounds.X, bounds.Y, bounds.Width, bounds.Height);
  }

  /// <inheritdoc />
  public void InvalidateAll() {
    if (_widget != 0)
      NativeMethods.gtk_widget_queue_draw(_widget);
  }

  /// <summary>The widget the drag-source signals were connected to, so each widget is wired once.</summary>
  private nint _dragSourceWidget;

  /// <inheritdoc />
  /// <remarks>An asynchronous GTK drag; see <see cref="GtkFileDragSource"/>.</remarks>
  public bool TryBeginFileDrag(string[] paths, DragDropEffects allowedEffects, Action<DragDropEffects> completed)
      => this.ConnectDragSource() && GtkFileDragSource.TryDrag(_widget, paths, allowedEffects, completed);

  /// <inheritdoc />
  /// <remarks>An asynchronous GTK drag offering direct save (XDS) and a URI list; see <see cref="GtkFileDragSource"/>.</remarks>
  public bool TryBeginVirtualFileDrag(VirtualFile[] files, DragDropEffects allowedEffects, Action<DragDropEffects> completed)
      => this.ConnectDragSource() && GtkFileDragSource.TryDragVirtual(_widget, files, allowedEffects, completed);

  /// <summary>Wires the drag-source signals to the current widget once; answers whether there is a widget.</summary>
  private bool ConnectDragSource() {
    if (_widget == 0)
      return false;

    if (_dragSourceWidget != _widget) {
      GtkFileDragSource.Connect(_widget);
      _dragSourceWidget = _widget;
    }

    return true;
  }

  /// <inheritdoc />
  public void SetFocusable(bool focusable) {
    _focusable = focusable;
    if (_widget != 0)
      NativeMethods.gtk_widget_set_can_focus(_widget, Bool(focusable));
  }

  // --- Event raisers (called from the native callbacks) ---------------------------------------

  // GTK 3 already double-buffers every "draw" dispatch (the cairo_t* targets an off-screen
  // surface GDK flips at the end of the frame), so no explicit buffer is needed here — only the
  // managed wrappers are cached and reused so a steady-state repaint allocates nothing.
  private GtkGraphics? _graphics;
  private PaintEventArgs? _paintArgs;

  /// <summary>
  /// Saves the cairo state and clips it to the control's client rectangle, so our own
  /// <see cref="Paint"/> cannot leave it.
  ///
  /// The clip comes from <see cref="GtkControlPeer._bounds"/> — the size the toolkit asked for —
  /// and deliberately not from the widget's allocation: <c>gtk_widget_set_size_request</c> only
  /// sets a <em>minimum</em>, so a GtkFixed hands this canvas the bounding box of its children
  /// whenever they overflow, and clipping to that would be clipping to the spill itself.
  /// This bounds our own drawing only — the native children are confined by
  /// <see cref="GtkControlPeer.ClampAllocation"/>, because GTK 3's draw marshaller wraps every handler in
  /// <c>cairo_save</c>/<c>cairo_restore</c> and so discards this clip before the children draw.
  /// </summary>
  private void ClipToClientRectangle(nint cr) {
    NativeMethods.cairo_save(cr);
    NativeMethods.cairo_rectangle(cr, 0, 0, _bounds.Width, _bounds.Height);
    NativeMethods.cairo_clip(cr);
  }

  /// <summary>Wraps the Cairo context and raises <see cref="Paint"/> for the invalidated region
  /// (the context's clip, which GDK set from the queued draw areas), falling back to the whole
  /// allocation when the clip is unbounded.</summary>
  private void RaisePaint(nint cr) {
    Rectangle clip;
    if (NativeMethods.gdk_cairo_get_clip_rectangle(cr, out var clipRect) != 0)
      clip = new Rectangle(clipRect.X, clipRect.Y, clipRect.Width, clipRect.Height);
    else {
      var width = NativeMethods.gtk_widget_get_allocated_width(_widget);
      var height = NativeMethods.gtk_widget_get_allocated_height(_widget);
      clip = new Rectangle(0, 0, width, height);
    }

    var graphics = _graphics ??= new GtkGraphics(cr);
    graphics.Bind(cr);
    var args = _paintArgs ??= new PaintEventArgs(graphics, clip);
    args.Reset(graphics, clip);
    Paint?.Invoke(this, args);
  }

  /// <inheritdoc />
  public void AttachAccessible(Control owner) {
    _accessibleOwner = owner;
    GtkAccessibility.Attach(_widget, owner); // a no-op until the widget exists; OnWidgetRealized repeats it
  }

  /// <inheritdoc />
  public void NotifyAccessible(AccessibleEvent kind, AccessibleObject element) => GtkAccessibility.Notify(_widget, kind, element);

  /// <summary>The control this canvas realizes, for the accessibility bridge.</summary>
  private Control? _accessibleOwner;

  /// <inheritdoc />
  public override void Dispose() {
    GtkAccessibility.Detach(_widget, _accessibleOwner);
    _graphics?.Dispose();
    _graphics = null;
    base.Dispose();
  }

  private void RaiseMouseDown(MouseButtons button, int x, int y, KeyModifiers modifiers, int clicks = 1)
      => MouseDown?.Invoke(this, new MouseEventArgs(button, x, y, 0, modifiers, clicks));

  private void RaiseMouseUp(MouseButtons button, int x, int y, KeyModifiers modifiers)
      => MouseUp?.Invoke(this, new MouseEventArgs(button, x, y, 0, modifiers));

  internal static MouseEventArgs MotionArgs(in GdkEventMotion e)
    => new(MouseButtons.None, (int)e.X, (int)e.Y, 0, ToModifiers(e.State));

  private void RaiseMouseMove(MouseEventArgs e) {
    MouseMove?.Invoke(this, e);
    this.RaisePointerMove(e);
  }

  private void RaiseMouseWheel(int delta, int x, int y, KeyModifiers modifiers)
      => MouseWheel?.Invoke(this, new MouseEventArgs(MouseButtons.None, x, y, delta, modifiers));

  /// <summary>Whole notches still owed from the fractional part of previous smooth-scroll events.</summary>
  private double _smoothScroll;

  /// <summary>Turns a smooth-scroll amount (positive downwards) into whole ±120 notches.</summary>
  private void RaiseSmoothScroll(double deltaY, int x, int y, KeyModifiers modifiers) {
    _smoothScroll -= deltaY;
    while (_smoothScroll >= 1) {
      _smoothScroll -= 1;
      this.RaiseMouseWheel(120, x, y, modifiers);
    }

    while (_smoothScroll <= -1) {
      _smoothScroll += 1;
      this.RaiseMouseWheel(-120, x, y, modifiers);
    }
  }

  private void RaiseMouseLeave() {
    MouseLeave?.Invoke(this, EventArgs.Empty);
    this.RaisePointerLeave();
  }

  /// <summary>Raises KeyDown and reports whether a handler consumed the key.</summary>
  private bool RaiseKeyDown(Keys key, KeyModifiers modifiers) {
    if (KeyDown is not { } handler)
      return false;

    var args = new KeyEventArgs(key, modifiers);
    handler(this, args);
    return args.Handled;
  }

  /// <summary>Raises KeyUp and reports whether a handler consumed the key.</summary>
  private bool RaiseKeyUp(Keys key, KeyModifiers modifiers) {
    if (KeyUp is not { } handler)
      return false;

    var args = new KeyEventArgs(key, modifiers);
    handler(this, args);
    return args.Handled;
  }

  /// <summary>Raises KeyPress and reports whether a handler consumed the character.</summary>
  private bool RaiseKeyPress(char keyChar) {
    if (KeyPress is not { } handler)
      return false;

    var args = new KeyPressEventArgs(keyChar);
    handler(this, args);
    return args.Handled;
  }

  // --- Mapping helpers ------------------------------------------------------------------------

  /// <summary>Maps a GDK button number to a <see cref="MouseButtons"/> value.</summary>
  /// <remarks>
  /// GDK numbers the side buttons 8 and 9, straight after the scroll axes that used to be buttons
  /// 4 through 7. A mouse that has them sends nothing else, so leaving them unmapped is what made
  /// the thumb buttons do nothing at all.
  /// </remarks>
  internal static MouseButtons ToButton(uint button) => button switch {
    1 => MouseButtons.Left,
    2 => MouseButtons.Middle,
    3 => MouseButtons.Right,
    8 => MouseButtons.XButton1,
    9 => MouseButtons.XButton2,
    _ => MouseButtons.None,
  };

  /// <summary>Maps a GDK modifier mask to <see cref="KeyModifiers"/>.</summary>
  internal static KeyModifiers ToModifiers(uint state) {
    var modifiers = KeyModifiers.None;
    if ((state & NativeMethods.GDK_SHIFT_MASK) != 0)
      modifiers |= KeyModifiers.Shift;
    if ((state & NativeMethods.GDK_CONTROL_MASK) != 0)
      modifiers |= KeyModifiers.Control;
    if ((state & NativeMethods.GDK_MOD1_MASK) != 0)
      modifiers |= KeyModifiers.Alt;
    return modifiers;
  }

  /// <summary>
  /// Maps a key event to the physical key the Windows Forms contract describes. <see cref="Keys.D2"/>
  /// names the key marked 2 whatever Shift does to it, but GDK reports the symbol the layout
  /// produces: Shift+2 is <c>@</c> on a US layout, and on AZERTY the unshifted digit row is
  /// <c>&amp; é " …</c>. Either way the event mapped to nothing, so Ctrl+Shift+2 and every other
  /// shifted-digit accelerator never fired. When the symbol maps to nothing, the same physical key
  /// is looked up at the other shift level.
  /// </summary>
  internal static Keys ToKey(in GdkEventKey e) {
    var key = ToKey(e.KeyVal);
    if (key != Keys.None)
      return key;

    var keymap = NativeMethods.gdk_keymap_get_for_display(NativeMethods.gdk_display_get_default());
    if (keymap == 0)
      return Keys.None;

    return NativeMethods.gdk_keymap_translate_keyboard_state(
        keymap, e.HardwareKeycode, e.State ^ NativeMethods.GDK_SHIFT_MASK, e.Group,
        out var otherLevel, out _, out _, out _) != 0
        ? ToKey(e.KeyVal, otherLevel)
        : Keys.None;
  }

  /// <summary>
  /// The key for <paramref name="keyval"/>, or — when it maps to nothing — for the same physical
  /// key's symbol at the other shift level, <paramref name="otherLevelKeyval"/>, if that is a digit.
  /// Only digits are recovered this way: letters already map at both levels, and a symbol that
  /// changes into another symbol names no <see cref="Keys"/> member either way.
  /// </summary>
  internal static Keys ToKey(uint keyval, uint otherLevelKeyval) {
    var key = ToKey(keyval);
    if (key != Keys.None)
      return key;

    var other = ToKey(otherLevelKeyval);
    return other is >= Keys.D0 and <= Keys.D9 || IsOemKey(other) ? other : Keys.None;
  }

  /// <summary>Whether <paramref name="key"/> is one of the punctuation keys mapped by symbol.</summary>
  private static bool IsOemKey(Keys key) => key is >= Keys.OemSemicolon and <= Keys.Oemtilde or >= Keys.OemOpenBrackets and <= Keys.OemQuotes;

  /// <summary>Maps a GDK key symbol to the toolkit's <see cref="Keys"/> (or <see cref="Keys.None"/>).</summary>
  internal static Keys ToKey(uint keyval) => keyval switch {
    NativeMethods.GDK_KEY_BackSpace => Keys.Back,
    NativeMethods.GDK_KEY_Tab or NativeMethods.GDK_KEY_ISO_Left_Tab => Keys.Tab,
    NativeMethods.GDK_KEY_Return or NativeMethods.GDK_KEY_KP_Enter => Keys.Enter,
    NativeMethods.GDK_KEY_Escape => Keys.Escape,
    NativeMethods.GDK_KEY_space => Keys.Space,
    NativeMethods.GDK_KEY_Page_Up => Keys.PageUp,
    NativeMethods.GDK_KEY_Page_Down => Keys.PageDown,
    NativeMethods.GDK_KEY_End => Keys.End,
    NativeMethods.GDK_KEY_Home => Keys.Home,
    NativeMethods.GDK_KEY_Left => Keys.Left,
    NativeMethods.GDK_KEY_Up => Keys.Up,
    NativeMethods.GDK_KEY_Right => Keys.Right,
    NativeMethods.GDK_KEY_Down => Keys.Down,
    NativeMethods.GDK_KEY_Insert => Keys.Insert,
    NativeMethods.GDK_KEY_Delete => Keys.Delete,
    NativeMethods.GDK_KEY_asterisk or NativeMethods.GDK_KEY_KP_Multiply => Keys.Multiply,
    NativeMethods.GDK_KEY_plus or NativeMethods.GDK_KEY_KP_Add => Keys.Add,
    NativeMethods.GDK_KEY_minus or NativeMethods.GDK_KEY_KP_Subtract => Keys.Subtract,
    NativeMethods.GDK_KEY_KP_Divide => Keys.Divide,

    // The modifier keys themselves, as Win32 reports VK_SHIFT, VK_CONTROL and VK_MENU: without them a
    // bare Alt press or release reaches controls as Keys.None and cannot be told from any other key.
    NativeMethods.GDK_KEY_Shift_L or NativeMethods.GDK_KEY_Shift_R => Keys.ShiftKey,
    NativeMethods.GDK_KEY_Control_L or NativeMethods.GDK_KEY_Control_R => Keys.ControlKey,
    NativeMethods.GDK_KEY_Alt_L or NativeMethods.GDK_KEY_Alt_R => Keys.Menu,

    // The unshifted punctuation of the US layout names the OEM key it sits on, as Win32's VK_OEM_*
    // codes do; a shifted symbol (? : < {) is recovered through the other shift level.
    ';' => Keys.OemSemicolon,
    ',' => Keys.Oemcomma,
    '.' => Keys.OemPeriod,
    '/' => Keys.OemQuestion,
    '`' => Keys.Oemtilde,
    '[' => Keys.OemOpenBrackets,
    '\\' => Keys.OemPipe,
    ']' => Keys.OemCloseBrackets,
    '\'' => Keys.OemQuotes,

    // F1..F12 are contiguous in both numberings, so the block maps as one range: without this
    // F2 — the grid's documented edit gesture — never reaches any control on GTK.
    >= NativeMethods.GDK_KEY_F1 and <= NativeMethods.GDK_KEY_F12
        => Keys.F1 + (int)(keyval - NativeMethods.GDK_KEY_F1),

    // Letters and digits carry their (uppercased) ASCII code, matching the Win32 virtual-key numbering.
    >= 'a' and <= 'z' => (Keys)(keyval - 0x20),
    >= 'A' and <= 'Z' => (Keys)keyval,
    >= '0' and <= '9' => (Keys)keyval,
    _ => Keys.None,
  };

  /// <summary>Recovers the peer bound to a native callback's <c>user_data</c>.</summary>
  private static GtkCanvasPeer? FromData(nint userData)
      => userData != 0 && GCHandle.FromIntPtr(userData).Target is GtkCanvasPeer peer ? peer : null;

  // --- Native callbacks (Cdecl, gboolean-returning) -------------------------------------------
  //
  // Event-routing policy. GTK hands an unhandled event to every ancestor widget in turn
  // (gtk_propagate_event) WITHOUT retranslating its coordinates, so an ancestor canvas would
  // re-interpret the child's client point as its own — a press at child-relative (10,5) inside a
  // TabPage would be hit-tested by the TabControl into its header strip. Pointer events therefore
  // return GDK_EVENT_STOP: the innermost canvas is the control at that pixel, exactly like a native
  // GtkButton or GtkEntry, and no ancestor has any business seeing them.
  //
  // Two deliberate exceptions keep returning GDK_EVENT_PROPAGATE:
  //   * "draw", so GtkFixed's default container handler still paints the native children on top of
  //     the owner-drawn background;
  //   * "scroll-event", so a control that does not scroll lets a scrollable ancestor take the wheel
  //     (the Windows Forms contract). This is safe precisely because every wheel handler in the
  //     toolkit reads only MouseEventArgs.Delta and never the coordinates.
  // Key events stop only once a managed handler has set Handled, which keeps unconsumed keys
  // bubbling to the form's dialog-key chain and to the popup surface's Escape dismissal.

  /// <summary>Native "draw" handler: <c>gboolean (GtkWidget*, cairo_t*, gpointer)</c>. Clips the
  /// context to the client rectangle for the duration of our own painting; the children are
  /// bounded by <see cref="GtkControlPeer.ClampAllocation"/>, not by this clip.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnDraw(nint widget, nint cr, nint userData) {
    try {
      if (FromData(userData) is not { } peer)
        return 0;

      peer.ClipToClientRectangle(cr);
      peer.RaisePaint(cr);
      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "draw" handler connected with <c>G_CONNECT_AFTER</c>: balances the
  /// <c>cairo_save</c> that <see cref="OnDraw"/> took, once the children have been drawn.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnDrawAfter(nint widget, nint cr, nint userData) {
    try {
      if (FromData(userData) is not null)
        NativeMethods.cairo_restore(cr);

      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>
  /// Whether a pointer event of the GDK window <paramref name="window"/> is not this surface's. GTK passes an event a
  /// child widget did not consume on to the widget around it, still at the child's coordinates.
  /// </summary>
  private protected virtual bool IgnoresPointerOf(nint window) => false;

  /// <summary>Native "button-press-event" handler: <c>gboolean (GtkWidget*, GdkEventButton*, gpointer)</c>.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnButtonPress(nint widget, nint eventPtr, nint userData) {
    try {
      var peer = FromData(userData);
      if (peer is not null) {
        unsafe {
          ref var e = ref Unsafe.AsRef<GdkEventButton>((void*)eventPtr);
          if (peer.IgnoresPointerOf(e.Window))
            return 0;

          // GDK follows the second press of a double click with a summary event describing the
          // whole gesture. It is passed on rather than dropped — controls that toggle on the
          // second press expect it — but it is labelled, so a control acting once per press can
          // tell the echo from a press of its own.
          var clicks = e.Type switch {
            _Gdk2ButtonPress => 2,
            _Gdk3ButtonPress => 3,
            _ => 1,
          };
          peer.RaiseMouseDown(ToButton(e.Button), (int)e.X, (int)e.Y, ToModifiers(e.State), clicks);
        }
      }

      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>GdkEventType.GDK_2BUTTON_PRESS — the "and that was a double click" summary.</summary>
  private const int _Gdk2ButtonPress = 5;

  /// <summary>GdkEventType.GDK_3BUTTON_PRESS — likewise for a triple.</summary>
  private const int _Gdk3ButtonPress = 6;

  /// <summary>Native "button-release-event" handler.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnButtonRelease(nint widget, nint eventPtr, nint userData) {
    try {
      var peer = FromData(userData);
      if (peer is not null) {
        unsafe {
          ref var e = ref Unsafe.AsRef<GdkEventButton>((void*)eventPtr);
          if (peer.IgnoresPointerOf(e.Window))
            return 0;

          peer.RaiseMouseUp(ToButton(e.Button), (int)e.X, (int)e.Y, ToModifiers(e.State));
        }
      }

      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "motion-notify-event" handler.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnMotion(nint widget, nint eventPtr, nint userData) {
    try {
      var peer = FromData(userData);
      if (peer is not null) {
        unsafe {
          ref var e = ref Unsafe.AsRef<GdkEventMotion>((void*)eventPtr);
          if (peer.IgnoresPointerOf(e.Window))
            return 0;

          peer.RaiseMouseMove(MotionArgs(in e));
        }
      }

      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>
  /// Native "scroll-event" handler: maps the wheel to the Windows Forms ±120-per-notch delta.
  ///
  /// Both GDK forms are honored. The discrete <c>GDK_SCROLL_UP</c>/<c>_DOWN</c> pair is one notch
  /// each; <c>GDK_SCROLL_SMOOTH</c> — what XI2 and Wayland deliver for a real wheel, and what a
  /// touchpad delivers exclusively — instead carries a continuous <c>delta_y</c>, positive
  /// downwards. Its fractions are accumulated so a touchpad's sub-notch steps are neither lost nor
  /// magnified into a full notch each.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnScroll(nint widget, nint eventPtr, nint userData) {
    try {
      var peer = FromData(userData);
      if (peer is not null) {
        unsafe {
          ref var e = ref Unsafe.AsRef<GdkEventScroll>((void*)eventPtr);
          if (e.Direction == NativeMethods.GDK_SCROLL_SMOOTH)
            peer.RaiseSmoothScroll(e.DeltaY, (int)e.X, (int)e.Y, ToModifiers(e.State));
          else {
            var delta = e.Direction switch {
              NativeMethods.GDK_SCROLL_UP => 120,
              NativeMethods.GDK_SCROLL_DOWN => -120,
              _ => 0,
            };
            if (delta != 0)
              peer.RaiseMouseWheel(delta, (int)e.X, (int)e.Y, ToModifiers(e.State));
          }
        }
      }

      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "leave-notify-event" handler.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnLeave(nint widget, nint eventPtr, nint userData) {
    try {
      var peer = FromData(userData);
      if (peer is null)
        return 0;

      peer.RaiseMouseLeave();
      return 1;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <inheritdoc/>
  public event EventHandler? CaptureLost;

  /// <summary>
  /// Native "grab-broken-event": the implicit grab of a press (or a grab of ours) was taken by another
  /// window or broken by the window system, so the press sees no release. Answers FALSE so GTK's own
  /// handling still runs.
  /// </summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnGrabBroken(nint widget, nint eventPtr, nint userData) {
    try {
      try {
        if (FromData(userData) is { } peer)
          peer.CaptureLost?.Invoke(peer, EventArgs.Empty);
      } catch {
        // An exception must not unwind into GTK's C frames.
      }

      return 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>
  /// The character a key types, as <c>TranslateMessage</c> makes it for <c>WM_CHAR</c>; <c>'\0'</c> for a key that
  /// types none. Enter, Backspace, Tab and Escape type their control character, Control with a letter its control code.
  /// </summary>
  internal static char TypedCharacter(uint keyval, KeyModifiers modifiers) {
    var control = (modifiers & KeyModifiers.Control) != 0;
    switch (keyval) {
      case NativeMethods.GDK_KEY_Return or NativeMethods.GDK_KEY_KP_Enter: return control ? '\n' : '\r';
      case NativeMethods.GDK_KEY_BackSpace: return control ? '\x7f' : '\b';
      case NativeMethods.GDK_KEY_Tab or NativeMethods.GDK_KEY_ISO_Left_Tab: return control ? '\0' : '\t';
      case NativeMethods.GDK_KEY_Escape: return '\x1b';
    }

    var code = NativeMethods.gdk_keyval_to_unicode(keyval);
    if (code is < 0x20 or 0x7F or > 0xFFFF)
      return '\0';

    var typed = (char)code;
    return control && (modifiers & KeyModifiers.Alt) == 0 && char.IsAsciiLetter(typed) ? (char)(char.ToUpperInvariant(typed) - '@') : typed;
  }

  /// <summary>Native "key-press-event" handler: raises KeyDown and, for a key that types a character, KeyPress.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnKeyPress(nint widget, nint eventPtr, nint userData) {
    try {
      var peer = FromData(userData);
      if (peer is null)
        return 0;

      bool handled;
      unsafe {
        ref var e = ref Unsafe.AsRef<GdkEventKey>((void*)eventPtr);
        handled = peer.RaiseKeyDown(ToKey(in e), ToModifiers(e.State));

        // The key may have closed the window it went to.
        if (peer._widget != 0 && TypedCharacter(e.KeyVal, ToModifiers(e.State)) is not '\0' and var typed)
          handled |= peer.RaiseKeyPress(typed);
      }

      return handled ? 1 : 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>Native "key-release-event" handler.</summary>
  [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
  private static int OnKeyRelease(nint widget, nint eventPtr, nint userData) {
    try {
      var peer = FromData(userData);
      if (peer is null)
        return 0;

      bool handled;
      unsafe {
        ref var e = ref Unsafe.AsRef<GdkEventKey>((void*)eventPtr);
        handled = peer.RaiseKeyUp(ToKey(in e), ToModifiers(e.State));
      }

      return handled ? 1 : 0;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }
}
