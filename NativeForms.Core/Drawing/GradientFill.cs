using System.Drawing;

namespace Hawkynt.NativeForms.Drawing;

/// <summary>A colour at a place of a gradient.</summary>
/// <param name="Color">The colour.</param>
/// <param name="Offset">The place: 0 at the start, 1 at the end.</param>
public readonly record struct GradientStop(Color Color, float Offset);

/// <summary>What a gradient shows beyond its ends.</summary>
public enum GradientSpread {
  /// <summary>The colour of that end.</summary>
  Pad,

  /// <summary>The gradient backwards, then forwards again.</summary>
  Reflect,

  /// <summary>The gradient from its start again.</summary>
  Repeat,
}

/// <summary>
/// A gradient that fills a <see cref="ShapeBox"/>. Its points are parts of the shape: (0, 0) is the upper-left corner of its
/// bounds and (1, 1) the lower-right one. It never changes, so shapes can share it.
/// </summary>
public abstract class GradientFill {
  /// <summary>The steps between the start and the end a surface tells apart.</summary>
  internal const int RampSize = 1024;

  private readonly GradientStop[] _stops;

  private protected GradientFill(GradientStop[] stops) {
    ArgumentNullException.ThrowIfNull(stops);
    foreach (var stop in stops)
      if (float.IsNaN(stop.Offset))
        throw new ArgumentException("The offset of a stop is not a number.", nameof(stops));

    // Stops at one place keep their order: that is a hard edge.
    _stops = new GradientStop[stops.Length];
    for (var i = 0; i < stops.Length; ++i) {
      var at = i;
      for (; at > 0 && _stops[at - 1].Offset > stops[i].Offset; --at)
        _stops[at] = _stops[at - 1];
      _stops[at] = stops[i];
    }
  }

  /// <summary>The colours by their place.</summary>
  public IReadOnlyList<GradientStop> Stops => _stops;

  /// <summary>What is beyond the ends.</summary>
  public GradientSpread Spread { get; init; }

  /// <summary>Prepares for a shape's bounds.</summary>
  internal abstract Measure MeasureIn(RectangleF bounds);

  /// <summary>The colours from the start to the end, as 0xAARRGGBB with straight alpha, blended channel by channel as WPF does.</summary>
  /// <param name="ramp"><see cref="RampSize"/> + 1 places.</param>
  internal void WriteRamp(Span<int> ramp) {
    if (_stops.Length == 0) {
      ramp.Clear();
      return;
    }

    var next = 0;
    for (var i = 0; i <= RampSize; ++i) {
      var at = (float)i / RampSize;
      while (next < _stops.Length && _stops[next].Offset <= at)
        ++next;
      // The start shows the first of several stops there, every other place the last.
      if (i == 0 && _stops[0].Offset == 0)
        next = 1;
      if (next == 0 || next == _stops.Length) {
        ramp[i] = _stops[Math.Max(0, next - 1)].Color.ToArgb();
        continue;
      }

      var (from, to) = (_stops[next - 1], _stops[next]);
      var part = to.Offset > from.Offset ? (at - from.Offset) / (to.Offset - from.Offset) : 0;
      ramp[i] = Color.FromArgb(Mix(from.Color.A, to.Color.A, part), Mix(from.Color.R, to.Color.R, part), Mix(from.Color.G, to.Color.G, part), Mix(from.Color.B, to.Color.B, part)).ToArgb();
    }

    static int Mix(int from, int to, float part) => (int)(from + ((to - from) * part) + 0.5f);
  }

  /// <summary>The place in the ramp a distance along the gradient has.</summary>
  internal int Step(double along) {
    along = this.Spread switch {
      GradientSpread.Repeat => along - Math.Floor(along),
      GradientSpread.Reflect => 1 - Math.Abs(along - (2 * Math.Floor(along / 2)) - 1),
      _ => along,
    };
    return along > 0 ? (int)((Math.Min(along, 1) * RampSize) + 0.5) : 0;
  }

  /// <summary>A gradient in the bounds of a shape: the distance along it at a point is <c>x·X + y·Y + Start</c>, or on rings.</summary>
  /// <param name="X">What a pixel to the right adds.</param>
  /// <param name="Y">What a pixel down adds.</param>
  /// <param name="Start">The distance at the origin.</param>
  /// <param name="Rings">The rings; <see langword="null"/> for a gradient along a line.</param>
  internal readonly record struct Measure(double X, double Y, double Start, Rings? Rings) {
    /// <summary>The distance along the gradient at a point.</summary>
    internal double At(double x, double y) => this.Rings is { } rings ? rings.At(x, y) : (x * this.X) + (y * this.Y) + this.Start;
  }

  /// <summary>The rings of a radial gradient: an ellipse, and the point within it they start from as part of its radii.</summary>
  internal readonly record struct Rings(double CenterX, double CenterY, double RadiusX, double RadiusY, double FocusX, double FocusY) {
    internal double At(double x, double y) {
      if (this.RadiusX <= 0 || this.RadiusY <= 0)
        return 1;

      // How far from the focus to the circle's edge the point is, where the ellipse is the circle of radius 1.
      var (dx, dy) = (((x - this.CenterX) / this.RadiusX) - this.FocusX, ((y - this.CenterY) / this.RadiusY) - this.FocusY);
      var length = (dx * dx) + (dy * dy);
      if (length == 0)
        return 0;

      var toward = (this.FocusX * dx) + (this.FocusY * dy);
      var inside = 1 - (this.FocusX * this.FocusX) - (this.FocusY * this.FocusY);
      return length / (Math.Sqrt((toward * toward) + (length * inside)) - toward);
    }
  }
}

/// <summary>A gradient along a line; its bands are perpendicular to it.</summary>
public sealed class LinearGradientFill : GradientFill {
  /// <summary>A gradient from one point to another.</summary>
  /// <param name="start">Where it starts, as part of the shape.</param>
  /// <param name="end">Where it ends.</param>
  /// <param name="stops">Its colours.</param>
  public LinearGradientFill(PointF start, PointF end, params GradientStop[] stops) : base(stops) => (this.Start, this.End) = (start, end);

  /// <summary>Where it starts, as part of the shape.</summary>
  public PointF Start { get; }

  /// <summary>Where it ends, as part of the shape.</summary>
  public PointF End { get; }

  /// <inheritdoc/>
  internal override Measure MeasureIn(RectangleF bounds) {
    double x = bounds.X + (this.Start.X * bounds.Width), y = bounds.Y + (this.Start.Y * bounds.Height);
    double dx = (this.End.X - this.Start.X) * bounds.Width, dy = (this.End.Y - this.Start.Y) * bounds.Height;
    var length = (dx * dx) + (dy * dy);
    // Without a length it is over at once.
    return length <= 0 ? new(0, 0, 1, null) : new(dx / length, dy / length, -((x * dx) + (y * dy)) / length, null);
  }
}

/// <summary>A gradient in rings, from a point to an ellipse around it.</summary>
public sealed class RadialGradientFill : GradientFill {
  /// <summary>A gradient from a point to an ellipse.</summary>
  /// <param name="center">The centre of the ellipse, as part of the shape.</param>
  /// <param name="origin">Where the gradient starts; it is kept within the ellipse.</param>
  /// <param name="radiusX">Half the width of the ellipse, as part of the shape's width.</param>
  /// <param name="radiusY">Half the height of the ellipse, as part of the shape's height.</param>
  /// <param name="stops">Its colours.</param>
  public RadialGradientFill(PointF center, PointF origin, float radiusX, float radiusY, params GradientStop[] stops) : base(stops)
    => (this.Center, this.Origin, this.RadiusX, this.RadiusY) = (center, origin, radiusX, radiusY);

  /// <summary>The centre of the ellipse, as part of the shape.</summary>
  public PointF Center { get; }

  /// <summary>Where the gradient starts, as part of the shape.</summary>
  public PointF Origin { get; }

  /// <summary>Half the width of the ellipse, as part of the shape's width.</summary>
  public float RadiusX { get; }

  /// <summary>Half the height of the ellipse, as part of the shape's height.</summary>
  public float RadiusY { get; }

  /// <inheritdoc/>
  internal override Measure MeasureIn(RectangleF bounds) {
    double x = this.RadiusX > 0 ? (this.Origin.X - this.Center.X) / this.RadiusX : 0, y = this.RadiusY > 0 ? (this.Origin.Y - this.Center.Y) / this.RadiusY : 0;
    var distance = Math.Sqrt((x * x) + (y * y));
    if (distance > 0.999)
      (x, y) = (x / distance * 0.999, y / distance * 0.999);
    return new(0, 0, 0, new(bounds.X + (this.Center.X * bounds.Width), bounds.Y + (this.Center.Y * bounds.Height), this.RadiusX * bounds.Width, this.RadiusY * bounds.Height, x, y));
  }
}
