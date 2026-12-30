namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// Command+A, C, V, X, Z and Shift+Command+Z in a native text view (#578). AppKit runs these as the key equivalents of
/// the main menu's Edit items, and an application of this toolkit has no main menu, so the event loop performs the
/// item's action itself: <c>-[NSApplication sendAction:to:from:]</c> up the responder chain from the text view.
/// </summary>
/// <remarks>
/// It runs after <see cref="CocoaTextBoxPeer.InterceptKey"/>, so a key the control, its form or
/// <see cref="TextBox.ShortcutsEnabled"/> consumed never arrives. Control+A and the like stay AppKit's own (the start of
/// the line). A password field gives nothing away: its text is not copied or cut, as its Edit items would be disabled.
/// </remarks>
internal static class CocoaEditingKeys {
  private const ulong _Shift = 1 << 17;
  private const ulong _Control = 1 << 18;
  private const ulong _Option = 1 << 19;
  private const ulong _Command = 1 << 20;

  /// <summary>The selector of the Edit item with this key equivalent under <c>NSEventModifierFlags</c>, or <see langword="null"/>.</summary>
  internal static string? ActionOf(Keys key, ulong flags) => (flags & (_Shift | _Control | _Option | _Command)) switch {
    _Command => key switch {
      Keys.A => "selectAll:",
      Keys.C => "copy:",
      Keys.V => "paste:",
      Keys.X => "cut:",
      Keys.Z => "undo:",
      _ => null,
    },
    _Command | _Shift when key == Keys.Z => "redo:",
    _ => null,
  };

  /// <summary>Performs the editing action a key press stands for in the text view with the keyboard; answers whether something did.</summary>
  internal static bool Intercept(nint theEvent) {
    // NSEventTypeKeyDown
    if (theEvent == 0 || CocoaRuntime.SendInteger(theEvent, CocoaRuntime.sel_registerName("type")) != 10)
      return false;

    var flags = (ulong)CocoaRuntime.SendInteger(theEvent, CocoaRuntime.sel_registerName("modifierFlags"));
    if ((flags & _Command) == 0 || ActionOf(CocoaCanvasPeer.KeyOf(theEvent), flags) is not { } action)
      return false;

    var window = CocoaRuntime.SendPointer(theEvent, CocoaRuntime.sel_registerName("window"));
    var responder = window == 0 ? 0 : CocoaRuntime.SendPointer(window, CocoaRuntime.sel_registerName("firstResponder"));
    if (!IsKind(responder, "NSText"))
      return false;

    if (action is "copy:" or "cut:" && IsKind(responder, "NSSecureTextView"))
      return true;

    var app = CocoaRuntime.SendToClass("NSApplication", "sharedApplication");
    // A BOOL comes back in the low byte only.
    return (CocoaRuntime.SendPointer(app, CocoaRuntime.sel_registerName("sendAction:to:from:"), CocoaRuntime.sel_registerName(action), 0, 0) & 0xFF) != 0;
  }

  private static bool IsKind(nint instance, string className)
    => instance != 0 && CocoaRuntime.objc_getClass(className) is var type and not 0
      && CocoaRuntime.SendBool(instance, CocoaRuntime.sel_registerName("isKindOfClass:"), type);
}
