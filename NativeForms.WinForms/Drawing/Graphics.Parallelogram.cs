using System.Drawing;
using System.Numerics;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

public sealed partial class Graphics {
  /// <summary>
  /// Draws the image into the parallelogram of three points, as GDI+ does: where its top left, top right and bottom
  /// left corners go. The points of a rotated rectangle rotate the image, others mirror or shear it.
  /// </summary>
  /// <param name="image">The image.</param>
  /// <param name="destPoints">The three corners.</param>
  /// <exception cref="ArgumentException"><paramref name="destPoints"/> are not three points.</exception>
  /// <exception cref="NotImplementedException"><paramref name="destPoints"/> are four points, which GDI+ does not draw either.</exception>
  public void DrawImage(IImage image, PointF[] destPoints) {
    ArgumentNullException.ThrowIfNull(image);
    this.DrawImage(image, destPoints, new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel);
  }

  /// <inheritdoc cref="DrawImage(IImage, PointF[])"/>
  public void DrawImage(IImage image, Point[] destPoints) => this.DrawImage(image, Floats(destPoints));

  /// <summary>
  /// Draws the part <paramref name="srcRect"/> of the image into the parallelogram of three points: where the part's top
  /// left, top right and bottom left corners go, recoloured by <paramref name="imageAttr"/>.
  /// </summary>
  /// <param name="image">The image.</param>
  /// <param name="destPoints">The three corners.</param>
  /// <param name="srcRect">The part; what of it lies outside the image is not drawn.</param>
  /// <param name="srcUnit">Its unit, at 96 dots per inch.</param>
  /// <param name="imageAttr">The colour changes, or <see langword="null"/>.</param>
  /// <param name="callback">Asked once, before anything is drawn, whether to stop.</param>
  /// <param name="callbackData">Passed to <paramref name="callback"/>.</param>
  /// <exception cref="ArgumentException"><paramref name="destPoints"/> are not three points, or <paramref name="srcUnit"/> is no length.</exception>
  /// <exception cref="NotImplementedException"><paramref name="destPoints"/> are four points, which GDI+ does not draw either.</exception>
  /// <exception cref="ExternalException"><paramref name="callback"/> stopped it, as in GDI+.</exception>
  public void DrawImage(IImage image, PointF[] destPoints, RectangleF srcRect, GraphicsUnit srcUnit, ImageAttributes? imageAttr = null, DrawImageAbort? callback = null, int callbackData = 0) {
    ArgumentNullException.ThrowIfNull(image);
    ArgumentNullException.ThrowIfNull(destPoints);
    if (destPoints.Length == 4)
      throw new NotImplementedException("Not implemented.");
    if (destPoints.Length != 3)
      throw new ArgumentException("A parallelogram is given by three points.", nameof(destPoints));

    var source = Pixels(srcRect, srcUnit);
    Ask(callback, callbackData);
    if (source.Width <= 0 || source.Height <= 0 || image.Width <= 0 || image.Height <= 0)
      return;

    image = imageAttr?.Apply(image) ?? image;
    var (origin, right, down) = (destPoints[0], destPoints[1], destPoints[2]);
    var whole = source == new RectangleF(0, 0, image.Width, image.Height);
    if (right.Y == origin.Y && down.X == origin.X && right.X >= origin.X && down.Y >= origin.Y) {
      var box = new RectangleF(origin.X, origin.Y, right.X - origin.X, down.Y - origin.Y);
      if (whole)
        this.DrawImage(image, box);
      else
        this.DrawImage(image, box, source, GraphicsUnit.Pixel);
      return;
    }

    var (ax, ay, bx, by) = ((right.X - origin.X) / source.Width, (right.Y - origin.Y) / source.Width, (down.X - origin.X) / source.Height, (down.Y - origin.Y) / source.Height);
    var place = new Matrix3x2(ax, ay, bx, by, origin.X - (source.X * ax) - (source.Y * bx), origin.Y - (source.X * ay) - (source.Y * by));
    if (!whole) {
      ReadOnlySpan<PointF> corners = [origin, right, new(right.X + down.X - origin.X, right.Y + down.Y - origin.Y), down];
      ReadOnlySpan<int> length = [4];
      _surface.PushClip(this.DevicePoints(corners), length, Hawkynt.NativeForms.Drawing.FillMode.Alternate);
    }

    _surface.DrawImage(Frame(image), new Rectangle(0, 0, image.Width, image.Height),
      this.InterpolationMode == InterpolationMode.NearestNeighbor ? ImageScaling.Crisp : ImageScaling.Smooth, place * _transform.ToMatrix());
    if (!whole)
      _surface.PopClip();
  }

  /// <inheritdoc cref="DrawImage(IImage, PointF[], RectangleF, GraphicsUnit, ImageAttributes?, DrawImageAbort?, int)"/>
  public void DrawImage(IImage image, Point[] destPoints, Rectangle srcRect, GraphicsUnit srcUnit, ImageAttributes? imageAttr = null, DrawImageAbort? callback = null, int callbackData = 0)
    => this.DrawImage(image, Floats(destPoints), (RectangleF)srcRect, srcUnit, imageAttr, callback, callbackData);

  /// <summary>Draws the part <paramref name="srcRect"/> of the image at its own size in pixels with its top left at the point.</summary>
  /// <exception cref="ArgumentException"><paramref name="srcUnit"/> is no length.</exception>
  public void DrawImage(IImage image, float x, float y, RectangleF srcRect, GraphicsUnit srcUnit) {
    var source = Pixels(srcRect, srcUnit);
    this.DrawImage(image, new RectangleF(x, y, source.Width, source.Height), source, GraphicsUnit.Pixel);
  }

  /// <inheritdoc cref="DrawImage(IImage, float, float, RectangleF, GraphicsUnit)"/>
  public void DrawImage(IImage image, int x, int y, Rectangle srcRect, GraphicsUnit srcUnit) => this.DrawImage(image, x, y, (RectangleF)srcRect, srcUnit);

  /// <summary>Draws part of the image scaled into the destination, recoloured by <paramref name="imageAttr"/>, unless <paramref name="callback"/> stops it.</summary>
  /// <exception cref="ExternalException"><paramref name="callback"/> stopped it, as in GDI+.</exception>
  public void DrawImage(IImage image, Rectangle destRect, int srcX, int srcY, int srcWidth, int srcHeight, GraphicsUnit srcUnit, ImageAttributes? imageAttr, DrawImageAbort? callback, nint callbackData = 0)
    => this.DrawImage(image, destRect, (float)srcX, srcY, srcWidth, srcHeight, srcUnit, imageAttr, callback, callbackData);

  /// <summary>Draws part of the image scaled into the destination, recoloured by <paramref name="imageAttrs"/>, unless <paramref name="callback"/> stops it.</summary>
  /// <exception cref="ExternalException"><paramref name="callback"/> stopped it, as in GDI+.</exception>
  public void DrawImage(IImage image, Rectangle destRect, float srcX, float srcY, float srcWidth, float srcHeight, GraphicsUnit srcUnit, ImageAttributes? imageAttrs, DrawImageAbort? callback, nint callbackData = 0) {
    ArgumentNullException.ThrowIfNull(image);
    Ask(callback, callbackData);
    this.DrawImage(image, destRect, srcX, srcY, srcWidth, srcHeight, srcUnit, imageAttrs);
  }

  /// <summary>
  /// Draws the part <paramref name="srcRect"/> of the image where it lies in the image, moved by
  /// <paramref name="transform"/>, after <paramref name="effect"/> ran over it. The image itself stays as it is.
  /// </summary>
  /// <remarks>As in GDI+ an effect that looks at a pixel's neighbours sees one pixel around the part and nothing beyond.</remarks>
  /// <param name="image">The image.</param>
  /// <param name="effect">The effect; <see langword="null"/> for none.</param>
  /// <param name="srcRect">The part; an empty one is the whole image.</param>
  /// <param name="transform">Where it goes in the world; <see langword="null"/> leaves it.</param>
  /// <param name="srcUnit">The unit of <paramref name="srcRect"/>, at 96 dots per inch.</param>
  /// <param name="imageAttr">The colour changes, or <see langword="null"/>.</param>
  /// <exception cref="ArgumentException"><paramref name="srcUnit"/> is no length.</exception>
  /// <exception cref="ObjectDisposedException"><paramref name="effect"/> was disposed.</exception>
  /// <exception cref="PlatformNotSupportedException">No backend is registered.</exception>
  public void DrawImage(IImage image, Effect? effect, RectangleF srcRect = default, Matrix? transform = null, GraphicsUnit srcUnit = GraphicsUnit.Pixel, ImageAttributes? imageAttr = null) {
    ArgumentNullException.ThrowIfNull(image);
    var bounds = new RectangleF(0, 0, image.Width, image.Height);
    var source = Pixels(srcRect, srcUnit);
    source = source.IsEmpty ? bounds : RectangleF.Intersect(source, bounds);
    if (source.Width <= 0 || source.Height <= 0)
      return;

    var destination = source;
    if (effect is not null) {
      // The part and a pixel around it.
      var area = Rectangle.FromLTRB((int)MathF.Floor(source.Left), (int)MathF.Floor(source.Top), (int)MathF.Ceiling(source.Right), (int)MathF.Ceiling(source.Bottom));
      area.Inflate(1, 1);
      area.Intersect(Rectangle.Round(bounds));
      image = ImageEffectsCompat.Changed(image, effect, area);
      source.Offset(-area.X, -area.Y);
    }

    image = imageAttr?.Apply(image) ?? image;
    var world = _world;
    if (transform is not null)
      this.World = transform.Value.Then(world);
    try {
      this.DrawImage(image, destination, source, GraphicsUnit.Pixel);
    } finally {
      this.World = world;
    }
  }

  /// <summary>Draws the image at its own size with its top left at the point; the width and height are ignored, as in GDI+.</summary>
  public void DrawImageUnscaled(IImage image, int x, int y, int width, int height) => this.DrawImage(image, x, y);

  /// <exception cref="ExternalException">The callback says to stop.</exception>
  private static void Ask(DrawImageAbort? callback, nint data) {
    if (callback is not null && callback(data))
      throw new ExternalException("Function was ended.");
  }

  private static PointF[] Floats(Point[] points) {
    ArgumentNullException.ThrowIfNull(points);
    return Array.ConvertAll(points, static p => (PointF)p);
  }
}
