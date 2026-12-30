namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Graphics.DrawImageAbort</c>: asked before an image is drawn whether to stop, <see langword="true"/> to do so.</summary>
/// <param name="callbackdata">What the caller passed along.</param>
public delegate bool DrawImageAbort(nint callbackdata);

/// <summary>GDI+'s <c>System.Drawing.Image.GetThumbnailImageAbort</c>: passed to <c>GetThumbnailImage</c>, which never calls it, as GDI+ does not.</summary>
public delegate bool GetThumbnailImageAbort();
