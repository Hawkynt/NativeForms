using System.Collections.Concurrent;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Base for lazily-realized child controls (buttons, labels). The native HWND does not exist until the
/// owning <see cref="WindowPeer"/> parents the peer through <see cref="CreateChildHandle"/>, at which
/// point the buffered state captured by <see cref="Win32ControlPeer"/> is flushed onto it.
/// </summary>
internal abstract class Win32ChildPeer : Win32ControlPeer, IRightToLeftLayoutPeer, IWindowMessageDefault {
  /// <summary>The subclass identity — one per peer class is enough, the HWND disambiguates.</summary>
  private const nuint _PointerSubclassId = 1;

  /// <summary>The parent window this peer was created under, for <see cref="RecreateHandle"/>.</summary>
  private nint _parent;

  /// <summary>The HMENU control id this peer was created with, for <see cref="RecreateHandle"/>.</summary>
  private int _controlId;

  /// <summary>Whether the window is created with <c>WS_EX_LAYOUTRTL</c>; see <see cref="SetRightToLeftLayout"/>.</summary>
  private bool _layoutRtl;

  /// <summary>
  /// The subclassed windows and the peers behind them, keyed by HWND.
  /// </summary>
  /// <remarks>
  /// A map rather than a <see cref="GCHandle"/> in COMCTL32's reference data, which is what this used
  /// to be, and which is the one operation in the subclass procedure that can fault: recovering a
  /// handle that has been freed — or was never one — is undefined and takes the process down with no
  /// managed exception to show for it. A dictionary lookup on a stale HWND simply misses. The sibling
  /// subclass on this very window (<c>TextBoxPeer.EditProc</c>) already worked this way; the two agree
  /// now.
  /// </remarks>
  private static readonly ConcurrentDictionary<nint, Win32ChildPeer> _pointerPeers = new();

  /// <summary>Whether the window belongs to a peer that offers its keys to the core: every one but the browser, which keeps them.</summary>
  private protected static bool OffersKeys(nint hwnd) => _pointerPeers.TryGetValue(hwnd, out var peer) && peer is not WebViewPeer;

  /// <summary>Whether leave tracking is currently armed, so it is re-armed once per crossing.</summary>
  private bool _leaveTracked;

  /// <summary>The native window class the control is built from (for example <c>"BUTTON"</c>).</summary>
  protected abstract string WindowClass { get; }

  /// <summary>Extra window-style bits OR-ed on top of <c>WS_CHILD | WS_VISIBLE</c>.</summary>
  protected abstract uint ExtraStyle { get; }

  /// <summary>
  /// Creates the native child window parented to <paramref name="parent"/>, using
  /// <paramref name="controlId"/> as the HMENU control identifier so <c>WM_COMMAND</c> notifications
  /// can be routed back to this peer, then flushes buffered state.
  /// </summary>
  internal virtual void CreateChildHandle(nint parent, int controlId) {
    // Remembered so a creation-time style bit can be changed later by rebuilding the window.
    _parent = parent;
    _controlId = controlId;

    // WS_CLIPSIBLINGS: an overlapping sibling above this one (a fly-out over a docked pane) is not
    // painted over, so what is seen on top is what the clicks reach (#138).
    var style = NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | NativeMethods.WS_CLIPSIBLINGS | ExtraStyle;
    Handle = NativeMethods.CreateWindowExW(
        _layoutRtl ? NativeMethods.WS_EX_LAYOUTRTL : 0,
        WindowClass,
        string.Empty,
        style,
        0,
        0,
        0,
        0,
        parent,
        controlId,
        NativeMethods.GetModuleHandleW(null),
        0);
    this.Host?.RequestArrange(); // Windows creates it under its siblings

    this.InstallPointerSubclass();
    FlushState();
  }

  /// <summary>The peer the window is a child of, which stacks its children (<see cref="Win32SiblingOrder"/>).</summary>
  internal Win32ControlPeer? Host { get; set; }

  /// <summary>Where the window can cover a sibling; empty while it is hidden.</summary>
  internal Rectangle CoveredBounds => _visible ? _bounds : default;

  /// <summary>Whether the window exists and is not hidden, so a client is to find it.</summary>
  internal bool IsShown => _visible && Handle != 0;

  /// <inheritdoc/>
  public override void SetBounds(Rectangle bounds) {
    var moved = bounds != _bounds;
    base.SetBounds(bounds);
    if (moved && _visible)
      this.Host?.RequestArrange(); // it may cover other siblings now
  }

  /// <inheritdoc/>
  public override void SetVisible(bool visible) {
    var changed = visible != _visible;
    base.SetVisible(visible);
    if (changed)
      this.Host?.RequestArrange();
  }

  /// <summary>Moves the window right below <paramref name="sibling"/>, or on top of all siblings for 0.</summary>
  internal void PlaceBelow(nint sibling)
      => NativeMethods.SetWindowPos(Handle, sibling, 0, 0, 0, 0, NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);

  /// <inheritdoc/>
  /// <remarks>
  /// <c>WS_EX_LAYOUTRTL</c> mirrors the common control itself — a progress bar fills from the right, a
  /// trackbar's minimum moves to the right end — and is applied to a live window by rewriting its
  /// extended style and repainting it; a window created later (or rebuilt) gets it at creation.
  /// </remarks>
  public void SetRightToLeftLayout(bool mirrored) {
    if (_layoutRtl == mirrored)
      return;

    _layoutRtl = mirrored;
    if (Handle == 0)
      return;

    var exStyle = (uint)NativeMethods.GetWindowLongPtrW(Handle, NativeMethods.GWL_EXSTYLE);
    exStyle = mirrored ? exStyle | NativeMethods.WS_EX_LAYOUTRTL : exStyle & ~NativeMethods.WS_EX_LAYOUTRTL;
    NativeMethods.SetWindowLongPtrW(Handle, NativeMethods.GWL_EXSTYLE, (nint)exStyle);
    unsafe {
      NativeMethods.InvalidateRect(Handle, null, true);
    }
  }

  /// <summary>
  /// Subclasses the stock control so its pointer messages become <see cref="IControlPeer.PointerMove"/>
  /// and <see cref="IControlPeer.PointerLeave"/>. A stock class owns its own window procedure, so
  /// this is the only way to observe hover on a native child; the messages are passed straight on
  /// to <c>DefSubclassProc</c>, so the control's own behavior is untouched.
  /// </summary>
  /// <summary>
  /// Whether this peer needs the subclass to report hover. A peer that already owns its window
  /// class and sees every message itself — the canvas — overrides this to <see langword="false"/>
  /// and feeds the pointer channel from its own procedure instead.
  /// </summary>
  private protected virtual bool NeedsPointerSubclass => true;

  private unsafe void InstallPointerSubclass() {
    if (Handle == 0 || !this.NeedsPointerSubclass)
      return;

    _pointerPeers[Handle] = this;
    NativeMethods.SetWindowSubclass(
        Handle,
        (nint)(delegate* unmanaged<nint, uint, nint, nint, nuint, nint, nint>)&PointerSubclassProc,
        _PointerSubclassId,
        0);
  }

  /// <summary>
  /// The subclass procedure: offers every message to the control's <c>WndProc</c>, whose <c>base.WndProc</c> runs
  /// <see cref="DefaultHandling"/>. Static and <see cref="UnmanagedCallersOnlyAttribute"/>
  /// so COMCTL32 can call it through a function pointer, with the peer found by HWND rather than through a captured
  /// closure or a handle in the reference data — a window the map does not know is simply passed straight on.
  /// </summary>
  [UnmanagedCallersOnly]
  private static nint PointerSubclassProc(nint hwnd, uint msg, nint wParam, nint lParam, nuint id, nint refData) {
    try {
      _pointerPeers.TryGetValue(hwnd, out var peer);
      if (peer?.Owner is not { } owner)
        return DefaultHandling(peer, hwnd, msg, wParam, lParam);

      var m = Message.Create(hwnd, (int)msg, wParam, lParam);
      Control.OfferWindowMessage(owner, ref m, peer);
      return m.Result;
    } catch (Exception exception) {
      Application.OnNativeCallbackException(exception);
    }

    return default;
  }

  /// <summary>
  /// The toolkit's handling of a native control's message: observes the pointer messages and offers the keys and
  /// context menu to the control, then defers to the stock control.
  /// </summary>
  private static nint DefaultHandling(Win32ChildPeer? peer, nint hwnd, uint msg, nint wParam, nint lParam) {
    if (peer is not null)
      switch (msg) {
        case NativeMethods.WM_MOUSEMOVE:
          peer.OnPointerMoveMessage(lParam);
          break;
        case NativeMethods.WM_MOUSELEAVE:
          peer._leaveTracked = false;
          peer.RaisePointerLeave();
          break;
        case NativeMethods.WM_CONTEXTMENU:
          // A control that opened its own menu suppresses the default one (an edit's
          // cut/copy/paste) by not deferring to DefSubclassProc.
          if (peer.OnContextMenu(lParam))
            return 0;
          break;
        case NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN:
          if (peer.OnKeyDownMessage(wParam))
            return 0;
          break;
        case NativeMethods.WM_CHAR:
        case _WM_SYSCHAR when peer is not TextBoxPeer: // WinForms raises KeyPress for an Alt chord too
          // The stock control types what the peer leaves in wParam, or nothing.
          if (!peer.OnCharMessage(ref wParam))
            return 0;
          break;
        case NativeMethods.WM_KEYUP or NativeMethods.WM_SYSKEYUP:
          if (peer.OnKeyUpMessage(wParam))
            return 0;
          break;
        case NativeMethods.WM_SETFOCUS or NativeMethods.WM_KILLFOCUS when peer.ReportsFocusItself && !peer.IsRebuilding:
          var result = peer.PassToStock(hwnd, msg, wParam, lParam);
          if (msg == NativeMethods.WM_SETFOCUS)
            peer.RaiseGotFocus();
          else
            peer.RaiseLostFocus();
          return result;
        default:
          break;
      }

    return peer?.PassToStock(hwnd, msg, wParam, lParam) ?? NativeMethods.DefSubclassProc(hwnd, msg, wParam, lParam);
  }

  /// <summary>Gives the stock control a message the toolkit has seen; a peer overrides it to change what the control makes of one.</summary>
  private protected virtual nint PassToStock(nint hwnd, uint msg, nint wParam, nint lParam)
    => NativeMethods.DefSubclassProc(hwnd, msg, wParam, lParam);

  /// <summary><c>base.WndProc</c> runs the toolkit's handling and the stock control's; <c>DefWndProc</c> only the latter.</summary>
  nint IWindowMessageDefault.RunDefault(in Message m, bool platformOnly)
    => platformOnly
        ? NativeMethods.DefSubclassProc(m.HWnd, (uint)m.Msg, m.WParam, m.LParam)
        : DefaultHandling(this, m.HWnd, (uint)m.Msg, m.WParam, m.LParam);

  /// <summary>
  /// Whether the focus is read off <c>WM_SETFOCUS</c> and <c>WM_KILLFOCUS</c>, for a class that has no
  /// <c>WM_COMMAND</c> notification for it (a trackbar, a link).
  /// </summary>
  private protected virtual bool ReportsFocusItself => false;

  /// <summary>
  /// Offers a <c>WM_KEYDOWN</c> (<c>WM_SYSKEYDOWN</c> with Alt) to the core before the stock control sees it;
  /// <see langword="true"/> swallows it. No dialog manager runs here, so without this a stock control keeps Tab, Enter
  /// and Escape to itself (#1061). A peer with a key route of its own overrides it.
  /// </summary>
  private protected virtual bool OnKeyDownMessage(nint virtualKey) {
    if (this.Owner is not { } owner)
      return false;

    var e = new KeyEventArgs((Keys)(int)virtualKey, Win32CanvasPeer.CurrentModifiers());
    var handled = owner.OfferWidgetKey(e);
    if (e.SuppressKeyPress)
      this.DiscardQueuedCharacter();
    return handled;
  }

  /// <summary>
  /// Takes the character of the key being handled back out of the queue: <c>TranslateMessage</c> put its
  /// <c>WM_CHAR</c> there before the key reached the core, and WinForms never dispatches a key its preprocessing took.
  /// </summary>
  private protected void DiscardQueuedCharacter() {
    if (Handle == 0)
      return;

    RuntimeNative.PeekMessageW(out _, Handle, NativeMethods.WM_CHAR, NativeMethods.WM_CHAR, RuntimeNative.PM_REMOVE);
    RuntimeNative.PeekMessageW(out _, Handle, _WM_SYSCHAR, _WM_SYSCHAR, RuntimeNative.PM_REMOVE);
  }

  /// <summary>The character of an Alt chord, queued after its <c>WM_SYSKEYDOWN</c>.</summary>
  private const uint _WM_SYSCHAR = 0x0106;

  /// <summary>
  /// Offers a <c>WM_CHAR</c> to the core before the stock control types it: <see langword="false"/> swallows it, and
  /// a character written back to <paramref name="character"/> is typed instead (#1075).
  /// </summary>
  private protected virtual bool OnCharMessage(ref nint character) {
    if (this.Owner is not { } owner)
      return true;

    var typed = (char)character;
    var handled = owner.OfferWidgetCharacter(ref typed);
    character = typed;
    return !handled;
  }

  /// <summary>
  /// Offers a <c>WM_KEYUP</c> (<c>WM_SYSKEYUP</c> with Alt) to the core before the stock control sees it; returning
  /// <see langword="true"/> swallows it (#1075).
  /// </summary>
  private protected virtual bool OnKeyUpMessage(nint virtualKey)
    => this.Owner is { } owner && owner.OfferWidgetKeyUp(new((Keys)(int)virtualKey, Win32CanvasPeer.CurrentModifiers()));

  /// <summary>
  /// Turns a <c>WM_CONTEXTMENU</c> into a client-space context-menu request: the cursor position for a
  /// right-click, or the control's centre when the Menu/Shift+F10 key raised it (<paramref name="lParam"/>
  /// is -1). Returns whether the core opened a menu, so the caller can suppress the default one.
  /// </summary>
  private protected bool OnContextMenu(nint lParam) {
    if (!this.HasContextMenuListener)
      return false;

    Point client;
    if (lParam == -1) {
      NativeMethods.GetClientRect(Handle, out var rect);
      client = new((rect.right - rect.left) / 2, (rect.bottom - rect.top) / 2);
    } else {
      var point = new NativeMethods.POINT { x = (short)(lParam & 0xFFFF), y = (short)((lParam >> 16) & 0xFFFF) };
      NativeMethods.ScreenToClient(Handle, ref point);
      client = new(point.x, point.y);
    }

    return this.RaiseContextMenu(client);
  }

  /// <summary>Arms leave tracking once per crossing and raises the move with client-space coordinates.</summary>
  private unsafe void OnPointerMoveMessage(nint lParam) {
    if (!this.HasPointerListener)
      return;

    if (!_leaveTracked) {
      var track = new NativeMethods.TRACKMOUSEEVENT {
        cbSize = (uint)sizeof(NativeMethods.TRACKMOUSEEVENT),
        dwFlags = NativeMethods.TME_LEAVE,
        hwndTrack = Handle,
      };
      _leaveTracked = NativeMethods.TrackMouseEvent(ref track);
    }

    this.RaisePointerMove((short)(lParam & 0xFFFF), (short)((lParam >> 16) & 0xFFFF));
  }

  /// <summary>Removes the pointer subclass and forgets the window before it goes.</summary>
  public override unsafe void Dispose() {
    if (Handle != 0 && _pointerPeers.TryRemove(Handle, out _))
      NativeMethods.RemoveWindowSubclass(
          Handle,
          (nint)(delegate* unmanaged<nint, uint, nint, nint, nuint, nint, nint>)&PointerSubclassProc,
          _PointerSubclassId);

    base.Dispose();
  }

  /// <summary>
  /// Rebuilds the HWND with the current style bits. Several stock controls read their style only at
  /// creation (<c>BS_BITMAP</c>, <c>PBS_MARQUEE</c>, <c>TBS_VERT</c>), so changing one means
  /// making a new window; buffered state is re-flushed by creation, and the new window takes the focus
  /// over from the old one before that goes.
  /// </summary>
  private protected void RecreateHandle() {
    if (Handle == 0)
      return;

    var old = Handle;
    var focused = NativeMethods.GetFocus() == old;
    this.IsRebuilding = true;
    try {
      this.CreateChildHandle(_parent, _controlId);
      this.PlaceBelow(old);
      if (focused)
        NativeMethods.SetFocus(Handle);
      NativeMethods.DestroyWindow(old);
    } finally {
      this.IsRebuilding = false;
    }
  }

  /// <summary>Whether <see cref="RecreateHandle"/> is moving the focus between the two windows, which nobody else did.</summary>
  private protected bool IsRebuilding { get; private set; }

  /// <summary>
  /// Handles a <c>WM_COMMAND</c> notification addressed to this control. The base implementation does
  /// nothing; interactive controls (buttons) override it.
  /// </summary>
  internal virtual void OnCommand(int notifyCode) { }

  /// <summary>
  /// Whether this widget shows its parent through the space around its content — a check box, a
  /// radio button, a label — rather than a field of its own. Such a child on a toolkit-painted
  /// surface is given the surface's own pixels behind it (see the canvas's <c>WM_CTLCOLOR*</c>
  /// answer), so it sits on a gradient, a tab body or an image exactly as on a flat colour.
  /// </summary>
  internal virtual bool ShowsParentBackground => false;

  /// <summary>
  /// Handles a <c>WM_HSCROLL</c>/<c>WM_VSCROLL</c> notification this control sent to its parent. The
  /// base implementation does nothing; sliders and scroll bars override it.
  /// </summary>
  /// <param name="scrollCode">The <c>SB_*</c> code in the low word of <c>wParam</c>.</param>
  internal virtual void OnScroll(int scrollCode) { }

  /// <summary>
  /// Handles a <c>WM_NOTIFY</c> notification addressed to this control; <paramref name="lParam"/>
  /// points at the notification-specific structure (which starts with an <c>NMHDR</c>). The base
  /// implementation does nothing; controls with structured notifications (rich edits) override it.
  /// </summary>
  internal virtual void OnNotify(int code, nint lParam) { }

  /// <summary>
  /// A <c>WM_NOTIFY</c> whose answer matters — a rich edit's <c>EN_PROTECTED</c> is refused by a nonzero one.
  /// The default passes it to <see cref="OnNotify"/> and answers 0.
  /// </summary>
  internal virtual nint OnNotifyWithResult(int code, nint lParam) {
    this.OnNotify(code, lParam);
    return 0;
  }
}
