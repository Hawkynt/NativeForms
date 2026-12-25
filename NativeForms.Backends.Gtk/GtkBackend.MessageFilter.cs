using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

// Application.AddMessageFilter on GTK (#578). GDK hands every event to one handler, which GTK sets to
// gtk_main_do_event; the backend puts its own in front. While a filter is installed it synthesizes the Windows
// input messages from key, button, motion and scroll events (InputMessages), and a swallowed message drops the
// event before GTK dispatches it. With no filter the event goes straight on.
public sealed partial class GtkBackend {
  private const int GDK_MOTION_NOTIFY = 3;
  private const int GDK_2BUTTON_PRESS = 5;
  private const int GDK_3BUTTON_PRESS = 6;
  private const int GDK_BUTTON_RELEASE = 7;
  private const int GDK_KEY_PRESS = 8;
  private const int GDK_KEY_RELEASE = 9;
  private const int GDK_SCROLL = 31;
  private const uint GDK_BUTTON2_MASK = 1 << 9;
  private const uint GDK_BUTTON3_MASK = 1 << 10;

  /// <summary>The hardware key that went down last and is still down, to tell auto-repeat from a new press.</summary>
  private static ushort _keyDown;

  /// <summary>Puts <see cref="OnGdkEvent"/> ahead of GTK's own dispatch; called once, after <c>gtk_init</c>.</summary>
  private static unsafe void HookMessageFilters()
    => GtkMessageNative.gdk_event_handler_set(&OnGdkEvent, 0, 0);

  /// <summary>GTK hands the input of realized forms and native controls to their <c>WndProc</c> as synthesized messages.</summary>
  public bool SynthesizesWindowMessages => true;

  [UnmanagedCallersOnly]
  private static void OnGdkEvent(nint gdkEvent, nint data) {
    try {
      if (InputMessages.IsWanted && Filter(gdkEvent))
        return;

      NativeMethods.gtk_main_do_event(gdkEvent);
    } catch (Exception exception) {
      // As a throwing filter on Win32: reported, and the event counts as consumed.
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>
  /// Offers the messages <paramref name="gdkEvent"/> stands for to the filters, then to the <c>WndProc</c> of the form
  /// or native control they are for; answers whether one swallowed it.
  /// </summary>
  internal static unsafe bool Filter(nint gdkEvent) {
    var type = *(int*)gdkEvent;
    switch (type) {
      case GDK_KEY_PRESS or GDK_KEY_RELEASE: {
        ref var e = ref Unsafe.AsRef<GdkEventKey>((void*)gdkEvent);
        var target = FocusOf(GtkMessageNative.gtk_get_event_widget(gdkEvent));
        var key = GtkCanvasPeer.ToKey(in e);
        var modifiers = GtkCanvasPeer.ToModifiers(e.State);
        if (type == GDK_KEY_RELEASE) {
          if (_keyDown == e.HardwareKeycode)
            _keyDown = 0;
          return key != Keys.None && InputMessages.KeyUp(target, key, modifiers, OwnerOf(target));
        }

        var repeat = _keyDown == e.HardwareKeycode;
        _keyDown = e.HardwareKeycode;
        return key != Keys.None && InputMessages.KeyDown(target, key, modifiers, Typed(e.KeyVal, modifiers), repeat, OwnerOf(target));
      }

      case NativeMethods.GDK_BUTTON_PRESS or GDK_2BUTTON_PRESS or GDK_3BUTTON_PRESS or GDK_BUTTON_RELEASE: {
        ref var e = ref Unsafe.AsRef<GdkEventButton>((void*)gdkEvent);
        var button = e.Button switch {
          1 => MouseButtons.Left,
          2 => MouseButtons.Middle,
          3 => MouseButtons.Right,
          8 => MouseButtons.XButton1,
          9 => MouseButtons.XButton2,
          _ => MouseButtons.None,
        };
        var release = type == GDK_BUTTON_RELEASE;

        // GDK's state is the one before the event; Windows reports the buttons held after it.
        var held = release ? Held(e.State) & ~button : Held(e.State) | button;
        var msg = InputMessages.ButtonMessage(button, type == GDK_2BUTTON_PRESS ? 2 : 1, release);
        var widget = GtkMessageNative.gtk_get_event_widget(gdkEvent);
        return InputMessages.Mouse(widget, msg, held, GtkCanvasPeer.ToModifiers(e.State), new((int)e.X, (int)e.Y), button, OwnerOf(widget));
      }

      case GDK_MOTION_NOTIFY: {
        ref var e = ref Unsafe.AsRef<GdkEventMotion>((void*)gdkEvent);
        var widget = GtkMessageNative.gtk_get_event_widget(gdkEvent);
        return InputMessages.Mouse(widget, InputMessages.WM_MOUSEMOVE, Held(e.State), GtkCanvasPeer.ToModifiers(e.State),
          new((int)e.X, (int)e.Y), owner: OwnerOf(widget));
      }

      case GDK_SCROLL: {
        ref var e = ref Unsafe.AsRef<GdkEventScroll>((void*)gdkEvent);
        var (delta, horizontal) = e.Direction switch {
          NativeMethods.GDK_SCROLL_UP => (120, false),
          NativeMethods.GDK_SCROLL_DOWN => (-120, false),
          2 => (-120, true), // GDK_SCROLL_LEFT
          3 => (120, true), // GDK_SCROLL_RIGHT
          _ => e.DeltaY != 0 ? ((int)(-e.DeltaY * 120), false) : ((int)(e.DeltaX * 120), true),
        };
        var widget = GtkMessageNative.gtk_get_event_widget(gdkEvent);
        return delta != 0 && InputMessages.Wheel(widget, delta, horizontal, Held(e.State),
          GtkCanvasPeer.ToModifiers(e.State), new((int)e.XRoot, (int)e.YRoot), OwnerOf(widget));
      }

      default:
        return false;
    }
  }

  /// <summary>The widget with the keyboard focus in <paramref name="widget"/>'s window, where Windows sends the key; else the widget.</summary>
  /// <summary>
  /// The widget of the control <paramref name="widget"/> belongs to — itself, or the nearest container that is a
  /// control's, such as the scrolled window around a multiline box's text view or a form's window around its client
  /// area — so the message reaches that control's <c>WndProc</c>; 0 for none.
  /// </summary>
  private static nint OwnerOf(nint widget) {
    if (!Control.HasWindowMessageTargets)
      return 0;

    for (var depth = 0; widget != 0 && depth < 32; ++depth) {
      if (Control.IsMessageTarget(widget))
        return widget;

      widget = GtkMessageNative.gtk_widget_get_parent(widget);
    }

    return 0;
  }

  private static nint FocusOf(nint widget) {
    if (widget == 0)
      return 0;

    var toplevel = NativeMethods.gtk_widget_get_toplevel(widget);
    var focus = toplevel != 0 && GtkMessageNative.gtk_widget_is_toplevel(toplevel) != 0 ? NativeMethods.gtk_window_get_focus(toplevel) : 0;
    return focus != 0 ? focus : widget;
  }

  /// <summary>The character a key types, as <c>TranslateMessage</c> makes it: Control with a letter types its control code.</summary>
  private static char Typed(uint keyval, KeyModifiers modifiers) {
    var code = NativeMethods.gdk_keyval_to_unicode(keyval);
    if (code is 0 or > 0xFFFF)
      return '\0';

    var typed = (char)code;
    return (modifiers & KeyModifiers.Control) != 0 && char.IsAsciiLetter(typed) ? (char)(char.ToUpperInvariant(typed) - '@') : typed;
  }

  /// <summary>The buttons a GDK modifier state holds down.</summary>
  private static MouseButtons Held(uint state) {
    var held = MouseButtons.None;
    if ((state & NativeMethods.GDK_BUTTON1_MASK) != 0)
      held |= MouseButtons.Left;
    if ((state & GDK_BUTTON2_MASK) != 0)
      held |= MouseButtons.Middle;
    if ((state & GDK_BUTTON3_MASK) != 0)
      held |= MouseButtons.Right;
    return held;
  }
}

internal static unsafe partial class GtkMessageNative {
  private const string Gtk = "libgtk-3.so.0";
  private const string Gdk = "libgdk-3.so.0";

  /// <summary>Sets the function GDK passes every event to (GTK's is <c>gtk_main_do_event</c>).</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_event_handler_set(delegate* unmanaged<nint, nint, void> func, nint data, nint notify);

  /// <summary>The widget an event's window belongs to, or zero.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_get_event_widget(nint gdkEvent);

  [LibraryImport(Gtk)]
  internal static partial int gtk_widget_is_toplevel(nint widget);

  /// <summary>The widget's parent container, or zero for a toplevel.</summary>
  [LibraryImport(Gtk)]
  internal static partial nint gtk_widget_get_parent(nint widget);
}
