using System.Drawing;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// <see cref="Application.AddMessageFilter"/> on macOS (#578): the loop offers each event here before AppKit's
/// <c>sendEvent:</c>, and while a filter is installed the Windows input messages are synthesized from it
/// (<see cref="InputMessages"/>). A swallowed message drops the event. The key messages go to the window's first
/// responder, the pointer messages to the view under the pointer, with the point in its own top-left space.
/// </summary>
internal static class CocoaMessageFilter {
  private const int NSEventTypeLeftMouseDown = 1;
  private const int NSEventTypeLeftMouseUp = 2;
  private const int NSEventTypeRightMouseDown = 3;
  private const int NSEventTypeRightMouseUp = 4;
  private const int NSEventTypeMouseMoved = 5;
  private const int NSEventTypeLeftMouseDragged = 6;
  private const int NSEventTypeRightMouseDragged = 7;
  private const int NSEventTypeKeyDown = 10;
  private const int NSEventTypeKeyUp = 11;
  private const int NSEventTypeScrollWheel = 22;
  private const int NSEventTypeOtherMouseDown = 25;
  private const int NSEventTypeOtherMouseUp = 26;
  private const int NSEventTypeOtherMouseDragged = 27;

  /// <summary>
  /// Offers the messages <paramref name="theEvent"/> stands for to the filters, then to the <c>WndProc</c> of the form
  /// or native control they are for; answers whether one swallowed it.
  /// </summary>
  internal static bool Filter(nint theEvent) {
    if (!InputMessages.IsWanted)
      return false;

    var type = (int)CocoaRuntime.SendInteger(theEvent, CocoaRuntime.sel_registerName("type"));
    var window = CocoaRuntime.SendPointer(theEvent, CocoaRuntime.sel_registerName("window"));
    switch (type) {
      case NSEventTypeKeyDown or NSEventTypeKeyUp: {
        var key = CocoaCanvasPeer.KeyOf(theEvent);
        if (key == Keys.None)
          return false;

        var target = window == 0 ? 0 : CocoaRuntime.SendPointer(window, CocoaRuntime.sel_registerName("firstResponder"));
        var modifiers = CocoaCanvasPeer.ModifiersOf(theEvent);
        if (type == NSEventTypeKeyUp)
          return InputMessages.KeyUp(target, key, modifiers, OwnerOf(target));

        var repeat = CocoaRuntime.SendBool(theEvent, CocoaRuntime.sel_registerName("isARepeat"));
        return InputMessages.KeyDown(target, key, modifiers, Typed(theEvent), repeat, OwnerOf(target));
      }

      case NSEventTypeLeftMouseDown or NSEventTypeLeftMouseUp or NSEventTypeRightMouseDown or NSEventTypeRightMouseUp
        or NSEventTypeOtherMouseDown or NSEventTypeOtherMouseUp: {
        var button = type switch {
          NSEventTypeLeftMouseDown or NSEventTypeLeftMouseUp => MouseButtons.Left,
          NSEventTypeRightMouseDown or NSEventTypeRightMouseUp => MouseButtons.Right,
          _ => CocoaRuntime.SendInteger(theEvent, CocoaRuntime.sel_registerName("buttonNumber")) switch {
            2 => MouseButtons.Middle,
            3 => MouseButtons.XButton1,
            4 => MouseButtons.XButton2,
            _ => MouseButtons.None,
          },
        };
        var release = type is NSEventTypeLeftMouseUp or NSEventTypeRightMouseUp or NSEventTypeOtherMouseUp;
        var clicks = (int)CocoaRuntime.SendInteger(theEvent, CocoaRuntime.sel_registerName("clickCount"));
        var held = Held();
        held = release ? held & ~button : held | button;
        var view = ViewUnder(window, theEvent);
        return InputMessages.Mouse(view, InputMessages.ButtonMessage(button, clicks == 2 ? 2 : 1, release), held,
          CocoaCanvasPeer.ModifiersOf(theEvent), Local(view, theEvent), button, OwnerOf(view));
      }

      case NSEventTypeMouseMoved or NSEventTypeLeftMouseDragged or NSEventTypeRightMouseDragged or NSEventTypeOtherMouseDragged: {
        var view = ViewUnder(window, theEvent);
        return InputMessages.Mouse(view, InputMessages.WM_MOUSEMOVE, Held(), CocoaCanvasPeer.ModifiersOf(theEvent), Local(view, theEvent), owner: OwnerOf(view));
      }

      case NSEventTypeScrollWheel: {
        // The sign of the canvas' own wheel events: scrollingDeltaY in notches of 120. Horizontally a positive
        // scrollingDeltaX moves the content right, which is WM_MOUSEHWHEEL's negative (hypothesis: not yet checked
        // on a Mac).
        var dy = CocoaRuntime.SendDouble(theEvent, CocoaRuntime.sel_registerName("scrollingDeltaY"));
        var dx = CocoaRuntime.SendDouble(theEvent, CocoaRuntime.sel_registerName("scrollingDeltaX"));
        var (delta, horizontal) = dy != 0 ? ((int)(dy * 120), false) : ((int)(-dx * 120), true);
        if (delta == 0)
          return false;

        var screen = CocoaBackend.CursorPosition() ?? Point.Empty;
        var under = ViewUnder(window, theEvent);
        return InputMessages.Wheel(under, delta, horizontal, Held(), CocoaCanvasPeer.ModifiersOf(theEvent), screen, OwnerOf(under));
      }

      default:
        return false;
    }
  }

  /// <summary>The first character the key types, or <c>'\0'</c>; AppKit already makes Control+letter its control code.</summary>
  internal static char Typed(nint theEvent) {
    var characters = CocoaRuntime.SendPointer(theEvent, CocoaRuntime.sel_registerName("characters"));
    if (characters == 0)
      return '\0';

    var text = CocoaNative.ReadString(characters);
    return text.Length == 1 ? text[0] : '\0';
  }

  /// <summary>The deepest view of the event's window under the pointer, or the window itself when none is.</summary>
  private static nint ViewUnder(nint window, nint theEvent) {
    if (window == 0)
      return 0;

    var content = CocoaRuntime.SendPointer(window, CocoaRuntime.sel_registerName("contentView"));
    if (content == 0)
      return window;

    // hitTest: takes the point in the receiver's superview; the content view's is the window's frame view.
    var inWindow = CocoaRuntime.SendPoint(theEvent, CocoaRuntime.sel_registerName("locationInWindow"));
    var superview = CocoaRuntime.SendPointer(content, CocoaRuntime.sel_registerName("superview"));
    var point = superview == 0 ? inWindow : CocoaRuntime.SendConvert(superview, CocoaRuntime.sel_registerName("convertPoint:fromView:"), inWindow, 0);
    var hit = CocoaRuntime.SendIntegerAt(content, CocoaRuntime.sel_registerName("hitTest:"), point);
    return hit != 0 ? hit : content;
  }

  /// <summary>The event's point in <paramref name="view"/>'s own space.</summary>
  private static Point Local(nint view, nint theEvent) => view == 0 ? Point.Empty : CocoaCanvasPeer.LocationOf(view, theEvent);

  /// <summary>The buttons down now (<c>+[NSEvent pressedMouseButtons]</c>).</summary>
  private static MouseButtons Held() => CocoaBackend.PressedButtons();

  /// <summary>
  /// The view (or window) of the control <paramref name="view"/> belongs to — itself, or the nearest superview that
  /// is a control's, up to the form's window — so the message reaches that control's <c>WndProc</c>; 0 for none.
  /// </summary>
  private static nint OwnerOf(nint view) {
    if (!Control.HasWindowMessageTargets)
      return 0;

    for (var depth = 0; view != 0 && depth < 32; ++depth) {
      if (Control.IsMessageTarget(view))
        return view;

      view = ParentOf(view);
    }

    return 0;
  }

  /// <summary>
  /// A view's superview, or for a window's top view the window, so a message for a view inside a control (the text
  /// view of a multiline box) or the content view of a form reaches the control's <c>WndProc</c>. Guarded, as
  /// <c>CocoaFocus</c> climbs: a responder is not always a view, and an unknown selector aborts the process.
  /// </summary>
  private static nint ParentOf(nint view) {
    if (!CocoaRuntime.Responds(view, "superview"))
      return 0;

    var parent = CocoaRuntime.SendPointer(view, CocoaRuntime.sel_registerName("superview"));
    return parent != 0 ? parent : CocoaRuntime.SendPointer(view, CocoaRuntime.sel_registerName("window"));
  }
}
