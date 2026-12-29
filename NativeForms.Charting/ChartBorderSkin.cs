using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>The frames a chart can stand in.</summary>
public enum ChartBorderSkinStyle {
  /// <summary>No frame.</summary>
  None,

  /// <summary>A rounded sheet above the page.</summary>
  Emboss,

  /// <summary>A rounded sheet with a raised edge.</summary>
  Raised,

  /// <summary>A rounded sheet with a sunken edge.</summary>
  Sunken,

  /// <summary>A thin frame, round inside and out.</summary>
  FrameThin1,

  /// <summary>A thin frame, round at the top only.</summary>
  FrameThin2,

  /// <summary>A thin frame with square corners.</summary>
  FrameThin3,

  /// <summary>A thin frame, square outside and round inside.</summary>
  FrameThin4,

  /// <summary>A thin round frame with a screw in every corner.</summary>
  FrameThin5,

  /// <summary>A thin frame, round outside and square inside.</summary>
  FrameThin6,

  /// <summary>As <see cref="FrameThin1"/>, with room for the title.</summary>
  FrameTitle1,

  /// <summary>As <see cref="FrameThin2"/>, with room for the title.</summary>
  FrameTitle2,

  /// <summary>As <see cref="FrameThin3"/>, with room for the title.</summary>
  FrameTitle3,

  /// <summary>As <see cref="FrameThin4"/>, with room for the title.</summary>
  FrameTitle4,

  /// <summary>As <see cref="FrameThin5"/>, with room for the title.</summary>
  FrameTitle5,

  /// <summary>As <see cref="FrameThin6"/>, with room for the title.</summary>
  FrameTitle6,

  /// <summary>Room for the title and no frame at the right.</summary>
  FrameTitle7,

  /// <summary>Room for the title and no frame at the sides.</summary>
  FrameTitle8,
}

/// <summary>The frame around a chart (<see cref="Chart.BorderSkin"/>), as in DataVisualization.</summary>
public sealed class ChartBorderSkin : ChartElement {
  /// <summary>A skin that is not turned on.</summary>
  public ChartBorderSkin() { }

  internal ChartBorderSkin(Chart owner) => this.Parent = owner;

  /// <summary>The kind of frame; <see cref="ChartBorderSkinStyle.None"/> (the default) shows none, whatever the other settings say.</summary>
  public ChartBorderSkinStyle SkinStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The colour of the page the frame lies on.</summary>
  public Color PageColor {
    get => field;
    set => this.Set(ref field, value);
  } = Color.White;

  /// <summary>The frame's colour.</summary>
  public Color BackColor {
    get => field;
    set => this.Set(ref field, value);
  } = Color.Gray;

  /// <summary>How the surface runs from its back colour to <see cref="BackSecondaryColor"/>.</summary>
  public ChartGradientStyle BackGradientStyle {
    get => _surface?.Gradient ?? default;
    set {
      if (this.BackGradientStyle == value)
        return;

      (_surface ??= new()).Gradient = value;
      this.Repaint();
    }
  }

  /// <summary>The far colour of the gradient, or the ground of <see cref="BackHatchStyle"/>; <see cref="Color.Empty"/> takes white.</summary>
  public Color BackSecondaryColor {
    get => _surface?.Secondary ?? default;
    set {
      if (this.BackSecondaryColor == value)
        return;

      (_surface ??= new()).Secondary = value;
      this.Repaint();
    }
  }

  /// <summary>The pattern of the surface, in its back colour over <see cref="BackSecondaryColor"/>; it takes the place of a gradient.</summary>
  public ChartHatchStyle BackHatchStyle {
    get => _surface?.Hatch ?? default;
    set {
      if (this.BackHatchStyle == value)
        return;

      (_surface ??= new()).Hatch = value;
      this.Repaint();
    }
  }

  /// <summary>The image over the surface: a name in <see cref="Chart.Images"/> or the path of a file; empty (the default) shows none, as does a file that cannot be read.</summary>
  public string BackImage {
    get => _surface?.Image?.Name ?? string.Empty;
    set {
      if (this.BackImage == (value ??= string.Empty))
        return;

      (_surface ??= new()).OwnImage.Name = value;
      this.Repaint();
    }
  }

  /// <summary>The colour of the image that lets the surface through; <see cref="Color.Empty"/> (the default) for none.</summary>
  public Color BackImageTransparentColor {
    get => _surface?.Image?.Transparent ?? default;
    set {
      if (this.BackImageTransparentColor == value)
        return;

      (_surface ??= new()).OwnImage.Transparent = value;
      this.Repaint();
    }
  }

  /// <summary>How the image fills the surface; repeated unless set.</summary>
  public ChartImageWrapMode BackImageWrapMode {
    get => _surface?.Image?.Wrap ?? default;
    set {
      if (this.BackImageWrapMode == value)
        return;

      (_surface ??= new()).OwnImage.Wrap = value;
      this.Repaint();
    }
  }

  /// <summary>Where an unscaled image lies.</summary>
  public ChartImageAlignmentStyle BackImageAlignment {
    get => _surface?.Image?.Alignment ?? default;
    set {
      if (this.BackImageAlignment == value)
        return;

      (_surface ??= new()).OwnImage.Alignment = value;
      this.Repaint();
    }
  }

  /// <summary>The gradient, pattern and image of the frame, or <see langword="null"/> without any.</summary>
  internal ChartSurfaceStyle? Surface => _surface;

  internal ChartSurfaceStyle OwnSurface => _surface ??= new();

  private ChartSurfaceStyle? _surface;

  /// <summary>The colour of the line around the frame.</summary>
  public Color BorderColor {
    get => field;
    set => this.Set(ref field, value);
  } = Color.Black;

  /// <summary>The width of the line around the frame in pixels at 96 dpi; 0 (the default) draws none.</summary>
  public int BorderWidth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  }

  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Repaint();
  }
}

/// <summary>
/// The geometry and painting of the border skins: insets, corners and shades follow DataVisualization's EmbossBorder and
/// EmbedBorder (THIRD-PARTY-NOTICE.DataVisualization.txt), its soft edges are the toolkit's shadows.
/// </summary>
internal static class BorderSkinPainter {
  /// <summary>Which corners of a sheet are round.</summary>
  [Flags]
  private enum Corners { None = 0, TopLeft = 1, TopRight = 2, BottomRight = 4, BottomLeft = 8, All = 15 }

  private static bool IsFrame(ChartBorderSkinStyle style) => style >= ChartBorderSkinStyle.FrameThin1;
  private static bool HasTitle(ChartBorderSkinStyle style) => style >= ChartBorderSkinStyle.FrameTitle1;

  /// <summary>The frame's room at each side; empty for a skin without one.</summary>
  private static (float Left, float Top, float Right, float Bottom) Frame(ChartBorderSkinStyle style, float radius) {
    if (!IsFrame(style))
      return default;
    var side = radius * 0.8f;
    return (style == ChartBorderSkinStyle.FrameTitle8 ? 0 : side, HasTitle(style) ? radius * 2 : side,
      style is ChartBorderSkinStyle.FrameTitle7 or ChartBorderSkinStyle.FrameTitle8 ? 0 : side, side);
  }

  /// <summary>The chart's room inside the skin; a side that would lose more than 30 percent keeps its room.</summary>
  public static Rectangle Inside(ChartBorderSkinStyle style, Rectangle bounds, float radius) {
    var (left, top, right, bottom) = style == ChartBorderSkinStyle.Emboss
      ? (radius * 0.5f, radius * 0.5f, radius * 0.75f, radius * 0.75f)
      : Frame(style, radius) is var frame ? (frame.Left + radius * 0.7f, frame.Top + radius * 0.85f, frame.Right + radius * 0.7f, frame.Bottom + radius * 0.7f) : default;
    int l = Limit(left, bounds.Width), t = Limit(top, bounds.Height), r = Limit(right, bounds.Width), b = Limit(bottom, bounds.Height);
    return new(bounds.X + l, bounds.Y + t, Math.Max(0, bounds.Width - l - r), Math.Max(0, bounds.Height - t - b));

    static int Limit(float inset, int extent) => inset > extent * 0.3f ? 0 : (int)Math.Round(inset);
  }

  /// <summary>The band of a title frame that takes the chart's title, or an empty rectangle.</summary>
  public static Rectangle TitleBand(ChartBorderSkinStyle style, Rectangle bounds, float radius) {
    if (!HasTitle(style))
      return Rectangle.Empty;
    var edge = (int)Math.Round(radius * 0.25f);
    return new(bounds.X + edge, bounds.Y + edge, Math.Max(0, bounds.Width - 2 * edge), (int)Math.Round(radius * 1.6f));
  }

  /// <summary>Paints the page, the skin and the chart's own surface in it.</summary>
  public static void Paint(IGraphics g, ChartBorderSkin skin, Rectangle bounds, float radius, float unit,
      Color back, ChartSurfaceStyle? surface, Color border, int borderWidth) {
    var chart = skin.Chart;
    g.FillRectangle(skin.PageColor, bounds);
    radius = MathF.Ceiling(Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f));
    if (radius < 1)
      return;

    var style = skin.SkinStyle;
    if (style == ChartBorderSkinStyle.Emboss) {
      var darkening = 0.2 + 0.4 * Brightness(skin.PageColor);
      Soft(g, new(bounds.X, bounds.Y, Less(bounds.Width, 0.3f), Less(bounds.Height, 0.3f)), radius, 1.4f, Shade(skin.PageColor, darkening + 0.2));
      Soft(g, new(bounds.X + (int)(radius / 3), bounds.Y + (int)(radius / 3), Less(bounds.Width, 1 / 3f), Less(bounds.Height, 1 / 3f)), radius, 1.3f,
        skin.PageColor.A == 0 ? Color.FromArgb(60, 0, 0, 0) : Shade(skin.PageColor, darkening));
      var lift = (int)Math.Round(3 * unit);
      var sheet = new Rectangle(bounds.X + lift, bounds.Y + lift, Less(bounds.Width, 0.75f), Less(bounds.Height, 0.75f));
      Sheet(g, chart, sheet, Corners.All, radius, back, surface, border, borderWidth);
      return;
    }

    if (!IsFrame(style)) {
      Edged(g, chart, bounds, Corners.All, radius, skin.PageColor, back, surface, border, borderWidth, sunken: style == ChartBorderSkinStyle.Sunken, inner: false);
      return;
    }

    var (outerCorners, innerCorners) = style switch {
      ChartBorderSkinStyle.FrameThin2 or ChartBorderSkinStyle.FrameTitle2 => (Corners.TopLeft | Corners.TopRight, Corners.TopLeft | Corners.TopRight),
      ChartBorderSkinStyle.FrameThin3 or ChartBorderSkinStyle.FrameTitle3 => (Corners.None, Corners.None),
      ChartBorderSkinStyle.FrameThin4 or ChartBorderSkinStyle.FrameTitle4 => (Corners.None, Corners.All),
      ChartBorderSkinStyle.FrameThin6 or ChartBorderSkinStyle.FrameTitle6 or ChartBorderSkinStyle.FrameTitle8 => (Corners.All, Corners.None),
      ChartBorderSkinStyle.FrameTitle7 => (Corners.All, Corners.TopLeft | Corners.BottomLeft),
      _ => (Corners.All, Corners.All),
    };
    var plate = Edged(g, chart, bounds, outerCorners, radius, skin.PageColor, skin.BackColor, skin.Surface, skin.BorderColor,
      (int)Math.Round(skin.BorderWidth * unit), sunken: false, inner: false);
    if (style is ChartBorderSkinStyle.FrameThin5 or ChartBorderSkinStyle.FrameTitle5)
      Screws(g, plate, radius, unit, skin.BackColor);

    var frame = Frame(style, radius);
    var sheetBounds = new Rectangle(bounds.X + (int)frame.Left, bounds.Y + (int)frame.Top, bounds.Width - (int)(frame.Left + frame.Right), bounds.Height - (int)(frame.Top + frame.Bottom));
    if (sheetBounds is { Width: > 0, Height: > 0 })
      Edged(g, chart, sheetBounds, innerCorners, radius, Color.Transparent, back, surface, border, borderWidth, sunken: true, inner: true);

    int Less(int extent, float share) => extent - (int)Math.Round(radius * share);
  }

  /// <summary>A sheet with a light and a dark edge, on a soft shadow; returns where it went.</summary>
  private static Rectangle Edged(IGraphics g, Chart? chart, Rectangle bounds, Corners corners, float radius, Color page, Color back, ChartSurfaceStyle? surface,
      Color border, int borderWidth, bool sunken, bool inner) {
    var third = (int)Math.Round(radius * 0.3f);
    var sheet = new Rectangle(bounds.X, bounds.Y, bounds.Width - third, bounds.Height - third);
    if (sheet.Width <= 0 || sheet.Height <= 0)
      return sheet;

    var darkening = 0.3 + 0.4 * (inner ? 1 : Brightness(page));
    if (inner) // the frame's shadow falls onto its sunken sheet from above and from the left
      Soft(g, sheet with { X = sheet.X - third, Y = sheet.Y - third }, radius, 1.4f, Color.FromArgb(128, 0, 0, 0));
    Soft(g, sheet with { X = sheet.X + third, Y = sheet.Y + third }, radius, inner ? 1.4f : 0.9f, page.A == 0 ? Color.FromArgb(60, 0, 0, 0) : Shade(page, darkening + 0.2));
    Sheet(g, chart, sheet, corners, radius, back, surface, border, borderWidth);

    var dark = Shade(back.IsEmpty ? Color.White : back, darkening);
    Edge(g, sheet, corners, radius, sunken ? dark : Color.White, upper: true);
    if (!inner)
      Edge(g, sheet, corners, radius, sunken ? Color.White : dark, upper: false);
    return sheet;
  }

  /// <summary>A sheet in its colour or gradient, with a line around it.</summary>
  private static void Sheet(IGraphics g, Chart? chart, Rectangle sheet, Corners corners, float radius, Color back, ChartSurfaceStyle? surface, Color border, int borderWidth) {
    if (sheet.Width <= 0 || sheet.Height <= 0)
      return;

    Span<Point> outline = stackalloc Point[36];
    outline = outline[..Outline(outline, sheet, corners, radius)];
    if (surface is not { Fills: true } && corners == Corners.All)
      g.FillRoundedRectangle(back, sheet, (int)radius);
    else {
      g.PushClip(outline, [outline.Length]);
      SurfacePainter.Fill(g, chart, sheet, back, surface);
      g.PopClip();
    }

    if (borderWidth <= 0)
      return;
    if (corners == Corners.All)
      g.DrawRoundedRectangle(border, sheet, (int)radius, borderWidth);
    else
      g.DrawPolygon(border, outline, borderWidth);
  }

  /// <summary>Light or shade along the two upper or the two lower sides, strongest at the rim.</summary>
  private static void Edge(IGraphics g, Rectangle sheet, Corners corners, float radius, Color color, bool upper) {
    Span<Point> outline = stackalloc Point[36];
    outline = outline[..Outline(outline, sheet, corners, radius)];
    g.PushClip(outline, [outline.Length]);
    var depth = Math.Min(Math.Max(2, (int)(radius / 2)), Math.Min(sheet.Width, sheet.Height));
    Color rim = Color.FromArgb(175, color.R, color.G, color.B), gone = Color.FromArgb(0, color.R, color.G, color.B);
    if (upper) {
      g.FillGradient(rim, gone, sheet with { Height = depth }, GradientDirection.Vertical);
      g.FillGradient(rim, gone, sheet with { Width = depth }, GradientDirection.Horizontal);
    } else {
      g.FillGradient(gone, rim, sheet with { Y = sheet.Bottom - depth, Height = depth }, GradientDirection.Vertical);
      g.FillGradient(gone, rim, sheet with { X = sheet.Right - depth, Width = depth }, GradientDirection.Horizontal);
    }

    g.PopClip();
  }

  /// <summary>A rounded sheet of a colour that fades out over a band at its rim.</summary>
  private static void Soft(IGraphics g, Rectangle bounds, float radius, float scale, Color color) {
    var band = Math.Max(1, (int)(radius * scale / 2));
    var core = Rectangle.Inflate(bounds, -band, -band);
    if (core is { Width: > 0, Height: > 0 })
      g.DrawShadow(core, Math.Max(0, (int)radius - band), Point.Empty, band, color);
  }

  /// <summary>The slotted screws in the corners of a plate.</summary>
  private static void Screws(IGraphics g, Rectangle plate, float radius, float unit, Color back) {
    int offset = (int)(radius * 0.4f), size = (int)(radius * 0.55f), one = Math.Max(1, (int)unit);
    // Mixed here, because a pen of a platform need not be translucent.
    Color light = SurfacePainter.Mix(back, Color.White, 0.5), dark = SurfacePainter.Mix(back, Color.Black, 0.5);
    foreach (var x in (ReadOnlySpan<int>)[plate.X + offset, plate.Right - offset - size])
      foreach (var y in (ReadOnlySpan<int>)[plate.Y + offset, plate.Bottom - offset - size]) {
        g.DrawEllipse(light, new(x, y, size, size));
        g.DrawLine(light, x + 2 * one, y + size - 2 * one, x + size - 2 * one, y + 2 * one);
        g.DrawEllipse(dark, new(x + one, y + one, size, size));
        g.DrawLine(dark, x + 3 * one, y + size - one, x + size - one, y + 3 * one);
      }
  }

  /// <summary>The outline of a rectangle with some round corners, into <paramref name="points"/>; returns how many there are.</summary>
  private static int Outline(Span<Point> points, Rectangle bounds, Corners corners, float radius) {
    var count = 0;
    Corner(points, Corners.TopLeft, bounds.Left, bounds.Top, 1, 1, 180);
    Corner(points, Corners.TopRight, bounds.Right, bounds.Top, -1, 1, 270);
    Corner(points, Corners.BottomRight, bounds.Right, bounds.Bottom, -1, -1, 0);
    Corner(points, Corners.BottomLeft, bounds.Left, bounds.Bottom, 1, -1, 90);
    return count;

    void Corner(Span<Point> into, Corners corner, int x, int y, int right, int down, int from) {
      if ((corners & corner) == 0) {
        into[count++] = new(x, y);
        return;
      }

      for (var i = 0; i <= 8; ++i) {
        var (sine, cosine) = Math.SinCos((from + i * 90 / 8.0) * Math.PI / 180);
        into[count++] = new((int)Math.Round(x + right * radius + cosine * radius), (int)Math.Round(y + down * radius + sine * radius));
      }
    }
  }

  private static double Brightness(Color color) => (color.R + color.G + color.B) / 765.0;

  private static Color Shade(Color color, double share) => Color.FromArgb((int)(color.R * share), (int)(color.G * share), (int)(color.B * share));
}
