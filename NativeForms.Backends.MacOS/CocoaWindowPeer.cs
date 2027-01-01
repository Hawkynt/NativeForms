using System.ComponentModel;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.MacOS;

/// <summary>
/// A top-level window: a real <c>NSWindow</c> driven through Objective-C messaging.
/// </summary>
/// <remarks>
/// <para>
/// Cocoa's screen origin is the bottom left and its y-axis grows upward, while the toolkit's — like
/// Win32's and GTK's — is the top left growing down. Every rectangle crossing this boundary is flipped
/// against the main screen's height, in one place, so the rest of the backend can think in the
/// toolkit's coordinates. Getting this wrong does not crash; it puts windows off-screen and reads as
/// "nothing appeared", which is why it lives in one named pair of helpers rather than at each call.
/// </para>
/// <para>
/// Members that AppKit needs a hosted view or a run loop for are honest no-ops for now rather than
/// throws: a throw from <c>SetCursor</c> would take the process down over a cursor, and the probe
/// exists to report how far the window gets, which it cannot do if every unimplemented corner is
/// fatal. What is genuinely missing is tracked in <c>docs/PRD.md</c> §2 rather than by exception.
/// </para>
/// </remarks>
internal sealed partial class CocoaWindowPeer : IWindowPeer, ICocoaWindowDelegateTarget {
  private readonly CocoaBackend _backend;
  // NSWindowStyleMask
  private const nint _Titled = 1 << 0;
  private const nint _Closable = 1 << 1;
  private const nint _Miniaturizable = 1 << 2;
  private const nint _Resizable = 1 << 3;
  private const nint _Borderless = 0;

  /// <summary>NSBackingStoreBuffered.</summary>
  private const nint _Buffered = 2;

  private nint _window;
  private Rectangle _bounds = new(0, 0, 400, 300);
  private nint _style = _Titled | _Closable | _Miniaturizable | _Resizable;

  private bool _quitsOnClose;

  /// <summary>Whether <see cref="Close"/> has already run, which is also what ends a modal loop.</summary>
  private volatile bool _closed;

  /// <summary>NSWindowButton: the miniaturize button is 1 and the zoom button 2.</summary>
  private const nint _MiniaturizeButton = 1;
  private const nint _ZoomButton = 2;

  /// <summary>
  /// What AppKit's own <c>maxSize</c> starts as, and therefore what "no limit on this axis" is.
  /// </summary>
  private const double _Unbounded = double.MaxValue;

  // Buffered, because a border-style change rewrites the whole style mask and AppKit rebuilds the
  // caption's buttons from it — so whatever was said about them has to be said again afterwards.
  private bool _minimizeBox = true;
  private bool _maximizeBox = true;

  /// <summary>The window's delegate, which reports its moves and resizes (#162).</summary>
  private nint _delegate;

  /// <summary>The user's move or resize in flight, if any (#162).</summary>
  private CocoaMoveSizeGesture _gesture;

  /// <summary>Set while <see cref="SetBounds"/> moves the window, so its own move is not reported back as the user's.</summary>
  private bool _settingBounds;

  /// <summary>The window state the form last heard, read back from <c>isMiniaturized</c>/<c>isZoomed</c>.</summary>
  private FormWindowState _windowState;

  /// <summary>The windows with a gesture in flight, which the event loop polls for its end.</summary>
  private static readonly List<CocoaWindowPeer> _gestures = [];

  public CocoaWindowPeer(CocoaBackend backend) {
    _backend = backend;

    // The toolkit's own NSWindow subclass rather than the stock one: a first responder only ever
    // changes because something asked the window to change it, so that is where this backend hears
    // about focus (see CocoaFocus). Nothing else about the window differs.
    var windows = CocoaFocus.WindowClass;
    var allocated = windows == 0 ? 0 : CocoaRuntime.SendPointer(windows, CocoaRuntime.sel_registerName("alloc"));
    _window = allocated == 0
        ? 0
        : CocoaRuntime.SendRect(
            allocated,
            CocoaRuntime.sel_registerName("initWithContentRect:styleMask:backing:defer:"),
            ToCocoa(_bounds),
            _style,
            _Buffered,
            false);

    // Off by default, and a window that has it off never even generates the events its views would
    // have to be offered — so a press arrived, a drag arrived, the wheel arrived, and hover did
    // not. Nothing under the pointer highlighted and a menu could not be read at all.
    if (_window != 0)
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setAcceptsMouseMovedEvents:"), true);

    // A window built this way frees itself when it is closed, which is right for a document window
    // AppKit owns and wrong for one a peer holds a pointer to: the core closes a modal form and
    // then disposes its peer tree, so the second message would go to memory that is no longer a
    // window. Held instead, and the peer is the only owner there is.
    if (_window != 0)
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setReleasedWhenClosed:"), false);

    // A window's content view is a plain NSView, so its origin is the bottom left and every direct
    // child lands mirrored — the menu bar at the foot of the window, the tab strip off the top.
    // Replacing it with the canvas class, which answers isFlipped, makes the window agree with the
    // coordinates its children were laid out in. The same view is the external file-drop destination.
    if (_window != 0 && CocoaCanvasPeer.CreateFlippedView() is var content && content != 0) {
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setContentView:"), content);
      CocoaLifetime.HandOver(content);
      CocoaExternalDrop.Attach(content, this);
      _contents[content] = this;
    }

    _delegate = CocoaWindowDelegate.Attach(_window, this);
    if (_window != 0)
      _backingScale = CocoaRuntime.SendDouble(_window, CocoaRuntime.sel_registerName("backingScaleFactor"));
  }

  /// <summary>The window handle, for the parts of the backend that message it directly.</summary>
  internal nint Handle => _window;

  /// <inheritdoc/>
  public nint NativeHandle => _window;

  public event EventHandler? GotFocus;
  public event EventHandler? LostFocus;
  public event EventHandler<MouseEventArgs>? PointerMove;
  public event EventHandler? PointerLeave;
  public event EventHandler<ContextMenuRequestedEventArgs>? ContextMenuRequested;
  public event EventHandler<CancelEventArgs>? CloseRequested;
  public event EventHandler? Closed;
  public event EventHandler<Rectangle>? BoundsChangedByUser;
  public event EventHandler<FormWindowState>? WindowStateChanged;
  public event EventHandler? MoveSizeStarted;
  public event EventHandler? MoveSizeEnded;
  public event EventHandler? Activated;
  public event EventHandler? Deactivated;
  public event EventHandler<DpiChangedEventArgs>? DpiChanged;

  /// <summary>Whether the caption keeps its buttons (<c>ControlBox</c>); off, the style mask loses them.</summary>
  private bool _controlBox = true;

  /// <summary>The style mask the border style asks for, before <see cref="_controlBox"/> takes the buttons away.</summary>
  private nint _borderMask = _Titled | _Closable | _Miniaturizable | _Resizable;

  /// <summary>The backing scale as last seen, so a change can report the old DPI.</summary>
  private double _backingScale;

  /// <summary>Waits for the window to be ordered front (<see cref="InvokeWhenPainted"/>).</summary>
  private Action? _whenShown;

  /// <summary>The main screen's height, which is the axis every flip turns around.</summary>
  private static double ScreenHeight => CocoaNative.CGDisplayPixelsHigh(CocoaNative.CGMainDisplayID());

  /// <summary>Turns a toolkit rectangle into Cocoa's bottom-left space.</summary>
  private static CocoaRuntime.CGRect ToCocoa(Rectangle bounds)
      => new(bounds.X, ScreenHeight - bounds.Y - bounds.Height, bounds.Width, bounds.Height);

  /// <summary>Turns a Cocoa frame back into the toolkit's top-left space.</summary>
  private static Rectangle FromCocoa(CocoaRuntime.CGRect frame)
      => new(
          (int)Math.Round(frame.X),
          (int)Math.Round(ScreenHeight - frame.Y - frame.Height),
          (int)Math.Round(frame.Width),
          (int)Math.Round(frame.Height));

  public void SetBounds(Rectangle bounds) {
    _bounds = bounds;
    if (_window == 0)
      return;

    _settingBounds = true;
    try {
      CocoaRuntime.SendRectVoid(_window, CocoaRuntime.sel_registerName("setFrame:display:"), ToCocoa(bounds), true);
    } finally {
      _settingBounds = false;
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// A move starts at <c>windowWillMove:</c> and a resize at <c>windowWillStartLiveResize:</c>, each only
  /// with the primary button held. A resize ends at <c>windowDidEndLiveResize:</c>; a move ends at the
  /// left mouse-up the event loop sees, or at the loop's poll of <c>+[NSEvent pressedMouseButtons]</c>,
  /// because the window server runs a caption drag and the release may never come back as an event.
  /// The decisions are <see cref="CocoaMoveSizeGesture"/>'s; this peer only feeds it.
  /// </para>
  /// <para>
  /// The frame is read back before the end is reported, so a form hears the final
  /// <c>LocationChanged</c> before <c>ResizeEnd</c> even where AppKit reports the move late.
  /// </para>
  /// </remarks>
  public void OnWindowNotice(CocoaWindowNotice notice) {
    switch (notice) {
      case CocoaWindowNotice.WillMove:
        if (_gesture.OnWillMove(PrimaryButtonHeld()))
          this.StartGesture();
        break;
      case CocoaWindowNotice.WillStartLiveResize:
        if (_gesture.OnWillStartLiveResize(PrimaryButtonHeld()))
          this.StartGesture();
        break;
      case CocoaWindowNotice.DidEndLiveResize:
        this.SyncFrame();
        if (_gesture.OnDidEndLiveResize())
          this.EndGesture();
        break;
      case CocoaWindowNotice.DidMove:
      case CocoaWindowNotice.DidResize:
        this.SyncFrame();
        break;
      case CocoaWindowNotice.DidBecomeKey:
        if (!CocoaPopupPeer.KeyReturnedTo(_window))
          Activated?.Invoke(this, EventArgs.Empty);
        break;
      case CocoaWindowNotice.DidResignKey:
        if (!CocoaPopupPeer.IsTakingKeyFrom(_window))
          Deactivated?.Invoke(this, EventArgs.Empty);
        break;
      case CocoaWindowNotice.DidChangeBackingProperties:
        this.OnBackingScaleChanged();
        break;
    }
  }

  /// <summary>Whether the primary mouse button is down right now, whatever the event queue says.</summary>
  private static bool PrimaryButtonHeld() {
    var events = CocoaRuntime.objc_getClass("NSEvent");
    return events != 0 && (CocoaRuntime.SendInteger(events, CocoaRuntime.sel_registerName("pressedMouseButtons")) & 1) != 0;
  }

  /// <summary>
  /// Reports where the window really is when that differs from what the toolkit last knew — the user's
  /// move or resize. The peer's own <see cref="SetBounds"/> is not reported back.
  /// </summary>
  private void SyncFrame() {
    if (_window == 0 || _settingBounds || _closed)
      return;

    var actual = FromCocoa(CocoaRuntime.SendRect(_window, CocoaRuntime.sel_registerName("frame")));
    if (actual == _bounds)
      return;

    _bounds = actual;
    this.SyncWindowState();
    BoundsChangedByUser?.Invoke(this, actual);
  }

  /// <summary>
  /// Reports a minimize, zoom or un-zoom before the frame it moved the window to, so the form keeps the frame it
  /// had as its restore bounds. AppKit counts a window the user sized to fill the screen as zoomed, too.
  /// </summary>
  private void SyncWindowState() {
    var state = CocoaRuntime.SendBool(_window, CocoaRuntime.sel_registerName("isMiniaturized"))
        ? FormWindowState.Minimized
        : CocoaRuntime.SendBool(_window, CocoaRuntime.sel_registerName("isZoomed"))
            ? FormWindowState.Maximized
            : FormWindowState.Normal;
    if (state == _windowState)
      return;

    _windowState = state;
    WindowStateChanged?.Invoke(this, state);
  }

  private void StartGesture() {
    _gestures.Add(this);
    MoveSizeStarted?.Invoke(this, EventArgs.Empty);
  }

  private void EndGesture() {
    _gestures.Remove(this);
    MoveSizeEnded?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>
  /// One turn of the event loop: every window mid-gesture reads its frame back — a caption drag the
  /// window server runs may report its moves late — and ends its gesture once the button is up.
  /// </summary>
  internal static void PollGestures() {
    if (_gestures.Count == 0)
      return;

    var held = PrimaryButtonHeld();
    for (var i = _gestures.Count - 1; i >= 0; --i) {
      if (i >= _gestures.Count)
        continue; // an earlier end's handlers closed more than one window

      var peer = _gestures[i];
      peer.SyncFrame();
      if (peer._gesture.OnPoll(held))
        peer.EndGesture();
    }
  }

  /// <summary>Offers an event the loop is about to dispatch: a left mouse-up ends every gesture in flight. Never consumes it.</summary>
  /// <summary>
  /// F1 at the top level, before the first responder sees it: a native button or list keeps its keys to
  /// itself, so this is the one place help can be requested for every control. Returns whether the
  /// window's form consumed it; one nobody took is dispatched as usual.
  /// </summary>
  internal static bool InterceptHelp(nint theEvent) {
    // NSEventTypeKeyDown.
    if (theEvent == 0 || CocoaRuntime.SendInteger(theEvent, CocoaRuntime.sel_registerName("type")) != 10
        || CocoaCanvasPeer.KeyOf(theEvent) != Keys.F1 || CocoaCanvasPeer.ModifiersOf(theEvent) != KeyModifiers.None)
      return false;

    var window = CocoaRuntime.SendPointer(theEvent, CocoaRuntime.sel_registerName("window"));
    return window != 0 && Form.FromNativeWindow(window)?.ProcessHelpKey() == true;
  }

  internal static void ObserveEvent(nint theEvent) {
    if (_gestures.Count == 0 || theEvent == 0)
      return;

    // NSEventTypeLeftMouseUp
    if (CocoaRuntime.SendInteger(theEvent, CocoaRuntime.sel_registerName("type")) != 2)
      return;

    for (var i = _gestures.Count - 1; i >= 0; --i) {
      if (i >= _gestures.Count)
        continue;

      var peer = _gestures[i];
      peer.SyncFrame();
      if (peer._gesture.OnLeftMouseUp())
        peer.EndGesture();
    }
  }

  public void SetText(string text) {
    if (_window == 0)
      return;

    var title = CocoaRuntime.NSString(text);
    if (title == 0)
      return;

    CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setTitle:"), title);
    CocoaNative.CFRelease(title);
  }

  public void SetVisible(bool visible) => this.SetVisible(visible, activate: true);

  /// <inheritdoc/>
  /// <remarks><c>orderFront:</c> instead of <c>makeKeyAndOrderFront:</c>: the window comes up without becoming key.</remarks>
  public void ShowWithoutActivation() => this.SetVisible(true, activate: false);

  private void SetVisible(bool visible, bool activate) {
    if (_window == 0)
      return;

    if (visible) {
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName(activate ? "makeKeyAndOrderFront:" : "orderFront:"), 0);
      if (_whenShown is { } action) {
        _whenShown = null;
        action();
      }
    } else
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("orderOut:"), 0);
  }

  /// <summary>
  /// AppKit draws an ordered-front window at the end of the run-loop pass, so "painted" is "ordered front": the
  /// action runs now when the window is on screen, otherwise when it is next shown (a modal session shows it).
  /// </summary>
  public void InvokeWhenPainted(Action action) {
    if (_window != 0 && !CocoaRuntime.SendBool(_window, CocoaRuntime.sel_registerName("isVisible"))) {
      _whenShown = action;
      return;
    }

    action();
  }

  public void Show() => this.SetVisible(true);

  /// <inheritdoc/>
  /// <remarks><c>activateIgnoringOtherApps:</c> on the application, then <c>makeKeyAndOrderFront:</c> on the window.</remarks>
  public void Activate() {
    if (_window == 0)
      return;
    var app = CocoaRuntime.SendToClass("NSApplication", "sharedApplication");
    if (app != 0)
      CocoaRuntime.SendVoid(app, CocoaRuntime.sel_registerName("activateIgnoringOtherApps:"), true);
    CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("makeKeyAndOrderFront:"), 0);
  }

  public void Close() {
    // Once. The core closes a form and then disposes its peer tree, and disposal closes too, so a
    // form shown modally would otherwise report itself closed twice and end a session that had
    // already ended.
    if (_closed)
      return;

    _closed = true;
    if (_gesture.Abandon())
      _gestures.Remove(this);

    if (_window != 0) {
      CocoaWindowDelegate.Detach(_window, _delegate);
      _delegate = 0;
      var content = CocoaRuntime.SendPointer(_window, CocoaRuntime.sel_registerName("contentView"));
      CocoaExternalDrop.Forget(content);
      CocoaCursor.Forget(content, this);
      _backgrounds.TryRemove(content, out _);
      _contents.TryRemove(content, out _);
      CocoaChildOrder.Forget(content);
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("close"));
    }

    Closed?.Invoke(this, EventArgs.Empty);

    // The main window closing is what ends the application. AppKit would normally do this through
    // NSApplicationDelegate's applicationShouldTerminateAfterLastWindowClosed:, which needs a
    // delegate object; the peer knows the same fact and can say so directly.
    if (_quitsOnClose)
      _backend.Quit();
  }

  public void SetBorderStyle(FormBorderStyle borderStyle) {
    _borderMask = borderStyle switch {
      FormBorderStyle.None => _Borderless,
      FormBorderStyle.FixedSingle or FormBorderStyle.FixedDialog or FormBorderStyle.FixedToolWindow
          => _Titled | _Closable,
      _ => _Titled | _Closable | _Miniaturizable | _Resizable,
    };

    this.ApplyStyleMask();
  }

  /// <summary>Writes the style mask: the border style's, without the closable and miniaturizable buttons while the control box is off.</summary>
  private void ApplyStyleMask() {
    _style = _controlBox ? _borderMask : _borderMask & ~(_Closable | _Miniaturizable);
    if (_window == 0)
      return;

    CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setStyleMask:"), _style);
    this.ApplyCaptionButtons();
  }

  /// <inheritdoc/>
  /// <remarks>The traffic lights go with it: the close and minimize buttons leave the style mask, and the zoom button is greyed.</remarks>
  public void SetControlBox(bool visible) {
    _controlBox = visible;
    this.ApplyStyleMask();
  }

  /// <inheritdoc/>
  /// <remarks>A window has no Dock entry of its own, so the nearest list a window can leave is the Window menu.</remarks>
  public void SetShowInTaskbar(bool visible) {
    if (_window != 0)
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setExcludedFromWindowsMenu:"), !visible);
  }

  /// <inheritdoc/>
  /// <remarks><c>NSWindowSharingNone</c> keeps the window out of captures; AppKit cannot black out only the content,
  /// so <see cref="ScreenCaptureMode.HideContent"/> hides it as well.</remarks>
  public void SetScreenCaptureMode(ScreenCaptureMode mode) {
    if (_window != 0)
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setSharingType:"), mode == ScreenCaptureMode.Allow ? (nint)1 : 0);
  }

  /// <summary><c>windowDidChangeBackingProperties:</c>: reports the new scale as a DPI change. AppKit keeps the window's size in points itself.</summary>
  private void OnBackingScaleChanged() {
    if (_window == 0)
      return;

    var scale = CocoaRuntime.SendDouble(_window, CocoaRuntime.sel_registerName("backingScaleFactor"));
    if (scale <= 0 || scale == _backingScale)
      return;

    var old = _backingScale > 0 ? _backingScale : 1d;
    _backingScale = scale;
    DpiChanged?.Invoke(this, new DpiChangedEventArgs((int)Math.Round(96 * old), (int)Math.Round(96 * scale), Rectangle.Empty));
  }

  public void SetWindowState(FormWindowState state) {
    var previous = _windowState;
    _windowState = state;
    if (_window == 0)
      return;

    switch (state) {
      case FormWindowState.Minimized:
        CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("miniaturize:"), 0);
        break;
      case FormWindowState.Maximized:
        if (!CocoaRuntime.SendBool(_window, CocoaRuntime.sel_registerName("isZoomed")))
          CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("zoom:"), 0);
        break;
      default:
        // Only a window that is in the Dock or on its way there: the window server answers later, and AppKit then
        // brings the window to the front whatever became of it, so a form closed at once would come back (#1138).
        if (previous == FormWindowState.Minimized || CocoaRuntime.SendBool(_window, CocoaRuntime.sel_registerName("isMiniaturized")))
          CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("deminiaturize:"), 0);

        // zoom: toggles, so a zoomed window goes back to the frame it had.
        if (CocoaRuntime.SendBool(_window, CocoaRuntime.sel_registerName("isZoomed")))
          CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("zoom:"), 0);
        break;
    }
  }

  public void SetTopMost(bool topMost) {
    if (_window != 0)
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setLevel:"), topMost ? 3 : 0);
  }

  public void SetOpacity(double opacity) {
    if (_window != 0)
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setAlphaValue:"), opacity);
  }

  /// <summary>The windows painting a background image, by content view: what the content view's
  /// <c>drawRect:</c> asks, since that view is a bare canvas-class view with no canvas behind it.</summary>
  private static readonly System.Collections.Concurrent.ConcurrentDictionary<nint, CocoaWindowPeer> _backgrounds = new();

  private IImage? _backgroundImage;
  private ImageLayout _backgroundLayout;
  private Rectangle _backgroundArea;

  /// <inheritdoc/>
  /// <remarks>
  /// Painted by the content view's own <c>drawRect:</c>, which AppKit runs before the subviews, over
  /// the window's background colour. A view that draws itself is redrawn whole when the window
  /// resizes, so a stretched or zoomed image follows the size.
  /// </remarks>
  public void SetBackgroundImage(IImage? image, ImageLayout layout) {
    _backgroundImage = image;
    _backgroundLayout = layout;
    var content = _window == 0 ? 0 : CocoaRuntime.SendPointer(_window, CocoaRuntime.sel_registerName("contentView"));
    if (content == 0)
      return;

    if (image is null)
      _backgrounds.TryRemove(content, out _);
    else
      _backgrounds[content] = this;

    CocoaRuntime.SendVoid(content, CocoaRuntime.sel_registerName("setNeedsDisplay:"), true);
  }

  /// <inheritdoc/>
  public void SetBackgroundImageArea(Rectangle area) {
    if (_backgroundArea == area)
      return;

    _backgroundArea = area;
    var content = _window == 0 || _backgroundImage is null ? 0 : CocoaRuntime.SendPointer(_window, CocoaRuntime.sel_registerName("contentView"));
    if (content != 0)
      CocoaRuntime.SendVoid(content, CocoaRuntime.sel_registerName("setNeedsDisplay:"), true);
  }

  /// <summary>The window behind each content view, which the view's own <c>scrollWheel:</c> asks.</summary>
  private static readonly System.Collections.Concurrent.ConcurrentDictionary<nint, CocoaWindowPeer> _contents = new();

  /// <inheritdoc/>
  public event EventHandler<MouseEventArgs>? MouseWheel;

  /// <summary>
  /// Raises <see cref="MouseWheel"/> for the window whose content view is <paramref name="view"/>: a turn over the
  /// client area, or one a control in it passed up the responder chain. <see langword="false"/> for any other view.
  /// </summary>
  internal static bool RaiseWheel(nint view, MouseEventArgs e) {
    if (!_contents.TryGetValue(view, out var window))
      return false;

    window.MouseWheel?.Invoke(window, e);
    return true;
  }

  /// <summary>Paints the background image of the window whose content view is <paramref name="view"/>; <see langword="false"/> when it has none.</summary>
  internal static bool DrawBackground(nint view, nint context) {
    if (!_backgrounds.TryGetValue(view, out var window) || window._backgroundImage is not { } image)
      return false;

    var frame = CocoaRuntime.SendRect(view, CocoaRuntime.sel_registerName("bounds"));
    var bounds = new Rectangle(0, 0, (int)Math.Ceiling(frame.Width), (int)Math.Ceiling(frame.Height));
    using var graphics = new CocoaGraphics(context);
    BackgroundImageRenderer.Paint(graphics, image, window._backgroundLayout, window._backgroundArea.IsEmpty ? bounds : window._backgroundArea, bounds);
    return true;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Of the content view, not of the window: a form states its client points inside its client area,
  /// and the window's own origin is the frame's — a caption's height above it. The frame arithmetic
  /// remains for a window that is not on screen yet, which has no view to ask.
  /// </remarks>
  public Point PointToScreen(Point clientPoint)
      => _window != 0
          && CocoaRuntime.TryScreenPoint(
              CocoaRuntime.SendPointer(_window, CocoaRuntime.sel_registerName("contentView")),
              clientPoint,
              out var screen)
          ? screen
          : new(_bounds.X + clientPoint.X, _bounds.Y + clientPoint.Y);

  /// <inheritdoc/>
  /// <remarks>
  /// A window has no cursor of its own here — the shape belongs to whichever view the pointer is
  /// over — so the form's goes to its content view, which is one of the backend's own flipped views
  /// and therefore already answers <c>resetCursorRects</c>. A child that sets its own shape claims
  /// its own rectangle on top of this one, exactly as the ambient cursor is meant to work.
  /// </remarks>
  public void SetCursor(Cursor cursor) {
    if (_window != 0)
      CocoaCursor.Apply(CocoaRuntime.SendPointer(_window, CocoaRuntime.sel_registerName("contentView")), cursor, this);
  }

  /// <inheritdoc/>
  /// <remarks>A window has no hover text of its own here either, so the form's goes to the view
  /// that fills it — the same place its cursor goes.</remarks>
  public void ShowToolTip(string? text) {
    if (_window != 0)
      CocoaToolTip.Apply(CocoaRuntime.SendPointer(_window, CocoaRuntime.sel_registerName("contentView")), text);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// A window takes the keyboard by becoming the key window, which on this desktop also brings it
  /// forward — there is no way to be key and behind, and pretending otherwise would leave a form
  /// that answers the keyboard from underneath another window.
  /// </remarks>
  public void Focus() {
    if (_window != 0)
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("makeKeyAndOrderFront:"), 0);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Only the background. A window has a colour of its own — what shows through wherever no view
  /// paints — and that is exactly what a form's <c>BackColor</c> means here. A foreground has
  /// nothing to apply to: a window draws no text, and the ambient colour reaches the children that
  /// do through the core rather than through this call.
  /// </remarks>
  public void SetColors(Color foreColor, Color backColor) {
    if (_window != 0 && CocoaRuntime.NSColorOf(backColor) is var back and not 0)
      CocoaRuntime.SendVoid(_window, CocoaRuntime.sel_registerName("setBackgroundColor:"), back);
  }

  // --- Not applicable to a window on this desktop ----------------------------------------------
  //
  // There is no disabled window here. Windows is asked to grey one out while a modal dialog is up;
  // AppKit runs a modal session instead, which withholds events from every other window of the
  // application without any of them being told. And a window has no font: the caption is drawn by
  // the desktop in the desktop's own, which is the point of it looking like every other window.

  public void SetEnabled(bool enabled) { }

  public void SetFont(Font font) { }

  /// <summary>The form this window realizes.</summary>
  private Control? _owner;

  /// <inheritdoc/>
  public void AttachAccessible(Control owner) => _owner = owner;

  /// <summary>
  /// Puts a child's view into the window's content view, which is what makes it appear at all.
  /// </summary>
  public void AddChild(IControlPeer child) {
    if (_window == 0 || ViewOf(child) is not { } view)
      return;

    var content = CocoaRuntime.SendPointer(_window, CocoaRuntime.sel_registerName("contentView"));
    if (content == 0)
      return;

    CocoaChildOrder.Follow(content, _owner);
    CocoaRuntime.SendVoid(content, CocoaRuntime.sel_registerName("addSubview:"), view);
  }

  /// <inheritdoc/>
  public void RemoveChild(IControlPeer child) {
    if (ViewOf(child) is { } view)
      CocoaRuntime.SendVoid(view, CocoaRuntime.sel_registerName("removeFromSuperview"));
  }

  /// <summary>The AppKit object behind a peer, whichever kind of peer it is.</summary>
  private static nint? ViewOf(IControlPeer child)
      => child switch {
        CocoaCanvasPeer canvas when canvas.Handle != 0 => canvas.Handle,
        CocoaControlPeer control when control.Handle != 0 => control.Handle,
        _ => null,
      };

  /// <inheritdoc/>
  /// <remarks>
  /// <para>
  /// The owner is not disabled, and there is nothing missing in that: Windows greys the owner out
  /// while a dialog is up, where AppKit withholds events from every other window of the application
  /// through the modal session itself, without any of them being told. Passing the owner in would
  /// buy nothing here — the session is against this window, and every other one is behind it by
  /// consequence rather than by instruction.
  /// </para>
  /// <para>
  /// The window is shown first and the session only entered if it is still open, because a form
  /// whose <c>Load</c> closed it again has nothing to block on: entering a session for a window that
  /// is already gone is how a dialog turns into a hang.
  /// </para>
  /// </remarks>
  public void RunModal(IWindowPeer? owner) {
    this.Show();
    if (!_closed)
      _backend.RunModal(this);
  }

  /// <summary>Whether the window has been closed, which is one of the things that ends a modal loop.</summary>
  internal bool IsClosed => _closed;

  /// <inheritdoc/>
  /// <remarks>Greyed rather than removed, which is what this desktop does: the traffic lights are
  /// three, always in that order, and a window missing one of them reads as broken rather than as
  /// restricted.</remarks>
  public void SetMinimizeBox(bool visible) {
    _minimizeBox = visible;
    this.ApplyCaptionButtons();
  }

  /// <inheritdoc cref="SetMinimizeBox"/>
  public void SetMaximizeBox(bool visible) {
    _maximizeBox = visible;
    this.ApplyCaptionButtons();
  }

  /// <summary>Pushes both caption flags onto the window's own buttons.</summary>
  private void ApplyCaptionButtons() {
    SetButtonEnabled(_window, _MiniaturizeButton, _minimizeBox && _controlBox);
    SetButtonEnabled(_window, _ZoomButton, _maximizeBox && _controlBox);
  }

  /// <summary>
  /// Enables or greys one of the caption's standard buttons, if the window has one to give.
  /// </summary>
  /// <remarks>A borderless window answers nothing for any of them, so the absence is expected rather
  /// than a failure.</remarks>
  private static void SetButtonEnabled(nint window, nint which, bool enabled) {
    var button = window == 0
        ? 0
        : CocoaRuntime.SendPointer(window, CocoaRuntime.sel_registerName("standardWindowButton:"), which);

    if (button != 0)
      CocoaRuntime.SendVoid(button, CocoaRuntime.sel_registerName("setEnabled:"), enabled);
  }

  /// <inheritdoc/>
  /// <remarks>
  /// AppKit's limits are on the window's frame rather than on its content, which is the measurement
  /// the toolkit states its bounds in here too — so the number a caller gives is the number the user
  /// drags against, chrome included, exactly as on the other two platforms. A zero component lifts
  /// the limit on that axis: zero is already AppKit's own minimum, and the maximum goes back to the
  /// enormous value it starts at rather than to zero, which would pin the window shut.
  /// </remarks>
  public void SetSizeLimits(Size minimum, Size maximum) {
    if (_window == 0)
      return;

    CocoaRuntime.SendVoid(
        _window,
        CocoaRuntime.sel_registerName("setMinSize:"),
        new CocoaRuntime.CGSize(Math.Max(0, minimum.Width), Math.Max(0, minimum.Height)));

    CocoaRuntime.SendVoid(
        _window,
        CocoaRuntime.sel_registerName("setMaxSize:"),
        new CocoaRuntime.CGSize(
            maximum.Width > 0 ? maximum.Width : _Unbounded,
            maximum.Height > 0 ? maximum.Height : _Unbounded));
  }

  /// <inheritdoc/>
  /// <remarks>
  /// Refused rather than approximated. A window has no icon on this desktop: the caption shows a
  /// proxy icon only for a window that stands for a file on disk, and the only icon a running process
  /// can set is the application's own in the Dock — one per process, where this property is one per
  /// window, so a second form would silently replace the first form's. An application that set a
  /// per-window icon and got a per-process one would be worse off than one that got nothing, because
  /// nothing is visible in this page and a wrong Dock icon is not.
  /// </remarks>
  public void SetIcon(int width, int height, ReadOnlySpan<int> argb) { }

  public void SetQuitsOnClose(bool quits) => _quitsOnClose = quits;

  /// <inheritdoc/>
  /// <remarks>
  /// The peer owns the window, which takes its content view along (#1138). A window closed by a button of its own is
  /// still sending that button's event, and the release waits for it.
  /// </remarks>
  public void Dispose() {
    this.Close();
    var window = _window;
    _window = 0;
    CocoaPopupPeer.WindowGone(window);
    CocoaLifetime.Release(window);
  }

  /// <summary>Keeps the compiler from warning that these are never raised while AppKit events are pending.</summary>
  private void Unused() {
    GotFocus?.Invoke(this, EventArgs.Empty);
    LostFocus?.Invoke(this, EventArgs.Empty);
    PointerLeave?.Invoke(this, EventArgs.Empty);
    PointerMove?.Invoke(this, new(MouseButtons.None, 0, 0, 0));
    ContextMenuRequested?.Invoke(this, new(Point.Empty));
    CloseRequested?.Invoke(this, new());
  }
}
