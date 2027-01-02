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

  /// <summary>A matrix of the elements of <paramref name="matrix"/>, as GDI+'s <c>Matrix(Matrix3x2)</c>.</summary>
  public Matrix(System.Numerics.Matrix3x2 matrix) => this.Value = new(matrix.M11, matrix.M12, matrix.M21, matrix.M22, matrix.M31, matrix.M32);

  /// <summary>
  /// The matrix that maps <paramref name="rect"/> onto the parallelogram of <paramref name="plgpts"/>, as GDI+'s
  /// <c>Matrix(Rectangle, Point[])</c>: its top-left corner to the first point, its top-right to the second and its
  /// bottom-left to the third.
  /// </summary>
  /// <exception cref="ArgumentNullException"><paramref name="plgpts"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">There are not three points, or the rectangle is empty.</exception>
  public Matrix(Rectangle rect, params Point[] plgpts) : this((RectangleF)rect, Floats(plgpts)) { }

  /// <summary>The matrix that maps <paramref name="rect"/> onto the parallelogram of <paramref name="plgpts"/>; see <see cref="Matrix(Rectangle, Point[])"/>.</summary>
  /// <exception cref="ArgumentNullException"><paramref name="plgpts"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">There are not three points, or the rectangle is empty.</exception>
  public Matrix(RectangleF rect, params PointF[] plgpts) {
    ArgumentNullException.ThrowIfNull(plgpts);
    if (plgpts.Length != 3)
      throw new ArgumentException("A parallelogram takes three points.", nameof(plgpts));
    if (rect.Width == 0 || rect.Height == 0)
      throw new ArgumentException("The rectangle is empty.", nameof(rect));

    var (p0, p1, p2) = (plgpts[0], plgpts[1], plgpts[2]);
    var m11 = (p1.X - p0.X) / rect.Width;
    var m12 = (p1.Y - p0.Y) / rect.Width;
    var m21 = (p2.X - p0.X) / rect.Height;
    var m22 = (p2.Y - p0.Y) / rect.Height;
    this.Value = new(m11, m12, m21, m22, p0.X - (rect.X * m11) - (rect.Y * m21), p0.Y - (rect.X * m12) - (rect.Y * m22));
  }

  internal Matrix(Affine value) => this.Value = value;

  private static PointF[] Floats(Point[] points) {
    ArgumentNullException.ThrowIfNull(points);
    return Array.ConvertAll(points, p => (PointF)p);
  }

  internal Affine Value { get; private set; }

  /// <summary>The six elements: m11, m12, m21, m22, dx, dy.</summary>
  public float[] Elements => [this.Value.M11, this.Value.M12, this.Value.M21, this.Value.M22, this.Value.Dx, this.Value.Dy];

  /// <summary>The elements as a <see cref="System.Numerics.Matrix3x2"/>, as GDI+'s <c>MatrixElements</c>.</summary>
  public System.Numerics.Matrix3x2 MatrixElements {
    get => new(this.Value.M11, this.Value.M12, this.Value.M21, this.Value.M22, this.Value.Dx, this.Value.Dy);
    set => this.Value = new(value.M11, value.M12, value.M21, value.M22, value.M31, value.M32);
  }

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
  public void TransformPoints(params PointF[] pts) {
    ArgumentNullException.ThrowIfNull(pts);
    this.TransformPoints((ReadOnlySpan<PointF>)pts);
  }

  /// <summary>Transforms the points in place: those the span looks at, as GDI+'s overload changes them.</summary>
  public void TransformPoints(params ReadOnlySpan<PointF> pts) {
    for (var i = 0; i < pts.Length; ++i) {
      ref var p = ref Graphics.Writable(in pts[i]);
      p = this.Value.Apply(p.X, p.Y);
    }
  }

  /// <summary>Transforms the points in place, rounded to whole pixels.</summary>
  public void TransformPoints(params Point[] pts) {
    ArgumentNullException.ThrowIfNull(pts);
    this.TransformPoints((ReadOnlySpan<Point>)pts);
  }

  /// <summary>Transforms the points in place, rounded to whole pixels: those the span looks at, as GDI+'s overload changes them.</summary>
  public void TransformPoints(params ReadOnlySpan<Point> pts) {
    for (var i = 0; i < pts.Length; ++i) {
      ref var p = ref Graphics.Writable(in pts[i]);
      p = Point.Round(this.Value.Apply(p.X, p.Y));
    }
  }

  /// <summary>Transforms the vectors in place, without the translation.</summary>
  public void TransformVectors(params PointF[] pts) {
    ArgumentNullException.ThrowIfNull(pts);
    this.TransformVectors((ReadOnlySpan<PointF>)pts);
  }

  /// <summary>Transforms the vectors in place, without the translation: those the span looks at, as GDI+'s overload changes them.</summary>
  public void TransformVectors(params ReadOnlySpan<PointF> pts) {
    for (var i = 0; i < pts.Length; ++i) {
      ref var p = ref Graphics.Writable(in pts[i]);
      p = this.Value.ApplyVector(p.X, p.Y);
    }
  }

  /// <summary>Transforms the vectors in place, without the translation, rounded to whole pixels.</summary>
  public void TransformVectors(params Point[] pts) {
    ArgumentNullException.ThrowIfNull(pts);
    this.TransformVectors((ReadOnlySpan<Point>)pts);
  }

  /// <summary>Transforms the vectors in place, without the translation, rounded to whole pixels: those the span looks at, as GDI+'s overload changes them.</summary>
  public void TransformVectors(params ReadOnlySpan<Point> pts) {
    for (var i = 0; i < pts.Length; ++i) {
      ref var p = ref Graphics.Writable(in pts[i]);
      p = Point.Round(this.Value.ApplyVector(p.X, p.Y));
    }
  }

  /// <summary>Transforms the vectors in place, without the translation, rounded to whole pixels, as GDI+'s <c>VectorTransformPoints</c>.</summary>
  public void VectorTransformPoints(params Point[] pts) => this.TransformVectors(pts);

  /// <summary>Transforms the vectors in place, without the translation, rounded to whole pixels: those the span looks at, as GDI+'s overload changes them.</summary>
  public void VectorTransformPoints(params ReadOnlySpan<Point> pts) => this.TransformVectors(pts);

  /// <inheritdoc/>
  public Matrix Clone() => new(this.Value);

  object ICloneable.Clone() => this.Clone();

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
/// GDI+'s <c>System.Drawing.Region</c>: a set of disjoint rectangles, combined exactly by <see cref="Intersect(Region)"/>,
/// <see cref="Union(Region)"/>, <see cref="Exclude(Region)"/>, <see cref="Xor(Region)"/> and
/// <see cref="Complement(Region)"/>. A region made from a path is the box around it.
/// </summary>
/// <remarks>
/// An infinite region is GDI+'s huge square from -4194304 to 4194304. Clipping to a region clips to its bounds less
/// the gaps between its rectangles (<see cref="Graphics.SetClip(Region, CombineMode)"/>); filling it fills each one.
/// </remarks>
public sealed partial class Region : IDisposable, ICloneable {
  /// <summary>GDI+'s infinite region.</summary>
  private static readonly RectangleF _Huge = new(-4194304, -4194304, 8388608, 8388608);

  private List<RectangleF> _parts = [];
  private bool _infinite;

  /// <summary>An infinite region.</summary>
  public Region() => this.MakeInfinite();

  /// <summary>The rectangle.</summary>
  public Region(RectangleF rect) {
    Add(_parts, rect);
    _shape = RegionNode.Of(rect);
  }

  /// <summary>The rectangle.</summary>
  public Region(Rectangle rect) : this((RectangleF)rect) { }

  /// <summary>The box around the path.</summary>
  public Region(GraphicsPath path) {
    ArgumentNullException.ThrowIfNull(path);
    Add(_parts, path.Flat().Bounds);
    _shape = RegionNode.Of(path);
  }

  internal bool Infinite => _infinite;

  /// <summary>The bounds of the rectangles; empty when there are none.</summary>
  internal RectangleF Box {
    get {
      if (_parts.Count == 0)
        return RectangleF.Empty;

      var box = _parts[0];
      for (var i = 1; i < _parts.Count; ++i)
        box = RectangleF.Union(box, _parts[i]);
      return box;
    }
  }

  /// <summary>The disjoint rectangles.</summary>
  internal List<RectangleF> Parts => _parts;

  /// <summary>Makes it infinite.</summary>
  public void MakeInfinite() {
    _parts.Clear();
    _parts.Add(_Huge);
    _infinite = true;
    _shape = RegionNode.Infinite;
  }

  /// <summary>Makes it empty.</summary>
  public void MakeEmpty() {
    _parts.Clear();
    _infinite = false;
    _shape = RegionNode.Empty;
  }

  /// <summary>Keeps only the part inside <paramref name="rect"/>.</summary>
  public void Intersect(RectangleF rect) => this.Intersect(new Region(rect));

  /// <summary>Keeps only the part inside <paramref name="rect"/>.</summary>
  public void Intersect(Rectangle rect) => this.Intersect((RectangleF)rect);

  /// <summary>Keeps only the part inside the box around <paramref name="path"/>.</summary>
  public void Intersect(GraphicsPath path) => this.Intersect(new Region(path));

  /// <summary>Keeps only the part inside <paramref name="region"/>.</summary>
  public void Intersect(Region region) {
    ArgumentNullException.ThrowIfNull(region);
    _shape = _shape.Combine(region._shape, CombineMode.Intersect);
    var result = new List<RectangleF>();
    foreach (var a in _parts)
      foreach (var b in region._parts)
        Add(result, RectangleF.Intersect(a, b));
    this.Become(result, _infinite && region._infinite);
  }

  /// <summary>Adds <paramref name="rect"/>.</summary>
  public void Union(RectangleF rect) => this.Union(new Region(rect));

  /// <summary>Adds <paramref name="rect"/>.</summary>
  public void Union(Rectangle rect) => this.Union((RectangleF)rect);

  /// <summary>Adds the box around <paramref name="path"/>.</summary>
  public void Union(GraphicsPath path) => this.Union(new Region(path));

  /// <summary>Adds <paramref name="region"/>.</summary>
  public void Union(Region region) {
    ArgumentNullException.ThrowIfNull(region);
    _shape = _shape.Combine(region._shape, CombineMode.Union);
    if (_infinite || region._infinite) {
      this.MakeInfinite();
      return;
    }

    var result = new List<RectangleF>(_parts);
    result.AddRange(Subtract(region._parts, _parts));
    this.Become(result, false);
  }

  /// <summary>Takes <paramref name="rect"/> out.</summary>
  public void Exclude(RectangleF rect) => this.Exclude(new Region(rect));

  /// <summary>Takes <paramref name="rect"/> out.</summary>
  public void Exclude(Rectangle rect) => this.Exclude((RectangleF)rect);

  /// <summary>Takes the box around <paramref name="path"/> out.</summary>
  public void Exclude(GraphicsPath path) => this.Exclude(new Region(path));

  /// <summary>Takes <paramref name="region"/> out.</summary>
  public void Exclude(Region region) {
    ArgumentNullException.ThrowIfNull(region);
    _shape = _shape.Combine(region._shape, CombineMode.Exclude);
    this.Become(Subtract(_parts, region._parts), false);
  }

  /// <summary>Becomes the part of <paramref name="rect"/> outside it.</summary>
  public void Complement(RectangleF rect) => this.Complement(new Region(rect));

  /// <summary>Becomes the part of <paramref name="rect"/> outside it.</summary>
  public void Complement(Rectangle rect) => this.Complement((RectangleF)rect);

  /// <summary>Becomes the part of the box around <paramref name="path"/> outside it.</summary>
  public void Complement(GraphicsPath path) => this.Complement(new Region(path));

  /// <summary>Becomes the part of <paramref name="region"/> outside it.</summary>
  public void Complement(Region region) {
    ArgumentNullException.ThrowIfNull(region);
    _shape = _shape.Combine(region._shape, CombineMode.Complement);
    this.Become(Subtract(region._parts, _parts), false);
  }

  /// <summary>Keeps what exactly one of it and <paramref name="rect"/> covers.</summary>
  public void Xor(RectangleF rect) => this.Xor(new Region(rect));

  /// <summary>Keeps what exactly one of it and <paramref name="rect"/> covers.</summary>
  public void Xor(Rectangle rect) => this.Xor((RectangleF)rect);

  /// <summary>Keeps what exactly one of it and the box around <paramref name="path"/> covers.</summary>
  public void Xor(GraphicsPath path) => this.Xor(new Region(path));

  /// <summary>Keeps what exactly one of it and <paramref name="region"/> covers.</summary>
  public void Xor(Region region) {
    ArgumentNullException.ThrowIfNull(region);
    _shape = _shape.Combine(region._shape, CombineMode.Xor);
    var result = Subtract(_parts, region._parts);
    result.AddRange(Subtract(region._parts, _parts));
    this.Become(result, false);
  }

  /// <summary>Moves it.</summary>
  public void Translate(float dx, float dy) {
    if (_infinite)
      return;

    _shape = _shape.Map(Affine.Translation(dx, dy));
    for (var i = 0; i < _parts.Count; ++i) {
      var part = _parts[i];
      part.Offset(dx, dy);
      _parts[i] = part;
    }
  }

  /// <summary>Moves it.</summary>
  public void Translate(int dx, int dy) => this.Translate((float)dx, dy);

  /// <summary>Maps every rectangle through <paramref name="matrix"/>; under a rotation or shear each becomes the box around it.</summary>
  public void Transform(Matrix matrix) {
    ArgumentNullException.ThrowIfNull(matrix);
    if (_infinite)
      return;

    _shape = _shape.Map(matrix.Value);
    var result = new List<RectangleF>(_parts.Count);
    foreach (var part in _parts)
      result.AddRange(Subtract([matrix.Value.Bounds(part)], result));
    this.Become(result, false);
  }

  /// <summary>Its rectangles, mapped through <paramref name="matrix"/>.</summary>
  public RectangleF[] GetRegionScans(Matrix matrix) {
    ArgumentNullException.ThrowIfNull(matrix);
    var scans = new RectangleF[_parts.Count];
    for (var i = 0; i < scans.Length; ++i)
      scans[i] = matrix.Value.Bounds(_parts[i]);
    return scans;
  }

  /// <summary>Its bounds; an infinite region reports GDI+'s huge square.</summary>
  public RectangleF GetBounds(Graphics g) => this.Box;

  /// <summary>Whether it is empty.</summary>
  public bool IsEmpty(Graphics g) => _parts.Count == 0;

  /// <summary>Whether it is infinite.</summary>
  public bool IsInfinite(Graphics g) => _infinite;

  /// <summary>Whether the point is inside.</summary>
  public bool IsVisible(PointF point) {
    foreach (var part in _parts)
      if (part.Contains(point))
        return true;
    return false;
  }

  /// <summary>Whether the point is inside.</summary>
  public bool IsVisible(Point point) => this.IsVisible((PointF)point);

  /// <summary>Whether the point is inside.</summary>
  public bool IsVisible(float x, float y) => this.IsVisible(new PointF(x, y));

  /// <summary>Whether any part of the rectangle is inside.</summary>
  public bool IsVisible(RectangleF rect) {
    foreach (var part in _parts)
      if (part.IntersectsWith(rect))
        return true;
    return false;
  }

  /// <summary>Whether any part of the rectangle is inside.</summary>
  public bool IsVisible(Rectangle rect) => this.IsVisible((RectangleF)rect);

  /// <summary>Whether any part of the rectangle lies inside.</summary>
  public bool IsVisible(float x, float y, float width, float height) => this.IsVisible(new RectangleF(x, y, width, height));

  /// <summary>Whether any part of the rectangle lies inside.</summary>
  public bool IsVisible(int x, int y, int width, int height) => this.IsVisible(new RectangleF(x, y, width, height));

  /// <summary>Whether the point lies inside; the graphics' transform is not looked at.</summary>
  public bool IsVisible(PointF point, Graphics? g) => this.IsVisible(point);

  /// <summary>Whether the point lies inside; the graphics' transform is not looked at.</summary>
  public bool IsVisible(Point point, Graphics? g) => this.IsVisible((PointF)point);

  /// <summary>Whether the point lies inside; the graphics' transform is not looked at.</summary>
  public bool IsVisible(float x, float y, Graphics? g) => this.IsVisible(new PointF(x, y));

  /// <summary>Whether the point lies inside; the graphics' transform is not looked at.</summary>
  public bool IsVisible(int x, int y, Graphics? g) => this.IsVisible(new PointF(x, y));

  /// <summary>Whether any part of the rectangle lies inside; the graphics' transform is not looked at.</summary>
  public bool IsVisible(RectangleF rect, Graphics? g) => this.IsVisible(rect);

  /// <summary>Whether any part of the rectangle lies inside; the graphics' transform is not looked at.</summary>
  public bool IsVisible(Rectangle rect, Graphics? g) => this.IsVisible((RectangleF)rect);

  /// <summary>Whether any part of the rectangle lies inside; the graphics' transform is not looked at.</summary>
  public bool IsVisible(float x, float y, float width, float height, Graphics? g) => this.IsVisible(new RectangleF(x, y, width, height));

  /// <summary>Whether any part of the rectangle lies inside; the graphics' transform is not looked at.</summary>
  public bool IsVisible(int x, int y, int width, int height, Graphics? g) => this.IsVisible(new RectangleF(x, y, width, height));

  /// <inheritdoc/>
  public Region Clone() => this.Copy();

  object ICloneable.Clone() => this.Clone();

  internal Region Copy() => new() { _parts = [.. _parts], _infinite = _infinite, _shape = _shape };

  /// <summary>Does nothing: the region holds no native resource.</summary>
  public void Dispose() => GC.SuppressFinalize(this);

  private void Become(List<RectangleF> parts, bool infinite) => (_parts, _infinite) = (parts, infinite);

  private static void Add(List<RectangleF> parts, RectangleF rect) {
    if (rect.Width > 0 && rect.Height > 0)
      parts.Add(rect);
  }

  /// <summary>What of <paramref name="from"/> lies outside every rectangle of <paramref name="cut"/>, as disjoint rectangles.</summary>
  private static List<RectangleF> Subtract(IReadOnlyList<RectangleF> from, IReadOnlyList<RectangleF> cut) {
    var pieces = new List<RectangleF>(from.Count);
    foreach (var part in from)
      Add(pieces, part);
    foreach (var hole in cut) {
      for (var i = pieces.Count - 1; i >= 0; --i) {
        var piece = pieces[i];
        if (!piece.IntersectsWith(hole))
          continue;

        // The bands above and below the hole, then the slabs left and right of it between them.
        pieces.RemoveAt(i);
        var top = MathF.Max(piece.Top, hole.Top);
        var bottom = MathF.Min(piece.Bottom, hole.Bottom);
        Add(pieces, RectangleF.FromLTRB(piece.Left, piece.Top, piece.Right, top));
        Add(pieces, RectangleF.FromLTRB(piece.Left, bottom, piece.Right, piece.Bottom));
        Add(pieces, RectangleF.FromLTRB(piece.Left, top, MathF.Max(piece.Left, hole.Left), bottom));
        Add(pieces, RectangleF.FromLTRB(MathF.Min(piece.Right, hole.Right), top, piece.Right, bottom));
      }
    }

    return pieces;
  }
}
