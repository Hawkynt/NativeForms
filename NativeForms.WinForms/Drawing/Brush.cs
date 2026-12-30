using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.WinForms.Drawing;

/// <summary>GDI+'s <c>System.Drawing.Brush</c>: what a <see cref="Graphics"/> fills with.</summary>
/// <remarks>Holds no native resource; <see cref="Dispose"/> is there for the <c>using</c> blocks of imported code.</remarks>
public abstract class Brush : IDisposable, ICloneable {
  /// <summary>The one colour that stands for the brush where a surface fills a shape with a single colour.</summary>
  internal abstract Color Solid { get; }

  /// <summary>Whether the brush fills with a picture (<see cref="FillPattern"/>) rather than with <see cref="Solid"/>.</summary>
  internal virtual bool IsPattern => false;

  /// <summary>Fills the path of closed figures (device pixels) with the brush's picture, on <paramref name="graphics"/>' surface.</summary>
  internal virtual void FillPattern(Graphics graphics, ReadOnlySpan<Point> device, ReadOnlySpan<int> lengths, Hawkynt.NativeForms.Drawing.FillMode mode) { }

  /// <summary>A copy of the brush.</summary>
  public abstract object Clone();

  /// <summary>Does nothing: the brush holds no native resource.</summary>
  public void Dispose() => GC.SuppressFinalize(this);
}

/// <summary>GDI+'s <c>System.Drawing.SolidBrush</c>: one colour.</summary>
/// <param name="color">The colour.</param>
public sealed class SolidBrush(Color color) : Brush {
  private Color _color = color;

  /// <summary>Whether this is one of the shared brushes of <see cref="Brushes"/> or <see cref="SystemBrushes"/>, which cannot be changed.</summary>
  internal bool IsShared { get; init; }

  /// <summary>The colour.</summary>
  /// <exception cref="ArgumentException">The brush is one of the shared brushes of <see cref="Brushes"/> or <see cref="SystemBrushes"/>.</exception>
  public Color Color {
    get => _color;
    set {
      if (this.IsShared)
        throw new ArgumentException("A shared brush of Brushes or SystemBrushes cannot be changed.", nameof(value));
      _color = value;
    }
  }

  internal override Color Solid => _color;

  /// <summary>Gives a shared system brush its colour after a theme change.</summary>
  internal void Refresh(Color color) => _color = color;

  /// <inheritdoc/>
  public override object Clone() => new SolidBrush(_color);
}

/// <summary>
/// GDI+'s <c>System.Drawing.Drawing2D.LinearGradientBrush</c>: two colours blended along a line. A rectangle
/// filled with it is drawn with <see cref="IGraphics.FillGradient"/>, horizontally or vertically, whichever
/// is nearer to the brush's angle; other shapes are filled with the colour halfway between.
/// </summary>
/// <remarks>
/// Shaped by a <see cref="Blend"/> (or a triangle or bell shape) or made of several <see cref="InterpolationColors"/>,
/// the gradient is computed into device pixels at the brush's own angle, from its start colour at the rectangle's
/// first corner along that direction to its end colour at the last, clamped beyond, and every shape is filled with
/// them through a <see cref="PixelPattern"/>. The pixels come from a shared pool, so a warm repaint allocates nothing.
/// </remarks>
public sealed class LinearGradientBrush : Brush {
  private Blend? _blend;
  private Affine _transform = Affine.Identity;
  private WrapMode _wrapMode;
  /// <summary>A gradient across <paramref name="rect"/> in the direction <paramref name="mode"/> names.</summary>
  public LinearGradientBrush(RectangleF rect, Color color1, Color color2, LinearGradientMode mode)
    : this(rect, color1, color2, mode switch {
      LinearGradientMode.Vertical => 90f,
      LinearGradientMode.ForwardDiagonal => 45f,
      LinearGradientMode.BackwardDiagonal => 135f,
      _ => 0f,
    }) { }

  /// <summary>A gradient across <paramref name="rect"/> in the direction <paramref name="mode"/> names.</summary>
  public LinearGradientBrush(Rectangle rect, Color color1, Color color2, LinearGradientMode mode) : this((RectangleF)rect, color1, color2, mode) { }

  /// <summary>A gradient across <paramref name="rect"/> at <paramref name="angle"/> degrees clockwise from the x axis.</summary>
  public LinearGradientBrush(RectangleF rect, Color color1, Color color2, float angle) {
    this.Rectangle = rect;
    this.LinearColors = [color1, color2];
    this.Angle = angle;
  }

  /// <summary>A gradient across <paramref name="rect"/> at <paramref name="angle"/> degrees clockwise from the x axis.</summary>
  public LinearGradientBrush(Rectangle rect, Color color1, Color color2, float angle) : this((RectangleF)rect, color1, color2, angle) { }

  /// <summary>A gradient across <paramref name="rect"/> at <paramref name="angle"/> degrees; the scaling flag is kept for imported code.</summary>
  public LinearGradientBrush(RectangleF rect, Color color1, Color color2, float angle, bool isAngleScaleable) : this(rect, color1, color2, angle) { }

  /// <summary>A gradient across <paramref name="rect"/> at <paramref name="angle"/> degrees; the scaling flag is kept for imported code.</summary>
  public LinearGradientBrush(Rectangle rect, Color color1, Color color2, float angle, bool isAngleScaleable) : this((RectangleF)rect, color1, color2, angle) { }

  /// <summary>A gradient from <paramref name="point1"/> in <paramref name="color1"/> to <paramref name="point2"/> in <paramref name="color2"/>.</summary>
  public LinearGradientBrush(PointF point1, PointF point2, Color color1, Color color2)
    : this(RectangleF.FromLTRB(MathF.Min(point1.X, point2.X), MathF.Min(point1.Y, point2.Y), MathF.Max(point1.X, point2.X), MathF.Max(point1.Y, point2.Y)),
      color1, color2, MathF.Atan2(point2.Y - point1.Y, point2.X - point1.X) * 180 / MathF.PI) { }

  /// <summary>A gradient from <paramref name="point1"/> in <paramref name="color1"/> to <paramref name="point2"/> in <paramref name="color2"/>.</summary>
  public LinearGradientBrush(Point point1, Point point2, Color color1, Color color2) : this((PointF)point1, (PointF)point2, color1, color2) { }

  /// <summary>The rectangle the gradient spans.</summary>
  public RectangleF Rectangle { get; }

  /// <summary>The angle, in degrees clockwise from the x axis.</summary>
  internal float Angle { get; }

  /// <summary>The start and end colours.</summary>
  public Color[] LinearColors { get; set; }

  /// <summary>Kept for imported code; blending is always linear.</summary>
  public bool GammaCorrection { get; set; }

  /// <summary>
  /// How much of the end colour the gradient has at each position, from the start (0) to the end (1); unset, GDI+'s
  /// one factor of 1 at the end, a straight ramp. Setting it drops the <see cref="InterpolationColors"/>.
  /// </summary>
  /// <exception cref="ArgumentException">The blend has two or more positions that do not run from 0 to 1.</exception>
  public Blend Blend {
    get => _blend ?? new(1) { Factors = [1], Positions = [1] };
    set {
      ArgumentNullException.ThrowIfNull(value);
      var count = Math.Min(value.Factors.Length, value.Positions.Length);
      if (count < 1 || (count >= 2 && (value.Positions[0] != 0 || value.Positions[count - 1] != 1)))
        throw new ArgumentException("A blend's positions run from 0 to 1.", nameof(value));

      _blend = value;
      this.InterpolationColors = null;
    }
  }

  /// <summary>Several colours at positions from the start (0) to the end (1), in place of the two <see cref="LinearColors"/>.</summary>
  public ColorBlend? InterpolationColors { get; set; }

  /// <summary>A triangle: all of <paramref name="scale"/> of the end colour at <paramref name="focus"/>, none at either end.</summary>
  public void SetBlendTriangularShape(float focus, float scale = 1) => this.Blend = GradientRamp.Triangle(focus, scale);

  /// <summary>A bell (two standard deviations of a normal distribution each side) peaking at <paramref name="focus"/> with <paramref name="scale"/>.</summary>
  public void SetSigmaBellShape(float focus, float scale = 1) => this.Blend = GradientRamp.Bell(focus, scale);

  internal override Color Solid => Mix(this.LinearColors[0], this.LinearColors[^1], 0.5f);

  /// <summary>How the gradient repeats beyond its rectangle: tiled by default, mirrored every other time for <c>TileFlipX</c> and <c>TileFlipXY</c>.</summary>
  /// <exception cref="ArgumentException"><see cref="WrapMode.Clamp"/>, which a GDI+ linear gradient refuses.</exception>
  public WrapMode WrapMode {
    get => _wrapMode;
    set {
      if (value is < WrapMode.Tile or >= WrapMode.Clamp)
        throw new ArgumentException("A linear gradient tiles; it cannot be clamped.", nameof(value));
      _wrapMode = value;
    }
  }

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

  internal override bool IsPattern => _blend is not null || this.InterpolationColors is { Colors.Length: >= 2 } || !_transform.IsIdentity || _wrapMode != WrapMode.Tile;

  internal override void FillPattern(Graphics graphics, ReadOnlySpan<Point> device, ReadOnlySpan<int> lengths, Hawkynt.NativeForms.Drawing.FillMode mode) {
    if (device.IsEmpty || _transform.Then(graphics.WorldTransform).Inverse() is not { } toBrush)
      return;

    var box = PathGradientBrush.Bounds(device);
    if (box.Width <= 0 || box.Height <= 0)
      return;

    // The position along the brush's direction, from the rectangle's corner furthest back (0) to the one furthest on (1).
    var radians = this.Angle * MathF.PI / 180;
    var (dx, dy) = (MathF.Cos(radians), MathF.Sin(radians));
    var r = this.Rectangle;
    var (a, b) = ((r.Left * dx) + (r.Top * dy), (r.Right * dx) + (r.Top * dy));
    var (c, d) = ((r.Left * dx) + (r.Bottom * dy), (r.Right * dx) + (r.Bottom * dy));
    var from = MathF.Min(MathF.Min(a, b), MathF.Min(c, d));
    var span = MathF.Max(MathF.Max(a, b), MathF.Max(c, d)) - from;
    var (start, end) = (this.LinearColors[0].ToArgb(), this.LinearColors[^1].ToArgb());
    var (blend, colors) = (_blend, this.InterpolationColors);
    var mirrored = _wrapMode is WrapMode.TileFlipX or WrapMode.TileFlipXY;

    var pixels = System.Buffers.ArrayPool<int>.Shared.Rent(box.Width * box.Height);
    try {
      for (var y = 0; y < box.Height; ++y)
        for (var x = 0; x < box.Width; ++x) {
          var p = toBrush.Apply(box.X + x + 0.5f, box.Y + y + 0.5f);
          var t = span > 0 ? Wrap(((p.X * dx) + (p.Y * dy) - from) / span, mirrored) : 0;
          pixels[(y * box.Width) + x] = GradientRamp.ColorAt(blend, colors, t, start, end);
        }

      graphics.Surface.FillPath(new PixelPattern(pixels.AsSpan(0, box.Width * box.Height), box.Width, box.Height,
          System.Numerics.Matrix3x2.CreateTranslation(box.X, box.Y), PatternWrap.Clamp), device, lengths, mode);
    } finally {
      System.Buffers.ArrayPool<int>.Shared.Return(pixels);
    }
  }

  /// <summary>The position <paramref name="t"/> brought into one repeat of the gradient, every other repeat mirrored when <paramref name="mirrored"/>.</summary>
  private static float Wrap(float t, bool mirrored) {
    var repeat = MathF.Floor(t);
    var within = t - repeat;
    return mirrored && ((long)repeat & 1) != 0 ? 1 - within : within;
  }

  /// <summary>
  /// The axis the gradient is drawn along and its colours at the edges of <paramref name="fill"/> (both in
  /// the brush's own coordinates): the brush's colours where the fill is its rectangle, the colours
  /// partway along it where the fill is part of it.
  /// </summary>
  internal (GradientDirection Direction, Color Start, Color End) Along(RectangleF fill) {
    var angle = ((this.Angle % 360) + 360) % 360;
    var quadrant = (int)MathF.Round(angle / 90) % 4;
    var vertical = quadrant is 1 or 3;
    var reversed = quadrant is 2 or 3;
    var (from, to) = vertical ? (this.Rectangle.Top, this.Rectangle.Bottom) : (this.Rectangle.Left, this.Rectangle.Right);
    var (start, end) = vertical ? (fill.Top, fill.Bottom) : (fill.Left, fill.Right);
    var span = to - from;
    float At(float p) => span <= 0 ? 0 : Math.Clamp((p - from) / span, 0, 1);
    var (first, last) = (this.LinearColors[0], this.LinearColors[^1]);
    if (reversed)
      (first, last) = (last, first);
    return (vertical ? GradientDirection.Vertical : GradientDirection.Horizontal, Mix(first, last, At(start)), Mix(first, last, At(end)));
  }

  private static Color Mix(Color a, Color b, float t) => Color.FromArgb(
    (int)MathF.Round(a.A + ((b.A - a.A) * t)), (int)MathF.Round(a.R + ((b.R - a.R) * t)),
    (int)MathF.Round(a.G + ((b.G - a.G) * t)), (int)MathF.Round(a.B + ((b.B - a.B) * t)));

  /// <inheritdoc/>
  public override object Clone() => new LinearGradientBrush(this.Rectangle, this.LinearColors[0], this.LinearColors[^1], this.Angle) {
    GammaCorrection = this.GammaCorrection,
    _transform = _transform,
    _wrapMode = _wrapMode,
    _blend = _blend is null ? null : new() { Factors = [.. _blend.Factors], Positions = [.. _blend.Positions] },
    InterpolationColors = this.InterpolationColors is { } colors ? new() { Colors = [.. colors.Colors], Positions = [.. colors.Positions] } : null,
  };
}

/// <summary>GDI+'s <c>System.Drawing.Pen</c>: the colour, width and dash pattern a <see cref="Graphics"/> strokes with.</summary>
/// <remarks>Holds no native resource; <see cref="Dispose"/> is there for the <c>using</c> blocks of imported code.</remarks>
public sealed class Pen : IDisposable, ICloneable {
  private Color _color;
  private float _width;

  /// <summary>A one-pixel pen.</summary>
  public Pen(Color color) : this(color, 1) { }

  /// <summary>A pen <paramref name="width"/> pixels wide.</summary>
  public Pen(Color color, float width) {
    _color = color;
    _width = width;
  }

  /// <summary>A one-pixel pen in the colour of <paramref name="brush"/>.</summary>
  public Pen(Brush brush) : this(brush, 1) { }

  /// <summary>A pen <paramref name="width"/> pixels wide in the colour of <paramref name="brush"/>.</summary>
  public Pen(Brush brush, float width) : this((brush ?? throw new ArgumentNullException(nameof(brush))).Solid, width) => this.Brush = brush;

  /// <summary>Whether this is one of the shared pens of <see cref="Pens"/> or <see cref="SystemPens"/>, which cannot be changed.</summary>
  internal bool IsShared { get; init; }

  /// <summary>The colour.</summary>
  public Color Color {
    get => _color;
    set {
      this.ThrowIfShared();
      _color = value;
    }
  }

  /// <summary>The width in pixels, before the graphics' transform scales it.</summary>
  public float Width {
    get => _width;
    set {
      this.ThrowIfShared();
      _width = value;
    }
  }

  /// <summary>The brush the pen was made from; a stroke uses its single colour.</summary>
  public Brush? Brush { get; set; }

  private float[]? _pattern;

  /// <summary>
  /// The dash pattern: one of the toolkit's styles, or <see cref="DashStyle.Custom"/> for <see cref="DashPattern"/>
  /// (solid until a pattern is set).
  /// </summary>
  public DashStyle DashStyle { get; set; }

  /// <summary>
  /// The lengths of dashes and gaps, alternately, in multiples of the width, as GDI+'s <c>Pen.DashPattern</c>.
  /// Setting it makes the style <see cref="DashStyle.Custom"/>; reading it gives a copy, or the pattern of a
  /// predefined style (Dash is 3, 1), and nothing for a solid pen.
  /// </summary>
  /// <exception cref="ArgumentException">The pattern is empty or holds a length that is not positive.</exception>
  public float[] DashPattern {
    get => this.DashStyle switch {
      DashStyle.Custom => _pattern is null ? [1f] : [.. _pattern],
      DashStyle.Dash => [3f, 1f],
      DashStyle.Dot => [1f, 1f],
      DashStyle.DashDot => [3f, 1f, 1f, 1f],
      DashStyle.DashDotDot => [3f, 1f, 1f, 1f, 1f, 1f],
      _ => [],
    };
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (value.Length == 0)
        throw new ArgumentException("A dash pattern has at least one length.", nameof(value));
      foreach (var length in value)
        if (!(length > 0) || float.IsInfinity(length))
          throw new ArgumentException("Every length of a dash pattern is positive.", nameof(value));

      _pattern = [.. value];
      this.DashStyle = DashStyle.Custom;
    }
  }

  /// <summary>How far into the pattern a line starts, in multiples of the width, as GDI+'s <c>Pen.DashOffset</c>.</summary>
  public float DashOffset { get; set; }

  /// <summary>How dashes end in <see cref="GraphicsPath.Widen(Pen)"/>; drawn ones end flat, as the backend ends a line.</summary>
  public DashCap DashCap { get; set; }

  /// <summary>The custom pattern a stroke is cut into, or empty for a solid or predefined one, which the surface draws.</summary>
  internal ReadOnlySpan<float> CustomPattern => this.DashStyle == DashStyle.Custom && _pattern is not null ? _pattern : default;

  private LineCap _startCap;
  private LineCap _endCap;
  private CustomLineCap? _customStart;
  private CustomLineCap? _customEnd;

  /// <summary>
  /// How a line starts. The anchors and <see cref="LineCap.Custom"/>, which <see cref="CustomStartCap"/> sets, are drawn;
  /// the others show in <see cref="GraphicsPath.Widen(Pen)"/>, while a drawn line ends as the backend ends it.
  /// </summary>
  public LineCap StartCap {
    get => _startCap;
    set => (_startCap, _customStart) = (value, null);
  }

  /// <summary>How a line ends, as <see cref="StartCap"/> says how it starts.</summary>
  public LineCap EndCap {
    get => _endCap;
    set => (_endCap, _customEnd) = (value, null);
  }

  /// <summary>The figure a line starts with. Setting it keeps a copy and makes <see cref="StartCap"/> <see cref="LineCap.Custom"/>; reading it gives a copy.</summary>
  /// <exception cref="ArgumentException">Read without one.</exception>
  public CustomLineCap CustomStartCap {
    get => _customStart?.Copy() ?? throw new ArgumentException("Parameter is not valid.");
    set {
      ArgumentNullException.ThrowIfNull(value);
      this.ThrowIfShared();
      (_startCap, _customStart) = (LineCap.Custom, value.Copy());
    }
  }

  /// <summary>The figure a line ends with, as <see cref="CustomStartCap"/> is the one it starts with.</summary>
  /// <exception cref="ArgumentException">Read without one.</exception>
  public CustomLineCap CustomEndCap {
    get => _customEnd?.Copy() ?? throw new ArgumentException("Parameter is not valid.");
    set {
      ArgumentNullException.ThrowIfNull(value);
      this.ThrowIfShared();
      (_endCap, _customEnd) = (LineCap.Custom, value.Copy());
    }
  }

  /// <summary>The figure of the start's anchor or custom cap, if it has one.</summary>
  internal CustomLineCap? StartShape => _customStart ?? CustomLineCap.Of(_startCap);

  /// <summary>The figure of the end's anchor or custom cap, if it has one.</summary>
  internal CustomLineCap? EndShape => _customEnd ?? CustomLineCap.Of(_endCap);

  private float[] _compound = [];

  /// <summary>
  /// Where across its width the pen draws: pairs of the start and end of a line, from 0 at the left edge to 1 at the
  /// right; empty for a pen of one line. Reading it gives a copy.
  /// </summary>
  /// <exception cref="ArgumentException">There are fewer than two values, or they do not ascend from 0 to 1.</exception>
  public float[] CompoundArray {
    get => [.. _compound];
    set {
      ArgumentNullException.ThrowIfNull(value);
      this.ThrowIfShared();
      var isValid = value.Length >= 2 && (value.Length & 1) == 0;
      for (var i = 0; i < value.Length; ++i)
        isValid &= value[i] is >= 0 and <= 1 && (i == 0 || value[i] >= value[i - 1]);
      if (!isValid)
        throw new ArgumentException("Parameter is not valid.", nameof(value));
      _compound = [.. value];
    }
  }

  /// <summary>Whether the pen draws several lines side by side.</summary>
  internal bool IsCompound => _compound.Length > 0;

  /// <summary>Whether a line drawn with the pen has more than its plain body: an anchor, a custom cap or lines side by side.</summary>
  internal bool IsShaped => this.IsCompound || this.StartShape is not null || this.EndShape is not null;

  /// <summary>What the outline of a stroke this wide depends on.</summary>
  internal StrokeStyle Style(float width) => new(width, _startCap, _endCap, this.LineJoin, this.MiterLimit) { Inset = this.Alignment == PenAlignment.Inset, Compound = _compound };

  /// <summary>Sets the three caps at once.</summary>
  public void SetLineCap(LineCap startCap, LineCap endCap, DashCap dashCap) => (this.StartCap, this.EndCap, this.DashCap) = (startCap, endCap, dashCap);

  /// <summary>How corners join in <see cref="GraphicsPath.Widen(Pen)"/>; drawn lines join as the backend joins them.</summary>
  public LineJoin LineJoin { get; set; }

  /// <summary>Where the stroke of a closed figure lies in <see cref="GraphicsPath.Widen(Pen)"/>; drawn strokes are centred on the line.</summary>
  public PenAlignment Alignment { get; set; }

  /// <summary>How far a mitred corner of <see cref="GraphicsPath.Widen(Pen)"/> may reach, 10 by default as in GDI+; drawn corners join as the backend joins them.</summary>
  public float MiterLimit { get; set; } = 10;

  /// <summary>The kind of brush the pen was made from: <see cref="PenType.SolidColor"/> without one.</summary>
  public PenType PenType => this.Brush switch {
    HatchBrush => PenType.HatchFill,
    TextureBrush => PenType.TextureFill,
    PathGradientBrush => PenType.PathGradient,
    LinearGradientBrush => PenType.LinearGradient,
    _ => PenType.SolidColor,
  };

  private Affine _transform = Affine.Identity;

  /// <summary>
  /// A copy of the pen's own transform; setting it copies the matrix in. A stroke's width grows by its area scale, as
  /// by the graphics' transform; its shear and direction are left out.
  /// </summary>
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

  /// <summary>The width a stroke has before the graphics' transform: <see cref="Width"/> scaled by the pen's transform.</summary>
  internal float StrokeWidth => _transform.IsIdentity ? _width : _width * _transform.LineScale;

  /// <summary>Gives a shared system pen its colour after a theme change.</summary>
  internal void Refresh(Color color) => _color = color;

  /// <summary>The colour strokes are drawn in: the brush's, when the pen was made from one.</summary>
  internal Color Ink => this.Brush?.Solid ?? _color;

  private void ThrowIfShared() {
    if (this.IsShared)
      throw new ArgumentException("A shared pen of Pens or SystemPens cannot be changed.");
  }

  /// <inheritdoc/>
  public object Clone() => new Pen(_color, _width) {
    Brush = this.Brush, DashStyle = this.DashStyle, _pattern = _pattern is null ? null : [.. _pattern], DashOffset = this.DashOffset, DashCap = this.DashCap,
    _startCap = _startCap, _endCap = _endCap, _customStart = _customStart, _customEnd = _customEnd, _compound = _compound, LineJoin = this.LineJoin, Alignment = this.Alignment, MiterLimit = this.MiterLimit,
    _transform = _transform,
  };

  /// <summary>Does nothing: the pen holds no native resource.</summary>
  public void Dispose() => GC.SuppressFinalize(this);
}

/// <summary>GDI+'s <c>System.Drawing.StringFormat</c>: alignment, wrapping and trimming for <see cref="Graphics.DrawString(string, Font, Brush, RectangleF, StringFormat)"/>.</summary>
public sealed class StringFormat : IDisposable, ICloneable {
  /// <summary>Near alignment on both axes, wrapping at the layout box.</summary>
  public StringFormat() { }

  /// <summary>A format with the given flags.</summary>
  public StringFormat(StringFormatFlags options) => this.FormatFlags = options;

  /// <summary>A format with the given flags; the language is kept for imported code.</summary>
  public StringFormat(StringFormatFlags options, int language) => this.FormatFlags = options;

  /// <summary>A copy of <paramref name="format"/>.</summary>
  public StringFormat(StringFormat format) {
    ArgumentNullException.ThrowIfNull(format);
    this.Alignment = format.Alignment;
    this.LineAlignment = format.LineAlignment;
    this.FormatFlags = format.FormatFlags;
    this.Trimming = format.Trimming;
    this.HotkeyPrefix = format.HotkeyPrefix;
    this.IsTypographic = format.IsTypographic;
    this.FirstTabOffset = format.FirstTabOffset;
    _ranges = format._ranges;
    _tabStops = format._tabStops;
  }

  private float[] _tabStops = [];

  private CharacterRange[] _ranges = [];

  /// <summary>A new default format.</summary>
  public static StringFormat GenericDefault => new();

  /// <summary>A new typographic format: no wrapping padding, no clipping.</summary>
  public static StringFormat GenericTypographic => new(StringFormatFlags.FitBlackBox | StringFormatFlags.LineLimit | StringFormatFlags.NoClip) { Trimming = StringTrimming.None, IsTypographic = true };

  /// <summary>Whether the format came from <see cref="GenericTypographic"/>, which lays text out without room around it.</summary>
  internal bool IsTypographic { get; private init; }

  /// <summary>Horizontal alignment.</summary>
  public StringAlignment Alignment { get; set; }

  /// <summary>Vertical alignment.</summary>
  public StringAlignment LineAlignment { get; set; }

  /// <summary>The flags; <see cref="StringFormatFlags.NoWrap"/> keeps the text on one line.</summary>
  public StringFormatFlags FormatFlags { get; set; }

  /// <summary>How text that does not fit is cut.</summary>
  public StringTrimming Trimming { get; set; } = StringTrimming.Character;

  /// <summary>What an ampersand does.</summary>
  public HotkeyPrefix HotkeyPrefix { get; set; }

  /// <summary>
  /// Sets where tabs end: each stop is a distance from the one before it, the first from
  /// <paramref name="firstTabOffset"/>; past the last one its distance repeats. Text with tabs is drawn a line per hard
  /// break, not wrapped; in a path it is wrapped too.
  /// </summary>
  /// <exception cref="ArgumentException">The offset is negative.</exception>
  /// <exception cref="NotImplementedException">A stop is negative.</exception>
  public void SetTabStops(float firstTabOffset, float[] tabStops) {
    ArgumentNullException.ThrowIfNull(tabStops);
    if (firstTabOffset < 0)
      throw new ArgumentException($"Value of '{firstTabOffset}' is not valid for 'firstTabOffset'.", nameof(firstTabOffset));
    if (tabStops.AsSpan().ContainsAnyInRange(float.NegativeInfinity, -float.Epsilon))
      throw new NotImplementedException("A tab stop cannot be negative.");

    this.FirstTabOffset = firstTabOffset;
    _tabStops = (float[])tabStops.Clone();
  }

  /// <summary>The distances between the tab stops and, in <paramref name="firstTabOffset"/>, where they start.</summary>
  public float[] GetTabStops(out float firstTabOffset) {
    firstTabOffset = this.FirstTabOffset;
    return (float[])_tabStops.Clone();
  }

  internal ReadOnlySpan<float> TabStops => _tabStops;

  /// <summary>Where a tab at <paramref name="position"/> ends, both from the start of the line; without stops where it is.</summary>
  internal double NextTab(double position) {
    const double near = 1e-6;
    double stop = this.FirstTabOffset;
    foreach (var distance in _tabStops) {
      stop += distance;
      if (stop > position + near)
        return stop;
    }

    // Past the stops the last distance repeats, from the start of the line.
    double last = _tabStops is [.., var end] ? end : 0;
    return last > 0 ? (Math.Floor(position / last + near) + 1) * last : position;
  }

  internal float FirstTabOffset { get; private set; }

  /// <summary>The ranges <see cref="Graphics.MeasureCharacterRanges(string, Font, RectangleF, StringFormat)"/> measures, at most 32 as in GDI+.</summary>
  /// <exception cref="OverflowException">More than 32 ranges.</exception>
  public void SetMeasurableCharacterRanges(CharacterRange[] ranges) {
    ArgumentNullException.ThrowIfNull(ranges);
    if (ranges.Length > 32)
      throw new OverflowException("At most 32 character ranges can be measured at once.");
    _ranges = (CharacterRange[])ranges.Clone();
  }

  internal ReadOnlySpan<CharacterRange> Ranges => _ranges;

  /// <inheritdoc/>
  public object Clone() => new StringFormat(this);

  /// <summary>Does nothing: the format holds no native resource.</summary>
  public void Dispose() => GC.SuppressFinalize(this);
}

/// <summary>GDI+'s <c>System.Drawing.CharacterRange</c>: a run of characters in a string, from <see cref="First"/>.</summary>
public struct CharacterRange : IEquatable<CharacterRange> {
  /// <summary>The run of <paramref name="length"/> characters from <paramref name="first"/>.</summary>
  public CharacterRange(int first, int length) => (this.First, this.Length) = (first, length);

  /// <summary>The index of the first character.</summary>
  public int First { get; set; }

  /// <summary>How many characters.</summary>
  public int Length { get; set; }

  /// <inheritdoc/>
  public readonly bool Equals(CharacterRange other) => this.First == other.First && this.Length == other.Length;

  /// <inheritdoc/>
  public override readonly bool Equals(object? obj) => obj is CharacterRange other && this.Equals(other);

  /// <inheritdoc/>
  public override readonly int GetHashCode() => HashCode.Combine(this.First, this.Length);

  /// <summary>Whether both are the same run.</summary>
  public static bool operator ==(CharacterRange cr1, CharacterRange cr2) => cr1.Equals(cr2);

  /// <summary>Whether they differ.</summary>
  public static bool operator !=(CharacterRange cr1, CharacterRange cr2) => !cr1.Equals(cr2);
}
