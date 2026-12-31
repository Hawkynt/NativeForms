using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Backends.Windows;

/// <summary>
/// The Win32 peer for a push button — a native <c>BUTTON</c> window with <c>BS_PUSHBUTTON</c>. An
/// image is attached via <c>BM_SETIMAGE</c>; while the caption is empty the button renders the bitmap
/// alone (<c>BS_BITMAP</c>, chosen from the state at handle creation). A classic (non-visual-styles)
/// BUTTON cannot render image and text together — themed common controls draw both, classic rendering
/// keeps the text — and it offers no image placement, so alignment and relation are not rendered.
/// </summary>
internal sealed partial class ButtonPeer : Win32ButtonClassPeer, IButtonPeer {
  private Win32Image? _image;

  /// <inheritdoc/>
  private protected override uint ButtonStyle {
    get {
      var style = NativeMethods.BS_PUSHBUTTON;
      if (_image is not null && _text.Length == 0)
        style |= NativeMethods.BS_BITMAP;
      if (_isDefault)
        style |= NativeMethods.BS_DEFPUSHBUTTON;

      return style;
    }
  }

  private bool _isDefault;

  /// <inheritdoc/>
  public event EventHandler? Clicked;

  /// <inheritdoc/>
  /// <remarks>
  /// Changed on the live window: the form makes a button its default when it reports the focus, which is in the
  /// middle of the press that focuses it, and a rebuilt window would lose both.
  /// </remarks>
  public void SetDefault(bool isDefault) {
    if (_isDefault == isDefault)
      return;

    _isDefault = isDefault;
    if (Handle != 0)
      NativeMethods.SendMessageW(Handle, NativeMethods.BM_SETSTYLE, (nint)(isDefault ? NativeMethods.BS_DEFPUSHBUTTON : NativeMethods.BS_PUSHBUTTON), 1);
  }

  /// <inheritdoc/>
  internal override void CreateChildHandle(nint parent, int controlId) {
    base.CreateChildHandle(parent, controlId);

    if (_image is { Handle: not 0 } image)
      NativeMethods.SendMessageW(Handle, NativeMethods.BM_SETIMAGE, NativeMethods.IMAGE_BITMAP, image.Handle);
  }

  /// <inheritdoc/>
  public void SetImage(IImage? image, ContentAlignment imageAlign, TextImageRelation relation) {
    var native = image as Win32Image;
    if (ReferenceEquals(_image, native))
      return;

    _image = native;
    this.RecreateHandle();
  }

  /// <inheritdoc/>
  private protected override void OnClicked() => Clicked?.Invoke(this, EventArgs.Empty);
}
