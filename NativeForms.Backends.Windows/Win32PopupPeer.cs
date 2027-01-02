using System.Drawing;
using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The Win32 peer for a light-dismiss popup surface. It derives from <see cref="Win32CanvasPeer"/> so
/// the whole owner-drawn pipeline — window class, procedure, paint, mouse, keyboard, child hosting —
/// is reused untouched; only the window's creation and life cycle differ: instead of a child HWND it
/// is a topmost <c>WS_POPUP</c> tool window (<c>WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE</c>) owned by the
/// window that put it up, shown without activation so the owner window keeps focus. Light dismiss rides on mouse capture taken in
/// <see cref="ShowAt"/>: a left click outside the client area, losing the capture to another window,
/// losing keyboard focus, or Escape all hide the surface and then raise <see cref="Dismissed"/>.
/// Because the surface never activates, keyboard messages only arrive while it is explicitly focused;
/// forwarding richer keyboard input into an unfocused popup is left to the owning control.
/// </summary>
internal sealed partial class Win32PopupPeer : Win32CanvasPeer, IPopupPeer {
  private bool _shown;

  /// <summary>The window that owns the surface, or zero. An owned <c>WS_POPUP</c> stays above its
  /// owner, is destroyed with it and keeps off the taskbar; an unowned one is a stray window.</summary>
  private readonly nint _owner;

  /// <summary>Creates the hidden surface, owned by <paramref name="owner"/> when one is known.</summary>
  internal Win32PopupPeer(nint owner) => _owner = owner;

  /// <inheritdoc/>
  public event EventHandler? Dismissed;

  /// <inheritdoc/>
  public bool LightDismiss { get; set; } = true;

  /// <inheritdoc/>
  /// <remarks>Read when the window is created on the first show: the shadow is a class style, so the
  /// window is made from the shadowed sibling of the canvas class.</remarks>
  public bool DropShadow { get; set; }

  /// <summary>The buffered opacity, applied when the window exists.</summary>
  private double _opacity = 1d;

  /// <inheritdoc/>
  public void SetOpacity(double opacity) {
    _opacity = Math.Clamp(opacity, 0d, 1d);
    Win32Opacity.Apply(this.Handle, _opacity);
  }

  /// <inheritdoc/>
  public Func<Point, bool>? OutsidePress { get; set; }

  /// <inheritdoc/>
  public Action<Point>? OutsidePointerMove { get; set; }

  /// <summary>
  /// Set by <see cref="ExpectGrabHandoff"/>: the next capture loss is a child popup of the same
  /// cascade taking the capture, not a dismissal. Spent by that one loss.
  /// </summary>
  private bool _expectHandoff;

  /// <inheritdoc/>
  public void ExpectGrabHandoff() => _expectHandoff = true;

  /// <inheritdoc/>
  public void Regrab() {
    if (!this._shown || !this.LightDismiss || this.HostsControls || this.Handle == 0 || NativeMethods.GetCapture() == this.Handle)
      return;

    NativeMethods.SetCapture(this.Handle);
  }

  /// <inheritdoc/>
  /// <inheritdoc/>
  public void Resize(Size size) {
    if (!this._shown || this.Handle == 0)
      return;

    // Size only: no move, no activation and no z-order change, so the capture this surface already
    // holds for light dismiss is untouched.
    NativeMethods.SetWindowPos(
        this.Handle,
        0,
        0,
        0,
        size.Width,
        size.Height,
        NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOZORDER);
    this.InvalidateAll();
  }

  public void ShowAt(Point screenLocation, Size size) {
    this.EnsureHandle();
    if (this.Handle == 0)
      return;

    Win32Opacity.Apply(this.Handle, _opacity);

    NativeMethods.SetWindowPos(
        this.Handle,
        NativeMethods.HWND_TOPMOST,
        screenLocation.X,
        screenLocation.Y,
        size.Width,
        size.Height,
        NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    this._shown = true;

    if (this.HostsControls) {
      this.StartHosting();
      return;
    }

    // A passive surface — a tooltip — takes no capture at all, so the next click keeps its normal
    // delivery path and reaches the window the user aimed at.
    if (!this.LightDismiss)
      return;

    // Capture routes every mouse message here — including clicks outside the surface — without
    // stealing activation from the owner window.
    NativeMethods.SetCapture(this.Handle);
  }

  /// <inheritdoc/>
  public void Hide() {
    // Drop the shown flag first: releasing capture posts WM_CAPTURECHANGED, which must not
    // re-enter dismissal for a surface that is already going away.
    this._shown = false;
    this._expectHandoff = false;
    this.EndHosting();
    if (this.Handle == 0)
      return;

    if (NativeMethods.GetCapture() == this.Handle)
      NativeMethods.ReleaseCapture();

    NativeMethods.ShowWindow(this.Handle, NativeMethods.SW_HIDE);
  }

  /// <inheritdoc/>
  public override void Dispose() {
    this.Hide();
    base.Dispose();
  }

  /// <summary>Releasing a button must not end the capture that keeps light dismiss armed — the
  /// release of the very click that opened the surface would otherwise close it again.</summary>
  private protected override bool KeepsCaptureOnRelease => this._shown && this.LightDismiss && !this.HostsControls;

  /// <inheritdoc/>
  private protected override bool PreProcessMessage(uint msg, nint wParam, nint lParam) {
    if (this.HostsControls)
      return this.PreProcessHosting(msg, wParam);

    switch (msg) {
      case NativeMethods.WM_LBUTTONUP or NativeMethods.WM_RBUTTONUP or NativeMethods.WM_MBUTTONUP
          when this.KeepsCaptureOnRelease && !this.IsInClient(lParam):
        // A release outside the surface belongs to the press that happened before it opened —
        // the click on the drop-down button, the right-click that asked for a context menu.
        // Swallow it, the way native menus do, and stay open.
        return true;

      case NativeMethods.WM_LBUTTONDOWN:
        // Captured clicks arrive in this window's client space even when they land outside it.
        if (this.IsInClient(lParam))
          return false;

        // Outside this surface. Offer it to the owner first (in screen space): a menu routes a
        // click on a shallower level of the same cascade there rather than tearing the menu down.
        var point = new NativeMethods.POINT { x = LoWord(lParam), y = HiWord(lParam) };
        NativeMethods.ClientToScreen(this.Handle, ref point);
        if (this.OutsidePress?.Invoke(new Point(point.x, point.y)) == true)
          return true;

        this.Dismiss();
        return true;

      case NativeMethods.WM_CAPTURECHANGED:
        // Another window took the mouse capture that keeps light dismiss armed. When that window is
        // a submenu this surface just opened, the loss is the cascade's handoff: stay on screen, the
        // deepest level now catches outside clicks and gives the capture back when it closes.
        if (lParam == this.Handle)
          return false;

        if (_expectHandoff) {
          _expectHandoff = false;
          return false;
        }

        this.Dismiss();
        return false;

      case NativeMethods.WM_KILLFOCUS:
        // Dismiss, but let the canvas raise LostFocus as usual.
        this.Dismiss();
        return false;

      case NativeMethods.WM_KEYDOWN when wParam == NativeMethods.VK_ESCAPE:
        this.Dismiss();
        return true;
    }

    return false;
  }

  /// <summary>Whether a (captured) mouse message's client-space point lies on this surface.</summary>
  private bool IsInClient(nint lParam) {
    NativeMethods.GetClientRect(this.Handle, out var client);
    var x = LoWord(lParam);
    var y = HiWord(lParam);
    return x >= client.left && x < client.right && y >= client.top && y < client.bottom;
  }

  /// <summary>Hides the surface, then raises <see cref="Dismissed"/>. A no-op while hidden.</summary>
  private void Dismiss() {
    if (!this._shown)
      return;

    this.Hide();
    this.Dismissed?.Invoke(this, EventArgs.Empty);
  }

  /// <summary>Creates the (hidden) topmost popup tool window of the shared canvas class on first show.</summary>
  private void EnsureHandle() {
    if (this.Handle != 0)
      return;

    EnsureClassRegistered();
    if (this.DropShadow)
      EnsureShadowClassRegistered();

    this.Handle = NativeMethods.CreateWindowExW(
        NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE,
        this.DropShadow ? ShadowClassName : ClassName,
        string.Empty,
        NativeMethods.WS_POPUP,
        0,
        0,
        0,
        0,
        _owner,
        0,
        NativeMethods.GetModuleHandleW(null),
        0);

    if (this.Handle != 0)
      this.OnHandleCreated();
  }
}
