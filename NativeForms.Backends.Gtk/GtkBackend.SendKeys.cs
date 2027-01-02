using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Gtk;

// SendKeys as real keystrokes (#578): one GdkEventKey per press and release, put on the GDK queue for the window of
// the form the user works in, so the keys pass GDK's event handler (the message filters, WndProc), GTK's dispatch,
// input methods, key bindings, accelerators and mnemonics as typed ones do — on X11 and Wayland alike, which XTest
// would not.
public sealed partial class GtkBackend {

  /// <inheritdoc/>
  /// <remarks>
  /// Declines — and the core delivers to the focused control — when there is no form window to type into, or when a
  /// key has no GDK symbol; then nothing is queued.
  /// </remarks>
  public bool SendKeys(ReadOnlySpan<KeyStroke> strokes) {
    EnsureInitialized();
    if (Hawkynt.NativeForms.SendKeys.TargetForm() is not { Handle: not 0 } form)
      return false;

    var window = NativeMethods.gtk_widget_get_window(form.Handle);
    if (window == 0)
      return false;

    foreach (var stroke in strokes)
      if (KeyvalOf(stroke) == 0)
        return false;

    var display = NativeMethods.gdk_display_get_default();
    var keymap = display == 0 ? 0 : NativeMethods.gdk_keymap_get_for_display(display);
    var keyboard = display == 0 ? 0 : GtkKeyNative.gdk_seat_get_keyboard(NativeMethods.gdk_display_get_default_seat(display));
    var state = 0u;
    foreach (var stroke in strokes) {
      var keyval = KeyvalOf(stroke);
      var (keycode, shifted) = KeycodeOf(keymap, keyval);

      // A virtual key types what its key types under the modifiers held, as the keyboard would: Shift+A is 'A'.
      if (stroke.Key != Keys.None && keycode != 0 && (state & NativeMethods.GDK_SHIFT_MASK) != 0
          && NativeMethods.gdk_keymap_translate_keyboard_state(keymap, keycode, state, 0, out var translated, out _, out _, out _) != 0)
        keyval = translated;

      // GDK reports the modifiers held before the event, so a modifier's own press carries the state without it.
      var eventState = state | (stroke.Key == Keys.None && shifted ? NativeMethods.GDK_SHIFT_MASK : 0);
      Put(window, keyboard, stroke.Down ? GDK_KEY_PRESS : GDK_KEY_RELEASE, keyval, keycode, eventState);
      var modifier = ModifierMask(stroke.Key);
      state = stroke.Down ? state | modifier : state & ~modifier;
    }

    return true;
  }

  /// <summary>The GDK modifier bit a modifier key sets, or 0.</summary>
  private static uint ModifierMask(Keys key) => key switch {
    Keys.ShiftKey => NativeMethods.GDK_SHIFT_MASK,
    Keys.ControlKey => NativeMethods.GDK_CONTROL_MASK,
    Keys.Menu => NativeMethods.GDK_MOD1_MASK,
    _ => 0,
  };

  /// <summary>The key symbol a stroke sends: its virtual key's, or the symbol of the character it types; 0 for none.</summary>
  internal static uint KeyvalOf(KeyStroke stroke) => stroke.Key != Keys.None
    ? KeyvalOf(stroke.Key)
    : stroke.Character switch {
      '\r' or '\n' => NativeMethods.GDK_KEY_Return,
      '\t' => NativeMethods.GDK_KEY_Tab,
      '\b' => NativeMethods.GDK_KEY_BackSpace,
      '\x1b' => NativeMethods.GDK_KEY_Escape,
      '\0' => 0,
      var c => GtkKeyNative.gdk_unicode_to_keyval(c),
    };

  /// <summary>The key symbol of a virtual key — the unshifted one of a letter, digit or US punctuation key; 0 for none.</summary>
  /// <remarks>The inverse of <see cref="GtkCanvasPeer.ToKey(uint)"/>, with the keys only <c>SendKeys</c> names added.</remarks>
  internal static uint KeyvalOf(Keys key) => key switch {
    Keys.Back => NativeMethods.GDK_KEY_BackSpace,
    Keys.Tab => NativeMethods.GDK_KEY_Tab,
    Keys.Enter => NativeMethods.GDK_KEY_Return,
    Keys.Escape => NativeMethods.GDK_KEY_Escape,
    Keys.Space => NativeMethods.GDK_KEY_space,
    Keys.PageUp => NativeMethods.GDK_KEY_Page_Up,
    Keys.PageDown => NativeMethods.GDK_KEY_Page_Down,
    Keys.End => NativeMethods.GDK_KEY_End,
    Keys.Home => NativeMethods.GDK_KEY_Home,
    Keys.Left => NativeMethods.GDK_KEY_Left,
    Keys.Up => NativeMethods.GDK_KEY_Up,
    Keys.Right => NativeMethods.GDK_KEY_Right,
    Keys.Down => NativeMethods.GDK_KEY_Down,
    Keys.Insert => NativeMethods.GDK_KEY_Insert,
    Keys.Delete => NativeMethods.GDK_KEY_Delete,
    Keys.Multiply => NativeMethods.GDK_KEY_KP_Multiply,
    Keys.Add => NativeMethods.GDK_KEY_KP_Add,
    Keys.Subtract => NativeMethods.GDK_KEY_KP_Subtract,
    Keys.Divide => NativeMethods.GDK_KEY_KP_Divide,
    Keys.Decimal => 0xffae, // GDK_KEY_KP_Decimal
    >= Keys.NumPad0 and <= Keys.NumPad9 => 0xffb0 + (uint)(key - Keys.NumPad0), // GDK_KEY_KP_0 …
    Keys.ShiftKey => NativeMethods.GDK_KEY_Shift_L,
    Keys.ControlKey => NativeMethods.GDK_KEY_Control_L,
    Keys.Menu => NativeMethods.GDK_KEY_Alt_L,
    Keys.CapsLock => 0xffe5, // GDK_KEY_Caps_Lock
    Keys.NumLock => 0xff7f, // GDK_KEY_Num_Lock
    Keys.Scroll => 0xff14, // GDK_KEY_Scroll_Lock
    Keys.PrintScreen => 0xff61, // GDK_KEY_Print
    Keys.Cancel => 0xff6b, // GDK_KEY_Break
    Keys.Pause => 0xff13, // GDK_KEY_Pause
    Keys.Help => 0xff6a, // GDK_KEY_Help
    Keys.Apps => 0xff67, // GDK_KEY_Menu
    Keys.LWin => 0xffeb, // GDK_KEY_Super_L
    Keys.RWin => 0xffec, // GDK_KEY_Super_R
    >= Keys.F1 and <= Keys.F24 => NativeMethods.GDK_KEY_F1 + (uint)(key - Keys.F1),
    >= Keys.A and <= Keys.Z => (uint)key + 0x20,
    >= Keys.D0 and <= Keys.D9 => (uint)key,
    Keys.OemSemicolon => ';',
    Keys.Oemplus => '=',
    Keys.Oemcomma => ',',
    Keys.OemMinus => '-',
    Keys.OemPeriod => '.',
    Keys.OemQuestion => '/',
    Keys.Oemtilde => '`',
    Keys.OemOpenBrackets => '[',
    Keys.OemPipe => '\\',
    Keys.OemCloseBrackets => ']',
    Keys.OemQuotes => '\'',
    _ => 0,
  };

  /// <summary>The hardware keycode the live keymap puts <paramref name="keyval"/> on, and whether it takes Shift there; 0 when no key has it.</summary>
  private static unsafe (ushort Keycode, bool Shifted) KeycodeOf(nint keymap, uint keyval) {
    if (keymap == 0 || GtkKeyNative.gdk_keymap_get_entries_for_keyval(keymap, keyval, out var keys, out var count) == 0 || count <= 0)
      return (0, false);

    ref var first = ref Unsafe.AsRef<GdkKeymapKey>((void*)keys);
    var result = ((ushort)first.Keycode, first.Level == 1);
    NativeMethods.g_free(keys);
    return result;
  }

  /// <summary>Queues one key event for <paramref name="window"/>; GDK takes its own copy.</summary>
  private static unsafe void Put(nint window, nint keyboard, int type, uint keyval, ushort keycode, uint state) {
    var evt = GtkKeyNative.gdk_event_new(type);
    ref var key = ref Unsafe.AsRef<GdkEventKey>((void*)evt);
    key.Window = NativeMethods.g_object_ref(window); // the event owns a reference, released by gdk_event_free
    key.SendEvent = 1;
    key.Time = (uint)Environment.TickCount64;
    key.State = state;
    key.KeyVal = keyval;
    key.HardwareKeycode = keycode;
    if (keyboard != 0)
      GtkKeyNative.gdk_event_set_device(evt, keyboard);

    GtkKeyNative.gdk_event_put(evt);
    NativeMethods.gdk_event_free(evt);
  }

  /// <summary>One entry of the array <c>gdk_keymap_get_entries_for_keyval</c> fills.</summary>
  [StructLayout(LayoutKind.Sequential)]
  private partial struct GdkKeymapKey {
    public uint Keycode;
    public int Group;
    public int Level;
  }
}

internal static partial class GtkKeyNative {
  private const string Gdk = "libgdk-3.so.0";

  [LibraryImport(Gdk)]
  internal static partial nint gdk_event_new(int type);

  /// <summary>Appends a copy of the event to the display's queue.</summary>
  [LibraryImport(Gdk)]
  internal static partial void gdk_event_put(nint gdkEvent);

  [LibraryImport(Gdk)]
  internal static partial void gdk_event_set_device(nint gdkEvent, nint device);

  [LibraryImport(Gdk)]
  internal static partial nint gdk_seat_get_keyboard(nint seat);

  [LibraryImport(Gdk)]
  internal static partial uint gdk_unicode_to_keyval(uint wc);

  [LibraryImport(Gdk)]
  internal static partial int gdk_keymap_get_entries_for_keyval(nint keymap, uint keyval, out nint keys, out int count);
}
