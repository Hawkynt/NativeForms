using System.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>
/// A 2-D affine transform in GDI+'s row-vector convention: a point is <c>(x, y, 1)</c> times the matrix, so
/// <c>a.Then(b)</c> applies <c>a</c> first. A value type, so a <see cref="Graphics"/> keeps its transform
/// without allocating.
/// </summary>
internal readonly record struct Affine(float M11, float M12, float M21, float M22, float Dx, float Dy) {
  public static Affine Identity { get; } = new(1, 0, 0, 1, 0, 0);

  public bool IsIdentity => this == Identity;

  /// <summary>Whether rectangles stay rectangles: no rotation or shear, only scale and offset.</summary>
  public bool IsAxisAligned => this.M12 == 0 && this.M21 == 0;

  /// <summary>Whether text keeps its shape, so that a larger font stands for the transform: one scale for both axes.</summary>
  public bool KeepsLetterShapes => this.IsAxisAligned && MathF.Abs(MathF.Abs(this.M11) - MathF.Abs(this.M22)) <= 0.01f * MathF.Abs(this.M11);

  /// <summary>How much a length grows, on average over both axes (the square root of the determinant).</summary>
  public float LineScale => MathF.Sqrt(MathF.Abs(this.Determinant));

  /// <summary>How much a length grows at most and at least: the half axes of the ellipse a unit circle becomes.</summary>
  public (float Major, float Minor) AxisScales {
    get {
      var (a, b, c) = ((this.M11 * this.M11) + (this.M12 * this.M12), (this.M21 * this.M21) + (this.M22 * this.M22), (this.M11 * this.M21) + (this.M12 * this.M22));
      var (mean, half) = ((a + b) / 2, (a - b) / 2);
      var spread = MathF.Sqrt((half * half) + (c * c));
      return (MathF.Sqrt(mean + spread), MathF.Sqrt(MathF.Max(0, mean - spread)));
    }
  }

  public float Determinant => (this.M11 * this.M22) - (this.M12 * this.M21);

  public Affine Then(Affine b) => new(
    (this.M11 * b.M11) + (this.M12 * b.M21), (this.M11 * b.M12) + (this.M12 * b.M22),
    (this.M21 * b.M11) + (this.M22 * b.M21), (this.M21 * b.M12) + (this.M22 * b.M22),
    (this.Dx * b.M11) + (this.Dy * b.M21) + b.Dx, (this.Dx * b.M12) + (this.Dy * b.M22) + b.Dy);

  /// <summary>Combines <paramref name="operation"/> with this transform: before it for <see cref="MatrixOrder.Prepend"/>, after it for <see cref="MatrixOrder.Append"/>.</summary>
  public Affine Combine(Affine operation, MatrixOrder order) => order == MatrixOrder.Append ? this.Then(operation) : operation.Then(this);

  public PointF Apply(float x, float y) => new((x * this.M11) + (y * this.M21) + this.Dx, (x * this.M12) + (y * this.M22) + this.Dy);

  public PointF ApplyVector(float x, float y) => new((x * this.M11) + (y * this.M21), (x * this.M12) + (y * this.M22));

  /// <summary>The inverse, or <see langword="null"/> when the transform collapses the plane.</summary>
  public Affine? Inverse() {
    var det = this.Determinant;
    if (det == 0 || !float.IsFinite(det))
      return null;

    var m11 = this.M22 / det;
    var m12 = -this.M12 / det;
    var m21 = -this.M21 / det;
    var m22 = this.M11 / det;
    return new(m11, m12, m21, m22, -((this.Dx * m11) + (this.Dy * m21)), -((this.Dx * m12) + (this.Dy * m22)));
  }

  /// <summary>The same transform as a <see cref="System.Numerics.Matrix3x2"/>, which keeps GDI+'s row-vector order.</summary>
  public System.Numerics.Matrix3x2 ToMatrix() => new(this.M11, this.M12, this.M21, this.M22, this.Dx, this.Dy);

  public static Affine Translation(float dx, float dy) => new(1, 0, 0, 1, dx, dy);

  public static Affine Scaling(float sx, float sy) => new(sx, 0, 0, sy, 0, 0);

  public static Affine Shearing(float sx, float sy) => new(1, sy, sx, 1, 0, 0);

  /// <summary>A rotation by <paramref name="degrees"/>, clockwise on a y-down surface, as GDI+ turns.</summary>
  public static Affine Rotation(float degrees) {
    var radians = degrees * MathF.PI / 180;
    var (sin, cos) = MathF.SinCos(radians);
    return new(cos, sin, -sin, cos, 0, 0);
  }

  /// <summary>The axis-aligned box around a rectangle after the transform.</summary>
  public RectangleF Bounds(RectangleF rect) {
    var a = this.Apply(rect.Left, rect.Top);
    var b = this.Apply(rect.Right, rect.Top);
    var c = this.Apply(rect.Right, rect.Bottom);
    var d = this.Apply(rect.Left, rect.Bottom);
    var left = MathF.Min(MathF.Min(a.X, b.X), MathF.Min(c.X, d.X));
    var top = MathF.Min(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y));
    var right = MathF.Max(MathF.Max(a.X, b.X), MathF.Max(c.X, d.X));
    var bottom = MathF.Max(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y));
    return RectangleF.FromLTRB(left, top, right, bottom);
  }
}
