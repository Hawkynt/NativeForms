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
public sealed class LinearGradientBrush : Brush {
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

  internal override Color Solid => Blend(this.LinearColors[0], this.LinearColors[^1], 0.5f);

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
    return (vertical ? GradientDirection.Vertical : GradientDirection.Horizontal, Blend(first, last, At(start)), Blend(first, last, At(end)));
  }

  private static Color Blend(Color a, Color b, float t) => Color.FromArgb(
    (int)MathF.Round(a.A + ((b.A - a.A) * t)), (int)MathF.Round(a.R + ((b.R - a.R) * t)),
    (int)MathF.Round(a.G + ((b.G - a.G) * t)), (int)MathF.Round(a.B + ((b.B - a.B) * t)));

  /// <inheritdoc/>
  public override object Clone() => new LinearGradientBrush(this.Rectangle, this.LinearColors[0], this.LinearColors[^1], this.Angle) { GammaCorrection = this.GammaCorrection };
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

  /// <summary>Kept for imported code; dashes end flat, as the backend ends a line.</summary>
  public DashCap DashCap { get; set; }

  /// <summary>The custom pattern a stroke is cut into, or empty for a solid or predefined one, which the surface draws.</summary>
  internal ReadOnlySpan<float> CustomPattern => this.DashStyle == DashStyle.Custom && _pattern is not null ? _pattern : default;

  /// <summary>Kept for imported code; lines end as the backend ends them.</summary>
  public LineCap StartCap { get; set; }

  /// <summary>Kept for imported code; lines end as the backend ends them.</summary>
  public LineCap EndCap { get; set; }

  /// <summary>Sets the three caps at once.</summary>
  public void SetLineCap(LineCap startCap, LineCap endCap, DashCap dashCap) => (this.StartCap, this.EndCap, this.DashCap) = (startCap, endCap, dashCap);

  /// <summary>Kept for imported code; corners join as the backend joins them.</summary>
  public LineJoin LineJoin { get; set; }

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
    StartCap = this.StartCap, EndCap = this.EndCap, LineJoin = this.LineJoin,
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
    _ranges = format._ranges;
  }

  private CharacterRange[] _ranges = [];

  /// <summary>A new default format.</summary>
  public static StringFormat GenericDefault => new() { Trimming = StringTrimming.Character };

  /// <summary>A new typographic format: no wrapping padding, no clipping.</summary>
  public static StringFormat GenericTypographic => new(StringFormatFlags.FitBlackBox | StringFormatFlags.LineLimit | StringFormatFlags.NoClip);

  /// <summary>Horizontal alignment.</summary>
  public StringAlignment Alignment { get; set; }

  /// <summary>Vertical alignment.</summary>
  public StringAlignment LineAlignment { get; set; }

  /// <summary>The flags; <see cref="StringFormatFlags.NoWrap"/> keeps the text on one line.</summary>
  public StringFormatFlags FormatFlags { get; set; }

  /// <summary>How text that does not fit is cut.</summary>
  public StringTrimming Trimming { get; set; }

  /// <summary>What an ampersand does.</summary>
  public HotkeyPrefix HotkeyPrefix { get; set; }

  /// <summary>The ranges <see cref="Graphics.MeasureCharacterRanges"/> measures, at most 32 as in GDI+.</summary>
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
