using System.Buffers;
using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.Blend</c>: how much of the far colour a gradient has at each position.</summary>
public sealed class Blend {
  /// <summary>One factor at one position.</summary>
  public Blend() : this(1) { }

  /// <summary><paramref name="count"/> factors and positions, all zero.</summary>
  public Blend(int count) {
    this.Factors = new float[count];
    this.Positions = new float[count];
  }

  /// <summary>The share of the far colour, 0 to 1, at each position.</summary>
  public float[] Factors { get; set; }

  /// <summary>The positions, 0 to 1, ascending.</summary>
  public float[] Positions { get; set; }
}

/// <summary>GDI+'s <c>System.Drawing.Drawing2D.ColorBlend</c>: the colours of a gradient of several colours and where they are.</summary>
public sealed class ColorBlend {
  /// <summary>One colour at one position.</summary>
  public ColorBlend() : this(1) { }

  /// <summary><paramref name="count"/> colours and positions.</summary>
  public ColorBlend(int count) {
    this.Colors = new Color[count];
    this.Positions = new float[count];
  }

  /// <summary>The colours.</summary>
  public Color[] Colors { get; set; }

  /// <summary>Their positions, 0 to 1, ascending.</summary>
  public float[] Positions { get; set; }
}

/// <summary>
/// GDI+'s <c>System.Drawing.Drawing2D.PathGradientBrush</c>: the colour runs from <see cref="CenterColor"/> at
/// <see cref="CenterPoint"/> out to the <see cref="SurroundColors"/> on the boundary, blended between neighbouring
/// boundary points, shaped by <see cref="Blend"/> or replaced by <see cref="InterpolationColors"/>.
/// </summary>
/// <remarks>
/// <para>Each fill computes the gradient into pixels over the box around the brush (in device pixels, through the
/// brush's <see cref="Transform"/> and the world transform) — a fan of triangles from the centre to each boundary
/// edge, the position along it from the edge (0) to the centre (1) — and fills the shape with them through
/// <see cref="IGraphics.FillPath(in PixelPattern, ReadOnlySpan{Point}, ReadOnlySpan{int}, Hawkynt.NativeForms.Drawing.FillMode)"/>,
/// clamped or tiled as <see cref="WrapMode"/> says. The pixels come from a shared pool, so a warm repaint
/// allocates nothing.</para>
/// <para><see cref="FocusScales"/> grows the area of pure centre colour by the mean of its two scales. Colours
/// blend as GDI+ blends them, alpha-weighted.</para>
/// </remarks>
public sealed class PathGradientBrush : Brush {
  private readonly PointF[] _points;
  private Affine _transform = Affine.Identity;
  private Color[] _surround = [Color.White];

  /// <summary>A gradient over the polygon through <paramref name="points"/>.</summary>
  public PathGradientBrush(PointF[] points) : this(points, WrapMode.Clamp) { }

  /// <summary>A gradient over the polygon through <paramref name="points"/>.</summary>
  /// <exception cref="ArgumentException">Fewer than two points.</exception>
  public PathGradientBrush(PointF[] points, WrapMode wrapMode) {
    ArgumentNullException.ThrowIfNull(points);
    if (points.Length < 2)
      throw new ArgumentException("A path gradient needs at least two points.", nameof(points));

    _points = [.. points];
    this.WrapMode = wrapMode;
    var (x, y) = (0f, 0f);
    foreach (var p in _points)
      (x, y) = (x + p.X, y + p.Y);
    this.CenterPoint = new(x / _points.Length, y / _points.Length);
  }

  /// <summary>A gradient over the polygon through <paramref name="points"/>.</summary>
  public PathGradientBrush(Point[] points) : this(points, WrapMode.Clamp) { }

  /// <summary>A gradient over the polygon through <paramref name="points"/>.</summary>
  public PathGradientBrush(Point[] points, WrapMode wrapMode) : this(Floats(points), wrapMode) { }

  /// <summary>A gradient over the points of <paramref name="path"/>.</summary>
  public PathGradientBrush(GraphicsPath path) : this((path ?? throw new ArgumentNullException(nameof(path))).PathPoints, WrapMode.Clamp) { }

  private PathGradientBrush(PathGradientBrush source) {
    _points = source._points;
    _transform = source._transform;
    _surround = [.. source._surround];
    this.WrapMode = source.WrapMode;
    this.CenterPoint = source.CenterPoint;
    this.CenterColor = source.CenterColor;
    this.FocusScales = source.FocusScales;
    this.Blend = source.Blend;
    this.InterpolationColors = source.InterpolationColors;
  }

  /// <summary>The colour at the centre; black by default.</summary>
  public Color CenterColor { get; set; } = Color.Black;

  /// <summary>Where the centre colour is; the mean of the points by default.</summary>
  public PointF CenterPoint { get; set; }

  /// <summary>The colours of the boundary points, one each; the last stands for the points after it. White by default.</summary>
  /// <exception cref="ArgumentException">More colours than points, or none.</exception>
  public Color[] SurroundColors {
    get => [.. _surround];
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (value.Length == 0 || value.Length > _points.Length)
        throw new ArgumentException("There must be between one colour and one colour per point.", nameof(value));
      _surround = [.. value];
    }
  }

  /// <summary>The box around the boundary.</summary>
  public RectangleF Rectangle {
    get {
      float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
      foreach (var p in _points)
        (left, top, right, bottom) = (MathF.Min(left, p.X), MathF.Min(top, p.Y), MathF.Max(right, p.X), MathF.Max(bottom, p.Y));
      return RectangleF.FromLTRB(left, top, right, bottom);
    }
  }

  /// <summary>How the centre colour falls off towards the boundary: factors of it at positions from the boundary (0) to the centre (1).</summary>
  public Blend? Blend { get; set; }

  /// <summary>Several colours from the boundary (position 0) to the centre (1), in place of the surround and centre colours.</summary>
  public ColorBlend? InterpolationColors { get; set; }

  /// <summary>How far, as a share of the path, the centre colour reaches before it starts to fall off.</summary>
  public PointF FocusScales { get; set; }

  /// <summary>How the gradient repeats beyond its box; clamped by default.</summary>
  public WrapMode WrapMode { get; set; }

  /// <summary>A copy of the transform from the brush's coordinates to the world; setting it copies the matrix in.</summary>
  public Matrix Transform {
    get => new(_transform);
    set => _transform = (value ?? throw new ArgumentNullException(nameof(value))).Value;
  }

  /// <summary>Combines the transform with <paramref name="matrix"/>.</summary>
  public void MultiplyTransform(Matrix matrix, MatrixOrder order = MatrixOrder.Prepend) {
    ArgumentNullException.ThrowIfNull(matrix);
    _transform = _transform.Combine(matrix.Value, order);
  }

  /// <summary>Resets the transform.</summary>
  public void ResetTransform() => _transform = Affine.Identity;

  /// <summary>Adds a clockwise rotation.</summary>
  public void RotateTransform(float angle, MatrixOrder order = MatrixOrder.Prepend) => _transform = _transform.Combine(Affine.Rotation(angle), order);

  /// <summary>Adds a scale.</summary>
  public void ScaleTransform(float sx, float sy, MatrixOrder order = MatrixOrder.Prepend) => _transform = _transform.Combine(Affine.Scaling(sx, sy), order);

  /// <summary>Adds a translation.</summary>
  public void TranslateTransform(float dx, float dy, MatrixOrder order = MatrixOrder.Prepend) => _transform = _transform.Combine(Affine.Translation(dx, dy), order);

  /// <summary>A linear fall-off: all of <paramref name="scale"/> of the centre colour at <paramref name="focus"/>, none at either end.</summary>
  public void SetBlendTriangularShape(float focus, float scale = 1) {
    var (factors, positions) = (new List<float>(3), new List<float>(3));
    if (focus != 0) {
      factors.Add(0);
      positions.Add(0);
    }

    factors.Add(scale);
    positions.Add(focus);
    if (focus != 1) {
      factors.Add(0);
      positions.Add(1);
    }

    this.Blend = new() { Factors = [.. factors], Positions = [.. positions] };
    this.InterpolationColors = null;
  }

  /// <summary>A bell-shaped fall-off (two standard deviations of a normal distribution each side) peaking at <paramref name="focus"/> with <paramref name="scale"/>.</summary>
  public void SetSigmaBellShape(float focus, float scale = 1) {
    const int precision = 16;
    var range = 2.0 / Math.Sqrt(2);
    var minimum = Erf(-range);
    var normal = scale / (-2.0 * minimum);
    var (factors, positions) = (new List<float>(33), new List<float>(33));
    if (focus != 0) {
      factors.Add(0);
      positions.Add(0);
      for (var i = 1; i < precision; ++i) {
        positions.Add(focus * i / precision);
        factors.Add((float)(normal * (Erf((2 * range * i / precision) - range) - minimum)));
      }
    }

    positions.Add(focus);
    factors.Add(scale);
    if (focus != 1) {
      for (var i = 1; i < precision; ++i) {
        positions.Add(focus + ((1 - focus) * i / precision));
        factors.Add((float)(normal * (Erf(range - (2 * range * i / precision)) - minimum)));
      }

      positions.Add(1);
      factors.Add(0);
    }

    this.Blend = new() { Factors = [.. factors], Positions = [.. positions] };
    this.InterpolationColors = null;
  }

  /// <summary>The error function, to within 1.5e-7 (Abramowitz and Stegun, 7.1.26).</summary>
  internal static double Erf(double x) {
    var t = 1 / (1 + (0.3275911 * Math.Abs(x)));
    var y = 1 - ((((((((1.061405429 * t) - 1.453152027) * t) + 1.421413741) * t) - 0.284496736) * t) + 0.254829592) * t * Math.Exp(-x * x);
    return x < 0 ? -y : y;
  }

  internal override Color Solid => this.CenterColor;

  internal override bool IsPattern => true;

  internal override void FillPattern(Graphics graphics, ReadOnlySpan<Point> device, ReadOnlySpan<int> lengths, Hawkynt.NativeForms.Drawing.FillMode mode) {
    if (device.IsEmpty)
      return;

    var toDevice = _transform.Then(graphics.WorldTransform);
    var boundary = ArrayPool<PointF>.Shared.Rent(_points.Length);
    try {
      float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
      for (var i = 0; i < _points.Length; ++i) {
        var p = boundary[i] = toDevice.Apply(_points[i].X, _points[i].Y);
        (left, top, right, bottom) = (MathF.Min(left, p.X), MathF.Min(top, p.Y), MathF.Max(right, p.X), MathF.Max(bottom, p.Y));
      }

      var box = System.Drawing.Rectangle.FromLTRB((int)MathF.Floor(left), (int)MathF.Floor(top), (int)MathF.Ceiling(right), (int)MathF.Ceiling(bottom));
      if (this.WrapMode == WrapMode.Clamp)
        box = System.Drawing.Rectangle.Intersect(box, Bounds(device));
      if (box.Width <= 0 || box.Height <= 0)
        return;

      var pixels = ArrayPool<int>.Shared.Rent(box.Width * box.Height);
      try {
        this.Rasterize(boundary.AsSpan(0, _points.Length), toDevice.Apply(this.CenterPoint.X, this.CenterPoint.Y), box, pixels);
        graphics.Surface.FillPath(new PixelPattern(pixels.AsSpan(0, box.Width * box.Height), box.Width, box.Height,
            Matrix3x2.CreateTranslation(box.X, box.Y), (PatternWrap)this.WrapMode), device, lengths, mode);
      } finally {
        ArrayPool<int>.Shared.Return(pixels);
      }
    } finally {
      ArrayPool<PointF>.Shared.Return(boundary);
    }
  }

  /// <summary>Writes the gradient's colour at every pixel centre of <paramref name="box"/>; transparent outside the fan.</summary>
  internal void Rasterize(ReadOnlySpan<PointF> boundary, PointF center, System.Drawing.Rectangle box, Span<int> pixels) {
    var count = boundary.Length;
    var centerColor = this.CenterColor.ToArgb();
    var focus = Math.Clamp((this.FocusScales.X + this.FocusScales.Y) / 2, 0, 1);
    var edge = 0;
    for (var y = 0; y < box.Height; ++y)
      for (var x = 0; x < box.Width; ++x) {
        var q = new PointF(box.X + x + 0.5f, box.Y + y + 0.5f);
        var color = 0;
        for (var k = 0; k < count; ++k) {
          var i = (edge + k) % count;
          var j = (i + 1) % count;
          if (!Barycentric(center, boundary[i], boundary[j], q, out var u, out var v))
            continue;

          edge = i;
          var outer = u + v;
          var along = outer > 0 ? v / outer : 0;
          var t = Math.Clamp(1 - outer, 0, 1);
          if (focus > 0)
            t = focus >= 1 ? 1 : MathF.Min(1, t / (1 - focus));
          color = this.ColorAt(t, ColorBlending.Blend(this.Surround(i), this.Surround(j), along), centerColor);
          break;
        }

        pixels[(y * box.Width) + x] = color;
      }
  }

  private int Surround(int index) => _surround[Math.Min(index, _surround.Length - 1)].ToArgb();

  /// <summary>The colour <paramref name="t"/> of the way from the boundary (0) to the centre (1).</summary>
  private int ColorAt(float t, int boundary, int center) {
    if (this.InterpolationColors is { Colors.Length: >= 2 } blend) {
      var positions = blend.Positions;
      var last = Math.Min(positions.Length, blend.Colors.Length) - 1;
      if (t <= positions[0])
        return blend.Colors[0].ToArgb();
      for (var k = 1; k <= last; ++k)
        if (t <= positions[k]) {
          var span = positions[k] - positions[k - 1];
          return ColorBlending.Blend(blend.Colors[k - 1], blend.Colors[k], span > 0 ? (t - positions[k - 1]) / span : 1);
        }

      return blend.Colors[last].ToArgb();
    }

    return ColorBlending.Blend(boundary, center, this.Blend is { } shape ? Lookup(shape, t) : t);
  }

  /// <summary>The blend's factor at <paramref name="t"/>, linear between its positions.</summary>
  private static float Lookup(Blend blend, float t) {
    var (factors, positions) = (blend.Factors, blend.Positions);
    var last = Math.Min(factors.Length, positions.Length) - 1;
    if (last < 0)
      return t;
    if (t <= positions[0])
      return factors[0];
    for (var k = 1; k <= last; ++k)
      if (t <= positions[k]) {
        var span = positions[k] - positions[k - 1];
        return span > 0 ? factors[k - 1] + ((factors[k] - factors[k - 1]) * (t - positions[k - 1]) / span) : factors[k];
      }

    return factors[last];
  }

  /// <summary>Whether <paramref name="q"/> lies in the triangle (<paramref name="c"/>, <paramref name="a"/>, <paramref name="b"/>), and its weights towards <paramref name="a"/> and <paramref name="b"/>.</summary>
  private static bool Barycentric(PointF c, PointF a, PointF b, PointF q, out float u, out float v) {
    float ax = a.X - c.X, ay = a.Y - c.Y, bx = b.X - c.X, by = b.Y - c.Y, qx = q.X - c.X, qy = q.Y - c.Y;
    var det = (ax * by) - (bx * ay);
    if (MathF.Abs(det) < 1e-6f) {
      u = v = 0;
      return false;
    }

    u = ((qx * by) - (bx * qy)) / det;
    v = ((ax * qy) - (qx * ay)) / det;
    const float slack = 1e-4f;
    return u >= -slack && v >= -slack && u + v <= 1 + slack;
  }

  private static System.Drawing.Rectangle Bounds(ReadOnlySpan<Point> points) {
    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    foreach (var p in points)
      (left, top, right, bottom) = (Math.Min(left, p.X), Math.Min(top, p.Y), Math.Max(right, p.X), Math.Max(bottom, p.Y));
    return System.Drawing.Rectangle.FromLTRB(left, top, right, bottom);
  }

  private static PointF[] Floats(Point[] points) {
    ArgumentNullException.ThrowIfNull(points);
    var floats = new PointF[points.Length];
    for (var i = 0; i < points.Length; ++i)
      floats[i] = points[i];
    return floats;
  }

  /// <inheritdoc/>
  public override object Clone() => new PathGradientBrush(this);
}
