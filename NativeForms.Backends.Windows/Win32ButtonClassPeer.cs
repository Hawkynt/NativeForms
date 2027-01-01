using Hawkynt.NativeForms.Backends;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// Base for the peers built on the stock <c>BUTTON</c> class that take the keyboard: push button, check box and
/// radio button. Holds what the class does the same way for all three: reporting the focus and the second press of a
/// fast double click.
/// </summary>
/// <remarks>
/// A <c>BUTTON</c> sends <c>BN_SETFOCUS</c> and <c>BN_KILLFOCUS</c> only with the style <c>BS_NOTIFY</c>; without it
/// the toolkit never hears that the button has the focus (#1048).
/// </remarks>
internal abstract partial class Win32ButtonClassPeer : Win32ChildPeer, ISpaceClickPeer {
  /// <inheritdoc/>
  protected sealed override string WindowClass => "BUTTON";

  /// <inheritdoc/>
  protected sealed override uint ExtraStyle => NativeMethods.BS_NOTIFY | NativeMethods.WS_TABSTOP | this.ButtonStyle;

  /// <summary>The <c>BS_*</c> type of the button and what the peer adds to it.</summary>
  private protected abstract uint ButtonStyle { get; }

  /// <summary>The button was clicked (<c>BN_CLICKED</c>).</summary>
  private protected abstract void OnClicked();

  /// <inheritdoc/>
  internal sealed override void OnCommand(int notifyCode) {
    switch (notifyCode) {
      case NativeMethods.BN_CLICKED:
        this.OnClicked();
        break;

      case NativeMethods.BN_SETFOCUS when !this.IsRebuilding:
        this.RaiseGotFocus();
        break;

      case NativeMethods.BN_KILLFOCUS when !this.IsRebuilding:
        this.RaiseLostFocus();
        break;
    }
  }

  /// <inheritdoc/>
  /// <remarks>
  /// With <c>BS_NOTIFY</c>, and in a radio button always, the class answers the second press of a fast double click
  /// with <c>BN_DBLCLK</c> and then ignores its release, so every other fast click would be lost. Windows Forms'
  /// buttons click on each release, so the press goes to the class as the ordinary one it is.
  /// </remarks>
  private protected override nint PassToStock(nint hwnd, uint msg, nint wParam, nint lParam)
      => base.PassToStock(hwnd, msg == NativeMethods.WM_LBUTTONDBLCLK ? NativeMethods.WM_LBUTTONDOWN : msg, wParam, lParam);

  /// <inheritdoc/>
  /// <remarks>
  /// A <c>BUTTON</c> holds the mouse from the press of Space to its release and clicks then. A release it does not get
  /// would leave it pressed, so the press is taken back: losing the mouse ends it without a click.
  /// </remarks>
  private protected override bool OnKeyUpMessage(nint virtualKey) {
    _released = false;
    var taken = base.OnKeyUpMessage(virtualKey);
    if (_released) {
      _released = false;
      return true; // the class has had it, between the form's preview and KeyUp
    }

    if (!taken)
      return false;

    if ((Keys)(int)virtualKey == Keys.Space && Handle != 0) {
      if (NativeMethods.GetCapture() == Handle)
        NativeMethods.ReleaseCapture();
      NativeMethods.SendMessageW(Handle, NativeMethods.BM_SETSTATE, 0, 0);
    }

    return true;
  }

  /// <summary>Whether the class was given the release that is being handled.</summary>
  private bool _released;

  /// <inheritdoc/>
  void ISpaceClickPeer.ClickOnSpaceRelease() {
    if (Handle != 0)
      this.PassToStock(Handle, NativeMethods.WM_KEYUP, (nint)(int)Keys.Space, _SpaceUp);
    _released = true;
  }

  /// <summary>The <c>lParam</c> of a released Space: one repeat, its scan code, previously down, going up.</summary>
  private const nint _SpaceUp = unchecked((nint)(int)0xC0390001);
}
