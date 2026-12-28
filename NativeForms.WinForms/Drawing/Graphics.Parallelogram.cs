using System.Drawing;
using System.Numerics;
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
  public void DrawImage(IImage image, PointF[] destPoints) {
    ArgumentNullException.ThrowIfNull(image);
    ArgumentNullException.ThrowIfNull(destPoints);
    if (destPoints.Length != 3)
      throw new ArgumentException("A parallelogram is given by three points.", nameof(destPoints));

    var (origin, right, down) = (destPoints[0], destPoints[1], destPoints[2]);
    if (right.Y == origin.Y && down.X == origin.X && right.X >= origin.X && down.Y >= origin.Y) {
      this.DrawImage(image, new RectangleF(origin.X, origin.Y, right.X - origin.X, down.Y - origin.Y));
      return;
    }

    if (image.Width <= 0 || image.Height <= 0)
      return;
    var place = new Matrix3x2(
      (right.X - origin.X) / image.Width, (right.Y - origin.Y) / image.Width,
      (down.X - origin.X) / image.Height, (down.Y - origin.Y) / image.Height,
      origin.X, origin.Y);
    _surface.DrawImage(Frame(image), new Rectangle(0, 0, image.Width, image.Height),
      this.InterpolationMode == InterpolationMode.NearestNeighbor ? ImageScaling.Crisp : ImageScaling.Smooth, place * _transform.ToMatrix());
  }

  /// <inheritdoc cref="DrawImage(IImage, PointF[])"/>
  public void DrawImage(IImage image, Point[] destPoints) {
    ArgumentNullException.ThrowIfNull(destPoints);
    this.DrawImage(image, Array.ConvertAll(destPoints, static p => (PointF)p));
  }
}
