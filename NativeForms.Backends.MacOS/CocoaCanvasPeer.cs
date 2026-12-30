using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// The owner-draw surface: an <c>NSView</c> subclass built at run time whose <c>drawRect:</c> calls
/// back into managed code.
/// </summary>
/// <remarks>
/// <para>
/// AppKit has no way to be told "call this function when you need painting" — it calls a method on a
/// class. So the class is created with <c>objc_allocateClassPair</c> and given a <c>drawRect:</c>
/// whose implementation is an <see cref="System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute"/>
/// static passed as a function pointer, which is the same shape the Win32 window procedure and the GTK
/// draw signal already use, and keeps §2's rule against marshalled delegates intact.
/// </para>
/// <para>
/// The view is registered once per process, not once per canvas: registering a class pair twice under
/// the same name fails, and a gallery has dozens of canvases.
/// </para>
/// </remarks>
internal sealed unsafe class CocoaCanvasPeer : ICanvasPeer, ICocoaFocusTarget, IFileDragSourcePeer, IVirtualFileDragSourcePeer {
  /// <summary>The runtime class, built on first use.</summary>
  private static nint _viewClass;

  /// <summary>Whether the view is an owner-drawn surface.</summary>
  internal static bool IsCanvas(nint view) => CanvasOf(view) is not null;

  private nint _view;
  private Rectangle _bounds;

  public CocoaCanvasPeer() {
    EnsureViewClass();
    var allocated = _viewClass == 0 ? 0 : CocoaRuntime.SendPointer(_viewClass, CocoaRuntime.sel_registerName("alloc"));
    _view = allocated == 0
        ? 0
        : CocoaRuntime.SendRectInit(allocated, CocoaRuntime.sel_registerName("initWithFrame:"), new(0, 0, 1, 1));

    if (_view == 0)
      return;

    CocoaFocus.Watch(_view, this);
    InstallTrackingArea(_view);
  }

  /// <summary>
  /// Asks AppKit to route the pointer's movement over this view to it.
  /// </summary>
  /// <remarks>
  /// <para>
  /// Hover has to be asked for twice on AppKit and neither half works alone, which is why nothing
  /// highlighted under the pointer while presses, drags and the wheel all arrived: a window drops
  /// mouse-moved events unless <c>setAcceptsMouseMovedEvents:</c> turns them on (the window peers do
  /// that), and even then it sends <c>mouseMoved:</c> to its first responder rather than to the view
  /// under the pointer. A tracking area is what makes the view under the pointer the one that hears
  /// it — and it is also what produces <c>mouseEntered:</c> and <c>mouseExited:</c>, without which a
  /// highlight would light up and never go out.
  /// </para>
  /// <para>
  /// <c>NSTrackingInVisibleRect</c> because the rectangle would otherwise be a snapshot: the view is
  /// created at 1×1 and given its real frame later, and every layout after that moves it again.
  /// AppKit keeps an in-visible-rect area glued to the view's visible bounds itself, so the hover
  /// region cannot drift away from the control the way a rectangle passed once would.
  /// <c>NSTrackingActiveAlways</c> because a menu surface is never the key window, and hover is the
  /// whole of how a menu is read.
  /// </para>
  /// </remarks>
  private static void InstallTrackingArea(nint view) {
    // NSTrackingMouseEnteredAndExited | NSTrackingMouseMoved | NSTrackingActiveAlways |
    // NSTrackingInVisibleRect.
    const nint options = 0x01 | 0x02 | 0x80 | 0x200;

    var allocated = CocoaRuntime.Allocate("NSTrackingArea");
    if (allocated == 0)
      return;

    var area = CocoaRuntime.SendTrackingArea(
        allocated,
        CocoaRuntime.sel_registerName("initWithRect:options:owner:userInfo:"),
        new(0, 0, 1, 1), // ignored: NSTrackingInVisibleRect substitutes the view's own visible rect
        options,
        view,
        0);

    if (area != 0) {
      CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("addTrackingArea:"), area);
      CocoaLifetime.HandOver(area);
    }
  }

  /// <summary>
  /// A bare view of the canvas class, for use where something needs the flipped coordinate system
  /// without a canvas behind it — a window's content view, which is otherwise a plain
  /// <c>NSView</c> and therefore bottom-up.
  /// </summary>
  internal static nint CreateFlippedView() {
    EnsureViewClass();
    if (_viewClass == 0)
      return 0;

    var allocated = CocoaRuntime.SendPointer(_viewClass, CocoaRuntime.sel_registerName("alloc"));
    return allocated == 0
        ? 0
        : CocoaRuntime.SendRectInit(allocated, CocoaRuntime.sel_registerName("initWithFrame:"), new(0, 0, 1, 1));
  }

  /// <summary>The view handle, so a container can add it to its own.</summary>
  internal nint Handle => _view;

  /// <inheritdoc/>
  public nint NativeHandle => _view;

  /// <inheritdoc/>
  /// <remarks>An asynchronous AppKit dragging session; see <see cref="CocoaFileDragSource"/>.</remarks>
  public bool TryBeginFileDrag(string[] paths, DragDropEffects allowedEffects, Action<DragDropEffects> completed)
      => CocoaFileDragSource.TryDrag(_view, paths, allowedEffects, completed);

  /// <inheritdoc/>
  /// <remarks>An asynchronous AppKit dragging session of file promises; see <see cref="CocoaFilePromises"/>.</remarks>
  public bool TryBeginVirtualFileDrag(VirtualFile[] files, DragDropEffects allowedEffects, Action<DragDropEffects> completed)
      => CocoaFileDragSource.TryDragVirtual(_view, files, allowedEffects, completed);

  /// <summary>
  /// Whether a view is one this backend built, and therefore one that answers
  /// <see cref="ResetCursorRects"/> for itself.
  /// </summary>
  /// <remarks>
  /// What keeps the two cursor routes disjoint. A group box's host is one of these while its peer is
  /// a control peer, so without the question it would be given a cursor rectangle and a tracking
  /// area both saying the same thing.
  /// </remarks>
  internal static bool IsOwnView(nint view)
      => view != 0 && _viewClass != 0 && CocoaRuntime.object_getClass(view) is var cls && (cls == _viewClass || CocoaChildOrder.IsOrdered(cls));

  public event EventHandler<PaintEventArgs>? Paint;
  public event EventHandler<MouseEventArgs>? MouseDown;
  public event EventHandler<MouseEventArgs>? MouseUp;
  public event EventHandler<MouseEventArgs>? MouseMove;
  public event EventHandler<MouseEventArgs>? MouseWheel;
  public event EventHandler? MouseLeave;
  public event EventHandler<KeyEventArgs>? KeyDown;
  public event EventHandler<KeyEventArgs>? KeyUp;
  public event EventHandler<KeyPressEventArgs>? KeyPress;
  public event EventHandler? GotFocus;
  public event EventHandler? LostFocus;
  public event EventHandler<MouseEventArgs>? PointerMove;
  public event EventHandler? PointerLeave;
  public event EventHandler<ContextMenuRequestedEventArgs>? ContextMenuRequested;

  /// <summary>Creates the <c>NSView</c> subclass once per process.</summary>
  private static void EnsureViewClass() {
    if (_viewClass != 0 || !CocoaRuntime.Available)
      return;

    var superclass = CocoaRuntime.objc_getClass("NSView");
    if (superclass == 0)
      return;

    var created = CocoaRuntime.objc_allocateClassPair(superclass, "NativeFormsCanvas", 0);
    if (created == 0)
      return;

    // "v@:{CGRect={CGPoint=dd}{CGSize=dd}}": returns void, takes self, _cmd and a rectangle.
    CocoaRuntime.class_addMethod(
        created,
        CocoaRuntime.sel_registerName("drawRect:"),
        (nint)(delegate* unmanaged<nint, nint, CocoaRuntime.CGRect, void>)&DrawRect,
        "v@:{CGRect={CGPoint=dd}{CGSize=dd}}");

    // A flipped view puts its origin at the top left with y growing down, which is the toolkit's
    // convention and Win32's and GTK's. Without it every child sits mirrored inside its parent —
    // laid out correctly and drawn in the wrong half, which reads as a layout bug rather than a
    // coordinate one.
    CocoaRuntime.class_addMethod(
        created,
        CocoaRuntime.sel_registerName("isFlipped"),
        (nint)(delegate* unmanaged<nint, nint, byte>)&IsFlipped,
        "c@:");

    // The input selectors. AppKit delivers each as a method on the view, so each is a function
    // pointer on the runtime class exactly as drawRect: is — the pattern, repeated, rather than a
    // second mechanism.
    Add(created, "mouseDown:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMouseDown);
    Add(created, "mouseUp:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMouseUp);
    Add(created, "mouseDragged:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMouseMoved);
    Add(created, "mouseMoved:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMouseMoved);

    // The tracking area's own pair. Entering is a move like any other, so it goes to the same
    // place; leaving is what puts a highlight out again, and without it the last cell the pointer
    // touched stays lit after the pointer has gone somewhere else entirely.
    Add(created, "mouseEntered:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMouseMoved);
    Add(created, "mouseExited:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMouseExited);
    Add(created, "rightMouseDown:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnRightMouseDown);

    // Everything that is neither the left nor the right button — the wheel pressed, and the two
    // side buttons a mouse puts under the thumb — arrives through this one pair and says which it
    // was in buttonNumber. Without them AppKit had no way to report any of the three.
    Add(created, "otherMouseDown:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnOtherMouseDown);
    Add(created, "otherMouseUp:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnOtherMouseUp);
    Add(created, "otherMouseDragged:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMouseMoved);
    Add(created, "scrollWheel:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnScrollWheel);
    Add(created, "keyDown:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&KeyDownEvent);
    Add(created, "keyUp:", (nint)(delegate* unmanaged<nint, nint, nint, void>)&KeyUpEvent);

    // The pointer's shape. AppKit has no "set the cursor on this view" message: a view declares
    // the rectangles it wants a shape over when asked to, and this is the asking.
    CocoaRuntime.class_addMethod(
        created,
        CocoaRuntime.sel_registerName("resetCursorRects"),
        (nint)(delegate* unmanaged<nint, nint, void>)&ResetCursorRects,
        "v@:");

    // The help VoiceOver reads (VO-Shift-H): asked of the control's accessible object on every request,
    // which is where Control.QueryAccessibilityHelp answers, the description standing in for none.
    CocoaRuntime.class_addMethod(
        created,
        CocoaRuntime.sel_registerName("accessibilityHelp"),
        (nint)(delegate* unmanaged<nint, nint, nint>)&AccessibilityHelp,
        "@@:");

    CocoaCanvasAccessibility.AddTo(created, superclass);

    // Without this the view never becomes first responder and no key ever arrives.
    CocoaRuntime.class_addMethod(
        created,
        CocoaRuntime.sel_registerName("acceptsFirstResponder"),
        (nint)(delegate* unmanaged<nint, nint, byte>)&AcceptsFirstResponder,
        "c@:");

    // A click on a window in the background acts on the surface under it as well as bringing the
    // window forward, as it does on Win32 and GTK; AppKit would otherwise spend it on the activation
    // alone. A strip's AllowClickThrough is this behaviour, so it holds on every backend.
    CocoaRuntime.class_addMethod(
        created,
        CocoaRuntime.sel_registerName("acceptsFirstMouse:"),
        (nint)(delegate* unmanaged<nint, nint, nint, byte>)&AcceptsFirstMouse,
        "c@:@");

    CocoaRuntime.objc_registerClassPair(created);
    _viewClass = created;
  }

  /// <summary>Attaches one event method, whose encoded signature is "void, self, _cmd, object".</summary>
  private static void Add(nint cls, string selector, nint implementation)
      => CocoaRuntime.class_addMethod(cls, CocoaRuntime.sel_registerName(selector), implementation, "v@:@");

  /// <summary>Whether this surface will take the keyboard when it is offered.</summary>
  private bool _focusable = true;

  /// <summary>
  /// Whether the view can take the keyboard, which is the peer's own answer where it has one.
  /// </summary>
  /// <remarks>
  /// A view without a canvas behind it — a window's content view, a group box's host — answers yes,
  /// which is what it did before this question existed and what keeps a container out of the way of
  /// the children it holds.
  /// </remarks>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static byte AcceptsFirstResponder(nint self, nint selector)
      => CanvasOf(self) is { } canvas && !canvas._focusable ? (byte)0 : (byte)1;

  /// <summary>Where an event landed, in the view's own (flipped) coordinates.</summary>
  internal static Point LocationOf(nint view, nint theEvent) {
    var inWindow = CocoaRuntime.SendPoint(theEvent, CocoaRuntime.sel_registerName("locationInWindow"));
    var local = CocoaRuntime.SendConvert(view, CocoaRuntime.sel_registerName("convertPoint:fromView:"), inWindow, 0);
    return new((int)local.X, (int)local.Y);
  }

  /// <summary>The toolkit's modifier set for an event's AppKit flags.</summary>
  /// <remarks>Shared with the text box, whose keys the loop reads off the same events.</remarks>
  internal static KeyModifiers ModifiersOf(nint theEvent) {
    var flags = CocoaRuntime.SendInteger(theEvent, CocoaRuntime.sel_registerName("modifierFlags"));
    var modifiers = KeyModifiers.None;
    if ((flags & (1 << 17)) != 0)
      modifiers |= KeyModifiers.Shift;

    // Command is mapped to Control, because it is the platform's own accelerator key and every
    // shortcut the toolkit defines reads as Control — mapping it to anything else would leave a
    // Mac user pressing the key that says Control on a keyboard that never uses it.
    if ((flags & ((1 << 18) | (1 << 20))) != 0)
      modifiers |= KeyModifiers.Control;
    if ((flags & (1 << 19)) != 0)
      modifiers |= KeyModifiers.Alt;

    return modifiers;
  }

  private static CocoaCanvasPeer? CanvasOf(nint self) => CocoaFocus.PeerOf(self) as CocoaCanvasPeer;

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void OnMouseDown(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is not { } canvas)
        return;

      var at = LocationOf(self, theEvent);
      canvas.MouseDown?.Invoke(canvas, new(MouseButtons.Left, at.X, at.Y, 0, ModifiersOf(theEvent)));
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void OnMouseUp(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is not { } canvas)
        return;

      var at = LocationOf(self, theEvent);
      canvas.MouseUp?.Invoke(canvas, new(MouseButtons.Left, at.X, at.Y, 0, ModifiersOf(theEvent)));
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void OnOtherMouseDown(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is not { } canvas)
        return;

      var at = LocationOf(self, theEvent);
      canvas.MouseDown?.Invoke(canvas, new(OtherButtonOf(theEvent), at.X, at.Y, 0, ModifiersOf(theEvent)));
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void OnOtherMouseUp(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is not { } canvas)
        return;

      var at = LocationOf(self, theEvent);
      canvas.MouseUp?.Invoke(canvas, new(OtherButtonOf(theEvent), at.X, at.Y, 0, ModifiersOf(theEvent)));
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Which button an otherMouse* event is about: AppKit numbers them from zero.</summary>
  /// <remarks>0 and 1 are the left and right buttons, which have selectors of their own.</remarks>
  private static MouseButtons OtherButtonOf(nint theEvent)
      => CocoaRuntime.SendInteger(theEvent, CocoaRuntime.sel_registerName("buttonNumber")) switch {
        2 => MouseButtons.Middle,
        3 => MouseButtons.XButton1,
        4 => MouseButtons.XButton2,
        _ => MouseButtons.None,
      };

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void OnMouseMoved(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is not { } canvas)
        return;

      var at = LocationOf(self, theEvent);
      var motion = new MouseEventArgs(MouseButtons.None, at.X, at.Y, 0, ModifiersOf(theEvent));
      canvas.MouseMove?.Invoke(canvas, motion);
      canvas.PointerMove?.Invoke(canvas, motion);
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void OnMouseExited(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is { } canvas) {
        canvas.MouseLeave?.Invoke(canvas, EventArgs.Empty);
        canvas.PointerLeave?.Invoke(canvas, EventArgs.Empty);
      }
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void OnRightMouseDown(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is not { } canvas)
        return;

      var at = LocationOf(self, theEvent);
      canvas.MouseDown?.Invoke(canvas, new(MouseButtons.Right, at.X, at.Y, 0, ModifiersOf(theEvent)));
      canvas.ContextMenuRequested?.Invoke(canvas, new(at));
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void OnScrollWheel(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      var at = LocationOf(self, theEvent);
      // AppKit reports the wheel in points; the toolkit counts notches of 120 like every other backend.
      var delta = (int)(CocoaRuntime.SendDouble(theEvent, CocoaRuntime.sel_registerName("scrollingDeltaY")) * 120);
      var e = new MouseEventArgs(MouseButtons.None, at.X, at.Y, delta, ModifiersOf(theEvent));
      if (CanvasOf(self) is { } canvas)
        canvas.MouseWheel?.Invoke(canvas, e);
      else if (!CocoaWindowPeer.RaiseWheel(self, e)
               && CocoaRuntime.SendPointer(self, CocoaRuntime.sel_registerName("nextResponder")) is var next and not 0)
        CocoaRuntime.SendVoid(next, CocoaRuntime.sel_registerName("scrollWheel:"), theEvent); // a bare host has no use for it
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void KeyDownEvent(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is not { } canvas)
        return;

      if (CameFromWidget(theEvent))
        return;

      canvas.KeyDown?.Invoke(canvas, new(KeyOf(theEvent), ModifiersOf(theEvent)));

      // The typed characters come separately from the key, because a keystroke and the text it
      // produces are different things — dead keys and IME make one keystroke none or several.
      var characters = CocoaRuntime.SendPointer(theEvent, CocoaRuntime.sel_registerName("characters"));
      if (characters == 0)
        return;

      foreach (var c in CocoaNative.ReadString(characters))
        if (!char.IsControl(c))
          canvas.KeyPress?.Invoke(canvas, new(c));
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void KeyUpEvent(nint self, nint selector, nint theEvent) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is { } canvas && !CameFromWidget(theEvent))
        canvas.KeyUp?.Invoke(canvas, new(KeyOf(theEvent), ModifiersOf(theEvent)));
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Whether the key was a widget's inside, which left it alone, and came up the responder chain: the core has heard of it already.</summary>
  private static bool CameFromWidget(nint theEvent) {
    var window = CocoaRuntime.SendPointer(theEvent, CocoaRuntime.sel_registerName("window"));
    return window != 0 && CocoaFocus.Resolve(CocoaRuntime.SendPointer(window, CocoaRuntime.sel_registerName("firstResponder"))) is CocoaControlPeer;
  }

  /// <summary>
  /// The character a key types, as <c>WM_CHAR</c> has it; <c>'\0'</c> for a key that types none. AppKit has characters of
  /// its own for Backspace, a Shift+Tab and the keypad's Enter, and private ones for the arrows and function keys.
  /// </summary>
  internal static char TypedCharacter(nint theEvent, Keys key) => key switch {
    Keys.Enter => '\r',
    Keys.Back => '\b',
    Keys.Tab => '\t',
    Keys.Escape => '\x1b',
    Keys.Delete => '\0',
    _ => CocoaMessageFilter.Typed(theEvent) is var typed && typed is < '\uF700' or > '\uF8FF' ? typed : '\0',
  };

  /// <summary>The toolkit key for an event, read from its key code and then from what it types.</summary>
  /// <remarks>
  /// <para>
  /// Shared with the text box, so a canvas and a native editor read a key the same way.
  /// </para>
  /// <para>
  /// Two passes, because a Mac keyboard numbers its keys by where they are rather than by what they
  /// say. A key code is a position on the keyboard and nothing else: 0x00 is the key at the left of
  /// the home row, which is A on a US layout, Q on a French one and neither on Dvorak — so a table
  /// from key codes to letters would name the wrong letter for most of the world. The named keys
  /// have no such problem and go first; everything else is read off
  /// <c>charactersIgnoringModifiers</c>, which is the layout's own answer to what that key means.
  /// </para>
  /// <para>
  /// Without the second pass every letter and digit arrived as <see cref="Keys.None"/>, which is
  /// every accelerator, every mnemonic and every Ctrl-shortcut an owner-drawn control defines:
  /// copy, paste, select-all and find all reach the toolkit as a key it has no name for.
  /// </para>
  /// <para>
  /// The function keys are listed one by one rather than as a range. They are contiguous on GTK and
  /// on Win32; here F1 is 0x7A, F2 is 0x78 and F3 is 0x63, and a range over that would hand back
  /// whatever key happened to sit at the arithmetic.
  /// </para>
  /// </remarks>
  internal static Keys KeyOf(nint theEvent) {
    var named = CocoaRuntime.SendUShort(theEvent, CocoaRuntime.sel_registerName("keyCode")) switch {
      0x24 or 0x4C => Keys.Enter, // Return and the keypad's own Enter
      0x30 => Keys.Tab,
      0x31 => Keys.Space,
      0x33 => Keys.Back,
      0x35 => Keys.Escape,
      0x75 => Keys.Delete,
      0x73 => Keys.Home,
      0x77 => Keys.End,
      0x74 => Keys.PageUp,
      0x79 => Keys.PageDown,
      0x7B => Keys.Left,
      0x7C => Keys.Right,
      0x7D => Keys.Down,
      0x7E => Keys.Up,
      0x7A => Keys.F1,
      0x78 => Keys.F2,
      0x63 => Keys.F3,
      0x76 => Keys.F4,
      0x60 => Keys.F5,
      0x61 => Keys.F6,
      0x62 => Keys.F7,
      0x64 => Keys.F8,
      0x65 => Keys.F9,
      0x6D => Keys.F10,
      0x67 => Keys.F11,
      0x6F => Keys.F12,
      _ => Keys.None,
    };

    if (named != Keys.None)
      return named;

    var typed = CocoaRuntime.SendPointer(theEvent, CocoaRuntime.sel_registerName("charactersIgnoringModifiers"));
    if (typed == 0 || CocoaRuntime.SendInteger(typed, CocoaRuntime.sel_registerName("length")) < 1)
      return Keys.None;

    // Asked for as one character rather than read back as a string: a key press is not the paint
    // path, but an allocation per keystroke is still one nobody asked for.
    var character = (char)CocoaRuntime.SendUShort(typed, CocoaRuntime.sel_registerName("characterAtIndex:"), 0);

    // Letters and digits carry their (uppercased) ASCII code, matching the Win32 virtual-key
    // numbering that Keys is built on — the same arithmetic the GTK backend does.
    return char.ToUpperInvariant(character) switch {
      >= 'A' and <= 'Z' or >= '0' and <= '9' => (Keys)char.ToUpperInvariant(character),
      '+' or '=' => Keys.Oemplus,
      '-' or '_' => Keys.OemMinus,
      ',' => Keys.Oemcomma,
      '.' => Keys.OemPeriod,
      '*' => Keys.Multiply,
      '/' or '?' => Keys.OemQuestion,
      ';' or ':' => Keys.OemSemicolon,
      '`' or '~' => Keys.Oemtilde,
      '[' or '{' => Keys.OemOpenBrackets,
      '\\' or '|' => Keys.OemPipe,
      ']' or '}' => Keys.OemCloseBrackets,
      '\'' or '"' => Keys.OemQuotes,
      _ => Keys.None,
    };
  }

  /// <summary>
  /// AppKit is rebuilding this view's cursor rectangles: claim the whole of it for the shape the
  /// control asked for, or claim nothing and let the window's own arrow stand.
  /// </summary>
  /// <remarks>
  /// The rectangle is read back off the view rather than taken from the peer's buffered bounds,
  /// because a cursor rectangle is in the view's own coordinates and a window's content view is one
  /// of these too without having a peer behind it. <c>NSView</c>'s own implementation claims nothing,
  /// so overriding it without calling up loses no platform behaviour.
  /// </remarks>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void ResetCursorRects(nint self, nint selector) {
    try {
      var cursor = CocoaCursor.For(self);
      if (cursor == 0)
        return;

      var bounds = CocoaRuntime.SendRect(self, CocoaRuntime.sel_registerName("bounds"));
      CocoaRuntime.SendCursorRect(self, CocoaRuntime.sel_registerName("addCursorRect:cursor:"), bounds, cursor);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }
  }

  /// <summary>Answers YES, so this view's coordinates run top-left down like the toolkit's.</summary>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static byte IsFlipped(nint self, nint selector) => 1;

  /// <summary>The activating click goes through to the surface (see the class setup).</summary>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static byte AcceptsFirstMouse(nint self, nint selector, nint theEvent) => 1;

  /// <summary>AppKit's paint callback, dispatched to the canvas that owns the view.</summary>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static void DrawRect(nint self, nint selector, CocoaRuntime.CGRect dirty) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is not { } canvas) {
        // A window's content view is of this class too, with no canvas behind it: it paints the
        // window's background image, if the window has one.
        if (CocoaNative.CurrentContext() is var windowContext and not 0)
          CocoaWindowPeer.DrawBackground(self, windowContext);

        return;
      }

      var context = CocoaNative.CurrentContext();
      if (context == 0)
        return;

      var area = new Rectangle(0, 0, canvas._bounds.Width, canvas._bounds.Height);
      using var graphics = new CocoaGraphics(context);
      canvas.Paint?.Invoke(canvas, new(graphics, area));
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }
  }

  public void SetBounds(Rectangle bounds) {
    _bounds = bounds;
    if (_view != 0)
      CocoaRuntime.SendRectVoidOnly(_view, CocoaRuntime.sel_registerName("setFrame:"), new(bounds.X, bounds.Y, bounds.Width, bounds.Height));
  }

  public void InvalidateAll() {
    if (_view != 0)
      CocoaRuntime.SendVoid(_view, CocoaRuntime.sel_registerName("setNeedsDisplay:"), true);
  }

  public void Invalidate(Rectangle bounds) => this.InvalidateAll();

  /// <inheritdoc cref="CocoaControlPeer.PointToScreen"/>
  public Point PointToScreen(Point clientPoint)
      => CocoaRuntime.TryScreenPoint(_view, clientPoint, out var screen)
          ? screen
          : new(_bounds.X + clientPoint.X, _bounds.Y + clientPoint.Y);

  public void AddChild(IControlPeer child) {
    if (_view == 0)
      return;

    CocoaChildOrder.Follow(_view, _accessibleOwner);

    var view = child switch {
      CocoaCanvasPeer canvas when canvas.Handle != 0 => canvas.Handle,
      CocoaControlPeer control when control.Handle != 0 => control.Handle,
      _ => 0,
    };

    if (view != 0)
      CocoaRuntime.SendVoid(_view, CocoaRuntime.sel_registerName("addSubview:"), view);
  }

  /// <inheritdoc/>
  /// <remarks>Adding a subview that is already one moves it to the top of its siblings.</remarks>
  public void BringChildToFront(IControlPeer child) {
    var view = child switch {
      CocoaCanvasPeer canvas => canvas.Handle,
      CocoaControlPeer control => control.Handle,
      _ => 0,
    };

    if (_view != 0 && view != 0)
      CocoaRuntime.SendVoid(_view, CocoaRuntime.sel_registerName("addSubview:"), view);
  }

  /// <inheritdoc/>
  public void RemoveChild(IControlPeer child) {
    var view = child switch {
      CocoaCanvasPeer canvas => canvas.Handle,
      CocoaControlPeer control => control.Handle,
      _ => 0,
    };

    if (view != 0)
      CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("removeFromSuperview"));
  }

  public void SetVisible(bool visible) {
    if (_view != 0)
      CocoaRuntime.SendVoid(_view, CocoaRuntime.sel_registerName("setHidden:"), !visible);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The case the seam exists for. Nothing an owner-drawn control paints is legible to an
  /// accessibility client — the view is one rectangle of pixels — so whatever the core says here is
  /// the only description there will ever be.
  /// </remarks>
  public void SetAccessibleInfo(string? name, string? description, AccessibleRole role) {
    _accessibleDescription = description;
    CocoaAccessibility.Describe(_view, name, description, role);
  }

  /// <summary>The description the core set, which <c>accessibilityHelp</c> answers when the control has no help.</summary>
  private string? _accessibleDescription;

  /// <summary>The control this canvas realizes, whose accessible object answers <c>accessibilityHelp</c>.</summary>
  private Control? _accessibleOwner;

  /// <inheritdoc/>
  public void AttachAccessible(Control owner) => _accessibleOwner = owner;

  /// <summary>The control painted on <paramref name="view"/>; null for a view without one, such as a window's content.</summary>
  internal static Control? OwnerOf(nint view) => CanvasOf(view)?._accessibleOwner;

  /// <inheritdoc/>
  /// <remarks>The control's own check mark or position; its parts have no elements here yet (#269).</remarks>
  public void NotifyAccessible(AccessibleEvent kind, AccessibleObject element) {
    if (kind is AccessibleEvent.StateChange or AccessibleEvent.ValueChange && _accessibleOwner is { } owner && ReferenceEquals(owner.AccessibilityObject, element))
      CocoaAccessibility.ValueChanged(_view);
  }

  /// <inheritdoc/>
  public void NotifyLiveRegion(string text, AutomationLiveSetting setting) => CocoaAccessibility.Announce(_view, text, setting);

  /// <summary><c>accessibilityHelp</c>: the control's help, else its description, as an autoreleased string; nil for none.</summary>
  [System.Runtime.InteropServices.UnmanagedCallersOnly]
  private static nint AccessibilityHelp(nint self, nint selector) {
    try {
      using var held = CocoaLifetime.Hold();
      if (CanvasOf(self) is not { } canvas)
        return 0;

      string? help;
      try {
        help = canvas._accessibleOwner?.AccessibilityObject.Help;
      } catch {
        help = null; // an exception must not unwind into AppKit's frames
      }

      if (string.IsNullOrEmpty(help))
        help = canvas._accessibleDescription;

      if (string.IsNullOrEmpty(help) || CocoaRuntime.NSString(help) is not (var text and not 0))
        return 0;

      return CocoaRuntime.SendPointer(text, CocoaRuntime.sel_registerName("autorelease"));
    } catch (Exception exception) {
      using var held = CocoaLifetime.Hold();
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <inheritdoc/>
  /// <remarks>Parked for the view's own <see cref="ResetCursorRects"/> to claim, since AppKit asks
  /// rather than being told.</remarks>
  public void SetCursor(Cursor cursor) => CocoaCursor.Apply(_view, cursor, this);

  /// <inheritdoc/>
  /// <remarks>
  /// Served the same way a native widget's is, though the core does not come here for it: an
  /// owner-drawn control is watched through its canvas mouse pipeline and floats the toolkit's own
  /// popup. The seam is <c>IControlPeer</c>'s, so a caller that reaches it gets the platform's tip
  /// rather than silence.
  /// </remarks>
  public void ShowToolTip(string? text) => CocoaToolTip.Apply(_view, text);

  /// <inheritdoc/>
  /// <remarks>
  /// The window is what holds the keyboard, and it is told which of its views has it. A canvas that
  /// is not in a window yet has nothing to ask, which is the same shape every other late-binding
  /// call in this backend has.
  /// </remarks>
  public void Focus() {
    if (_view == 0)
      return;

    var window = CocoaRuntime.SendPointer(_view, CocoaRuntime.sel_registerName("window"));
    if (window != 0)
      CocoaRuntime.SendVoid(window, CocoaRuntime.sel_registerName("makeFirstResponder:"), _view);
  }

  /// <inheritdoc/>
  /// <remarks>Read back by the class's own <c>acceptsFirstResponder</c>, because AppKit asks the view
  /// rather than being told — the same asking-not-telling shape the cursor takes.</remarks>
  public void SetFocusable(bool focusable) => _focusable = focusable;

  /// <inheritdoc/>
  /// <remarks>Raised by <see cref="CocoaFocus"/> from the window's own <c>makeFirstResponder:</c>,
  /// which is the one call every focus change on this platform passes through.</remarks>
  void ICocoaFocusTarget.RaiseGotFocus() => GotFocus?.Invoke(this, EventArgs.Empty);

  /// <inheritdoc cref="ICocoaFocusTarget.RaiseGotFocus"/>
  void ICocoaFocusTarget.RaiseLostFocus() => LostFocus?.Invoke(this, EventArgs.Empty);

  // --- Not applicable to a surface the toolkit paints itself -----------------------------------
  //
  // A canvas is a rectangle of pixels the control draws into. Its caption, its font, its colours and
  // its enabled look are all things the control's own OnPaint puts there, from the core's state and
  // the platform's theme — so a view told any of them would either draw nothing with it or draw it
  // twice. The core keeps every one of these and hands them to the painter; there is nothing here to
  // forward them to.

  public void SetText(string text) { }

  public void SetEnabled(bool enabled) { }

  public void SetFont(Font font) { }

  public void SetColors(Color foreColor, Color backColor) { }

  public void Dispose() {
    var view = _view;
    _view = 0;
    CocoaFocus.Forget(view, this);
    CocoaCursor.Forget(view, this);
    CocoaChildOrder.Forget(view);
    CocoaLifetime.Discard(view);
  }
}
