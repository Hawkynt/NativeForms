using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>BufferedGraphicsManager</c>: the application's <see cref="BufferedGraphicsContext"/>.
/// </summary>
/// <remarks>Every NativeForms surface is double-buffered already; imported code that buffers by hand keeps working.</remarks>
public static class BufferedGraphicsManager {
  /// <summary>The application's buffer context.</summary>
  public static BufferedGraphicsContext Current { get; } = new();
}

/// <summary>GDI+'s <c>BufferedGraphicsContext</c>: it allocates <see cref="BufferedGraphics"/> for a surface.</summary>
public sealed class BufferedGraphicsContext : IDisposable {
  /// <summary>Kept for imported code: every buffer is an off-screen bitmap of its own.</summary>
  public Size MaximumBuffer { get; set; } = new(225, 96);

  /// <summary>
  /// A buffer for <paramref name="targetRectangle"/> of <paramref name="targetGraphics"/>, as GDI+'s
  /// <c>Allocate(Graphics, Rectangle)</c>: its <see cref="BufferedGraphics.Graphics"/> draws in the target's
  /// coordinates onto an off-screen bitmap of the rectangle's size, which <see cref="BufferedGraphics.Render()"/> draws
  /// onto the target.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="targetGraphics"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The rectangle is empty.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public BufferedGraphics Allocate(Graphics targetGraphics, Rectangle targetRectangle) {
    ArgumentNullException.ThrowIfNull(targetGraphics);
    return new(targetGraphics, targetRectangle, Bitmaps.Create(targetRectangle.Width, targetRectangle.Height));
  }

  /// <summary>Does nothing: no buffer is shared between allocations.</summary>
  public void Invalidate() { }

  /// <summary>Does nothing: each <see cref="BufferedGraphics"/> releases its own bitmap.</summary>
  public void Dispose() { }
}

/// <summary>
/// GDI+'s <c>BufferedGraphics</c>: an off-screen bitmap to draw a frame on, then <see cref="Render()"/> onto the
/// surface it was allocated for. Dispose it when done; that releases the bitmap.
/// </summary>
public sealed class BufferedGraphics : IDisposable {
  private readonly Graphics _target;
  private readonly Rectangle _bounds;
  private readonly IBitmapSurface _bitmap;

  internal BufferedGraphics(Graphics target, Rectangle bounds, IBitmapSurface bitmap) {
    _target = target;
    _bounds = bounds;
    _bitmap = bitmap;
    this.Graphics = new(bitmap.Graphics);
    this.Graphics.TranslateTransform(-bounds.X, -bounds.Y);
  }

  /// <summary>The surface to draw the frame on, in the target's coordinates.</summary>
  public Graphics Graphics { get; }

  /// <summary>Draws the buffer onto the surface it was allocated for, at the allocated rectangle.</summary>
  public void Render() => this.Render(_target);

  /// <summary>Draws the buffer onto <paramref name="target"/>, at the allocated rectangle.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="target"/> is <see langword="null"/>.</exception>
  public void Render(Graphics target) {
    ArgumentNullException.ThrowIfNull(target);
    target.DrawImage(_bitmap, _bounds);
  }

  /// <summary>Releases the bitmap.</summary>
  public void Dispose() {
    this.Graphics.Dispose();
    _bitmap.Dispose();
  }
}
