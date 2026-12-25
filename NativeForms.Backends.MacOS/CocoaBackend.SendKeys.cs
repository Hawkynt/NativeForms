using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.MacOS;

// SendKeys as real keystrokes (#578): one CGEvent per press and release — the ANSI virtual key code, the modifier
// flags of the Shift, Control (Command, as the toolkit maps it) and Alt strokes before it, the Unicode string of a
// typed character — turned into an NSEvent and posted to the application's own queue. The loop then takes it like
// a typed key: the interception (filters, WndProc, popups), the key window's first responder, input methods and
// key equivalents. Posting to the own queue needs no accessibility permission, which CGEventPost would.
public sealed partial class CocoaBackend {
  /// <summary><c>kCGEventFlagMaskShift</c>, <c>kCGEventFlagMaskAlternate</c> and <c>kCGEventFlagMaskCommand</c>.</summary>
  private const ulong _FlagShift = 0x00020000;
  private const ulong _FlagAlternate = 0x00080000;
  private const ulong _FlagCommand = 0x00100000;

  /// <inheritdoc/>
  /// <remarks>
  /// Declines — and the core delivers to the focused control — when there is no form to type into, or when a key has
  /// no virtual key code; then nothing is posted.
  /// </remarks>
  public bool SendKeys(ReadOnlySpan<KeyStroke> strokes) {
    if (Hawkynt.NativeForms.SendKeys.TargetForm() is null)
      return false;

    foreach (var stroke in strokes)
      if (stroke.Key != Keys.None && KeyCodeOf(stroke.Key) < 0)
        return false;

    var app = CocoaRuntime.SendToClass("NSApplication", "sharedApplication");
    var nsEvent = CocoaRuntime.objc_getClass("NSEvent");
    var fromCGEvent = CocoaRuntime.sel_registerName("eventWithCGEvent:");
    var post = CocoaRuntime.sel_registerName("postEvent:atStart:");
    var flags = 0ul;
    foreach (var stroke in strokes) {
      var modifier = FlagOf(stroke.Key);
      if (modifier != 0) {
        // A modifier is a flags change in AppKit, not a key: it shows in the flags of the keys that follow.
        flags = stroke.Down ? flags | modifier : flags & ~modifier;
        continue;
      }

      var code = stroke.Key == Keys.None ? KeyCodeOf(stroke.Character) : KeyCodeOf(stroke.Key);
      var cgEvent = CGKeyboard.CGEventCreateKeyboardEvent(0, (ushort)Math.Max(code, 0), stroke.Down);
      if (cgEvent == 0)
        continue;

      CGKeyboard.CGEventSetFlags(cgEvent, flags);
      var typed = (ushort)Typed(stroke, flags);
      if (typed != 0)
        CGKeyboard.CGEventKeyboardSetUnicodeString(cgEvent, 1, in typed);

      var keyEvent = CocoaRuntime.SendPointer(nsEvent, fromCGEvent, cgEvent);
      if (keyEvent != 0)
        CocoaRuntime.SendVoid(app, post, keyEvent, false);

      CocoaNative.CFRelease(cgEvent);
    }

    return true;
  }

  /// <summary>The character a stroke types, when the layout's own one is not it: a typed character, or a letter under Shift.</summary>
  private static char Typed(KeyStroke stroke, ulong flags) => stroke.Key switch {
    Keys.None => stroke.Character,
    >= Keys.A and <= Keys.Z => (char)((flags & _FlagShift) != 0 ? (int)stroke.Key : (int)stroke.Key + 0x20),
    _ => '\0',
  };

  /// <summary>The <c>CGEventFlags</c> bit a modifier key sets, or 0.</summary>
  private static ulong FlagOf(Keys key) => key switch {
    Keys.ShiftKey => _FlagShift,
    Keys.ControlKey => _FlagCommand, // the platform's accelerator key, as CocoaCanvasPeer.ModifiersOf maps it
    Keys.Menu => _FlagAlternate,
    _ => 0,
  };

  /// <summary>The ANSI key a character sits on, so its key code is the keyboard's; 0 (the A key's) for any other character.</summary>
  internal static int KeyCodeOf(char c) => c switch {
    '\r' or '\n' => 0x24,
    '\t' => 0x30,
    '\b' => 0x33,
    >= 'a' and <= 'z' => KeyCodeOf((Keys)(c - 0x20)),
    >= 'A' and <= 'Z' or >= '0' and <= '9' => KeyCodeOf((Keys)c),
    ' ' => 0x31,
    _ => 0,
  };

  /// <summary>The virtual key code (<c>kVK_*</c> of <c>Events.h</c>, the ANSI layout) of a key, or -1 for none.</summary>
  internal static int KeyCodeOf(Keys key) => key switch {
    Keys.A => 0x00, Keys.S => 0x01, Keys.D => 0x02, Keys.F => 0x03, Keys.H => 0x04, Keys.G => 0x05,
    Keys.Z => 0x06, Keys.X => 0x07, Keys.C => 0x08, Keys.V => 0x09, Keys.B => 0x0B, Keys.Q => 0x0C,
    Keys.W => 0x0D, Keys.E => 0x0E, Keys.R => 0x0F, Keys.Y => 0x10, Keys.T => 0x11, Keys.O => 0x1F,
    Keys.U => 0x20, Keys.I => 0x22, Keys.P => 0x23, Keys.L => 0x25, Keys.J => 0x26, Keys.K => 0x28,
    Keys.N => 0x2D, Keys.M => 0x2E,
    Keys.D1 => 0x12, Keys.D2 => 0x13, Keys.D3 => 0x14, Keys.D4 => 0x15, Keys.D6 => 0x16, Keys.D5 => 0x17,
    Keys.D9 => 0x19, Keys.D7 => 0x1A, Keys.D8 => 0x1C, Keys.D0 => 0x1D,
    Keys.Oemplus => 0x18, Keys.OemMinus => 0x1B, Keys.OemCloseBrackets => 0x1E, Keys.OemOpenBrackets => 0x21,
    Keys.OemQuotes => 0x27, Keys.OemSemicolon => 0x29, Keys.OemPipe => 0x2A, Keys.Oemcomma => 0x2B,
    Keys.OemQuestion => 0x2C, Keys.OemPeriod => 0x2F, Keys.Oemtilde => 0x32,
    Keys.Enter => 0x24, Keys.Tab => 0x30, Keys.Space => 0x31, Keys.Back => 0x33, Keys.Escape => 0x35,
    Keys.ShiftKey => 0x38, Keys.CapsLock => 0x39, Keys.Menu => 0x3A, Keys.ControlKey => 0x37,
    Keys.Decimal => 0x41, Keys.Multiply => 0x43, Keys.Add => 0x45, Keys.Divide => 0x4B, Keys.Subtract => 0x4E,
    Keys.NumPad0 => 0x52, Keys.NumPad1 => 0x53, Keys.NumPad2 => 0x54, Keys.NumPad3 => 0x55, Keys.NumPad4 => 0x56,
    Keys.NumPad5 => 0x57, Keys.NumPad6 => 0x58, Keys.NumPad7 => 0x59, Keys.NumPad8 => 0x5B, Keys.NumPad9 => 0x5C,
    Keys.F1 => 0x7A, Keys.F2 => 0x78, Keys.F3 => 0x63, Keys.F4 => 0x76, Keys.F5 => 0x60, Keys.F6 => 0x61,
    Keys.F7 => 0x62, Keys.F8 => 0x64, Keys.F9 => 0x65, Keys.F10 => 0x6D, Keys.F11 => 0x67, Keys.F12 => 0x6F,
    Keys.F13 => 0x69, Keys.F14 => 0x6B, Keys.F15 => 0x71, Keys.F16 => 0x6A, Keys.F17 => 0x40, Keys.F18 => 0x4F,
    Keys.F19 => 0x50, Keys.F20 => 0x5A,
    Keys.Help or Keys.Insert => 0x72, Keys.Home => 0x73, Keys.PageUp => 0x74, Keys.Delete => 0x75, Keys.End => 0x77,
    Keys.PageDown => 0x79, Keys.Left => 0x7B, Keys.Right => 0x7C, Keys.Down => 0x7D, Keys.Up => 0x7E,
    _ => -1,
  };
}

internal static partial class CGKeyboard {
  private const string _CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

  /// <summary>A key press or release (<c>CGEventRef</c>, release it with <c>CFRelease</c>); a null source is the default one.</summary>
  [LibraryImport(_CoreGraphics)]
  internal static partial nint CGEventCreateKeyboardEvent(nint source, ushort virtualKey, [MarshalAs(UnmanagedType.U1)] bool keyDown);

  [LibraryImport(_CoreGraphics)]
  internal static partial void CGEventSetFlags(nint cgEvent, ulong flags);

  /// <summary>The characters the event types, overriding the ones the layout derives from its key code.</summary>
  [LibraryImport(_CoreGraphics)]
  internal static partial void CGEventKeyboardSetUnicodeString(nint cgEvent, nuint length, in ushort unicodeString);
}
