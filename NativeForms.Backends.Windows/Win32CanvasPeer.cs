using System.Collections.Concurrent;
using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The Win32 peer for an owner-drawn surface. It is a focusable child window of its own background-less
/// class, so the toolkit paints every pixel itself in <c>WM_PAINT</c> through a <see cref="Win32Graphics"/>.
/// The window procedure — a static <see cref="UnmanagedCallersOnlyAttribute"/> function pointer, never a
/// managed delegate — recovers the peer from the static <see cref="_canvases"/> map keyed by HWND, then
/// translates native paint, mouse, keyboard and focus messages into the <see cref="ICanvasPeer"/> events
/// the managed control subscribes to. As an <see cref="IContainerPeer"/> it also hosts nested child
/// HWNDs on top of its painted surface, exactly like <see cref="WindowPeer"/> hosts them in a form's
/// client area: children added before this canvas has its own HWND are buffered and parented the
/// moment it is created. <see cref="Win32PopupPeer"/> derives from it, reusing the same window class,
/// procedure and event pipeline for the light-dismiss popup surface.
/// </summary>
internal unsafe partial class Win32CanvasPeer : Win32ChildPeer, ICanvasPeer, IFileDragSourcePeer, IVirtualFileDragSourcePeer {
  /// <summary>The shared canvas window class every owner-drawn surface (canvas or popup) is built from.</summary>
  private protected const string ClassName = "HawkyntNativeFormsCanvas";

  /// <summary>Maps a live canvas HWND to its peer so the static <see cref="WndProc"/> can find it.</summary>
  private static readonly ConcurrentDictionary<nint, Win32CanvasPeer> _canvases = new();

  /// <summary>Whether the window is an owner-drawn surface.</summary>
  private protected static bool IsCanvas(nint hwnd) => _canvases.ContainsKey(hwnd);

  private static int _classRegistered;
  private static nint _classNamePtr;

  /// <summary>The class of the popups that want a drop shadow: the canvas class plus
  /// <c>CS_DROPSHADOW</c>, which Windows only offers per class, never per window.</summary>
  private protected const string ShadowClassName = "HawkyntNativeFormsShadowCanvas";

  private static int _shadowClassRegistered;
  private static nint _shadowClassNamePtr;

  /// <summary>Child controls hosted by this surface, keyed by their HMENU control identifier. Created
  /// on first use so leaf canvases (the overwhelming majority) pay nothing for the container role.</summary>
  private Dictionary<int, Win32ChildPeer>? _children;

  private int _nextControlId = 1000;

  private bool _focusable;

  /// <inheritdoc/>
  public event EventHandler<PaintEventArgs>? Paint;

  /// <inheritdoc/>
  public event EventHandler<MouseEventArgs>? MouseDown;

  /// <inheritdoc/>
  public event EventHandler<MouseEventArgs>? MouseUp;

  /// <inheritdoc/>
  public event EventHandler<MouseEventArgs>? MouseMove;

  /// <inheritdoc/>
  public event EventHandler<MouseEventArgs>? MouseWheel;

  /// <inheritdoc/>
  public event EventHandler? MouseLeave;

  /// <inheritdoc/>
  public event EventHandler<KeyEventArgs>? KeyDown;

  /// <inheritdoc/>
  public event EventHandler<KeyEventArgs>? KeyUp;

  /// <inheritdoc/>
  public event EventHandler<KeyPressEventArgs>? KeyPress;

  /// <inheritdoc/>
  /// <remarks>A modal shell drag; see <see cref="Win32FileDragSource"/>.</remarks>
  public bool TryBeginFileDrag(string[] paths, DragDropEffects allowedEffects, Action<DragDropEffects> completed)
      => Win32FileDragSource.TryDrag(this.Handle, paths, allowedEffects, completed);

  /// <inheritdoc/>
  /// <remarks>A modal shell drag of file descriptors and streams; see <see cref="Win32FileDragSource"/>.</remarks>
  public bool TryBeginVirtualFileDrag(VirtualFile[] files, DragDropEffects allowedEffects, Action<DragDropEffects> completed)
      => Win32FileDragSource.TryDragVirtual(this.Handle, files, allowedEffects, completed);

  /// <inheritdoc/>
  protected override string WindowClass => ClassName;

  /// <inheritdoc/>
  protected override uint ExtraStyle => this._focusable ? NativeMethods.WS_TABSTOP : 0;

  /// <inheritdoc/>
  internal override void CreateChildHandle(nint parent, int controlId) {
    EnsureClassRegistered();
    base.CreateChildHandle(parent, controlId);
    if (this.Handle != 0)
      this.OnHandleCreated();
  }

  /// <summary>
  /// Registers the fresh HWND for message routing and flushes children that were added while this
  /// surface had no HWND of its own yet. Called by every creation path — child and popup alike.
  /// </summary>
  private protected void OnHandleCreated() {
    _canvases[this.Handle] = this;
    if (_accessibleName is { } name)
      NativeMethods.SetWindowTextW(this.Handle, name);

    if (this._children is null)
      return;

    foreach (var (childId, child) in this._children)
      child.CreateChildHandle(this.Handle, childId);
  }

  /// <summary>
  /// Peer-specific first look at a message, ahead of the shared canvas handling. Return
  /// <see langword="true"/> to report the message fully handled; the popup peer uses this to
  /// implement light dismiss without duplicating the window procedure.
  /// </summary>
  private protected virtual bool PreProcessMessage(uint msg, nint wParam, nint lParam) => false;

  /// <summary>
  /// Whether a button release leaves this window's mouse capture in place. A canvas captures on a
  /// press and lets go on the release; a light-dismiss popup holds the capture for its whole life,
  /// because losing it is what dismisses it.
  /// </summary>
  private protected virtual bool KeepsCaptureOnRelease => false;

  /// <summary>Ends the press-to-release capture, unless <see cref="KeepsCaptureOnRelease"/>.</summary>
  private void ReleaseCaptureAfterRelease() {
    if (this.KeepsCaptureOnRelease)
      return;

    _releasingCapture = true;
    try {
      NativeMethods.ReleaseCapture();
    } finally {
      _releasingCapture = false;
    }
  }

  /// <inheritdoc/>
  public void ReleaseCapture() {
    if (this.Handle != 0 && NativeMethods.GetCapture() == this.Handle)
      this.ReleaseCaptureAfterRelease();
  }

  /// <summary>Whether this canvas is giving the capture up itself, so its <c>WM_CAPTURECHANGED</c> is no loss.</summary>
  private bool _releasingCapture;

  /// <inheritdoc/>
  public event EventHandler? CaptureLost;

  /// <inheritdoc/>
  /// <remarks>
  /// The canvas is the case the base class describes: our own window class, with no caption of its own,
  /// so its window text is free to carry the accessible name that MSAA would otherwise not have.
  /// </remarks>
  public override void SetAccessibleInfo(string? name, string? description, AccessibleRole role) {
    // Windows takes the access key of an MSAA object from the mark in the window text, and leaves the mark out of the name.
    if (_accessibleOwner is { AccessibleName: null, TextHasMnemonic: true } owner)
      name = owner.Text;

    _accessibleName = name;
    if (_uia is not null && (role == AccessibleRole.Default) != (_accessibleRole == AccessibleRole.Default)) {
      _uia.Dispose(); // it says more or less than before; the next request makes the right one
      _uia = null;
    }

    _accessibleRole = role;
    if (this.Handle != 0)
      NativeMethods.SetWindowTextW(this.Handle, name ?? string.Empty);

    // A shadow already built for a different role is wrong now; the next request rebuilds it.
    if (_accessibleShadow != 0) {
      Win32ShadowProc.Forget(_accessibleShadow);
      NativeMethods.DestroyWindow(_accessibleShadow);
      _accessibleShadow = 0;
    }
  }

  /// <summary>The accessible name, buffered until the window exists.</summary>
  private string? _accessibleName;

  /// <summary>The role the control asked to be announced as.</summary>
  private AccessibleRole _accessibleRole;

  /// <summary>The control whose <see cref="Control.AccessibilityObject"/> the UIA provider publishes.</summary>
  private Control? _accessibleOwner;

  /// <summary>The UI Automation provider, created on the first UIA request.</summary>
  private Win32UiaProvider? _uia;

  /// <inheritdoc/>
  public override void AttachAccessible(Control owner) {
    base.AttachAccessible(owner);
    _accessibleOwner = owner;
  }

  /// <inheritdoc/>
  /// <remarks>
  /// What UI Automation has an event for is raised from the provider while a client listens; the rest
  /// (<see cref="AccessibleEvent.Show"/>, <see cref="AccessibleEvent.SystemAlert"/>, …) of the control's own element
  /// go out as the WinEvent its number is, as Windows Forms raises them, which MSAA clients and UIA's proxy hear.
  /// </remarks>
  public void NotifyAccessible(AccessibleEvent kind, AccessibleObject element) {
    _uia?.Notify(kind, element);
    if (!Win32UiaProvider.RaisesAsUia(kind) && element.IsControlRoot && this.Handle != 0)
      NativeMethods.NotifyWinEvent((uint)kind, this.Handle, NativeMethods.OBJID_CLIENT, 0);
  }

  /// <inheritdoc/>
  /// <remarks>A UIA notification from the canvas's own provider, for the element itself; without a provider nobody asked, and nobody would hear it.</remarks>
  public override bool NotifyAutomation(AccessibleObject element, AutomationNotificationKind kind, AutomationNotificationProcessing processing, string text)
      => _uia is { } uia && uia.Announce(element, text, kind, processing);

  /// <inheritdoc/>
  /// <remarks>
  /// The canvas answers UI Automation itself, so the announcement is a UIA notification from its provider —
  /// which exists once a client asked for it; without one nobody would hear it.
  /// </remarks>
  public override void NotifyLiveRegion(string text, AutomationLiveSetting setting) => _uia?.Announce(text, setting);

  /// <summary>
  /// The stock control whose accessible identity this canvas borrows, created on the first request.
  /// </summary>
  private nint _accessibleShadow;

  /// <summary>
  /// Answers <c>WM_GETOBJECT</c> with the accessible object of a stock control matching the role the
  /// owner-drawn control claims, so MSAA reports what the surface <em>is</em> rather than what its
  /// window class says it is.
  /// </summary>
  /// <remarks>
  /// Nothing exists until something asks: an application no assistive technology is reading never
  /// creates a shadow window at all, which is what keeps this off the footprint budget of §4.
  /// </remarks>
  private nint OnGetObject(nint wParam, nint lParam) {
    if ((int)lParam == NativeMethods.UiaRootObjectId) {
      // A plain panel is Windows' own to describe, except for the order its children are read in.
      var plain = _accessibleRole == AccessibleRole.Default;
      if (_accessibleOwner is not { } owner || plain && !this.ReadsInOtherOrder || this.Handle == 0)
        return 0;

      _uia ??= new(this.Handle, owner, plain);
      return _uia.Reply(wParam, lParam);
    }

    if ((int)lParam != NativeMethods.OBJID_CLIENT || _accessibleRole == AccessibleRole.Default)
      return 0;

    if (_accessibleShadow == 0) {
      NativeMethods.GetClientRect(this.Handle, out var client);
      _accessibleShadow = Win32AccessibleShadow.Create(
          this.Handle,
          _accessibleRole,
          _accessibleName,
          new Size(client.right - client.left, client.bottom - client.top));
    }

    return Win32AccessibleShadow.Reply(_accessibleShadow, wParam);
  }

  /// <inheritdoc/>
  public void AddChild(IControlPeer child) {
    ArgumentNullException.ThrowIfNull(child);
    if (child is not Win32ChildPeer childPeer)
      throw new ArgumentException($"Expected a {nameof(Win32ChildPeer)} but got {child.GetType()}.", nameof(child));

    var controlId = this._nextControlId++;
    (this._children ??= new())[controlId] = childPeer;
    childPeer.Host = this;
    if (this.Handle != 0)
      childPeer.CreateChildHandle(this.Handle, controlId);
  }

  /// <inheritdoc/>
  public void BringChildToFront(IControlPeer child) {
    if (child is Win32ControlPeer { Handle: not 0 } peer)
      NativeMethods.SetWindowPos(peer.Handle, 0 /* HWND_TOP */, 0, 0, 0, 0, NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
  }

  /// <inheritdoc/>
  public void RemoveChild(IControlPeer child) {
    // Drop the id → peer entry so notifications never reach a disposed child; the child window is
    // destroyed by the child peer's own Dispose.
    if (this._children is null || child is not Win32ChildPeer childPeer)
      return;

    _uia?.Forget(childPeer.Owner);

    foreach (var (id, peer) in this._children)
      if (ReferenceEquals(peer, childPeer)) {
        this._children.Remove(id);
        return;
      }
  }

  /// <inheritdoc/>
  public void Invalidate(Rectangle bounds) {
    if (this.Handle == 0)
      return;

    var rect = new NativeMethods.RECT { left = bounds.Left, top = bounds.Top, right = bounds.Right, bottom = bounds.Bottom };
    NativeMethods.InvalidateRect(this.Handle, &rect, false);
  }

  /// <inheritdoc/>
  public void InvalidateAll() {
    if (this.Handle != 0)
      NativeMethods.InvalidateRect(this.Handle, null, false);
  }

  /// <inheritdoc/>
  public void SetFocusable(bool focusable) {
    this._focusable = focusable;
    if (this.Handle == 0)
      return;

    var style = (uint)NativeMethods.GetWindowLongPtrW(this.Handle, NativeMethods.GWL_STYLE);
    style = focusable ? style | NativeMethods.WS_TABSTOP : style & ~NativeMethods.WS_TABSTOP;
    NativeMethods.SetWindowLongPtrW(this.Handle, NativeMethods.GWL_STYLE, (nint)style);
  }

  /// <inheritdoc/>
  public override void Dispose() {
    this.ReleaseBuffer();
    _uia?.Dispose();
    _uia = null;
    if (_accessibleShadow != 0) {
      Win32ShadowProc.Forget(_accessibleShadow);
      NativeMethods.DestroyWindow(_accessibleShadow);
      _accessibleShadow = 0;
    }

    if (this.Handle != 0)
      _canvases.TryRemove(this.Handle, out _);

    base.Dispose();
  }

  /// <summary>Routes a <c>WM_COMMAND</c> notification from a hosted native child to its peer.</summary>
  private void OnCommandMessage(nint wParam) {
    if (this._children is not null && this._children.TryGetValue((int)(wParam & 0xFFFF), out var child))
      child.OnCommand((int)((wParam >> 16) & 0xFFFF));
  }

  /// <summary>Routes a <c>WM_NOTIFY</c> notification from a hosted native child to its peer.</summary>
  private nint OnNotifyMessage(nint lParam) {
    var header = (NativeMethods.NMHDR*)lParam;
    return this._children is not null && this._children.TryGetValue((int)header->idFrom, out var child)
        ? child.OnNotifyWithResult((int)header->code, lParam)
        : 0;
  }

  /// <summary>The hosted child peer owning the given HWND, or <see langword="null"/>.</summary>
  private Win32ChildPeer? ChildFromHandle(nint hwnd) {
    if (this._children is null)
      return null;

    foreach (var child in this._children.Values)
      if (child.Handle == hwnd)
        return child;

    return null;
  }

  /// <summary>
  /// Answers a <c>WM_CTLCOLOR*</c> from a hosted native child (see the window peer's twin). A child
  /// with colours of its own gets its brush. A child that shows its parent through it (a check box, a
  /// label) and has none gets this surface's own pixels painted behind it and a hollow brush, so it
  /// sits on whatever the surface paints rather than on a flat system colour.
  /// </summary>
  private nint OnControlColor(nint hdc, nint childHwnd) {
    if (this.ChildFromHandle(childHwnd) is not { } child)
      return 0;

    var brush = child.HandleControlColor(hdc);
    if (brush != 0 || !child.ShowsParentBackground)
      return brush;

    // Paint this surface into the child's DC, shifted so the child's corner lands on its own spot —
    // directly rather than through uxtheme's DrawThemeParentBackground, so the clip below is ours.
    NativeMethods.GetWindowRect(childHwnd, out var window);
    var origin = new NativeMethods.POINT { x = window.left, y = window.top };
    NativeMethods.ScreenToClient(this.Handle, ref origin);
    NativeMethods.GetClientRect(childHwnd, out var client);
    var saved = NativeMethods.SaveDC(hdc);
    try {
      // Stock statics and buttons paint with their parent's DC (CS_PARENTDC), clipped to the parent:
      // without narrowing it to the child, the surface would be painted over the siblings too.
      NativeMethods.IntersectClipRect(hdc, 0, 0, client.right, client.bottom);
      NativeMethods.OffsetViewportOrgEx(hdc, -origin.x, -origin.y, 0);
      this.OnPrintClient(hdc);
    } finally {
      NativeMethods.RestoreDC(hdc, saved);
    }

    NativeMethods.SetBkMode(hdc, NativeMethods.TRANSPARENT);
    return NativeMethods.GetStockObject(NativeMethods.NULL_BRUSH);
  }

  private Win32Graphics? _printGraphics;
  private PaintEventArgs? _printArgs;

  /// <summary>
  /// Paints the surface into a foreign DC (<c>WM_PRINTCLIENT</c>) — what a themed child asks for to
  /// draw its parent's background behind itself, and what <c>PrintWindow</c> asks for. Uses a
  /// graphics and event-args pair of its own: the request can arrive while this surface is itself
  /// painting, and must not rebind the pair that paint is using.
  /// </summary>
  private void OnPrintClient(nint hdc) {
    if (hdc == 0 || this.Paint is null)
      return;

    NativeMethods.GetClipBox(hdc, out var box);
    var clip = Rectangle.FromLTRB(box.left, box.top, box.right, box.bottom);
    if (clip.Width <= 0 || clip.Height <= 0) {
      NativeMethods.GetClientRect(this.Handle, out var client);
      clip = Rectangle.FromLTRB(client.left, client.top, client.right, client.bottom);
    }

    var saved = NativeMethods.SaveDC(hdc);
    try {
      var graphics = this._printGraphics ??= new Win32Graphics(hdc);
      graphics.Bind(hdc);
      var args = this._printArgs ??= new PaintEventArgs(graphics, clip);
      args.Reset(graphics, clip);
      this.Paint.Invoke(this, args);
    } finally {
      NativeMethods.RestoreDC(hdc, saved);
    }
  }

  /// <summary>
  /// Resolves <c>WM_SETCURSOR</c> over the surface: the canvas's own buffered cursor, or a hosted
  /// native child's. Returns whether it was handled.
  /// </summary>
  private bool OnSetCursor(nint targetHwnd) {
    var cursor = targetHwnd == this.Handle ? CursorValue : this.ChildFromHandle(targetHwnd)?.CursorValue;
    if (cursor is null)
      return false;

    NativeMethods.SetCursor(NativeMethods.LoadCursorW(0, ToCursorResource(cursor.Kind)));
    return true;
  }

  // The classic double buffer: painting goes into a client-sized memory bitmap that is blitted to
  // the window DC at the end of WM_PAINT, so partial repaints never flicker. The buffer, the
  // graphics wrapper and the paint args all live in the peer and are reused frame over frame — a
  // steady-state repaint performs zero managed allocations.
  private nint _bufferDc;
  private nint _bufferBitmap;
  private nint _bufferOldBitmap;
  private int _bufferWidth;
  private int _bufferHeight;
  private Win32Graphics? _graphics;
  private PaintEventArgs? _paintArgs;

  /// <summary>Paints the update region by driving the managed <see cref="Paint"/> handler over the
  /// off-screen GDI buffer, then flips the invalid rectangle onto the window.</summary>
  private void OnPaintMessage(nint hwnd) {
    var hdc = NativeMethods.BeginPaint(hwnd, out var ps);
    try {
      // The buffer is blitted onto the window, and hosted children are not repainted with it: a blit
      // across them would wipe them until something else redraws them — the flicker of #137.
      this.ExcludeHostedChildren(hdc);

      var clip = Rectangle.FromLTRB(ps.rcPaint.left, ps.rcPaint.top, ps.rcPaint.right, ps.rcPaint.bottom);
      if (clip.Width <= 0 || clip.Height <= 0)
        return;

      NativeMethods.GetClientRect(hwnd, out var client);
      var target = this.EnsureBuffer(hdc, client.right - client.left, client.bottom - client.top);

      // Only the update rectangle is blitted, so clip the buffer to it as well: GDI then skips every
      // call outside it instead of rasterizing chrome nobody will see. (BeginPaint already clips the
      // window DC itself, for the unbuffered fall-back.)
      if (target != hdc)
        NativeMethods.IntersectClipRect(target, clip.Left, clip.Top, clip.Right, clip.Bottom);

      var graphics = this._graphics ??= new Win32Graphics(target);
      graphics.Bind(target);
      var args = this._paintArgs ??= new PaintEventArgs(graphics, clip);
      args.Reset(graphics, clip);
      try {
        this.Paint?.Invoke(this, args);
      } finally {
        if (target != hdc) {
          NativeMethods.BitBlt(hdc, clip.X, clip.Y, clip.Width, clip.Height, target, clip.X, clip.Y, NativeMethods.SRCCOPY);
          NativeMethods.SelectClipRgn(target, 0); // the buffer outlives this paint; the next one sets its own
        }
      }
    } finally {
      NativeMethods.EndPaint(hwnd, in ps);
    }
  }

  /// <summary>
  /// Removes the rectangles of the visible native windows this surface hosts from <paramref name="hdc"/>'s
  /// clip — what <c>WS_CLIPCHILDREN</c> would do, except that it spares the helper windows that are no
  /// hosted peer (the accessibility shadow, a group box's stock frame): those paint nothing of their own
  /// and need this surface painted underneath them. Allocation-free.
  /// </summary>
  internal void ExcludeHostedChildren(nint hdc) {
    if (this._children is not { Count: > 0 } children)
      return;

    foreach (var (_, child) in children) {
      var handle = child.Handle;
      if (handle == 0 || !NativeMethods.IsWindowVisible(handle) || !NativeMethods.GetWindowRect(handle, out var window))
        continue;

      var topLeft = new NativeMethods.POINT { x = window.left, y = window.top };
      NativeMethods.ScreenToClient(this.Handle, ref topLeft);
      NativeMethods.ExcludeClipRect(hdc, topLeft.x, topLeft.y, topLeft.x + (window.right - window.left), topLeft.y + (window.bottom - window.top));
    }
  }

  /// <summary>
  /// Returns the memory DC to paint into, (re)creating the client-sized buffer bitmap when the
  /// surface changed size. Falls back to the window DC — direct, unbuffered painting — when the
  /// buffer cannot be created.
  /// </summary>
  private nint EnsureBuffer(nint hdc, int width, int height) {
    if (width <= 0 || height <= 0)
      return hdc;

    if (this._bufferDc != 0 && width == this._bufferWidth && height == this._bufferHeight)
      return this._bufferDc;

    this.ReleaseBuffer();

    var memoryDc = NativeMethods.CreateCompatibleDC(hdc);
    if (memoryDc == 0)
      return hdc;

    var bitmap = NativeMethods.CreateCompatibleBitmap(hdc, width, height);
    if (bitmap == 0) {
      NativeMethods.DeleteDC(memoryDc);
      return hdc;
    }

    this._bufferOldBitmap = NativeMethods.SelectObject(memoryDc, bitmap);
    this._bufferDc = memoryDc;
    this._bufferBitmap = bitmap;
    this._bufferWidth = width;
    this._bufferHeight = height;
    return memoryDc;
  }

  /// <summary>Destroys the off-screen buffer's DC and bitmap, if any.</summary>
  private void ReleaseBuffer() {
    if (this._bufferDc != 0) {
      if (this._bufferOldBitmap != 0) {
        NativeMethods.SelectObject(this._bufferDc, this._bufferOldBitmap);
        this._bufferOldBitmap = 0;
      }

      NativeMethods.DeleteDC(this._bufferDc);
      this._bufferDc = 0;
    }

    if (this._bufferBitmap != 0) {
      NativeMethods.DeleteObject(this._bufferBitmap);
      this._bufferBitmap = 0;
    }

    this._bufferWidth = 0;
    this._bufferHeight = 0;
  }

  /// <summary>Raises a button-changed event, decoding the client-space coordinates from the message
  /// and the live modifier-key state.</summary>
  private void RaiseMouse(EventHandler<MouseEventArgs>? handler, MouseButtons button, nint lParam)
      => handler?.Invoke(this, new MouseEventArgs(button, LoWord(lParam), HiWord(lParam), 0, CurrentModifiers()));

  /// <summary>Which side button a WM_XBUTTON* message is about, from wParam's high word.</summary>
  internal static MouseButtons XButton(nint wParam)
      => ((wParam >> 16) & 0xFFFF) == NativeMethods.XBUTTON1 ? MouseButtons.XButton1 : MouseButtons.XButton2;

  /// <summary>Raises <see cref="MouseMove"/> and (re)arms leave tracking for the surface.</summary>
  private void OnMouseMoveMessage(nint lParam) {
    var track = new NativeMethods.TRACKMOUSEEVENT {
      cbSize = (uint)sizeof(NativeMethods.TRACKMOUSEEVENT),
      dwFlags = NativeMethods.TME_LEAVE,
      hwndTrack = this.Handle,
    };
    NativeMethods.TrackMouseEvent(ref track);

    var motion = new MouseEventArgs(MouseButtons.None, LoWord(lParam), HiWord(lParam), 0, CurrentModifiers());
    this.MouseMove?.Invoke(this, motion);
    this.RaisePointerMove(motion);
  }

  /// <summary>The canvas owns its window class and already tracks pointer messages, so it feeds the
  /// pointer channel directly rather than being subclassed a second time.</summary>
  private protected override bool NeedsPointerSubclass => false;

  /// <summary>Raises <see cref="MouseWheel"/>, extracting the signed notch delta from the high word
  /// and the modifier keys from the low-word key-state flags.</summary>
  private void OnMouseWheelMessage(nint wParam, nint lParam)
      => this.MouseWheel?.Invoke(this, WheelArgs(Handle, wParam, lParam));

  /// <summary>A <c>WM_MOUSEWHEEL</c> as toolkit arguments; its point is the pointer's on the screen, unlike every other mouse message.</summary>
  internal static MouseEventArgs WheelArgs(nint hwnd, nint wParam, nint lParam) {
    var delta = (short)((wParam >> 16) & 0xFFFF);
    var keyState = (uint)(wParam & 0xFFFF);
    var modifiers = KeyModifiers.None;
    if ((keyState & NativeMethods.MK_SHIFT) != 0)
      modifiers |= KeyModifiers.Shift;
    if ((keyState & NativeMethods.MK_CONTROL) != 0)
      modifiers |= KeyModifiers.Control;

    var at = new NativeMethods.POINT { x = LoWord(lParam), y = HiWord(lParam) };
    NativeMethods.ScreenToClient(hwnd, ref at);
    return new(MouseButtons.None, at.x, at.y, delta, modifiers);
  }

  /// <summary>Raises a key-changed event, mapping the virtual key and current modifier state.</summary>
  private void RaiseKey(EventHandler<KeyEventArgs>? handler, nint wParam)
      => handler?.Invoke(this, new KeyEventArgs((Keys)(int)wParam, CurrentModifiers()));

  /// <summary>Extracts the low word of a message parameter as a signed 16-bit coordinate.</summary>
  private protected static int LoWord(nint value) => (short)(value & 0xFFFF);

  /// <summary>Extracts the high word of a message parameter as a signed 16-bit coordinate.</summary>
  private protected static int HiWord(nint value) => (short)((value >> 16) & 0xFFFF);

  /// <summary>Reads the live Shift/Control/Alt state via <c>GetKeyState</c> into modifier flags.</summary>
  internal static KeyModifiers CurrentModifiers() {
    var modifiers = KeyModifiers.None;
    if ((NativeMethods.GetKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0)
      modifiers |= KeyModifiers.Shift;
    if ((NativeMethods.GetKeyState(NativeMethods.VK_CONTROL) & 0x8000) != 0)
      modifiers |= KeyModifiers.Control;
    if ((NativeMethods.GetKeyState(NativeMethods.VK_MENU) & 0x8000) != 0)
      modifiers |= KeyModifiers.Alt;
    return modifiers;
  }

  /// <summary>Registers the shared, background-less canvas window class exactly once per process.</summary>
  private protected static void EnsureClassRegistered() {
    if (Interlocked.CompareExchange(ref _classRegistered, 1, 0) != 0)
      return;

    // Kept alive for the whole process: the class stays registered and USER32 keeps the pointer.
    _classNamePtr = Marshal.StringToHGlobalUni(ClassName);

    var wc = new NativeMethods.WNDCLASSEXW {
      cbSize = (uint)sizeof(NativeMethods.WNDCLASSEXW),
      style = NativeMethods.CS_HREDRAW | NativeMethods.CS_VREDRAW,
      lpfnWndProc = WndProcPointer,
      hInstance = NativeMethods.GetModuleHandleW(null),
      hCursor = NativeMethods.LoadCursorW(0, NativeMethods.IDC_ARROW),

      // No background brush: the control owns every pixel and we swallow WM_ERASEBKGND.
      hbrBackground = 0,
      lpszClassName = _classNamePtr,
    };

    NativeMethods.RegisterClassExW(in wc);
  }

  /// <summary>Registers the shadowed sibling of the canvas class, with the same window procedure, once
  /// per process.</summary>
  private protected static void EnsureShadowClassRegistered() {
    if (Interlocked.CompareExchange(ref _shadowClassRegistered, 1, 0) != 0)
      return;

    _shadowClassNamePtr = Marshal.StringToHGlobalUni(ShadowClassName);
    var wc = new NativeMethods.WNDCLASSEXW {
      cbSize = (uint)sizeof(NativeMethods.WNDCLASSEXW),
      style = NativeMethods.CS_HREDRAW | NativeMethods.CS_VREDRAW | NativeMethods.CS_DROPSHADOW,
      lpfnWndProc = WndProcPointer,
      hInstance = NativeMethods.GetModuleHandleW(null),
      hCursor = NativeMethods.LoadCursorW(0, NativeMethods.IDC_ARROW),
      hbrBackground = 0,
      lpszClassName = _shadowClassNamePtr,
    };

    NativeMethods.RegisterClassExW(in wc);
  }

  /// <summary>
  /// The native window procedure. Static and <see cref="UnmanagedCallersOnlyAttribute"/> so USER32 can
  /// invoke it through a function pointer; it recovers the managed peer from the static HWND map and
  /// forwards the messages the toolkit cares about, deferring everything else to the default handler.
  /// </summary>
  [UnmanagedCallersOnly]
  private static nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam) {
    // As Windows Forms' NativeWindow.Callback: an exception a handler throws is reported, and the
    // message counts as answered with 0.
    try {
      return WndProcCore(hwnd, msg, wParam, lParam);
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
      return 0;
    }
  }

  private static nint WndProcCore(nint hwnd, uint msg, nint wParam, nint lParam) {
    if (_canvases.TryGetValue(hwnd, out var peer)) {
      if (peer.PreProcessMessage(msg, wParam, lParam))
        return 0;

      switch (msg) {
        case Win32SiblingOrder.Message:
          peer.Arrange();
          return 0;

        case NativeMethods.WM_ERASEBKGND:
          // Report the background as erased so Windows never paints it under us.
          return 1;

        case NativeMethods.WM_GETOBJECT:
          var accessible = peer.OnGetObject(wParam, lParam);
          if (accessible != 0)
            return accessible;

          break;

        case NativeMethods.WM_COMMAND:
          // A non-zero lParam means a hosted native child (its HWND) is notifying us.
          if (lParam != 0)
            peer.OnCommandMessage(wParam);
          return 0;

        case NativeMethods.WM_NOTIFY:
          return lParam != 0 ? peer.OnNotifyMessage(lParam) : 0;

        case NativeMethods.WM_HSCROLL:
        case NativeMethods.WM_VSCROLL:
          // A hosted slider or scroll bar identifies itself by HWND rather than control id.
          if (lParam != 0)
            peer.ChildFromHandle(lParam)?.OnScroll((int)(wParam & 0xFFFF));
          return 0;

        case NativeMethods.WM_CTLCOLORSTATIC:
        case NativeMethods.WM_CTLCOLOREDIT:
        case NativeMethods.WM_CTLCOLORLISTBOX:
        case NativeMethods.WM_CTLCOLORBTN:
          var brush = peer.OnControlColor(wParam, lParam);
          if (brush != 0)
            return brush;

          break;

        case NativeMethods.WM_SETCURSOR:
          if ((lParam & 0xFFFF) == NativeMethods.HTCLIENT && peer.OnSetCursor(wParam))
            return 1;

          break;

        case NativeMethods.WM_PAINT:
          peer.OnPaintMessage(hwnd);
          return 0;

        case NativeMethods.WM_PRINTCLIENT:
          peer.OnPrintClient(wParam);
          return 0;

        // A press captures the mouse until the release, like every WinForms control surface:
        // held-button moves keep flowing to this canvas even outside its bounds — what
        // slider thumbs and the in-process drag engine rely on. (GTK gets the same behavior
        // from the X11 implicit grab, without asking.)
        case NativeMethods.WM_LBUTTONDOWN:
          NativeMethods.SetCapture(hwnd);
          peer.RaiseMouse(peer.MouseDown, MouseButtons.Left, lParam);
          return 0;

        case NativeMethods.WM_RBUTTONDOWN:
          NativeMethods.SetCapture(hwnd);
          peer.RaiseMouse(peer.MouseDown, MouseButtons.Right, lParam);
          return 0;

        case NativeMethods.WM_MBUTTONDOWN:
          NativeMethods.SetCapture(hwnd);
          peer.RaiseMouse(peer.MouseDown, MouseButtons.Middle, lParam);
          return 0;

        // Another window took the mouse mid-press (a popup, a modal loop, Alt+Tab): the press will see
        // no release. lParam names the window gaining the capture.
        case NativeMethods.WM_CAPTURECHANGED:
          if (!peer._releasingCapture && lParam != hwnd)
            peer.CaptureLost?.Invoke(peer, EventArgs.Empty);

          break;

        case NativeMethods.WM_LBUTTONUP:
          peer.ReleaseCaptureAfterRelease();
          peer.RaiseMouse(peer.MouseUp, MouseButtons.Left, lParam);
          return 0;

        case NativeMethods.WM_RBUTTONUP:
          peer.ReleaseCaptureAfterRelease();
          peer.RaiseMouse(peer.MouseUp, MouseButtons.Right, lParam);
          return 0;

        case NativeMethods.WM_MBUTTONUP:
          peer.ReleaseCaptureAfterRelease();
          peer.RaiseMouse(peer.MouseUp, MouseButtons.Middle, lParam);
          return 0;

        // Both side buttons share one message pair and say which they are in wParam's high
        // word. Windows also wants a non-zero reply to say the message was handled.
        case NativeMethods.WM_XBUTTONDOWN:
          NativeMethods.SetCapture(hwnd);
          peer.RaiseMouse(peer.MouseDown, XButton(wParam), lParam);
          return 1;

        case NativeMethods.WM_XBUTTONUP:
          peer.ReleaseCaptureAfterRelease();
          peer.RaiseMouse(peer.MouseUp, XButton(wParam), lParam);
          return 1;

        case NativeMethods.WM_MOUSEMOVE:
          peer.OnMouseMoveMessage(lParam);
          return 0;

        case NativeMethods.WM_MOUSEWHEEL:
          peer.OnMouseWheelMessage(wParam, lParam);
          return 0;

        case NativeMethods.WM_MOUSELEAVE:
          peer.MouseLeave?.Invoke(peer, EventArgs.Empty);
          peer.RaisePointerLeave();
          return 0;

        case NativeMethods.WM_KEYDOWN:
        case NativeMethods.WM_SYSKEYDOWN:
          // WM_SYSKEYDOWN carries Alt-held keys — the form's mnemonic chain needs them.
          peer.RaiseKey(peer.KeyDown, wParam);
          return 0;

        case NativeMethods.WM_KEYUP:
        case NativeMethods.WM_SYSKEYUP:
          peer.RaiseKey(peer.KeyUp, wParam);
          return 0;

        case NativeMethods.WM_CHAR:
          peer.KeyPress?.Invoke(peer, new KeyPressEventArgs((char)wParam));
          return 0;

        case NativeMethods.WM_SETFOCUS:
          peer.RaiseGotFocus();
          return 0;

        case NativeMethods.WM_KILLFOCUS:
          peer.RaiseLostFocus();
          return 0;
      }
    }

    return NativeMethods.DefWindowProcW(hwnd, msg, wParam, lParam);
  }
}
