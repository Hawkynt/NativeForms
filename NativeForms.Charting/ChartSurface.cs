using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>How a surface runs from its back colour to its secondary one.</summary>
public enum ChartGradientStyle {
  /// <summary>One colour.</summary>
  None,

  /// <summary>From left to right.</summary>
  LeftRight,

  /// <summary>From top to bottom.</summary>
  TopBottom,

  /// <summary>From the middle to every edge.</summary>
  Center,

  /// <summary>From the upper left corner to the lower right one.</summary>
  DiagonalLeft,

  /// <summary>From the upper right corner to the lower left one.</summary>
  DiagonalRight,

  /// <summary>From the top to the secondary colour at half height and back.</summary>
  HorizontalCenter,

  /// <summary>From the left to the secondary colour at half width and back.</summary>
  VerticalCenter,
}

/// <summary>The gradient and shadow of a chart's surface; an element has one only once a setting of it is used.</summary>
internal sealed class ChartSurfaceStyle {
  public static readonly Color DefaultShadow = Color.FromArgb(128, 0, 0, 0);

  public ChartGradientStyle Gradient;
  public Color Secondary;
  public Color ShadowColor = DefaultShadow;
  public int ShadowOffset;
  public ChartLineStyle BorderDash;
  public ChartHatchStyle Hatch;
  public ChartBackImage? Image;

  public ChartBackImage OwnImage => this.Image ??= new();

  /// <summary>Whether something is drawn whatever the back colour.</summary>
  public bool Fills => this.Gradient != ChartGradientStyle.None || this.Hatch != ChartHatchStyle.None || !string.IsNullOrEmpty(this.Image?.Name);

  // A title's line; an area and a legend keep theirs themselves.
  public Color BorderColor;
  public int BorderWidth;
}

/// <summary>A chart element with a surface of its own: an area, a legend or a title, with a gradient and a shadow.</summary>
public abstract class ChartSurfaceElement : ChartNamedElement {
  /// <summary>The gradient and shadow, or <see langword="null"/> while the surface is a plain one.</summary>
  internal ChartSurfaceStyle? Surface { get; private protected set; }

  internal ChartSurfaceStyle OwnSurface => this.Surface ??= new();

  private protected void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }

  /// <summary>How the surface runs from its back colour to <see cref="BackSecondaryColor"/>.</summary>
  public ChartGradientStyle BackGradientStyle {
    get => this.Surface?.Gradient ?? default;
    set {
      if (this.BackGradientStyle == value)
        return;

      (this.Surface ??= new()).Gradient = value;
      this.Repaint();
    }
  }

  /// <summary>The far colour of the gradient; <see cref="Color.Empty"/> takes white.</summary>
  public Color BackSecondaryColor {
    get => this.Surface?.Secondary ?? default;
    set {
      if (this.BackSecondaryColor == value)
        return;

      (this.Surface ??= new()).Secondary = value;
      this.Repaint();
    }
  }

  /// <summary>The pattern of the surface, in its back colour over <see cref="BackSecondaryColor"/>; it takes the place of a gradient.</summary>
  public ChartHatchStyle BackHatchStyle {
    get => this.Surface?.Hatch ?? default;
    set {
      if (this.BackHatchStyle == value)
        return;

      (this.Surface ??= new()).Hatch = value;
      this.Repaint();
    }
  }

  /// <summary>The image over the surface: a name in <see cref="Chart.Images"/> or the path of a file; empty (the default) shows none, as does a file that cannot be read.</summary>
  public string BackImage {
    get => this.Surface?.Image?.Name ?? string.Empty;
    set {
      if (this.BackImage == (value ??= string.Empty))
        return;

      (this.Surface ??= new()).OwnImage.Name = value;
      this.Repaint();
    }
  }

  /// <summary>The colour of the image that lets the surface through; <see cref="Color.Empty"/> (the default) for none.</summary>
  public Color BackImageTransparentColor {
    get => this.Surface?.Image?.Transparent ?? default;
    set {
      if (this.BackImageTransparentColor == value)
        return;

      (this.Surface ??= new()).OwnImage.Transparent = value;
      this.Repaint();
    }
  }

  /// <summary>How the image fills the surface; repeated unless set.</summary>
  public ChartImageWrapMode BackImageWrapMode {
    get => this.Surface?.Image?.Wrap ?? default;
    set {
      if (this.BackImageWrapMode == value)
        return;

      (this.Surface ??= new()).OwnImage.Wrap = value;
      this.Repaint();
    }
  }

  /// <summary>Where an unscaled image lies.</summary>
  public ChartImageAlignmentStyle BackImageAlignment {
    get => this.Surface?.Image?.Alignment ?? default;
    set {
      if (this.BackImageAlignment == value)
        return;

      (this.Surface ??= new()).OwnImage.Alignment = value;
      this.Repaint();
    }
  }

  /// <summary>The colour of the shadow; half transparent black unless set.</summary>
  public Color ShadowColor {
    get => this.Surface?.ShadowColor ?? ChartSurfaceStyle.DefaultShadow;
    set {
      if (this.ShadowColor == value)
        return;

      (this.Surface ??= new()).ShadowColor = value;
      this.Repaint();
    }
  }

  /// <summary>How far the shadow falls to the right and down in pixels at 96 dpi; 0 (the default) draws none, a negative one falls to the other side.</summary>
  public int ShadowOffset {
    get => this.Surface?.ShadowOffset ?? 0;
    set {
      if (this.ShadowOffset == value)
        return;

      (this.Surface ??= new()).ShadowOffset = value;
      this.Repaint();
    }
  }

  /// <summary>How the line around the surface is broken.</summary>
  public ChartLineStyle BorderDashStyle {
    get => this.Surface?.BorderDash ?? default;
    set {
      if (this.BorderDashStyle == value)
        return;

      (this.Surface ??= new()).BorderDash = value;
      this.Repaint();
    }
  }
}

/// <summary>Paints the surfaces of a chart. Nothing here allocates.</summary>
internal static class SurfacePainter {
  /// <summary>The shadow, the fill, the image and the frame of an element.</summary>
  public static void Paint(IGraphics g, Chart? chart, Rectangle bounds, Color back, ChartSurfaceStyle? style, Color border, int borderWidth, int shadowOffset) {
    if (style is not null && shadowOffset != 0 && (back.A > 0 || style.Fills))
      g.DrawShadow(bounds, 0, new(shadowOffset, shadowOffset), Math.Max(1, Math.Abs(shadowOffset) / 2), style.ShadowColor);
    Fill(g, chart, bounds, back, style);
    if (borderWidth > 0)
      Frame(g, bounds, border, borderWidth, style?.BorderDash ?? default);
  }

  /// <summary>The colour, gradient or pattern of a surface, and its image over it.</summary>
  public static void Fill(IGraphics g, Chart? chart, Rectangle bounds, Color back, ChartSurfaceStyle? style) {
    if (style is { Hatch: not ChartHatchStyle.None } && bounds is { Width: > 0, Height: > 0 }) {
      ReadOnlySpan<Point> corners = [bounds.Location, new(bounds.Right, bounds.Top), new(bounds.Right, bounds.Bottom), new(bounds.Left, bounds.Bottom)];
      PointPainter.Hatch(g, corners, back, style.Hatch, style.Secondary);
    } else
      Fill(g, bounds, back, style?.Gradient ?? default, style?.Secondary ?? default);
    if (style?.Image is { } image)
      ImagePainter.Fill(g, chart, bounds, image);
  }

  /// <summary>The box around some points.</summary>
  public static Rectangle BoxOf(ReadOnlySpan<Point> corners) {
    int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
    foreach (var corner in corners) {
      left = Math.Min(left, corner.X);
      top = Math.Min(top, corner.Y);
      right = Math.Max(right, corner.X);
      bottom = Math.Max(bottom, corner.Y);
    }

    return corners.IsEmpty ? default : Rectangle.FromLTRB(left, top, right, bottom);
  }

  /// <summary>A colour, or a gradient as DataVisualization runs it.</summary>
  public static void Fill(IGraphics g, Rectangle bounds, Color back, ChartGradientStyle gradient, Color secondary) {
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;
    if (gradient == ChartGradientStyle.None) {
      if (!back.IsEmpty)
        g.FillRectangle(back, bounds);
      return;
    }

    if (back.IsEmpty)
      back = Color.Transparent;
    if (secondary.IsEmpty)
      secondary = Color.White;
    switch (gradient) {
      case ChartGradientStyle.LeftRight:
        g.FillGradient(back, secondary, bounds, GradientDirection.Horizontal);
        break;
      case ChartGradientStyle.TopBottom:
        g.FillGradient(back, secondary, bounds, GradientDirection.Vertical);
        break;
      case ChartGradientStyle.HorizontalCenter: {
        var half = bounds.Height / 2;
        g.FillGradient(back, secondary, bounds with { Height = half }, GradientDirection.Vertical);
        g.FillGradient(secondary, back, new(bounds.X, bounds.Y + half, bounds.Width, bounds.Height - half), GradientDirection.Vertical);
        break;
      }
      case ChartGradientStyle.VerticalCenter: {
        var half = bounds.Width / 2;
        g.FillGradient(back, secondary, bounds with { Width = half }, GradientDirection.Horizontal);
        g.FillGradient(secondary, back, new(bounds.X + half, bounds.Y, bounds.Width - half, bounds.Height), GradientDirection.Horizontal);
        break;
      }
      case ChartGradientStyle.Center:
        FillFromCenter(g, bounds, back, secondary);
        break;
      default:
        FillDiagonal(g, bounds, back, secondary, gradient == ChartGradientStyle.DiagonalRight);
        break;
    }
  }

  /// <summary>As <see cref="Fill(IGraphics, Rectangle, Color, ChartGradientStyle, Color)"/> for any polygon: the gradient runs over the box around it.</summary>
  public static void FillPolygon(IGraphics g, ReadOnlySpan<Point> corners, Color back, ChartGradientStyle gradient, Color secondary) {
    if (gradient == ChartGradientStyle.None) {
      g.FillPolygon(back, corners);
      return;
    }

    var bounds = BoxOf(corners);
    if (bounds.Width <= 0 || bounds.Height <= 0)
      return;

    if (secondary.IsEmpty)
      secondary = Color.White;
    ReadOnlySpan<int> lengths = [corners.Length];
    if (gradient == ChartGradientStyle.Center) {
      const int side = 48;
      Span<int> tile = stackalloc int[side * side];
      for (var y = 0; y < side; ++y)
        for (var x = 0; x < side; ++x) {
          double dx = (x + 0.5) / side * 2 - 1, dy = (y + 0.5) / side * 2 - 1;
          tile[y * side + x] = Mix(back, secondary, Math.Min(1, Math.Sqrt(dx * dx + dy * dy))).ToArgb();
        }

      g.FillPath(new PixelPattern(tile, side, side, new((float)bounds.Width / side, 0, 0, (float)bounds.Height / side, bounds.X, bounds.Y)), corners, lengths);
      return;
    }

    const int steps = 256;
    Span<int> ramp = stackalloc int[steps];
    var there = gradient is ChartGradientStyle.HorizontalCenter or ChartGradientStyle.VerticalCenter;
    for (var i = 0; i < steps; ++i) {
      var share = i / (steps - 1.0);
      ramp[i] = Mix(back, secondary, there ? 1 - Math.Abs(2 * share - 1) : share).ToArgb();
    }

    var run = gradient switch {
      ChartGradientStyle.LeftRight or ChartGradientStyle.VerticalCenter => new Matrix3x2((float)bounds.Width / steps, 0, 0, bounds.Height, bounds.X, bounds.Y),
      ChartGradientStyle.TopBottom or ChartGradientStyle.HorizontalCenter => new Matrix3x2(0, (float)bounds.Height / steps, bounds.Width, 0, bounds.X, bounds.Y),
      _ => Diagonal(bounds, steps, gradient == ChartGradientStyle.DiagonalRight),
    };
    g.FillPath(new PixelPattern(ramp, steps, 1, run), corners, lengths);
  }

  /// <summary>The frame of a surface.</summary>
  public static void Frame(IGraphics g, Rectangle bounds, Color color, int width, ChartLineStyle dash) {
    if (dash == ChartLineStyle.Solid) {
      g.DrawRectangle(color, bounds, width);
      return;
    }

    Span<Point> corners = [bounds.Location, new(bounds.Right - 1, bounds.Top), new(bounds.Right - 1, bounds.Bottom - 1), new(bounds.Left, bounds.Bottom - 1)];
    g.DrawPolygon(color, corners, width, Chart.ToDash(dash));
  }

  /// <summary>Rings of the rectangle's shape around its middle, at most 128 of them.</summary>
  private static void FillFromCenter(IGraphics g, Rectangle bounds, Color middle, Color edge) {
    var reach = (Math.Min(bounds.Width, bounds.Height) + 1) / 2;
    var rings = Math.Min(128, reach);
    var outer = bounds;
    for (var i = 0; i < rings; ++i) {
      var share = (double)(i + 1) / rings;
      var x = i == rings - 1 ? bounds.Width / 2 : (int)(bounds.Width * share / 2);
      var y = i == rings - 1 ? bounds.Height / 2 : (int)(bounds.Height * share / 2);
      var inner = new Rectangle(bounds.X + x, bounds.Y + y, bounds.Width - 2 * x, bounds.Height - 2 * y);
      var color = Mix(edge, middle, rings == 1 ? 1 : (double)i / (rings - 1));
      if (i == rings - 1) {
        g.FillRectangle(color, outer);
        break;
      }

      Strip(new(outer.X, outer.Y, outer.Width, inner.Y - outer.Y));
      Strip(new(outer.X, inner.Bottom, outer.Width, outer.Bottom - inner.Bottom));
      Strip(new(outer.X, inner.Y, inner.X - outer.X, inner.Height));
      Strip(new(inner.Right, inner.Y, outer.Right - inner.Right, inner.Height));
      outer = inner;

      void Strip(Rectangle strip) {
        if (strip is { Width: > 0, Height: > 0 })
          g.FillRectangle(color, strip);
      }
    }
  }

  /// <summary>A gradient across the diagonal: its lines run parallel to the other one.</summary>
  private static void FillDiagonal(IGraphics g, Rectangle bounds, Color start, Color end, bool fromRight) {
    const int steps = 256;
    Span<int> ramp = stackalloc int[steps];
    for (var i = 0; i < steps; ++i)
      ramp[i] = Mix(start, end, i / (steps - 1.0)).ToArgb();

    ReadOnlySpan<Point> corners = [bounds.Location, new(bounds.Right, bounds.Top), new(bounds.Right, bounds.Bottom), new(bounds.Left, bounds.Bottom)];
    g.FillPath(new PixelPattern(ramp, steps, 1, Diagonal(bounds, steps, fromRight)), corners, [4]);
  }

  /// <summary>Lays a row of <paramref name="steps"/> colours along the diagonal of a rectangle.</summary>
  private static Matrix3x2 Diagonal(Rectangle bounds, int steps, bool fromRight) {
    // The direction in which both corners beside the start lie equally far along.
    double width = bounds.Width, height = bounds.Height;
    var diagonal = Math.Sqrt(width * width + height * height);
    var (across, down) = ((fromRight ? -height : height) / diagonal, width / diagonal);
    var length = 2 * width * height / diagonal;
    var origin = new Vector2(fromRight ? bounds.Right : bounds.X, bounds.Y);
    var unit = length / steps;
    // The row of the ramp repeats sideways, so its height only has to be large.
    return new Matrix3x2((float)(across * unit), (float)(down * unit), (float)(-down * diagonal), (float)(across * diagonal), origin.X, origin.Y);
  }

  /// <summary>A colour between two, alpha included.</summary>
  internal static Color Mix(Color from, Color to, double share) => Color.FromArgb(
    Between(from.A, to.A, share), Between(from.R, to.R, share), Between(from.G, to.G, share), Between(from.B, to.B, share));

  private static int Between(byte from, byte to, double share) => (int)Math.Round(from + (to - from) * share);
}
