using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// GDI+'s <c>System.Drawing.Drawing2D.Matrix</c>: a 3×2 affine transform, applied to row vectors as GDI+ does,
/// so <see cref="MatrixOrder.Prepend"/> (the default) applies a new operation before the existing ones.
/// </summary>
public sealed class Matrix : IDisposable, ICloneable {
  /// <summary>The identity.</summary>
  public Matrix() => this.Value = Affine.Identity;

  /// <summary>A matrix of the six elements.</summary>
  public Matrix(float m11, float m12, float m21, float m22, float dx, float dy) => this.Value = new(m11, m12, m21, m22, dx, dy);

  internal Matrix(Affine value) => this.Value = value;

  internal Affine Value { get; private set; }

  /// <summary>The six elements: m11, m12, m21, m22, dx, dy.</summary>
  public float[] Elements => [this.Value.M11, this.Value.M12, this.Value.M21, this.Value.M22, this.Value.Dx, this.Value.Dy];

  /// <summary>The x translation.</summary>
  public float OffsetX => this.Value.Dx;

  /// <summary>The y translation.</summary>
  public float OffsetY => this.Value.Dy;

  /// <summary>Whether it is the identity.</summary>
  public bool IsIdentity => this.Value.IsIdentity;

  /// <summary>Whether it has an inverse.</summary>
  public bool IsInvertible => this.Value.Inverse() is not null;

  /// <summary>Resets it to the identity.</summary>
  public void Reset() => this.Value = Affine.Identity;

  /// <summary>Adds a translation.</summary>
  public void Translate(float offsetX, float offsetY, MatrixOrder order = MatrixOrder.Prepend) => this.Value = this.Value.Combine(Affine.Translation(offsetX, offsetY), order);

  /// <summary>Adds a scale.</summary>
  public void Scale(float scaleX, float scaleY, MatrixOrder order = MatrixOrder.Prepend) => this.Value = this.Value.Combine(Affine.Scaling(scaleX, scaleY), order);

  /// <summary>Adds a clockwise rotation about the origin.</summary>
  public void Rotate(float angle, MatrixOrder order = MatrixOrder.Prepend) => this.Value = this.Value.Combine(Affine.Rotation(angle), order);

  /// <summary>Adds a clockwise rotation about <paramref name="point"/>.</summary>
  public void RotateAt(float angle, PointF point, MatrixOrder order = MatrixOrder.Prepend) {
    var about = Affine.Translation(-point.X, -point.Y).Then(Affine.Rotation(angle)).Then(Affine.Translation(point.X, point.Y));
    this.Value = this.Value.Combine(about, order);
  }

  /// <summary>Adds a shear.</summary>
  public void Shear(float shearX, float shearY, MatrixOrder order = MatrixOrder.Prepend) => this.Value = this.Value.Combine(Affine.Shearing(shearX, shearY), order);

  /// <summary>Combines it with <paramref name="matrix"/>.</summary>
  public void Multiply(Matrix matrix, MatrixOrder order = MatrixOrder.Prepend) {
    ArgumentNullException.ThrowIfNull(matrix);
    this.Value = this.Value.Combine(matrix.Value, order);
  }

  /// <summary>Inverts it.</summary>
  /// <exception cref="ArgumentException">It has no inverse.</exception>
  public void Invert() => this.Value = this.Value.Inverse() ?? throw new ArgumentException("The matrix is not invertible.");

  /// <summary>Transforms the points in place.</summary>
  public void TransformPoints(PointF[] pts) {
    ArgumentNullException.ThrowIfNull(pts);
    for (var i = 0; i < pts.Length; ++i)
      pts[i] = this.Value.Apply(pts[i].X, pts[i].Y);
  }

  /// <summary>Transforms the points in place, rounded to whole pixels.</summary>
  public void TransformPoints(Point[] pts) {
    ArgumentNullException.ThrowIfNull(pts);
    for (var i = 0; i < pts.Length; ++i)
      pts[i] = Point.Round(this.Value.Apply(pts[i].X, pts[i].Y));
  }

  /// <summary>Transforms the vectors in place, without the translation.</summary>
  public void TransformVectors(PointF[] pts) {
    ArgumentNullException.ThrowIfNull(pts);
    for (var i = 0; i < pts.Length; ++i)
      pts[i] = this.Value.ApplyVector(pts[i].X, pts[i].Y);
  }

  /// <inheritdoc/>
  public object Clone() => new Matrix(this.Value);

  /// <summary>Does nothing: the matrix holds no native resource.</summary>
  public void Dispose() => GC.SuppressFinalize(this);
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.GraphicsState</c>: what <see cref="Graphics.Save"/> saved, for <see cref="Graphics.Restore"/>.</summary>
public sealed class GraphicsState {
  internal GraphicsState(Graphics.State state) => this.Saved = state;

  internal Graphics.State Saved { get; }
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.GraphicsContainer</c>: what <see cref="Graphics.BeginContainer()"/> saved, for <see cref="Graphics.EndContainer"/>.</summary>
public sealed class GraphicsContainer {
  internal GraphicsContainer(Graphics.State state) => this.Saved = state;

  internal Graphics.State Saved { get; }
}

/// <summary>
/// GDI+'s <c>System.Drawing.Region</c>, kept as a rectangle: clipping to it clips to its bounds. A region made
/// from a path, or the union of two that do not make a rectangle, is clipped to the box around it.
/// </summary>
public sealed class Region : IDisposable, ICloneable {
  private bool _infinite;
  private RectangleF _bounds;

  /// <summary>An infinite region.</summary>
  public Region() => _infinite = true;

  /// <summary>The rectangle.</summary>
  public Region(RectangleF rect) => _bounds = rect;

  /// <summary>The rectangle.</summary>
  public Region(Rectangle rect) => _bounds = rect;

  /// <summary>The box around the path.</summary>
  public Region(GraphicsPath path) {
    ArgumentNullException.ThrowIfNull(path);
    _bounds = path.GetBounds();
  }

  internal bool Infinite => _infinite;

  internal RectangleF Box => _bounds;

  /// <summary>Makes it infinite.</summary>
  public void MakeInfinite() => (_infinite, _bounds) = (true, RectangleF.Empty);

  /// <summary>Makes it empty.</summary>
  public void MakeEmpty() => (_infinite, _bounds) = (false, RectangleF.Empty);

  /// <summary>Keeps only the part inside <paramref name="rect"/>.</summary>
  public void Intersect(RectangleF rect) {
    _bounds = _infinite ? rect : RectangleF.Intersect(_bounds, rect);
    _infinite = false;
  }

  /// <summary>Keeps only the part inside <paramref name="rect"/>.</summary>
  public void Intersect(Rectangle rect) => this.Intersect((RectangleF)rect);

  /// <summary>Keeps only the part inside the box around <paramref name="path"/>.</summary>
  public void Intersect(GraphicsPath path) {
    ArgumentNullException.ThrowIfNull(path);
    this.Intersect(path.GetBounds());
  }

  /// <summary>Keeps only the part inside <paramref name="region"/>.</summary>
  public void Intersect(Region region) {
    ArgumentNullException.ThrowIfNull(region);
    if (!region._infinite)
      this.Intersect(region._bounds);
  }

  /// <summary>Adds <paramref name="rect"/>; the result is the box around both.</summary>
  public void Union(RectangleF rect) {
    if (!_infinite)
      _bounds = _bounds.IsEmpty ? rect : RectangleF.Union(_bounds, rect);
  }

  /// <summary>Adds <paramref name="rect"/>; the result is the box around both.</summary>
  public void Union(Rectangle rect) => this.Union((RectangleF)rect);

  /// <summary>Adds <paramref name="region"/>; the result is the box around both.</summary>
  public void Union(Region region) {
    ArgumentNullException.ThrowIfNull(region);
    if (region._infinite)
      this.MakeInfinite();
    else
      this.Union(region._bounds);
  }

  /// <summary>Moves it.</summary>
  public void Translate(float dx, float dy) {
    if (!_infinite)
      _bounds.Offset(dx, dy);
  }

  /// <summary>Moves it.</summary>
  public void Translate(int dx, int dy) => this.Translate((float)dx, dy);

  /// <summary>Its bounds; an infinite region reports GDI+'s huge square.</summary>
  public RectangleF GetBounds(Graphics g) => _infinite ? new(-4194304, -4194304, 8388608, 8388608) : _bounds;

  /// <summary>Whether it is empty.</summary>
  public bool IsEmpty(Graphics g) => !_infinite && (_bounds.Width <= 0 || _bounds.Height <= 0);

  /// <summary>Whether it is infinite.</summary>
  public bool IsInfinite(Graphics g) => _infinite;

  /// <summary>Whether the point is inside.</summary>
  public bool IsVisible(PointF point) => _infinite || _bounds.Contains(point);

  /// <summary>Whether the point is inside.</summary>
  public bool IsVisible(Point point) => this.IsVisible((PointF)point);

  /// <summary>Whether the point is inside.</summary>
  public bool IsVisible(float x, float y) => this.IsVisible(new PointF(x, y));

  /// <summary>Whether any part of the rectangle is inside.</summary>
  public bool IsVisible(RectangleF rect) => _infinite || _bounds.IntersectsWith(rect);

  /// <summary>Whether any part of the rectangle is inside.</summary>
  public bool IsVisible(Rectangle rect) => this.IsVisible((RectangleF)rect);

  /// <inheritdoc/>
  public object Clone() => this.Copy();

  internal Region Copy() => new() { _infinite = _infinite, _bounds = _bounds };

  /// <summary>Does nothing: the region holds no native resource.</summary>
  public void Dispose() => GC.SuppressFinalize(this);
}
