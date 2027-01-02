using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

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

  /// <summary>Whether the toolkit draws the face, because the application has a theme the visual style does not know.</summary>
  private bool _paintsFace;

  private Win32Graphics? _faceGraphics;
  private PaintEventArgs? _faceArgs;

  /// <inheritdoc/>
  /// <remarks>
  /// A button of ComCtl32 version 6 draws its text in the visual style's colour, whatever <c>WM_CTLCOLOR*</c> answers
  /// (#1208). It offers every drawing with <c>NM_CUSTOMDRAW</c> first, which is where the toolkit's painter steps in. A
  /// classic button sends no such offer and takes the colours.
  /// </remarks>
  public override unsafe bool SetTheme(ITheme? theme) {
    var paints = IsForeign(theme);
    if (_paintsFace != paints) {
      _paintsFace = paints;
      if (Handle != 0)
        NativeMethods.InvalidateRect(Handle, null, true);
    }

    return false;
  }

  /// <inheritdoc/>
  internal sealed override unsafe nint OnNotifyWithResult(int code, nint lParam) {
    if (code != NativeMethods.NM_CUSTOMDRAW || !_paintsFace || this.Owner is not ButtonBase owner)
      return base.OnNotifyWithResult(code, lParam);

    var draw = (NativeMethods.NMCUSTOMDRAW*)lParam;
    if (draw->dwDrawStage != NativeMethods.CDDS_PREPAINT || draw->hdc == 0)
      return NativeMethods.CDRF_DODEFAULT;

    this.PaintFace(owner, draw->hdc, draw->uItemState);
    return NativeMethods.CDRF_SKIPDEFAULT;
  }

  private void PaintFace(ButtonBase owner, nint hdc, uint state) {
    NativeMethods.GetClientRect(Handle, out var client);
    var bounds = Rectangle.FromLTRB(client.left, client.top, client.right, client.bottom);
    var saved = NativeMethods.SaveDC(hdc);
    try {
      // The parent's answer is the background: the widget's colour, or the parent's own pixels behind it.
      var brush = NativeMethods.SendMessageW(_parent, NativeMethods.WM_CTLCOLORSTATIC, hdc, Handle);
      if (brush != 0)
        NativeMethods.FillRect(hdc, in client, brush);

      var graphics = _faceGraphics ??= new(hdc);
      graphics.Bind(hdc);
      var args = _faceArgs ??= new(graphics, bounds);
      args.Reset(graphics, bounds);
      var focused = (state & NativeMethods.CDIS_FOCUS) != 0
          && (NativeMethods.SendMessageW(Handle, NativeMethods.WM_QUERYUISTATE, 0, 0) & NativeMethods.UISF_HIDEFOCUS) == 0;
      owner.PaintWidgetFace(args, (state & NativeMethods.CDIS_HOT) != 0, (state & NativeMethods.CDIS_SELECTED) != 0, focused);
    } finally {
      NativeMethods.RestoreDC(hdc, saved);
    }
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
