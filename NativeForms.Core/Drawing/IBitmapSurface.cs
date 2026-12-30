namespace Hawkynt.NativeForms.Drawing;

/// <summary>
/// An off-screen bitmap with an <see cref="IGraphics"/> over it — a chart rendered for export, a
/// thumbnail, a picture composed once and drawn many times. Created by
/// <c>IPlatformBackend.CreateBitmapSurface</c>; it is an <see cref="IImage"/>, so any
/// <see cref="IGraphics.DrawImage(IImage, System.Drawing.Rectangle)"/> of the same backend draws what was painted on it so far.
/// </summary>
/// <remarks>
/// <para>
/// A surface is always opaque. It starts filled with the background colour it was created with, every
/// pixel stays fully opaque whatever is drawn on it, and <see cref="CopyPixels"/> reads every alpha
/// back as 255. That is the one behaviour all three platforms can promise: GDI writes alpha 0 into
/// whatever it touches on a DIB section, and sub-pixel (ClearType) text has no colour to blend with
/// over a transparent pixel. Draw a translucent picture onto a surface and it is composited over the
/// background, as it would be on screen.
/// </para>
/// <para>
/// Text is drawn with the same engine and at the same scale as on screen — GDI on Win32, Pango on GTK,
/// CoreText on Cocoa — so it measures as <see cref="IGraphics.MeasureText"/> says.
/// </para>
/// <para>
/// A surface has no greyed sibling (<see cref="IImage.DisabledImage"/> is <see langword="null"/>), since
/// its pixels change whenever it is drawn on. Dispose it when done: it holds a native bitmap and its
/// drawing context, and <see cref="Graphics"/> must not be used afterwards.
/// </para>
/// </remarks>
public interface IBitmapSurface : IImage {
  /// <summary>
  /// The drawing surface over the bitmap, in pixels from its top-left corner. The same instance for
  /// the surface's whole life; <see cref="IGraphics.PushClip(System.Drawing.Rectangle)"/> and <see cref="IGraphics.PopClip"/>
  /// must be balanced as in a paint handler.
  /// </summary>
  /// <exception cref="ObjectDisposedException">The surface was disposed.</exception>
  IGraphics Graphics { get; }

  /// <summary>
  /// Copies the bitmap into <paramref name="argb"/> as row-major 0xAARRGGBB pixels (alpha always 255)
  /// — the layout <c>IPlatformBackend.CreateImage</c> takes and a PNG encoder wants.
  /// </summary>
  /// <param name="argb">The destination; at least <see cref="IImage.Width"/> × <see cref="IImage.Height"/> long.</param>
  /// <exception cref="ArgumentException"><paramref name="argb"/> is too short.</exception>
  /// <exception cref="ObjectDisposedException">The surface was disposed.</exception>
  void CopyPixels(Span<int> argb);

#if SUPPORTS_DEFAULT_INTERFACE_METHODS
  /// <inheritdoc/>
  bool IImage.TryCopyPixels(Span<int> argb) {
    if (argb.Length < this.Width * this.Height)
      return false;

    this.CopyPixels(argb);
    return true;
  }
#endif
}
