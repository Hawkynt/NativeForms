using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The Win32 peer for a promoted <see cref="GroupBox"/> (PRD §12): the toolkit's own container window
/// carrying the control's coordinate system, with a stock <c>BUTTON</c> in the <c>BS_GROUPBOX</c> style
/// behind everything else, filling it — so the frame and caption are drawn by the real control in the
/// real theme.
/// </summary>
/// <remarks>
/// Parenting the children to the stock group box directly would look simpler and be wrong twice over:
/// their bounds would shift by whatever the control reserves, and their <c>WM_COMMAND</c> notifications
/// would arrive at a stock window procedure that discards them, so a button inside a group box would go
/// dead. Hosting the frame instead of being hosted by it keeps both the layout and the routing that the
/// container already implements.
/// </remarks>
internal sealed partial class GroupBoxPeer : Win32CanvasPeer, IGroupBoxPeer {
  private nint _frame;

  /// <summary>The stock <c>BS_GROUPBOX</c> window drawn under the hosted children.</summary>
  internal nint FrameHandle => _frame;
  private Size _size;

  /// <inheritdoc/>
  public bool DrawsFrame { get; private set; } = true;

  /// <inheritdoc/>
  /// <remarks>
  /// The stock frame draws its caption in the visual style's colour, whatever it is told (#1208), and offers no custom
  /// drawing. While the application has a theme of its own, the frame window therefore stays for screen readers but
  /// paints nothing, and the control paints frame and caption on the surface under it.
  /// </remarks>
  public override bool SetTheme(ITheme? theme) {
    var draws = !IsForeign(theme);
    if (this.DrawsFrame != draws) {
      this.DrawsFrame = draws;
      if (_frame != 0) {
        if (draws)
          Win32ShadowProc.Uninstall(_frame);
        else
          Win32ShadowProc.Install(_frame);

        this.InvalidateAll();
        this.InvalidateFrame();
      }
    }

    return false;
  }

  private unsafe void InvalidateFrame() => NativeMethods.InvalidateRect(_frame, null, true);

  /// <summary>A container is not a tab stop; the frame it hosts takes no focus either.</summary>
  public GroupBoxPeer() => this.SetFocusable(false);

  /// <inheritdoc/>
  public override void SetText(string text) {
    base.SetText(text);
    if (_frame != 0)
      NativeMethods.SetWindowTextW(_frame, text);
  }

  /// <inheritdoc/>
  public override void SetBounds(Rectangle bounds) {
    base.SetBounds(bounds);
    _size = bounds.Size;
    this.SizeFrame();
  }

  /// <inheritdoc/>
  internal override void CreateChildHandle(nint parent, int controlId) {
    base.CreateChildHandle(parent, controlId);
    if (Handle == 0)
      return;

    // Created after the container but placed at the bottom of the z-order, so the children this
    // surface hosts stay on top of it.
    _frame = NativeMethods.CreateWindowExW(
        0,
        "BUTTON",
        _text,
        NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | NativeMethods.WS_CLIPSIBLINGS | NativeMethods.BS_GROUPBOX, // never over the children above it
        0,
        0,
        _size.Width,
        _size.Height,
        Handle,
        0,
        NativeMethods.GetModuleHandleW(null),
        0);

    NativeMethods.SetWindowPos(
        _frame,
        NativeMethods.HWND_BOTTOM,
        0,
        0,
        0,
        0,
        NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    if (!this.DrawsFrame)
      Win32ShadowProc.Install(_frame);
  }

  /// <inheritdoc/>
  public override void Dispose() {
    if (_frame != 0) {
      Win32ShadowProc.Forget(_frame);
      NativeMethods.DestroyWindow(_frame);
      _frame = 0;
    }

    base.Dispose();
  }

  /// <summary>Stretches the frame over the whole surface.</summary>
  private void SizeFrame() {
    if (_frame != 0 && !_size.IsEmpty)
      NativeMethods.MoveWindow(_frame, 0, 0, _size.Width, _size.Height, true);
  }
}
