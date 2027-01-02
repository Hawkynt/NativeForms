using System.Buffers;
using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>The pattern a surface is drawn in: the back colour over the secondary one.</summary>
public enum ChartHatchStyle : byte {
  /// <summary>No pattern.</summary>
  None,

  /// <summary>Horizontal.</summary>
  Horizontal,

  /// <summary>Vertical.</summary>
  Vertical,

  /// <summary>Forward diagonal.</summary>
  ForwardDiagonal,

  /// <summary>Backward diagonal.</summary>
  BackwardDiagonal,

  /// <summary>Cross.</summary>
  Cross,

  /// <summary>Diagonal cross.</summary>
  DiagonalCross,

  /// <summary>5 percent of the pixels in the back colour.</summary>
  Percent05,

  /// <summary>10 percent of the pixels in the back colour.</summary>
  Percent10,

  /// <summary>20 percent of the pixels in the back colour.</summary>
  Percent20,

  /// <summary>25 percent of the pixels in the back colour.</summary>
  Percent25,

  /// <summary>30 percent of the pixels in the back colour.</summary>
  Percent30,

  /// <summary>40 percent of the pixels in the back colour.</summary>
  Percent40,

  /// <summary>50 percent of the pixels in the back colour.</summary>
  Percent50,

  /// <summary>60 percent of the pixels in the back colour.</summary>
  Percent60,

  /// <summary>70 percent of the pixels in the back colour.</summary>
  Percent70,

  /// <summary>75 percent of the pixels in the back colour.</summary>
  Percent75,

  /// <summary>80 percent of the pixels in the back colour.</summary>
  Percent80,

  /// <summary>90 percent of the pixels in the back colour.</summary>
  Percent90,

  /// <summary>Light downward diagonal.</summary>
  LightDownwardDiagonal,

  /// <summary>Light upward diagonal.</summary>
  LightUpwardDiagonal,

  /// <summary>Dark downward diagonal.</summary>
  DarkDownwardDiagonal,

  /// <summary>Dark upward diagonal.</summary>
  DarkUpwardDiagonal,

  /// <summary>Wide downward diagonal.</summary>
  WideDownwardDiagonal,

  /// <summary>Wide upward diagonal.</summary>
  WideUpwardDiagonal,

  /// <summary>Light vertical.</summary>
  LightVertical,

  /// <summary>Light horizontal.</summary>
  LightHorizontal,

  /// <summary>Narrow vertical.</summary>
  NarrowVertical,

  /// <summary>Narrow horizontal.</summary>
  NarrowHorizontal,

  /// <summary>Dark vertical.</summary>
  DarkVertical,

  /// <summary>Dark horizontal.</summary>
  DarkHorizontal,

  /// <summary>Dashed downward diagonal.</summary>
  DashedDownwardDiagonal,

  /// <summary>Dashed upward diagonal.</summary>
  DashedUpwardDiagonal,

  /// <summary>Dashed horizontal.</summary>
  DashedHorizontal,

  /// <summary>Dashed vertical.</summary>
  DashedVertical,

  /// <summary>Small confetti.</summary>
  SmallConfetti,

  /// <summary>Large confetti.</summary>
  LargeConfetti,

  /// <summary>Zig zag.</summary>
  ZigZag,

  /// <summary>Wave.</summary>
  Wave,

  /// <summary>Diagonal brick.</summary>
  DiagonalBrick,

  /// <summary>Horizontal brick.</summary>
  HorizontalBrick,

  /// <summary>Weave.</summary>
  Weave,

  /// <summary>Plaid.</summary>
  Plaid,

  /// <summary>Divot.</summary>
  Divot,

  /// <summary>Dotted grid.</summary>
  DottedGrid,

  /// <summary>Dotted diamond.</summary>
  DottedDiamond,

  /// <summary>Shingle.</summary>
  Shingle,

  /// <summary>Trellis.</summary>
  Trellis,

  /// <summary>Sphere.</summary>
  Sphere,

  /// <summary>Small grid.</summary>
  SmallGrid,

  /// <summary>Small checker board.</summary>
  SmallCheckerBoard,

  /// <summary>Large checker board.</summary>
  LargeCheckerBoard,

  /// <summary>Outlined diamond.</summary>
  OutlinedDiamond,

  /// <summary>Solid diamond.</summary>
  SolidDiamond,
}

/// <summary>
/// What a series or a point sets of its look beyond its colour. Neither has one before such a setting is used, so
/// ten thousand plain points carry nothing for it. A point's unset values are those of its series.
/// </summary>
internal sealed class ChartLook {
  public ChartGradientStyle? Gradient;
  public ChartHatchStyle? Hatch;
  public Color? Secondary, BorderColor, MarkerColor, MarkerBorderColor, LabelForeColor, LabelBackColor, LabelBorderColor, ShadowColor;
  public int? BorderWidth, MarkerSize, MarkerBorderWidth, MarkerStep, LabelAngle, LabelBorderWidth, ShadowOffset;
  public ChartLineStyle? BorderDash, LabelBorderDash;
  public Font? Font;
  public string? LabelFormat, Label, AxisLabel, MarkerImage;
  public Color? MarkerImageTransparent;
  public ChartBackImage? Image;
  public ChartSmartLabelStyle? SmartLabels;
  public EmptyPointHolder? Empty;

  public ChartBackImage OwnImage => this.Image ??= new();

  public ChartBarDrawingStyle? Drawing;
  public ChartLabelPlacement? LabelPlacement;
  public ChartPieLabelStyle? PieLabels;
  public bool? Exploded;
  public ChartCustomProperties? Custom;
  public string? LegendToolTip, LabelToolTip;
  public bool? InLegend;
  public ChartColorPalette Palette = ChartColorPalette.Custom;

  public ChartLook Clone() {
    var copy = (ChartLook)this.MemberwiseClone();
    copy.Custom = this.Custom?.Clone();
    if (this.Image is { } image)
      copy.Image = new() { Name = image.Name, Transparent = image.Transparent, Wrap = image.Wrap, Alignment = image.Alignment };
    return copy;
  }

  /// <summary>Whether a surface is more than one colour.</summary>
  public bool FillsPlain => this.Image is null && this.Gradient is null or ChartGradientStyle.None && this.Hatch is null or ChartHatchStyle.None;
}

/// <summary>Paints the shapes of points in the look of their series and themselves. Nothing here allocates.</summary>
internal static class PointPainter {
  /// <summary>An upright or lying rectangle: shadow, fill, frame.</summary>
  public static void Bar(IGraphics g, ChartRenderContext context, Rectangle box, Color color, ChartSeries series, ChartPoint point) {
    if (context.Scene is { } scene) {
      scene.Graphics.IsRound = point.DrawingStyle == ChartBarDrawingStyle.Cylinder;
      if (point.BackHatchStyle == ChartHatchStyle.None && point.BackGradientStyle != ChartGradientStyle.None)
        color = ShapeRenderer.Mix(color, point.BackSecondaryColor.IsEmpty ? Color.White : point.BackSecondaryColor, 0.5);
      g.FillRectangle(color, box);
      scene.Graphics.IsRound = false;
      if (!point.BorderColor.IsEmpty)
        Frame(g, context, box, point.BorderColor, point.BorderWidth, point.BorderDashStyle);
      return;
    }

    if (series.Look is null && point.Look is null && series.OptionsOrDefault.DrawingStyle == ChartBarDrawingStyle.Default) {
      g.FillRectangle(color, box);
      if (!series.BorderColor.IsEmpty)
        Frame(g, context, box, series.BorderColor, series.LineWidth, series.LineStyle);
      return;
    }

    if (series.ShadowOffset != 0 && box is { Width: > 0, Height: > 0 }) {
      var offset = Scaled(context, series.ShadowOffset);
      g.DrawShadow(box, 0, new(offset, offset), Math.Max(1, Math.Abs(offset) / 2), series.ShadowColor);
    }

    if (point.BackHatchStyle != ChartHatchStyle.None) {
      Span<Point> corners = [box.Location, new(box.Right, box.Top), new(box.Right, box.Bottom), new(box.Left, box.Bottom)];
      Hatch(g, corners, color, point);
    } else
      SurfacePainter.Fill(g, box, color, point.BackGradientStyle, point.BackSecondaryColor);

    if (point.HasBackImage)
      ImagePainter.Fill(g, context.Chart, box, point.BackImage, point.BackImageTransparentColor, point.BackImageWrapMode, point.BackImageAlignment);
    Shade(g, box, point.DrawingStyle, !context.IsHorizontal);
    if (!point.BorderColor.IsEmpty)
      Frame(g, context, box, point.BorderColor, point.BorderWidth, point.BorderDashStyle);
  }

  /// <summary>Shades a bar over its fill, ported from DataVisualization's DrawRectangleBarStyle (THIRD-PARTY-NOTICE.DataVisualization.txt).</summary>
  private static void Shade(IGraphics g, Rectangle box, ChartBarDrawingStyle style, bool upright) {
    if (style == ChartBarDrawingStyle.Default || box.Width <= 0 || box.Height <= 0)
      return;

    var light = Color.FromArgb(120, Color.White);
    var clear = Color.FromArgb(0, Color.White);
    var direction = upright ? GradientDirection.Horizontal : GradientDirection.Vertical;
    var narrow = Math.Min(box.Width, box.Height);
    switch (style) {
      case ChartBarDrawingStyle.Cylinder: {
        // Lit a third of the way across.
        var lit = (int)Math.Round((upright ? box.Width : box.Height) * 0.3);
        var (near, far) = upright
          ? (box with { Width = lit }, Rectangle.FromLTRB(box.X + lit, box.Y, box.Right, box.Bottom))
          : (box with { Height = lit }, Rectangle.FromLTRB(box.X, box.Y + lit, box.Right, box.Bottom));
        if (lit > 0)
          g.FillGradient(clear, light, near, direction);
        g.FillGradient(light, Color.FromArgb(150, Color.Black), far, direction);
        break;
      }
      case ChartBarDrawingStyle.Emboss: {
        var edge = narrow < 6 ? 1 : narrow < 15 ? 2 : 3;
        g.FillPolygon(Color.FromArgb(100, Color.White), [
          new(box.Left, box.Bottom), box.Location, new(box.Right, box.Top),
          new(box.Right - edge, box.Top + edge), new(box.Left + edge, box.Top + edge), new(box.Left + edge, box.Bottom - edge),
        ]);
        g.FillPolygon(Color.FromArgb(80, Color.Black), [
          new(box.Right, box.Top), new(box.Right, box.Bottom), new(box.Left, box.Bottom),
          new(box.Left + edge, box.Bottom - edge), new(box.Right - edge, box.Bottom - edge), new(box.Right - edge, box.Top + edge),
        ]);
        break;
      }
      case ChartBarDrawingStyle.LightToDark: {
        var edge = narrow < 6 ? 2 : narrow < 15 ? 3 : 4;
        var inner = Rectangle.Inflate(box, -edge, -edge);
        var third = (upright ? inner.Height : inner.Width) / 3;
        if (third <= 0 || inner.Width <= 0 || inner.Height <= 0)
          break;

        var dark = Color.FromArgb(80, Color.Black);
        var none = Color.FromArgb(0, Color.Black);
        if (upright) {
          g.FillGradient(light, clear, inner with { Height = third }, GradientDirection.Vertical);
          g.FillGradient(none, dark, inner with { Y = inner.Bottom - third, Height = third }, GradientDirection.Vertical);
        } else {
          g.FillGradient(clear, light, inner with { X = inner.Right - third, Width = third }, GradientDirection.Horizontal);
          g.FillGradient(dark, none, inner with { Width = third }, GradientDirection.Horizontal);
        }

        break;
      }
      default: {
        // Three faces: the far side of the ridge and both ends.
        var size = Math.Min(narrow / 2, (upright ? box.Height : box.Width) / 2);
        var side = Color.FromArgb(90, Color.Black);
        var end = Color.FromArgb(50, Color.Black);
        var ridge = Color.FromArgb(40, Color.White);
        Point from, to;
        if (upright) {
          from = new(box.X + box.Width / 2, box.Y + size);
          to = new(from.X, box.Bottom - size);
          g.FillPolygon(side, [from, to, new(box.Right, box.Bottom), new(box.Right, box.Top)]);
          g.FillPolygon(end, [box.Location, from, new(box.Right, box.Top)]);
          g.FillPolygon(end, [new(box.Left, box.Bottom), to, new(box.Right, box.Bottom)]);
          g.DrawPolyline(ridge, [box.Location, from, new(box.Right, box.Top)]);
          g.DrawPolyline(ridge, [new(box.Left, box.Bottom), to, new(box.Right, box.Bottom)]);
        } else {
          from = new(box.X + size, box.Y + box.Height / 2);
          to = new(box.Right - size, from.Y);
          g.FillPolygon(side, [from, to, new(box.Right, box.Bottom), new(box.Left, box.Bottom)]);
          g.FillPolygon(end, [new(box.Right, box.Top), to, new(box.Right, box.Bottom)]);
          g.FillPolygon(end, [box.Location, from, new(box.Left, box.Bottom)]);
          g.DrawPolyline(ridge, [new(box.Right, box.Top), to, new(box.Right, box.Bottom)]);
          g.DrawPolyline(ridge, [box.Location, from, new(box.Left, box.Bottom)]);
        }

        g.DrawLine(ridge, from.X, from.Y, to.X, to.Y);
        break;
      }
    }
  }

  /// <summary>Fills a polygon (an area, a slice) in the look of <paramref name="point"/>, or of the series without one.</summary>
  public static void Polygon(IGraphics g, ReadOnlySpan<Point> corners, Color color, ChartSeries series, ChartPoint? point = null) {
    if (corners.Length < 3)
      return;

    if (IsPlain(series, point)) {
      g.FillPolygon(color, corners);
      return;
    }

    if ((point?.BackHatchStyle ?? series.BackHatchStyle) is not ChartHatchStyle.None)
      Hatch(g, corners, color, point, series);
    else
      SurfacePainter.FillPolygon(g, corners, color, point?.BackGradientStyle ?? series.BackGradientStyle, point?.BackSecondaryColor ?? series.BackSecondaryColor);
    if (point?.HasBackImage ?? series.Look?.Image is not null)
      ImagePainter.FillPolygon(g, series.Chart, corners, point?.BackImage ?? series.BackImage, point?.BackImageTransparentColor ?? series.BackImageTransparentColor,
        point?.BackImageWrapMode ?? series.BackImageWrapMode, point?.BackImageAlignment ?? series.BackImageAlignment);
  }

  /// <summary>Whether <see cref="Polygon"/> fills in one colour.</summary>
  public static bool IsPlain(ChartSeries series, ChartPoint? point) => (point?.Look?.FillsPlain ?? true) && (series.Look?.FillsPlain ?? true);

  /// <summary>The shadow of a polygon or, open, of a line.</summary>
  public static void Shadow(IGraphics g, ChartRenderContext context, ReadOnlySpan<Point> points, ChartSeries series, bool filled) {
    if (series.ShadowOffset == 0 || points.Length < 2 || context.Scene is not null)
      return;

    var offset = Scaled(context, series.ShadowOffset);
    var moved = ArrayPool<Point>.Shared.Rent(points.Length);
    for (var i = 0; i < points.Length; ++i)
      moved[i] = new(points[i].X + offset, points[i].Y + offset);
    if (filled)
      g.FillPolygon(series.ShadowColor, moved.AsSpan(0, points.Length));
    else
      g.DrawPolyline(series.ShadowColor, moved.AsSpan(0, points.Length), context.Scale(series.LineWidth), series.Dash);
    ArrayPool<Point>.Shared.Return(moved);
  }

  /// <summary>The line around a rectangle.</summary>
  public static void Frame(IGraphics g, ChartRenderContext context, Rectangle box, Color color, int width, ChartLineStyle dash) {
    if (width > 0)
      SurfacePainter.Frame(g, box, color, context.Scale(width), dash);
  }

  private static void Hatch(IGraphics g, ReadOnlySpan<Point> corners, Color color, ChartPoint? point, ChartSeries? series = null)
    => Hatch(g, corners, color, point?.BackHatchStyle ?? series!.BackHatchStyle, point?.BackSecondaryColor ?? series!.BackSecondaryColor);

  /// <summary>Fills a polygon with a pattern; an empty secondary colour takes white.</summary>
  public static void Hatch(IGraphics g, ReadOnlySpan<Point> corners, Color color, ChartHatchStyle style, Color secondary) {
    Span<int> tile = stackalloc int[64];
    HatchTiles.Write((int)style - 1, color, secondary.IsEmpty ? Color.White : secondary, tile);
    ReadOnlySpan<int> lengths = [corners.Length];
    g.FillPath(new PixelPattern(tile, 8, 8, Matrix3x2.Identity), corners, lengths);
  }

  /// <summary>A length that may be negative in device pixels.</summary>
  private static int Scaled(ChartRenderContext context, int length) => Math.Sign(length) * context.Scale(Math.Abs(length));
}
