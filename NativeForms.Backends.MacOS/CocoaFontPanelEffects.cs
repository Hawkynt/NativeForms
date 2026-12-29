using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;
using Color = System.Drawing.Color;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The underline, strikethrough and text colour of the shared font panel while a font dialog is up (#1047).
/// </summary>
/// <remarks>
/// AppKit has no way to read them off the panel. It sends <c>changeAttributes:</c>, and only inside that message do the
/// sender's <c>convertAttributes:</c> apply the change to the attributes handed in; asked at another time it knows nothing
/// of the colour and nothing of an effect taken away. So the panel gets a delegate for the time of the dialog, which AppKit
/// asks before the main window: a focused rich text box behind the dialog would take the change for its own text otherwise.
/// </remarks>
internal static unsafe class CocoaFontPanelEffects {
  internal const string Underline = "NSUnderline";
  internal const string Strikethrough = "NSStrikethrough";
  internal const string TextColor = "NSColor";

  /// <summary>The delegate, made once and kept: a window does not retain its own.</summary>
  private static nint _target;

  private static nint _previous;
  private static bool _colorPanelWasUp;
  private static Action? _changed;

  /// <summary>The attributes the dialog holds now, owned here, or 0 outside a dialog.</summary>
  internal static nint Attributes { get; private set; }

  /// <summary>Starts with the effects of <paramref name="font"/> and <paramref name="color"/>; <paramref name="changed"/> hears of every change.</summary>
  internal static void Begin(nint panel, Font font, Color color, Action changed) {
    if (_target == 0)
      _target = Create();

    var attributes = CocoaRuntime.SendPointer(CocoaRuntime.SendToClass("NSMutableDictionary", "alloc"), CocoaRuntime.sel_registerName("init"));
    Set(attributes, TextColor, CocoaRuntime.NSColorOf(color));
    if ((font.Style & FontStyle.Underline) != 0)
      Set(attributes, Underline, Single());
    if ((font.Style & FontStyle.Strikeout) != 0)
      Set(attributes, Strikethrough, Single());

    Attributes = attributes;
    _changed = changed;
    _colorPanelWasUp = ColorPanel() != 0;
    _previous = CocoaRuntime.SendPointer(panel, CocoaRuntime.sel_registerName("delegate"));
    CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setDelegate:"), _target);
  }

  /// <summary>Lets go of the panel, and closes the colour panel its text colour opened.</summary>
  internal static void End(nint panel) {
    CocoaRuntime.SendVoid(panel, CocoaRuntime.sel_registerName("setDelegate:"), _previous);
    if (!_colorPanelWasUp && ColorPanel() is var colors and not 0)
      CocoaRuntime.SendVoid(colors, CocoaRuntime.sel_registerName("orderOut:"), 0);

    CocoaRuntime.SendVoid(Attributes, CocoaRuntime.sel_registerName("release"));
    Attributes = _previous = 0;
    _changed = null;
  }

  /// <summary>Has the panel show the attributes, without which it would turn an effect on that is on already.</summary>
  internal static void Show(nint manager)
      => CocoaRuntime.SendVoid(manager, CocoaRuntime.sel_registerName("setSelectedAttributes:isMultiple:"), Attributes, false);

  /// <summary>The shared colour panel while it is on screen, or 0.</summary>
  private static nint ColorPanel() {
    var panels = CocoaRuntime.objc_getClass("NSColorPanel");
    if (panels == 0 || !CocoaRuntime.SendBool(panels, CocoaRuntime.sel_registerName("sharedColorPanelExists")))
      return 0;

    var panel = CocoaRuntime.SendPointer(panels, CocoaRuntime.sel_registerName("sharedColorPanel"));
    return CocoaRuntime.SendBool(panel, CocoaRuntime.sel_registerName("isVisible")) ? panel : 0;
  }

  /// <summary><c>NSUnderlineStyleSingle</c>, boxed.</summary>
  private static nint Single()
      => CocoaRuntime.SendPointer(CocoaRuntime.objc_getClass("NSNumber"), CocoaRuntime.sel_registerName("numberWithInteger:"), 1);

  private static void Set(nint attributes, string name, nint value) {
    var key = CocoaRuntime.NSString(name);
    if (value != 0 && key != 0)
      CocoaRuntime.SendVoid(attributes, CocoaRuntime.sel_registerName("setObject:forKey:"), value, key);
    if (key != 0)
      CocoaNative.CFRelease(key);
  }

  private static nint Create() {
    var superclass = CocoaRuntime.objc_getClass("NSObject");
    var created = superclass == 0 ? 0 : CocoaRuntime.objc_allocateClassPair(superclass, "NativeFormsFontPanelDelegate", 0);
    if (created == 0)
      return 0;

    // "v@:@": takes self, _cmd and the sender.
    CocoaRuntime.class_addMethod(created, CocoaRuntime.sel_registerName("changeAttributes:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&ChangeAttributes, "v@:@");
    CocoaRuntime.class_addMethod(created, CocoaRuntime.sel_registerName("changeFont:"), (nint)(delegate* unmanaged<nint, nint, nint, void>)&ChangeFont, "v@:@");
    CocoaRuntime.objc_registerClassPair(created);
    return CocoaRuntime.SendPointer(CocoaRuntime.SendPointer(created, CocoaRuntime.sel_registerName("alloc")), CocoaRuntime.sel_registerName("init"));
  }

  [UnmanagedCallersOnly]
  private static void ChangeAttributes(nint self, nint selector, nint sender) {
    try {
      using var held = CocoaLifetime.Hold();
      if (Attributes == 0 || CocoaRuntime.SendPointer(sender, CocoaRuntime.sel_registerName("convertAttributes:"), Attributes) is not (var converted and not 0))
        return;

      CocoaRuntime.SendPointer(converted, CocoaRuntime.sel_registerName("retain"));
      CocoaRuntime.SendVoid(Attributes, CocoaRuntime.sel_registerName("release"));
      Attributes = converted;
      _changed?.Invoke();
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Face and size are read off the panel itself; taking the message also keeps it from the main window.</summary>
  [UnmanagedCallersOnly]
  private static void ChangeFont(nint self, nint selector, nint sender) {
    try {
      using var held = CocoaLifetime.Hold();
      _changed?.Invoke();
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }
}
