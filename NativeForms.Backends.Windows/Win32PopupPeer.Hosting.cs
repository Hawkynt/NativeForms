using System.Drawing;
using System.Runtime.InteropServices;

namespace Hawkynt.NativeForms.Backends.Windows;

// A popup whose controls the user works in (#1037). It takes no mouse capture, which would keep every press from the
// hosted windows, and no activation until one of them is focused. A press outside is seen by the message loop instead,
// as Windows Forms does it with a message filter.
internal sealed partial class Win32PopupPeer {
  /// <summary>The open popups that host controls, deepest last.</summary>
  private static readonly List<Win32PopupPeer> _hosting = [];

  /// <summary>The window that had the focus when the popup was activated, which gets it back.</summary>
  private nint _returnFocus;

  /// <inheritdoc/>
  /// <remarks>Creates the window at once, hidden: the hosted controls are realized into it before it shows.</remarks>
  public bool HostsControls {
    get;
    set {
      field = value;
      if (value)
        this.EnsureHandle();
    }
  }

  private void StartHosting() {
    // The level or button that opened this popup may still hold the mouse; the hosted windows need it.
    if (this.LightDismiss && NativeMethods.GetCapture() != 0)
      NativeMethods.ReleaseCapture();

    if (!_hosting.Contains(this))
      _hosting.Add(this);
  }

  /// <summary>Hands the focus back to where it was, if it is on the popup.</summary>
  private void EndHosting() {
    if (!_hosting.Contains(this))
      return;

    var focus = HostingNative.GetFocus();
    if (focus != 0 && NativeMethods.GetAncestor(focus, _GaRoot) == this.Handle)
      NativeMethods.SetFocus(HostingNative.IsWindow(_returnFocus) ? _returnFocus : _owner);

    // Last, so the form recognizes the activation it just got back as one of its own.
    _hosting.Remove(this);
    _returnFocus = 0;
  }

  private const uint _GaRoot = 2;

  /// <summary>What a popup hosting controls answers itself: how it is activated, and the application going to the background.</summary>
  private bool PreProcessHosting(uint msg, nint wParam) {
    switch (msg) {
      case NativeMethods.WM_ACTIVATE:
        // The form keeps the look of the active window while the user works in its drop-down.
        if ((int)(wParam & 0xFFFF) != NativeMethods.WA_INACTIVE && _owner != 0)
          NativeMethods.SendMessageW(_owner, HostingNative.WM_NCACTIVATE, 1, 0);

        // Not for the default handler, which would put the focus on the popup itself.
        return true;

      case HostingNative.WM_ACTIVATEAPP when wParam == 0:
        if (_owner != 0)
          NativeMethods.SendMessageW(_owner, HostingNative.WM_NCACTIVATE, 0, 0);
        if (this.LightDismiss)
          this.Dismiss();
        return false;

      case NativeMethods.WM_KEYDOWN when wParam == NativeMethods.VK_ESCAPE && this.LightDismiss:
        this.Dismiss();
        return true;

      default:
        return false;
    }
  }

  /// <summary>
  /// Whether a <c>WM_ACTIVATE</c> of the form <paramref name="hwnd"/> exchanges the activation with one of its own
  /// drop-downs. On the way there it remembers the window that has the focus.
  /// </summary>
  internal static bool IsActivationWithin(nint hwnd, nint wParam, nint other) {
    foreach (var popup in _hosting)
      if (popup.Handle == other && popup._owner == hwnd) {
        if ((int)(wParam & 0xFFFF) == NativeMethods.WA_INACTIVE)
          popup._returnFocus = HostingNative.GetFocus();
        return true;
      }

    return false;
  }

  /// <summary>
  /// Offers a message the loop is about to dispatch to the deepest popup that hosts controls: a press outside it
  /// dismisses it, and so does Escape in a stock control that keeps its keys to itself. Returns whether it was consumed.
  /// </summary>
  internal static bool Intercept(in NativeMethods.MSG message) {
    // While something holds the mouse (a popup or a list a hosted control opened, a button being pressed), the
    // presses and Escape are its own.
    if (_hosting.Count == 0 || _hosting[^1] is not { LightDismiss: true } deepest || NativeMethods.GetCapture() != 0)
      return false;

    switch (message.message) {
      case NativeMethods.WM_KEYDOWN when message.wParam == NativeMethods.VK_ESCAPE:
        if (NativeMethods.GetAncestor(message.hwnd, _GaRoot) != deepest.Handle || IsCanvas(message.hwnd) || OffersKeys(message.hwnd))
          return false;

        deepest.Dismiss();
        return true;

      case NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_MBUTTONDOWN
          or HostingNative.WM_NCLBUTTONDOWN or HostingNative.WM_NCRBUTTONDOWN:
        if (NativeMethods.GetAncestor(message.hwnd, _GaRoot) == deepest.Handle)
          return false;

        if (deepest.OutsidePress?.Invoke(new Point(message.pt.x, message.pt.y)) == true)
          return true;

        deepest.Dismiss();

        // As with the capture of the other popups the press ends here, but not one on a caption, which moves or closes the window.
        return message.message is not (HostingNative.WM_NCLBUTTONDOWN or HostingNative.WM_NCRBUTTONDOWN);

      default:
        return false;
    }
  }

  private static partial class HostingNative {
    internal const uint WM_ACTIVATEAPP = 0x001C;
    internal const uint WM_NCACTIVATE = 0x0086;
    internal const uint WM_NCLBUTTONDOWN = 0x00A1;
    internal const uint WM_NCRBUTTONDOWN = 0x00A4;

    [LibraryImport("user32.dll")]
    internal static partial nint GetFocus();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool IsWindow(nint hWnd);
  }
}
