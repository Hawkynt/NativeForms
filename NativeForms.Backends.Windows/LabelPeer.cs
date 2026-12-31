using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The Win32 peer for a label — a native <c>STATIC</c> text window. Alignment, border and mnemonic
/// handling are style bits fixed at window creation, so the peer buffers them and — matching the
/// buffered-then-flushed pattern — recreates the HWND in place when one changes after realization.
/// Win32 statics honor the horizontal alignment plus a coarse vertical centering
/// (<c>SS_CENTERIMAGE</c>, single-line) only. A static is either text or bitmap, never both: with an
/// image and an empty caption (judged at handle creation) the peer builds an <c>SS_BITMAP</c> static
/// and attaches the bitmap via <c>STM_SETIMAGE</c>; a captioned label keeps its text and does not
/// render the image. The image alignment has no <c>SS_BITMAP</c> mapping and is not rendered.
/// </summary>
internal sealed partial class LabelPeer : Win32ChildPeer, ILabelPeer {
  /// <inheritdoc/>
  internal override bool ShowsParentBackground => true;

  private ContentAlignment _textAlign;
  private BorderStyle _borderStyle;
  private bool _useMnemonic = true;
  private bool _wrap;
  private bool _autoEllipsis;
  private Win32Image? _image;

  /// <summary>Whether the static renders the bitmap instead of text.</summary>
  private bool IsImageOnly => _image is not null && _text.Length == 0;

  /// <inheritdoc/>
  protected override string WindowClass => "STATIC";

  /// <inheritdoc/>
  protected override uint ExtraStyle {
    get {
      if (this.IsImageOnly)
        return NativeMethods.SS_BITMAP | (_borderStyle != BorderStyle.None ? NativeMethods.WS_BORDER : 0);

      var style = _textAlign switch {
        ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter
            => NativeMethods.SS_CENTER,
        ContentAlignment.TopRight or ContentAlignment.MiddleRight or ContentAlignment.BottomRight
            => NativeMethods.SS_RIGHT,
        _ => NativeMethods.SS_LEFT,
      };

      if (!_wrap && _textAlign is ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight)
        style |= NativeMethods.SS_CENTERIMAGE;

      if (_borderStyle != BorderStyle.None)
        style |= NativeMethods.WS_BORDER;

      if (!_useMnemonic)
        style |= NativeMethods.SS_NOPREFIX;

      if (_autoEllipsis)
        style |= NativeMethods.SS_ENDELLIPSIS;

      return style;
    }
  }

  /// <inheritdoc/>
  internal override void CreateChildHandle(nint parent, int controlId) {
    base.CreateChildHandle(parent, controlId);

    if (this.IsImageOnly && _image is { Handle: not 0 } image)
      NativeMethods.SendMessageW(Handle, NativeMethods.STM_SETIMAGE, NativeMethods.IMAGE_BITMAP, image.Handle);
  }

  /// <inheritdoc/>
  public void SetWordWrap(bool wrap) {
    var before = this.ExtraStyle;
    _wrap = wrap;
    if (before != this.ExtraStyle)
      this.RecreateHandle();
  }

  /// <inheritdoc/>
  public void SetTextAlign(ContentAlignment alignment) {
    if (_textAlign == alignment)
      return;

    _textAlign = alignment;
    this.RecreateHandle();
  }

  /// <inheritdoc/>
  public void SetBorderStyle(BorderStyle borderStyle) {
    if (_borderStyle == borderStyle)
      return;

    _borderStyle = borderStyle;
    this.RecreateHandle();
  }

  /// <inheritdoc/>
  public void SetUseMnemonic(bool useMnemonic) {
    if (_useMnemonic == useMnemonic)
      return;

    _useMnemonic = useMnemonic;
    this.RecreateHandle();
  }

  /// <inheritdoc/>
  public void SetAutoEllipsis(bool autoEllipsis) {
    if (_autoEllipsis == autoEllipsis)
      return;

    _autoEllipsis = autoEllipsis;
    this.RecreateHandle();
  }

  /// <inheritdoc/>
  public void SetImage(IImage? image, ContentAlignment imageAlign) {
    var native = image as Win32Image;
    if (ReferenceEquals(_image, native))
      return;

    _image = native;
    this.RecreateHandle();
  }
}
