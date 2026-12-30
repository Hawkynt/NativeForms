using System.Collections.Concurrent;
using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The Win32 peer for a top-level window (a <c>Form</c>). It registers a shared window class once,
/// creates a hidden <c>WS_OVERLAPPEDWINDOW</c>, hosts child controls in its client area, and translates
/// the native messages the toolkit cares about (<c>WM_COMMAND</c>, <c>WM_CLOSE</c>, <c>WM_DESTROY</c>)
/// into managed events.
/// </summary>
/// <remarks>
/// The window procedure is a static <see cref="UnmanagedCallersOnlyAttribute"/> function pointer (never
/// a managed delegate, which would not be AOT-safe and could be collected). It recovers the managed
/// peer purely through the static <see cref="_windows"/> map keyed by HWND — no captured state crosses
/// the native boundary.
/// </remarks>
internal sealed unsafe class WindowPeer : Win32ControlPeer, IWindowPeer, IWindowMessageDefault {
  private const string ClassName = "HawkyntNativeFormsWindow";

  /// <summary>Maps a live HWND to its managed peer so the static <see cref="WndProc"/> can find it.</summary>
  private static readonly ConcurrentDictionary<nint, WindowPeer> _windows = new();

  /// <summary>
  /// What a message loop does before dispatching: the application's message filters, then the keys it answers
  /// itself — the first Tab or Alt that shows the window's cues (never consumed), and a mnemonic or F1 that
  /// runs a handler the application wrote. An exception a filter or handler throws is reported like one from a
  /// window procedure, and the message counts as consumed.
  /// </summary>
  internal static bool PreDispatch(in NativeMethods.MSG message) {
    try {
      if (Filter(in message))
        return true;

      DispatchUICues(in message);
      if (Win32PopupPeer.Intercept(in message))
        return true;
      return DispatchMnemonic(in message) || DispatchHelp(in message);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
      return true;
    }
  }

  /// <summary>
  /// Offers the message to <see cref="Application.AddMessageFilter"/>'s filters, ahead of the toolkit's own
  /// routing, as WinForms' loop does: the real <c>MSG</c>, whatever it is. A filter's changes to it are not
  /// dispatched; answering true swallows it.
  /// </summary>
  internal static bool Filter(in NativeMethods.MSG message) {
    if (!Application.HasMessageFilters)
      return false;

    var m = Message.Create(message.hwnd, (int)message.message, (nint)message.wParam, message.lParam);
    return Application.FilterMessage(ref m);
  }

  // Translate Alt+key at the top level, including when a native child has focus.
  internal static bool DispatchMnemonic(in NativeMethods.MSG message) {
    if (message.message != NativeMethods.WM_SYSKEYDOWN || (message.lParam & (1 << 29)) == 0
        || NativeMethods.GetKeyState(NativeMethods.VK_CONTROL) < 0 || NativeMethods.GetKeyState(NativeMethods.VK_SHIFT) < 0)
      return false;
    var root = NativeMethods.GetAncestor(message.hwnd, 2); // GA_ROOT
    return _windows.TryGetValue(root, out var window) && Form.FromWindowPeer(window)?.ProcessMnemonic((Keys)message.wParam) == true;
  }

  // F1 at the top level, before the focused child sees it: a native button or list keeps its keys to
  // itself, so this is the one place help can be requested for every control. A consumed F1 is not
  // dispatched; one nobody took goes on to the focused window as usual.
  internal static bool DispatchHelp(in NativeMethods.MSG message) {
    if (message.message != NativeMethods.WM_KEYDOWN || message.wParam != NativeMethods.VK_F1
        || NativeMethods.GetKeyState(NativeMethods.VK_CONTROL) < 0 || NativeMethods.GetKeyState(NativeMethods.VK_SHIFT) < 0
        || NativeMethods.GetKeyState(NativeMethods.VK_MENU) < 0)
      return false;
    var root = NativeMethods.GetAncestor(message.hwnd, 2); // GA_ROOT
    return _windows.TryGetValue(root, out var window) && Form.FromWindowPeer(window)?.ProcessHelpKey() == true;
  }

  // The first keyboard navigation shows the cues a fresh window hides (see HideCuesUntilKeyboardUse): Tab the
  // focus rectangles, Alt or F10 the mnemonic underlines — what Windows Forms' ProcessUICues does on every key
  // down. Seen at the top level, before dispatch, so a native child that keeps its keys still shows them. The
  // message is never consumed.
  internal static void DispatchUICues(in NativeMethods.MSG message) {
    if (message.message != NativeMethods.WM_KEYDOWN && message.message != NativeMethods.WM_SYSKEYDOWN)
      return;

    var toShow = (int)message.wParam switch {
      NativeMethods.VK_TAB => NativeMethods.UISF_HIDEFOCUS,
      NativeMethods.VK_MENU or NativeMethods.VK_F10 => NativeMethods.UISF_HIDEACCEL,
      _ => 0,
    };
    if (toShow == 0)
      return;

    var root = NativeMethods.GetAncestor(message.hwnd, 2); // GA_ROOT
    if (!_windows.ContainsKey(root))
      return;

    var hidden = (int)NativeMethods.SendMessageW(root, NativeMethods.WM_QUERYUISTATE, 0, 0);
    if ((hidden & toShow) != 0)
      NativeMethods.SendMessageW(root, NativeMethods.WM_CHANGEUISTATE, NativeMethods.UIS_CLEAR | (toShow << 16), 0);
  }

  /// <summary>
  /// Hides the focus rectangles and mnemonic underlines of a fresh window until the keyboard is used, unless the
  /// user asked for keyboard cues always (<c>SPI_GETKEYBOARDCUES</c>) — the state Windows Forms gives every form
  /// it creates. A child created later inherits it from the window, and <see cref="DispatchUICues"/> clears it.
  /// </summary>
  private void HideCuesUntilKeyboardUse() {
    if (RuntimeNative.SystemParametersInfoW(NativeMethods.SPI_GETKEYBOARDCUES, 0, out var alwaysShown, 0) && alwaysShown != 0)
      return;

    NativeMethods.SendMessageW(
        Handle,
        NativeMethods.WM_CHANGEUISTATE,
        NativeMethods.UIS_SET | ((NativeMethods.UISF_HIDEFOCUS | NativeMethods.UISF_HIDEACCEL) << 16),
        0);
  }

  private static int _classRegistered;
  private static nint _classNamePtr;

  /// <summary>Child controls hosted by this window, keyed by their HMENU control identifier.</summary>
  private readonly Dictionary<int, Win32ChildPeer> _children = new();

  private int _nextControlId = 1000;

  /// <summary>Whether a <see cref="RunModal"/> loop currently owns this window.</summary>
  private bool _modal;

  /// <summary>Whether the modal window was closed (hidden); ends the <see cref="RunModal"/> loop.</summary>
  private bool _modalClosed;

  /// <summary>Whether an OLE drop target is registered on the window (else it takes <c>WM_DROPFILES</c>).</summary>
  private bool _oleDropTarget;

  private bool _quitsOnClose = true;

  /// <summary>Whether <see cref="Show"/> ran; before that, a window-state wish stays buffered.</summary>
  private bool _shown;

  private FormBorderStyle _borderStyle = FormBorderStyle.Sizable;
  private FormWindowState _windowState;
  private bool _minimizeBox = true;
  private bool _maximizeBox = true;
  private Size _minSize;
  private Size _maxSize;
  private double _opacity = 1d;
  private nint _icon;

  // The caption, taskbar and chrome settings (#455).
  private bool _controlBox = true;
  private bool _helpButton;
  private bool _showIcon = true;
  private bool _showInTaskbar = true;
  private System.Drawing.Color _transparencyKey;
  private Rectangle _maximizedBounds;

  /// <summary>The owner the form asked for, as opposed to the hidden one that keeps an unowned window out of the taskbar.</summary>
  private nint _owner;

  /// <summary>The size-grip scroll bar, or 0.</summary>
  private nint _sizeGrip;

  /// <summary>The DPI the window was last on, for <see cref="DpiChanged"/>'s old value.</summary>
  private uint _dpi;

  /// <summary>Whether the window has painted since it was shown; what waits for that, until then.</summary>
  private bool _painted;
  private Action? _whenPainted;

  /// <summary>Set while the caption's help button runs the system's context-help mode, so only its click becomes help.</summary>
  private bool _inContextHelp;

  /// <summary>Whether the user (<c>SC_CLOSE</c>) or the application (<see cref="Close"/>) is behind the <c>WM_CLOSE</c> being handled.</summary>
  private bool _closeIsOurs;

  /// <summary>Whether the forms agreed to the end of the session: Windows asks every window, the forms are asked once.</summary>
  private static bool _sessionMayEnd;

  /// <summary>
  /// The hidden window an unowned form with <c>ShowInTaskbar</c> off is owned by: the taskbar lists unowned
  /// windows only, and the hidden owner has no button of its own. Made once, on first use.
  /// </summary>
  private static nint _taskbarOwner;

  /// <inheritdoc/>
  public event EventHandler<System.ComponentModel.CancelEventArgs>? CloseRequested;

  /// <inheritdoc/>
  public event EventHandler? Closed;

  /// <inheritdoc/>
  public event EventHandler<Rectangle>? BoundsChangedByUser;

  /// <inheritdoc/>
  public event EventHandler<FormWindowState>? WindowStateChanged;

  /// <inheritdoc/>
  public event EventHandler? MoveSizeStarted;

  /// <inheritdoc/>
  public event EventHandler? MoveSizeEnded;

  /// <inheritdoc/>
  public event EventHandler<MouseEventArgs>? MouseWheel;

  /// <inheritdoc/>
  public event EventHandler? Activated;

  /// <inheritdoc/>
  public event EventHandler? Deactivated;

  /// <inheritdoc/>
  public event EventHandler<System.ComponentModel.CancelEventArgs>? HelpButtonClicked;

  /// <inheritdoc/>
  public event EventHandler<DpiChangedEventArgs>? DpiChanged;

  /// <inheritdoc/>
  public event EventHandler<InputLanguageChangingEventArgs>? InputLanguageChanging;

  /// <inheritdoc/>
  public event EventHandler<InputLanguageChangedEventArgs>? InputLanguageChanged;

  /// <inheritdoc/>
  public event EventHandler<UICuesEventArgs>? UICuesChanged;

  /// <inheritdoc/>
  /// <remarks><c>WM_QUERYUISTATE</c>: what the window hides; Windows keeps it per window and hands it to its children.</remarks>
  public UICues UICues {
    get {
      if (this.Handle == 0)
        return UICues.Shown;

      var hidden = (int)NativeMethods.SendMessageW(this.Handle, NativeMethods.WM_QUERYUISTATE, 0, 0);
      var cues = UICues.Shown;
      if ((hidden & NativeMethods.UISF_HIDEFOCUS) != 0)
        cues &= ~UICues.ShowFocus;
      if ((hidden & NativeMethods.UISF_HIDEACCEL) != 0)
        cues &= ~UICues.ShowKeyboard;

      return cues;
    }
  }

  /// <summary>Creates the (hidden) native top-level window and registers it for message routing.</summary>
  public WindowPeer() {
    EnsureClassRegistered();

    var hInstance = NativeMethods.GetModuleHandleW(null);
    Handle = NativeMethods.CreateWindowExW(
        0,
        ClassName,
        string.Empty,
        NativeMethods.WS_OVERLAPPEDWINDOW | NativeMethods.WS_CLIPCHILDREN, // erasing must not wipe the children (#137)
        NativeMethods.CW_USEDEFAULT,
        NativeMethods.CW_USEDEFAULT,
        NativeMethods.CW_USEDEFAULT,
        NativeMethods.CW_USEDEFAULT,
        0,
        0,
        hInstance,
        0);

    if (Handle != 0) {
      _windows[Handle] = this;
      this.HideCuesUntilKeyboardUse();
      _dpi = NativeMethods.GetDpiForWindow(Handle);
      _oleDropTarget = Win32DropTarget.Register(Handle, this);
      if (!_oleDropTarget)
        NativeMethods.DragAcceptFiles(Handle, true);
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The toolkit's form bounds are the outer top-left and the <em>client</em> size — what GTK's
  /// <c>gtk_window_resize</c> already means, and what the layout pass lays children out into. The
  /// native window is grown by the frame measured at its own DPI (<see cref="Win32FrameInsets"/>), so
  /// a bottom-docked strip sits inside the client area rather than under the bottom border; sizing the
  /// outer rectangle to the client size lost a caption's height off the bottom of every form, and a
  /// larger one the higher the display scale.
  /// </remarks>
  public override void SetBounds(Rectangle bounds) {
    _bounds = bounds;
    if (Handle == 0)
      return;

    var outer = Win32FrameInsets.Measure(Handle).ToOuter(bounds.Size);
    NativeMethods.MoveWindow(Handle, bounds.X, bounds.Y, outer.Width, outer.Height, true);
  }

  /// <inheritdoc/>
  public void AddChild(IControlPeer child) {
    ArgumentNullException.ThrowIfNull(child);
    if (child is not Win32ChildPeer childPeer)
      throw new ArgumentException($"Expected a {nameof(Win32ChildPeer)} but got {child.GetType()}.", nameof(child));

    var controlId = _nextControlId++;
    _children[controlId] = childPeer;
    childPeer.Host = this;
    childPeer.CreateChildHandle(Handle, controlId);
  }

  /// <inheritdoc/>
  public void RemoveChild(IControlPeer child) {
    // Drop the id → peer entry so WM_COMMAND/notify routing never reaches a disposed child; the
    // child window itself is destroyed by the child peer's own Dispose.
    if (child is not Win32ChildPeer childPeer)
      return;

    _order?.Forget(childPeer.Owner);

    foreach (var (id, peer) in _children)
      if (ReferenceEquals(peer, childPeer)) {
        _children.Remove(id);
        return;
      }
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  /// <remarks><c>SetForegroundWindow</c>; Windows only lets the foreground application take the focus, and flashes the task-bar button otherwise.</remarks>
  public void Activate() {
    if (this.Handle != 0)
      NativeMethods.SetForegroundWindow(this.Handle);
  }

  public void Show() => this.ShowWindow(activate: true);

  /// <inheritdoc />
  /// <remarks><c>SW_SHOWNOACTIVATE</c>, or <c>SW_SHOWMINNOACTIVE</c> for a minimized window; a maximized one is
  /// activated, as Windows Forms' is.</remarks>
  public void ShowWithoutActivation() => this.ShowWindow(activate: false);

  private void ShowWindow(bool activate) {
    _shown = true;
    NativeMethods.ShowWindow(Handle, _windowState switch {
      FormWindowState.Minimized => activate ? NativeMethods.SW_SHOWMINIMIZED : NativeMethods.SW_SHOWMINNOACTIVE,
      FormWindowState.Maximized => NativeMethods.SW_SHOWMAXIMIZED,
      _ => activate ? NativeMethods.SW_SHOW : NativeMethods.SW_SHOWNOACTIVATE,
    });

    if (_whenPainted is not null)
      this.PaintNow();
  }

  /// <inheritdoc/>
  /// <remarks>The window and its children paint synchronously (<c>RedrawWindow</c> with <c>RDW_UPDATENOW</c>), so
  /// the action runs after the first frame is on screen rather than after a <c>WM_PAINT</c> the queue holds back.</remarks>
  public void InvokeWhenPainted(Action action) {
    _whenPainted += action;
    if (_shown)
      this.PaintNow();
  }

  /// <summary>Paints the shown window and its children now, then runs what waited for it.</summary>
  private void PaintNow() {
    if (Handle != 0 && !_painted) {
      NativeMethods.RedrawWindow(Handle, 0, 0, NativeMethods.RDW_UPDATENOW | NativeMethods.RDW_ALLCHILDREN);
      _painted = true;
    }

    var pending = _whenPainted;
    _whenPainted = null;
    pending?.Invoke();
  }

  /// <inheritdoc/>
  /// <remarks>
  /// All the frame-related bits (<c>WS_THICKFRAME</c>, <c>WS_CAPTION</c>, <c>WS_EX_TOOLWINDOW</c> …)
  /// are toggled live via <c>SetWindowLongPtr</c> + <c>SWP_FRAMECHANGED</c> rather than by
  /// recreating the HWND: destroying a top-level window would take every child HWND with it, and
  /// USER32 supports flipping these particular styles on a live window (WinForms does the same).
  /// </remarks>
  public void SetBorderStyle(FormBorderStyle borderStyle) {
    _borderStyle = borderStyle;
    this.ApplyFrameStyle();
  }

  /// <inheritdoc/>
  public void SetWindowState(FormWindowState state) {
    _windowState = state;
    if (Handle == 0 || !_shown)
      return;

    NativeMethods.ShowWindow(Handle, state switch {
      FormWindowState.Minimized => NativeMethods.SW_MINIMIZE,
      FormWindowState.Maximized => NativeMethods.SW_SHOWMAXIMIZED,
      _ => NativeMethods.SW_RESTORE,
    });
  }

  /// <inheritdoc/>
  public void SetMinimizeBox(bool visible) {
    _minimizeBox = visible;
    this.ApplyFrameStyle();
  }

  /// <inheritdoc/>
  public void SetMaximizeBox(bool visible) {
    _maximizeBox = visible;
    this.ApplyFrameStyle();
  }

  /// <inheritdoc/>
  /// <remarks>The limits are stored and served from the <c>WM_GETMINMAXINFO</c> handler in
  /// <see cref="WndProc"/>, which USER32 consults on every interactive size change.</remarks>
  public void SetSizeLimits(Size minimum, Size maximum) {
    _minSize = minimum;
    _maxSize = maximum;
  }

  /// <inheritdoc/>
  public void SetIcon(int width, int height, ReadOnlySpan<int> argb) {
    var icon = Win32NotifyIconPeer.CreateIcon(width, height, argb);
    if (icon == 0)
      return;

    var previous = _icon;
    _icon = icon;
    this.ApplyIcons();
    if (previous != 0)
      NativeMethods.DestroyIcon(previous);
  }

  /// <summary>Hands the icon to the window: the big one always (taskbar, Alt+Tab), the caption's only while it shows the icon.</summary>
  private void ApplyIcons() {
    if (Handle == 0)
      return;

    if (_icon != 0)
      NativeMethods.SendMessageW(Handle, NativeMethods.WM_SETICON, NativeMethods.ICON_BIG, _icon);
    if (_icon != 0 || !_showIcon)
      NativeMethods.SendMessageW(Handle, NativeMethods.WM_SETICON, NativeMethods.ICON_SMALL, _showIcon ? _icon : 0);
  }

  /// <inheritdoc/>
  /// <remarks><c>WS_SYSMENU</c> carries the window menu and every caption button with it, as Windows Forms' <c>ControlBox</c> does.</remarks>
  public void SetControlBox(bool visible) {
    _controlBox = visible;
    this.ApplyFrameStyle();
  }

  /// <inheritdoc/>
  public void SetHelpButton(bool visible) {
    _helpButton = visible;
    this.ApplyFrameStyle();
  }

  /// <inheritdoc/>
  /// <remarks>As Windows Forms does: the caption's small icon is cleared and the frame takes a dialog's edge
  /// (<c>WS_EX_DLGMODALFRAME</c>), which is what keeps the system from drawing its default icon there.</remarks>
  public void SetShowIcon(bool visible) {
    _showIcon = visible;
    this.ApplyFrameStyle();
    this.ApplyIcons();
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The taskbar lists unowned windows, so off, an unowned window is owned by a hidden window (as Windows Forms
  /// does). An owned form stays out of the taskbar either way: Windows Forms would give it a button through
  /// <c>WS_EX_APPWINDOW</c>, but here an owned form is a tool window or a floating pane that should not have one.
  /// The taskbar reads the owner when a window is shown, so a visible window is hidden and shown again.
  /// </remarks>
  public void SetShowInTaskbar(bool visible) {
    _showInTaskbar = visible;
    if (Handle == 0)
      return;

    var shown = NativeMethods.IsWindowVisible(Handle);
    if (shown)
      NativeMethods.ShowWindow(Handle, NativeMethods.SW_HIDE);

    this.ApplyOwner();
    this.ApplyFrameStyle();
    if (shown)
      NativeMethods.ShowWindow(Handle, NativeMethods.SW_SHOWNA);
  }

  /// <summary>Sets the owner: the one asked for, else the hidden taskbar owner while the window stays out of the taskbar.</summary>
  private void ApplyOwner() {
    if (Handle == 0)
      return;

    var owner = _owner != 0 ? _owner : _showInTaskbar ? 0 : TaskbarOwner();
    NativeMethods.SetWindowLongPtrW(Handle, NativeMethods.GWLP_HWNDPARENT, owner);
  }

  private static nint TaskbarOwner() {
    if (_taskbarOwner == 0)
      _taskbarOwner = NativeMethods.CreateWindowExW(0, "Static", null, NativeMethods.WS_POPUP, 0, 0, 0, 0, 0, 0, NativeMethods.GetModuleHandleW(null), 0);

    return _taskbarOwner;
  }

  /// <inheritdoc/>
  /// <remarks>The native size grip: a <c>SBS_SIZEGRIP</c> scroll bar in the lower-right corner, which resizes its
  /// parent when dragged. It moves with the client area and hides while the window is maximized.</remarks>
  public void SetSizeGrip(bool visible) {
    if (!visible) {
      if (_sizeGrip != 0)
        NativeMethods.DestroyWindow(_sizeGrip);
      _sizeGrip = 0;
      return;
    }

    if (_sizeGrip != 0 || Handle == 0)
      return;

    _sizeGrip = NativeMethods.CreateWindowExW(0, "SCROLLBAR", null, NativeMethods.WS_CHILD | NativeMethods.SBS_SIZEGRIP,
        0, 0, 0, 0, Handle, 0, NativeMethods.GetModuleHandleW(null), 0);
    this.PlaceSizeGrip();
  }

  /// <summary>Tells UI Automation the order the children are read in where they are stacked in another one, once it asked.</summary>
  private Win32UiaProvider? _order;

  /// <summary>Puts the grip in the client area's lower-right corner, above the other children.</summary>
  private void PlaceSizeGrip() {
    if (_sizeGrip == 0 || !NativeMethods.GetClientRect(Handle, out var client))
      return;

    var dpi = Math.Max(96u, NativeMethods.GetDpiForWindow(Handle));
    var width = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SM_CXVSCROLL, dpi);
    var height = NativeMethods.GetSystemMetricsForDpi(NativeMethods.SM_CYHSCROLL, dpi);
    var flags = NativeMethods.SWP_NOACTIVATE | (_windowState == FormWindowState.Maximized ? NativeMethods.SWP_HIDEWINDOW : NativeMethods.SWP_SHOWWINDOW);
    NativeMethods.SetWindowPos(_sizeGrip, 0, client.right - width, client.bottom - height, width, height, flags);
  }

  /// <inheritdoc/>
  public void SetTransparencyKey(System.Drawing.Color key) {
    _transparencyKey = key;
    Win32Opacity.Apply(Handle, _opacity, _transparencyKey);
  }

  /// <inheritdoc/>
  /// <remarks><c>WDA_EXCLUDEFROMCAPTURE</c> needs Windows 10 2004; where it fails the window is blacked out instead (<c>WDA_MONITOR</c>).</remarks>
  public void SetScreenCaptureMode(ScreenCaptureMode mode) {
    if (Handle == 0)
      return;

    var affinity = mode switch {
      ScreenCaptureMode.HideContent => NativeMethods.WDA_MONITOR,
      ScreenCaptureMode.HideWindow => NativeMethods.WDA_EXCLUDEFROMCAPTURE,
      _ => NativeMethods.WDA_NONE,
    };

    if (!NativeMethods.SetWindowDisplayAffinity(Handle, affinity) && affinity == NativeMethods.WDA_EXCLUDEFROMCAPTURE)
      NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WDA_MONITOR);
  }

  /// <inheritdoc/>
  /// <remarks>Served from <c>WM_GETMINMAXINFO</c>'s maximized position and size.</remarks>
  public void SetMaximizedBounds(Rectangle bounds) => _maximizedBounds = bounds;

  /// <inheritdoc/>
  /// <remarks>Windows 11 DWM attributes; an earlier Windows ignores them.</remarks>
  public void SetChromeColors(System.Drawing.Color border, System.Drawing.Color captionBack, System.Drawing.Color captionText) {
    SetDwmColor(NativeMethods.DWMWA_BORDER_COLOR, border);
    SetDwmColor(NativeMethods.DWMWA_CAPTION_COLOR, captionBack);
    SetDwmColor(NativeMethods.DWMWA_TEXT_COLOR, captionText);

    void SetDwmColor(uint attribute, System.Drawing.Color color) {
      if (Handle == 0)
        return;

      var value = color.IsEmpty ? NativeMethods.DWMWA_COLOR_DEFAULT : (uint)(color.R | (color.G << 8) | (color.B << 16));
      NativeMethods.DwmSetWindowAttribute(Handle, attribute, &value, sizeof(uint));
    }
  }

  /// <inheritdoc/>
  /// <remarks>The toolkit's values are the <c>DWM_WINDOW_CORNER_PREFERENCE</c> ones, in the same order.</remarks>
  public void SetCornerPreference(FormCornerPreference preference) {
    if (Handle == 0)
      return;

    var value = (int)preference;
    NativeMethods.DwmSetWindowAttribute(Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, &value, sizeof(int));
  }

  /// <inheritdoc/>
  public void SetOwner(IWindowPeer? owner) {
    // For a top-level window GWLP_HWNDPARENT is the owner, not a parent: it keeps this window above
    // the owner and minimizes it along with it.
    _owner = (owner as WindowPeer)?.Handle ?? 0;
    this.ApplyOwner();
  }

  /// <inheritdoc/>
  public void SetTopMost(bool topMost) {
    if (Handle == 0)
      return;

    NativeMethods.SetWindowPos(
        Handle,
        topMost ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_NOTOPMOST,
        0,
        0,
        0,
        0,
        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
  }

  /// <inheritdoc/>
  public void SetQuitsOnClose(bool quits) => _quitsOnClose = quits;

  /// <inheritdoc/>
  public void SetOpacity(double opacity) {
    _opacity = Math.Clamp(opacity, 0d, 1d);
    Win32Opacity.Apply(Handle, _opacity, _transparencyKey);
  }

  private IImage? _backgroundImage;
  private ImageLayout _backgroundLayout;
  private Rectangle _backgroundArea;
  private Win32Graphics? _eraseGraphics;

  /// <inheritdoc/>
  public void SetBackgroundImage(IImage? image, ImageLayout layout) {
    _backgroundImage = image;
    _backgroundLayout = layout;
    if (Handle != 0)
      NativeMethods.InvalidateRect(Handle, null, true);
  }

  /// <inheritdoc/>
  public void SetBackgroundImageArea(Rectangle area) {
    if (_backgroundArea == area)
      return;

    _backgroundArea = area;
    if (Handle != 0 && _backgroundImage is not null)
      NativeMethods.InvalidateRect(Handle, null, true);
  }

  /// <summary>
  /// Erases the client area with the background image over the background colour, or returns
  /// <see langword="false"/> when there is no image and the plain erase applies. <c>WS_CLIPCHILDREN</c>
  /// keeps the children out of the DC, and the class's <c>CS_HREDRAW | CS_VREDRAW</c> repaints the whole
  /// area on a resize, which a stretched, centred or zoomed image needs.
  /// </summary>
  private bool EraseWithImage(nint hdc, in NativeMethods.RECT client) {
    if (_backgroundImage is not { } image)
      return false;

    NativeMethods.FillRect(hdc, in client, this.HasBackColor ? this.BackBrush : NativeMethods.COLOR_BTNFACE + 1);
    var bounds = Rectangle.FromLTRB(client.left, client.top, client.right, client.bottom);
    var graphics = _eraseGraphics ??= new Win32Graphics(hdc);
    graphics.Bind(hdc);
    BackgroundImageRenderer.Paint(graphics, image, _backgroundLayout, _backgroundArea.IsEmpty ? bounds : _backgroundArea, bounds);
    return true;
  }

  /// <summary>
  /// Recomputes the window's style bits from the buffered border style and caption-button wishes
  /// and refreshes the frame in place (<c>SWP_FRAMECHANGED</c>). The visibility bit and the
  /// externally managed extended bits (layered, topmost) are preserved.
  /// </summary>
  private void ApplyFrameStyle() {
    if (Handle == 0)
      return;

    var visible = (uint)NativeMethods.GetWindowLongPtrW(Handle, NativeMethods.GWL_STYLE) & NativeMethods.WS_VISIBLE;
    var style = _borderStyle switch {
      FormBorderStyle.None => NativeMethods.WS_POPUP,
      FormBorderStyle.FixedSingle => NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU | NativeMethods.WS_BORDER,
      FormBorderStyle.FixedDialog => NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU,
      FormBorderStyle.FixedToolWindow => NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU,
      _ => NativeMethods.WS_CAPTION | NativeMethods.WS_SYSMENU | NativeMethods.WS_THICKFRAME,
    };

    // Without the control box there is no window menu, and with it go all the caption buttons.
    if (!_controlBox)
      style &= ~NativeMethods.WS_SYSMENU;

    // Caption buttons exist only on captioned, non-tool frames with a window menu.
    if (_controlBox && _borderStyle is not FormBorderStyle.None and not FormBorderStyle.FixedToolWindow) {
      if (_minimizeBox)
        style |= NativeMethods.WS_MINIMIZEBOX;
      if (_maximizeBox)
        style |= NativeMethods.WS_MAXIMIZEBOX;
    }

    var exStyle = (uint)NativeMethods.GetWindowLongPtrW(Handle, NativeMethods.GWL_EXSTYLE);
    exStyle &= NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_TOPMOST;
    exStyle |= _borderStyle switch {
      FormBorderStyle.FixedDialog => NativeMethods.WS_EX_DLGMODALFRAME,
      FormBorderStyle.FixedToolWindow => NativeMethods.WS_EX_TOOLWINDOW,
      _ => 0,
    };
    if (!_showIcon && _borderStyle is not FormBorderStyle.None)
      exStyle |= NativeMethods.WS_EX_DLGMODALFRAME;
    if (_helpButton && _controlBox)
      exStyle |= NativeMethods.WS_EX_CONTEXTHELP;

    // The frame changes thickness with the style, so the outer size is re-derived from the client size
    // the window has now: changing the border keeps the client area, as it does in Windows Forms.
    var client = this.ClientSize();
    NativeMethods.SetWindowLongPtrW(Handle, NativeMethods.GWL_STYLE, (nint)(style | visible | NativeMethods.WS_CLIPCHILDREN));
    NativeMethods.SetWindowLongPtrW(Handle, NativeMethods.GWL_EXSTYLE, (nint)exStyle);
    var outer = Win32FrameInsets.Measure(Handle).ToOuter(client);
    var keepSize = client.IsEmpty || _windowState != FormWindowState.Normal;
    NativeMethods.SetWindowPos(
        Handle,
        0,
        0,
        0,
        outer.Width,
        outer.Height,
        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE
        | NativeMethods.SWP_FRAMECHANGED | (keepSize ? NativeMethods.SWP_NOSIZE : 0));
  }

  /// <summary>The native client area's size, or empty when there is no window.</summary>
  private Size ClientSize()
      => Handle != 0 && NativeMethods.GetClientRect(Handle, out var client)
          ? new Size(client.right - client.left, client.bottom - client.top)
          : Size.Empty;

  /// <summary>
  /// Handles a native size change: syncs the minimized/maximized/restored state (raising
  /// <see cref="WindowStateChanged"/> on a real transition) and reports the new bounds. A
  /// minimized window reports no bounds — its rectangle is the meaningless off-screen icon spot.
  /// </summary>
  private void OnNativeSizeChanged(int stateWord) {
    var state = stateWord switch {
      NativeMethods.SIZE_MINIMIZED => FormWindowState.Minimized,
      NativeMethods.SIZE_MAXIMIZED => FormWindowState.Maximized,
      _ => FormWindowState.Normal,
    };

    this.ReportWindowState(state);
    if (state != FormWindowState.Minimized)
      this.RaiseNativeBounds();

    this.PlaceSizeGrip();
  }

  /// <summary>Raises <see cref="WindowStateChanged"/> when <paramref name="state"/> is a real transition.</summary>
  private void ReportWindowState(FormWindowState state) {
    if (state == _windowState)
      return;

    _windowState = state;
    WindowStateChanged?.Invoke(this, state);
  }

  /// <summary>
  /// <c>WM_MOVE</c>: reports the state the window's style already carries before the bounds, so a maximize
  /// whose move arrives before its <c>WM_SIZE</c> still reaches the form as the state change first — the
  /// form keeps the bounds it had as its restore bounds. A minimized window reports no bounds.
  /// </summary>
  private void OnNativeMoved() {
    if (_shown)
      this.ReportWindowState(NativeMethods.IsIconic(Handle)
          ? FormWindowState.Minimized
          : NativeMethods.IsZoomed(Handle) ? FormWindowState.Maximized : FormWindowState.Normal);

    if (_windowState != FormWindowState.Minimized || !_shown)
      this.RaiseNativeBounds();
  }

  /// <summary>
  /// <c>WM_DPICHANGED</c>: tells the form, then moves the window to the rectangle Windows suggests so it keeps its
  /// physical size on the new display — unless a handler cancelled.
  /// </summary>
  private void OnDpiChanged(uint dpi, NativeMethods.RECT* suggested) {
    var old = _dpi == 0 ? 96u : _dpi;
    _dpi = dpi;
    var rectangle = suggested == null
        ? Rectangle.Empty
        : Rectangle.FromLTRB(suggested->left, suggested->top, suggested->right, suggested->bottom);
    var e = new DpiChangedEventArgs((int)old, (int)dpi, rectangle);
    DpiChanged?.Invoke(this, e);
    if (e.Cancel || suggested == null)
      return;

    NativeMethods.SetWindowPos(Handle, 0, rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height,
        NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
  }

  /// <summary>The caption's help button: whether a handler cancelled the context-help mode.</summary>
  private bool IsContextHelpCancelled() {
    if (HelpButtonClicked is not { } handler)
      return false;

    var e = new System.ComponentModel.CancelEventArgs();
    handler.Invoke(this, e);
    return e.Cancel;
  }

  /// <summary>Reports the window's outer top-left and client size through <see cref="BoundsChangedByUser"/> —
  /// the same pair <see cref="SetBounds"/> takes.</summary>
  private void RaiseNativeBounds() {
    if (Handle == 0 || BoundsChangedByUser is not { } handler || !NativeMethods.GetWindowRect(Handle, out var rect))
      return;

    handler.Invoke(this, new Rectangle(new Point(rect.left, rect.top), this.ClientSize()));
  }

  /// <summary>Unregisters the OLE drop target while the window still exists, releasing OLE's reference.</summary>
  private void RevokeDropTarget(nint hwnd) {
    if (!_oleDropTarget)
      return;

    _oleDropTarget = false;
    NativeMethods.RevokeDragDrop(hwnd);
  }

  /// <summary>Translates a shell <c>HDROP</c> into the toolkit's file-drop payload — the fallback
  /// for a window without an OLE drop target.</summary>
  private void OnDropFiles(nint hDrop) {
    try {
      if (!NativeMethods.DragQueryPoint(hDrop, out var clientPoint) || Win32DroppedData.ReadDropFiles(hDrop) is not { } files)
        return;

      var screenPoint = this.PointToScreen(new Point(clientPoint.x, clientPoint.y));
      ExternalDropBridge.Route(this, files, DragDropEffects.Copy, screenPoint);
    } finally {
      NativeMethods.DragFinish(hDrop);
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// The Win32 modal recipe: disable the owner, show this window, and pump a nested
  /// <c>GetMessage</c> loop bound to this window's lifetime. Closing hides the window (see
  /// <c>WM_CLOSE</c> in <see cref="WndProc"/>) rather than destroying it, so the peer survives the
  /// loop and the core disposes it normally afterwards. A <c>WM_QUIT</c> arriving mid-dialog is
  /// re-posted so the outer application loop unwinds too.
  /// </remarks>
  public void RunModal(IWindowPeer? owner) {
    var ownerHandle = (owner as WindowPeer)?.Handle ?? 0;
    _modal = true;
    _modalClosed = false;
    if (ownerHandle != 0)
      NativeMethods.EnableWindow(ownerHandle, false);

    try {
      this.Show();
      while (!_modalClosed && Handle != 0) {
        var result = NativeMethods.GetMessageW(out var msg, 0, 0, 0);

        // 0 => WM_QUIT (meant for the outer loop: re-post it and unwind); -1 => error.
        if (result is 0 or -1) {
          if (result == 0)
            NativeMethods.PostQuitMessage(0);

          break;
        }

        if (PreDispatch(in msg))
          continue;
        NativeMethods.TranslateMessage(in msg);
        NativeMethods.DispatchMessageW(in msg);
      }
    } finally {
      _modal = false;
      if (ownerHandle != 0) {
        NativeMethods.EnableWindow(ownerHandle, true);
        NativeMethods.SetActiveWindow(ownerHandle);
      }
    }
  }

  /// <inheritdoc/>
  public void Close() {
    if (Handle == 0)
      return;

    var ours = _closeIsOurs;
    _closeIsOurs = true;
    try {
      NativeMethods.SendMessageW(Handle, NativeMethods.WM_CLOSE, 0, 0);
    } finally {
      _closeIsOurs = ours;
    }
  }

  /// <summary>Routes a <c>WM_COMMAND</c> notification to the child identified by its control id.</summary>
  private void OnCommand(int controlId, int notifyCode) {
    if (_children.TryGetValue(controlId, out var child))
      child.OnCommand(notifyCode);
  }

  /// <summary>The hosted child peer owning the given HWND, or <see langword="null"/>.</summary>
  internal Win32ChildPeer? ChildFromHandle(nint hwnd) {
    foreach (var child in _children.Values)
      if (child.Handle == hwnd)
        return child;

    return null;
  }

  /// <summary>
  /// Answers a <c>WM_CTLCOLORSTATIC</c>/<c>EDIT</c>/<c>LISTBOX</c>/<c>BTN</c> for the child that
  /// sent it (<paramref name="childHwnd"/>), returning the brush to erase with or 0 for default
  /// handling. Classic <c>BUTTON</c> push buttons only honor the brush, not the text color — a
  /// USER32 limit; rich edits take their colors through <c>EM_SETBKGNDCOLOR</c>/<c>CHARFORMAT</c>
  /// instead and are not covered by this route.
  /// </summary>
  internal nint OnControlColor(nint hdc, nint childHwnd)
      => this.ChildFromHandle(childHwnd)?.HandleControlColor(hdc) ?? 0;

  /// <summary>
  /// Resolves <c>WM_SETCURSOR</c> over the client area: activates the buffered cursor of the
  /// window itself or of the native child under the pointer. Returns whether it was handled.
  /// </summary>
  internal bool OnSetCursor(nint targetHwnd) {
    var cursor = targetHwnd == Handle ? CursorValue : this.ChildFromHandle(targetHwnd)?.CursorValue;
    if (cursor is null)
      return false;

    NativeMethods.SetCursor(cursor.Kind == CursorKind.Custom
        ? CustomCursorHandle(cursor)
        : NativeMethods.LoadCursorW(0, ToCursorResource(cursor.Kind)));
    return true;
  }

  /// <summary>The cached <c>HCURSOR</c> for a custom bitmap cursor, built once per <see cref="Cursor"/>.</summary>
  private static readonly Dictionary<Cursor, nint> _customCursors = [];

  private static nint CustomCursorHandle(Cursor cursor) {
    if (_customCursors.TryGetValue(cursor, out var handle))
      return handle;

    handle = cursor.Pixels is { } pixels ? Win32NotifyIconPeer.CreateCursor(cursor.Width, cursor.Height, pixels, cursor.HotspotX, cursor.HotspotY) : 0;
    _customCursors[cursor] = handle;
    return handle;
  }

  /// <summary>Routes a <c>WM_NOTIFY</c> notification to the child identified by its control id.</summary>
  private nint OnNotify(int controlId, int code, nint lParam)
      => _children.TryGetValue(controlId, out var child) ? child.OnNotifyWithResult(code, lParam) : 0;

  /// <summary>Raises <see cref="Closed"/>.</summary>
  private void RaiseClosed() => Closed?.Invoke(this, EventArgs.Empty);

  /// <summary>
  /// Raises <see cref="CloseRequested"/> and reports whether a subscriber vetoed the close. A <c>WM_CLOSE</c> that
  /// followed neither <c>SC_CLOSE</c> nor <see cref="Close"/> came from outside: Task Manager, Windows Forms' reading of it.
  /// </summary>
  private bool IsCloseVetoed() {
    if (CloseRequested is not { } handler)
      return false;

    var args = new WindowCloseRequestedEventArgs(_closeIsOurs ? CloseReason.None : CloseReason.TaskManagerClosing);
    handler.Invoke(this, args);
    return args.Cancel;
  }

  /// <summary>Registers the shared window class exactly once for the lifetime of the process.</summary>
  private static void EnsureClassRegistered() {
    if (Interlocked.CompareExchange(ref _classRegistered, 1, 0) != 0)
      return;

    // Kept alive for the whole process: the class stays registered and USER32 keeps the pointer.
    _classNamePtr = Marshal.StringToHGlobalUni(ClassName);

    var wc = new NativeMethods.WNDCLASSEXW {
      cbSize = (uint)sizeof(NativeMethods.WNDCLASSEXW),
      style = NativeMethods.CS_HREDRAW | NativeMethods.CS_VREDRAW,
      lpfnWndProc = (nint)(delegate* unmanaged<nint, uint, nint, nint, nint>)&WndProc,
      hInstance = NativeMethods.GetModuleHandleW(null),
      hCursor = NativeMethods.LoadCursorW(0, NativeMethods.IDC_ARROW),
      // The dialog face, SystemColors.Control: what a Windows Forms form erases with, and what the stock
      // labels, check boxes and group boxes on it paint behind their text. COLOR_WINDOW is the field
      // colour (white), which left every form white around grey label boxes (#603).
      hbrBackground = NativeMethods.COLOR_BTNFACE + 1,
      lpszClassName = _classNamePtr,
    };

    NativeMethods.RegisterClassExW(in wc);
  }

  /// <summary>
  /// The native window procedure. Static and <see cref="UnmanagedCallersOnlyAttribute"/> so it can be
  /// invoked directly by USER32 through a function pointer; it recovers the managed peer from the
  /// static HWND map only. Every message of a window that has its form goes to the form's <c>WndProc</c>
  /// first, whose <c>base.WndProc</c> runs <see cref="WndProcCore"/>.
  /// </summary>
  [UnmanagedCallersOnly]
  private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam) {
    // As Windows Forms' NativeWindow.Callback: an exception a handler throws is reported, and the
    // message counts as answered with 0.
    try {
      if (!_windows.TryGetValue(hwnd, out var window) || window.Owner is not { } form)
        return WndProcCore(hwnd, msg, wParam, lParam);

      var m = Message.Create(hwnd, (int)msg, wParam, lParam);
      Control.OfferWindowMessage(form, ref m, window);
      return m.Result;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
      return 0;
    }
  }

  /// <summary><c>base.WndProc</c> runs the toolkit's handling of the window's message; <c>DefWndProc</c> only <c>DefWindowProc</c>.</summary>
  nint IWindowMessageDefault.RunDefault(in Message m, bool platformOnly)
    => platformOnly
        ? NativeMethods.DefWindowProcW(m.HWnd, (uint)m.Msg, m.WParam, m.LParam)
        : WndProcCore(m.HWnd, (uint)m.Msg, m.WParam, m.LParam);

  private static nint WndProcCore(nint hwnd, uint msg, nint wParam, nint lParam) {
    switch (msg) {
      case NativeMethods.WM_COMMAND:
        // A non-zero lParam means the message came from a control (its HWND); wParam packs the
        // control id in the low word and the notification code in the high word.
        if (lParam != 0 && _windows.TryGetValue(hwnd, out var commandWindow)) {
          var controlId = (int)(wParam & 0xFFFF);
          var notifyCode = (int)((wParam >> 16) & 0xFFFF);
          commandWindow.OnCommand(controlId, notifyCode);
        }

        return 0;

      case NativeMethods.WM_DROPFILES:
        if (wParam != 0 && _windows.TryGetValue(hwnd, out var dropWindow))
          dropWindow.OnDropFiles(wParam);

        return 0;

      case NativeMethods.WM_DPICHANGED:
        // lParam points at the rectangle Windows wants the window moved and resized to so it
        // keeps its physical size on the new display; honouring it is what per-monitor v2 asks of
        // an application, and skipping it leaves the window the wrong size (unless the form's
        // DpiChanged handler cancels). The low word of wParam is the new DPI.
        if (_windows.TryGetValue(hwnd, out var dpiWindow))
          dpiWindow.OnDpiChanged((uint)(wParam & 0xFFFF), (NativeMethods.RECT*)lParam);

        Win32Backend.NotifyDpiChanged(hwnd);
        return 0;

      case NativeMethods.WM_ACTIVATE:
        // The keyboard going into a drop-down of this window, or coming back, leaves the form the active one.
        if (Win32PopupPeer.IsActivationWithin(hwnd, wParam, lParam))
          break;

        if (_windows.TryGetValue(hwnd, out var activatedWindow)) {
          if ((int)(wParam & 0xFFFF) == NativeMethods.WA_INACTIVE)
            activatedWindow.Deactivated?.Invoke(activatedWindow, EventArgs.Empty);
          else
            activatedWindow.Activated?.Invoke(activatedWindow, EventArgs.Empty);
        }

        break;

      case NativeMethods.WM_SYSCOMMAND:
        // The caption's help button: the form may cancel; otherwise the system runs its context-help
        // mode, and the click that ends it arrives as WM_HELP while the flag is up.
        if (((int)wParam & 0xFFF0) == NativeMethods.SC_CONTEXTHELP && _windows.TryGetValue(hwnd, out var helpWindow)) {
          if (helpWindow.IsContextHelpCancelled())
            return 0;

          helpWindow._inContextHelp = true;
          try {
            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
          } finally {
            helpWindow._inContextHelp = false;
          }
        }

        // DefWindowProc sends WM_CLOSE from within the command, so the flag says who that one is from.
        if (((int)wParam & 0xFFF0) == NativeMethods.SC_CLOSE && _windows.TryGetValue(hwnd, out var userClosedWindow)) {
          var ours = userClosedWindow._closeIsOurs;
          userClosedWindow._closeIsOurs = true;
          try {
            return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
          } finally {
            userClosedWindow._closeIsOurs = ours;
          }
        }

        break;

      case NativeMethods.WM_QUERYENDSESSION:
        return (_sessionMayEnd = _sessionMayEnd || Application.QuerySessionEnd()) ? 1 : 0;

      case NativeMethods.WM_ENDSESSION:
        // Every window that was asked hears the outcome; the first one closes them all.
        _sessionMayEnd = false;
        if (wParam != 0)
          Application.EndSession();
        return 0;

      case NativeMethods.WM_HELP:
        if (lParam != 0 && _windows.TryGetValue(hwnd, out var askedWindow) && askedWindow._inContextHelp) {
          var help = (NativeMethods.HELPINFO*)lParam;
          Form.FromWindowPeer(askedWindow)?.ProcessContextHelp(help->hItemHandle, new Point(help->MousePos.x, help->MousePos.y));
          return 1;
        }

        break;

      case NativeMethods.WM_INPUTLANGCHANGEREQUEST:
        if (_windows.TryGetValue(hwnd, out var requestingWindow) && requestingWindow.InputLanguageChanging is { } changing) {
          var request = new InputLanguageChangingEventArgs(Win32InputLanguage.FromHkl(lParam), ((int)wParam & NativeMethods.INPUTLANGCHANGE_SYSCHARSET) != 0);
          changing.Invoke(requestingWindow, request);
          if (request.Cancel)
            return 0;
        }

        break;

      case NativeMethods.WM_MOUSEWHEEL:
        // Also what a stock child has no use for: DefWindowProc sends an unhandled turn up the parents.
        if (_windows.TryGetValue(hwnd, out var wheelWindow) && wheelWindow.MouseWheel is { } wheel) {
          wheel.Invoke(wheelWindow, Win32CanvasPeer.WheelArgs(hwnd, wParam, lParam));
          return 0;
        }

        break;

      case NativeMethods.WM_INPUTLANGCHANGE:
        if (_windows.TryGetValue(hwnd, out var changedWindow) && changedWindow.InputLanguageChanged is { } changed)
          changed.Invoke(changedWindow, new InputLanguageChangedEventArgs(Win32InputLanguage.FromHkl(lParam), (byte)wParam));

        break;

      case NativeMethods.WM_HSCROLL:
      case NativeMethods.WM_VSCROLL:
        // A slider or scroll bar reports through its parent, identifying itself by HWND in lParam
        // rather than by control id. A zero lParam is the window's own scroll bar, not a child.
        if (lParam != 0 && _windows.TryGetValue(hwnd, out var scrollWindow))
          scrollWindow.ChildFromHandle(lParam)?.OnScroll((int)(wParam & 0xFFFF));

        return 0;

      case NativeMethods.WM_NOTIFY:
        // Structured notifications (rich edits, common controls): lParam points at an NMHDR
        // carrying the sender's control id and the notification code.
        if (lParam != 0 && _windows.TryGetValue(hwnd, out var notifyWindow)) {
          var header = (NativeMethods.NMHDR*)lParam;
          return notifyWindow.OnNotify((int)header->idFrom, (int)header->code, lParam);
        }

        return 0;

      case NativeMethods.WM_CTLCOLORSTATIC:
      case NativeMethods.WM_CTLCOLOREDIT:
      case NativeMethods.WM_CTLCOLORLISTBOX:
      case NativeMethods.WM_CTLCOLORBTN:
        // wParam is the child's paint HDC, lParam its HWND; a non-zero brush answers the
        // message, 0 falls through to the default coloring.
        if (_windows.TryGetValue(hwnd, out var coloringWindow)) {
          var brush = coloringWindow.OnControlColor(wParam, lParam);
          if (brush != 0)
            return brush;
        }

        break;

      case NativeMethods.WM_SETCURSOR:
        // Only the client area: frame edges keep their resize arrows. wParam names the
        // window that contains the pointer (this window or a native child).
        if ((lParam & 0xFFFF) == NativeMethods.HTCLIENT
            && _windows.TryGetValue(hwnd, out var cursorWindow)
            && cursorWindow.OnSetCursor(wParam))
          return 1;

        break;

      case NativeMethods.WM_GETOBJECT:
        if ((int)lParam == NativeMethods.UiaRootObjectId && _windows.TryGetValue(hwnd, out var readWindow) && readWindow is { ReadsInOtherOrder: true, Owner: { } readForm })
          return (readWindow._order ??= new(hwnd, readForm, ordersOnly: true)).Reply(wParam, lParam);

        break;

      case Win32SiblingOrder.Message:
        if (_windows.TryGetValue(hwnd, out var arrangedWindow))
          arrangedWindow.Arrange(arrangedWindow._sizeGrip);
        return 0;

      case NativeMethods.WM_ERASEBKGND:
        // A background image paints over the colour; otherwise an explicit BackColor replaces the
        // class background brush.
        if (_windows.TryGetValue(hwnd, out var erasingWindow)
            && NativeMethods.GetClientRect(hwnd, out var clientRect)) {
          if (erasingWindow.EraseWithImage(wParam, in clientRect))
            return 1;

          if (erasingWindow.HasBackColor) {
            NativeMethods.FillRect(wParam, in clientRect, erasingWindow.BackBrush);
            return 1;
          }
        }

        break;

      case NativeMethods.WM_SIZE:
        if (_windows.TryGetValue(hwnd, out var sizedWindow))
          sizedWindow.OnNativeSizeChanged((int)wParam);

        return 0;

      case NativeMethods.WM_MOVE:
        if (_windows.TryGetValue(hwnd, out var movedWindow))
          movedWindow.OnNativeMoved();

        return 0;

      // The UI state changes (the first Alt shows the mnemonic underlines, the first Tab the focus
      // rectangles): DefWindowProc applies it and passes it on to the children; the form hears what changed.
      case NativeMethods.WM_UPDATEUISTATE:
        if (_windows.TryGetValue(hwnd, out var cuedWindow)) {
          var before = cuedWindow.UICues;
          var result = NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
          var after = cuedWindow.UICues;
          var toggled = (before ^ after) & UICues.Shown;
          if (toggled != 0)
            cuedWindow.UICuesChanged?.Invoke(cuedWindow, new UICuesEventArgs(after | (UICues)((int)toggled << 2)));

          return result;
        }

        break;

      case NativeMethods.WM_ENTERSIZEMOVE:
        if (_windows.TryGetValue(hwnd, out var grabbedWindow))
          grabbedWindow.MoveSizeStarted?.Invoke(grabbedWindow, EventArgs.Empty);

        return 0;

      case NativeMethods.WM_EXITSIZEMOVE:
        if (_windows.TryGetValue(hwnd, out var releasedWindow))
          releasedWindow.MoveSizeEnded?.Invoke(releasedWindow, EventArgs.Empty);

        return 0;

      case NativeMethods.WM_GETMINMAXINFO:
        // USER32 asks for the resize-tracking limits; answer from the buffered size limits
        // (zero components stay at the system defaults the struct arrives with).
        if (_windows.TryGetValue(hwnd, out var limitedWindow)) {
          var info = (NativeMethods.MINMAXINFO*)lParam;
          // The limits are client sizes like the bounds; the tracking sizes are outer ones.
          var insets = Win32FrameInsets.Measure(hwnd);
          var min = insets.ToOuterLimit(limitedWindow._minSize);
          var max = insets.ToOuterLimit(limitedWindow._maxSize);
          if (!limitedWindow._maximizedBounds.IsEmpty) {
            // Where a maximized window goes, and how large it gets: the bounds are the outer frame, in screen coordinates.
            info->ptMaxPosition.x = limitedWindow._maximizedBounds.X;
            info->ptMaxPosition.y = limitedWindow._maximizedBounds.Y;
            info->ptMaxSize.x = limitedWindow._maximizedBounds.Width;
            info->ptMaxSize.y = limitedWindow._maximizedBounds.Height;
          }

          if (min.Width > 0)
            info->ptMinTrackSize.x = min.Width;
          if (min.Height > 0)
            info->ptMinTrackSize.y = min.Height;
          if (max.Width > 0)
            info->ptMaxTrackSize.x = max.Width;
          if (max.Height > 0)
            info->ptMaxTrackSize.y = max.Height;

          return 0;
        }

        break;

      case NativeMethods.WM_THEMECHANGED:
      case NativeMethods.WM_SYSCOLORCHANGE:
      case NativeMethods.WM_SETTINGCHANGE:
        // The desktop announced a theme/system-color/settings change: drop the backend's
        // cached theme and let owner-drawn controls repaint, then let USER32 do its part.
        Win32Backend.NotifySystemThemeChanged();
        break;

      case NativeMethods.WM_CLOSE:
        // The single close gate for both the native close button and Form.Close (which
        // sends WM_CLOSE): the core may veto here, in which case the window stays open.
        if (_windows.TryGetValue(hwnd, out var closingWindow)) {
          if (closingWindow.IsCloseVetoed())
            return 0;

          // A modal window hides instead of dying: the peer must outlive its nested loop
          // so the core can read state and dispose it after ShowDialog returns.
          if (closingWindow._modal) {
            NativeMethods.ShowWindow(hwnd, NativeMethods.SW_HIDE);
            closingWindow._modalClosed = true;
            closingWindow.RaiseClosed();
            return 0;
          }
        }

        NativeMethods.DestroyWindow(hwnd);
        return 0;

      case NativeMethods.WM_DESTROY:
        if (_windows.TryRemove(hwnd, out var destroyedWindow)) {
          // A modal window already announced its close on WM_CLOSE; destruction is then
          // just the core disposing the peer and must neither re-notify nor quit the loop.
          var notify = !destroyedWindow._modalClosed;
          destroyedWindow.RevokeDropTarget(hwnd);
          destroyedWindow.Handle = 0;
          if (notify) {
            destroyedWindow.RaiseClosed();

            // A secondary window (a floating docking pane) closing must not end the
            // application's loop; only a loop-owning window posts WM_QUIT.
            if (destroyedWindow._quitsOnClose)
              NativeMethods.PostQuitMessage(0);
          }
        }

        return 0;
    }

    return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
  }

  /// <inheritdoc/>
  public override void Dispose() {
    _order?.Dispose();
    _order = null;
    if (Handle != 0) {
      this.RevokeDropTarget(Handle);
      NativeMethods.DragAcceptFiles(Handle, false);
      _windows.TryRemove(Handle, out _);
    }

    _sizeGrip = 0; // a child window: destroyed with the window
    base.Dispose();

    if (_icon == 0)
      return;

    NativeMethods.DestroyIcon(_icon);
    _icon = 0;
  }
}
