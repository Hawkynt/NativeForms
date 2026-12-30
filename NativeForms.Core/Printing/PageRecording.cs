using System.Buffers;
using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Printing;

/// <summary>
/// One printed page as the <see cref="PrintDocument.PrintPage"/> handlers drew it: every
/// <see cref="IGraphics"/> call, in page units (hundredths of an inch from the paper's top-left corner),
/// kept so it can be played onto any surface at any scale — a printer, a PDF context, a preview at some zoom.
/// </summary>
/// <remarks>
/// Recording happens once per page; <see cref="Render"/> reads the commands and allocates nothing, so a
/// preview repaints a page without running the document again.
/// </remarks>
public sealed partial class PageRecording {
  private readonly List<Command> _commands = [];
  private readonly List<Point> _points = [];

  /// <summary>A recording on no page: drawing kept to be replayed one to one (<see cref="ControlGraphics"/>).</summary>
  internal PageRecording() : this(new PageSettings()) { }

  internal PageRecording(PageSettings settings) {
    this.PageSettings = settings;
    this.Bounds = settings.Bounds;
  }

  /// <summary>The page's layout: paper, orientation, margins.</summary>
  public PageSettings PageSettings { get; }

  /// <summary>The page, oriented, in hundredths of an inch: 0, 0, then the paper's width and height (swapped in landscape).</summary>
  public Rectangle Bounds { get; }

  /// <summary>How many drawing calls the page holds.</summary>
  public int CommandCount => _commands.Count;

  /// <summary>
  /// Draws the page onto <paramref name="target"/>: a page unit becomes <paramref name="scale"/> target
  /// units, the page's top-left corner lands at <paramref name="offsetX"/>, <paramref name="offsetY"/>, and
  /// every font's point size is multiplied by <paramref name="fontScale"/> — the ratio that makes text as
  /// large on the target as on paper at that scale (1 where the target draws a point as a point at its own resolution).
  /// </summary>
  public void Render(IGraphics target, double scale, double fontScale, int offsetX = 0, int offsetY = 0) {
    ArgumentNullException.ThrowIfNull(target);
    if (!(scale > 0) || !double.IsFinite(scale) || !(fontScale > 0) || !double.IsFinite(fontScale))
      throw new ArgumentOutOfRangeException(nameof(scale), "The scales must be positive and finite.");

    var map = new Mapper(scale, offsetX, offsetY);
    var depth = 0;
    var commands = _commands;
    for (var i = 0; i < commands.Count; ++i) {
      var c = commands[i];
      switch (c.Op) {
        case Op.FillRectangle: target.FillRectangle(c.A, map.Rect(c.R)); break;
        case Op.DrawRectangle: target.DrawRectangle(c.A, map.Rect(c.R), map.Stroke(c.I0)); break;
        case Op.FillEllipse: target.FillEllipse(c.A, map.Rect(c.R)); break;
        case Op.DrawEllipse: target.DrawEllipse(c.A, map.Rect(c.R), map.Stroke(c.I0)); break;
        case Op.FillRoundedRectangle: target.FillRoundedRectangle(c.A, map.Rect(c.R), map.Length(c.I0)); break;
        case Op.DrawRoundedRectangle: target.DrawRoundedRectangle(c.A, map.Rect(c.R), map.Length(c.I0), map.Stroke(c.I1)); break;
        case Op.Line:
          target.DrawLine(c.A, map.X(c.R.X), map.Y(c.R.Y), map.X(c.R.Width), map.Y(c.R.Height), map.Stroke(c.I0), (DashStyle)c.I1);
          break;
        case Op.Text:
          // At scale one the recorded font is drawn as it is, so a replay allocates no font.
          if ((fontScale == 1 && c.Font.Family is not null && c.Font.SizeInPoints >= 0.5f ? c.Font : ScaleFont(c.Font, fontScale)) is { } font)
            target.DrawText(c.Text!, font, c.A, map.Rect(c.R), (ContentAlignment)c.I0);
          break;
        case Op.MappedText:
          if (ScaleFont(c.Font, fontScale) is { } mapped)
            target.DrawText(c.Text!, mapped, c.A, map.Rect(c.R), (ContentAlignment)c.I0, (TextTrimming)c.I1, map.Through((Matrix3x2)c.Extra!));
          break;
        case Op.TurnedText:
          if (ScaleFont(c.Font, fontScale) is { } turned)
            target.DrawTextRotated(c.Text!, turned, c.A, map.Rect(c.R), c.I0 != 0);
          break;
        case Op.PushPath:
          this.RenderPath(target, in c, in map);
          ++depth;
          break;
        case Op.Image:
          if (c.I0 < 0)
            target.DrawImage(c.Image!, map.Rect(c.R));
          else
            target.DrawImage(c.Image!, map.Rect(c.R), (ImageScaling)c.I0);
          break;
        case Op.PushClip:
          target.PushClip(map.Rect(c.R));
          ++depth;
          break;
        case Op.PopClip:
          if (depth > 0) {
            target.PopClip();
            --depth;
          }
          break;
        case Op.Polyline or Op.Polygon or Op.FillPolygon or Op.Bezier or Op.FillPath:
          this.RenderPath(target, in c, in map);
          break;
        case Op.Gradient:
          target.FillGradient(c.A, c.B, map.Rect(c.R), (GradientDirection)c.I0, map.Length(c.I1));
          break;
        case Op.Shadow:
          target.DrawShadow(map.Rect(c.R), map.Length(c.I0), new Point(map.Length(c.I1), map.Length(c.I2)), map.Length(c.I3), c.A);
          break;
      }
    }

    for (; depth > 0; --depth)
      target.PopClip();
  }

  private void RenderPath(IGraphics target, in Command c, in Mapper map) {
    var count = c.I1;
    Point[]? rented = null;
    var buffer = count <= 256 ? stackalloc Point[count] : (rented = ArrayPool<Point>.Shared.Rent(count)).AsSpan(0, count);
    try {
      for (var i = 0; i < count; ++i) {
        var p = _points[c.I0 + i];
        buffer[i] = new Point(map.X(p.X), map.Y(p.Y));
      }

      switch (c.Op) {
        case Op.Polyline: target.DrawPolyline(c.A, buffer, map.Stroke(c.I2), (DashStyle)c.I3); break;
        case Op.Polygon: target.DrawPolygon(c.A, buffer, map.Stroke(c.I2), (DashStyle)c.I3); break;
        case Op.FillPolygon: target.FillPolygon(c.A, buffer); break;
        case Op.PushPath: target.PushClip(buffer, ((Figures)c.Extra!).Lengths, (FillMode)c.I2); break;
        case Op.FillPath when c.Extra is PatternFigures p:
          target.FillPath(new PixelPattern(p.Argb, p.Width, p.Height, map.After(p.Transform), p.Wrap), buffer, p.Lengths, (FillMode)c.I2);
          break;
        case Op.FillPath: target.FillPath(c.A, buffer, ((Figures)c.Extra!).Lengths, (FillMode)c.I2); break;
        default: target.DrawBezier(c.A, buffer[0], buffer[1], buffer[2], buffer[3], map.Stroke(c.I2), (DashStyle)c.I3); break;
      }
    } finally {
      if (rented is not null)
        ArrayPool<Point>.Shared.Return(rented);
    }
  }

  private static Font? ScaleFont(Font font, double fontScale) {
    var size = (float)(font.SizeInPoints * fontScale);
    return size >= 0.5f && font.Family is not null ? new Font(font.Family, size, font.Style) : null;
  }

  /// <summary>A surface that records onto this page; <paramref name="origin"/> moves the handler's 0, 0 (<see cref="PrintDocument.OriginAtMargins"/>).</summary>
  internal Recorder CreateRecorder(Func<string, Font, Size> measure, Point origin) => new(this, measure, origin);

  private enum Op : byte {
    FillRectangle, DrawRectangle, FillEllipse, DrawEllipse, FillRoundedRectangle, DrawRoundedRectangle, Line, Text, Image,
    PushClip, PopClip, Polyline, Polygon, FillPolygon, Bezier, Gradient, Shadow, MappedText, TurnedText, PushPath, FillPath,
  }

  private partial struct Command {
    public Op Op;
    public Color A, B;
    public Rectangle R;
    public int I0, I1, I2, I3;
    public Font Font;
    public string? Text;
    public IImage? Image;

    /// <summary>What few commands need: the figures of a path, or the transform of a text.</summary>
    public object? Extra;
  }

  /// <summary>How many points each figure of a path has.</summary>
  private partial class Figures(int[] lengths) {
    public readonly int[] Lengths = lengths;
  }

  /// <summary>The figures of a path filled with a picture, and a copy of the picture.</summary>
  private sealed partial class PatternFigures(int[] lengths, in PixelPattern pattern, Matrix3x2 transform) : Figures(lengths) {
    public readonly int[] Argb = pattern.Argb[..(pattern.Width * pattern.Height)].ToArray();
    public readonly int Width = pattern.Width;
    public readonly int Height = pattern.Height;
    public readonly PatternWrap Wrap = pattern.Wrap;
    public readonly Matrix3x2 Transform = transform;
  }

  /// <summary>Page units to target units; edges are mapped, not sizes, so adjoining boxes stay adjoining.</summary>
  private readonly partial struct Mapper(double scale, int offsetX, int offsetY) {
    public int X(int x) => offsetX + (int)Math.Round(x * scale);

    public int Y(int y) => offsetY + (int)Math.Round(y * scale);

    public Rectangle Rect(Rectangle r) {
      var (left, top) = (this.X(r.X), this.Y(r.Y));
      return new Rectangle(left, top, this.X(r.Right) - left, this.Y(r.Bottom) - top);
    }

    /// <summary>A transform within the page as one within the target: back to the page, through it, and out again.</summary>
    public Matrix3x2 Through(Matrix3x2 m) => new Matrix3x2(1 / (float)scale, 0, 0, 1 / (float)scale, -offsetX / (float)scale, -offsetY / (float)scale) * this.After(m);

    /// <summary>A transform onto the page, continued onto the target.</summary>
    public Matrix3x2 After(Matrix3x2 m) => m * new Matrix3x2((float)scale, 0, 0, (float)scale, offsetX, offsetY);

    public int Length(int value) => (int)Math.Round(value * scale);

    public int Stroke(int thickness) => thickness <= 0 ? thickness : Math.Max(1, (int)Math.Round(thickness * scale));
  }

  /// <summary>The <see cref="IGraphics"/> a <see cref="PrintPageEventArgs"/> hands out: every call becomes a command.</summary>
  internal sealed partial class Recorder(PageRecording page, Func<string, Font, Size> measure, Point origin) : IGraphics {
    private int _depth;

    /// <summary>Closes clips the handler left open, so the recording is balanced.</summary>
    internal void Finish() {
      for (; _depth > 0; --_depth)
        page._commands.Add(new Command { Op = Op.PopClip });
    }

    private Rectangle Move(Rectangle r) => new(r.X + origin.X, r.Y + origin.Y, r.Width, r.Height);

    private void Add(Op op, Color color, Rectangle bounds, int i0 = 0, int i1 = 0)
        => page._commands.Add(new Command { Op = op, A = color, R = this.Move(bounds), I0 = i0, I1 = i1 });

    public void FillRectangle(Color color, Rectangle bounds) => this.Add(Op.FillRectangle, color, bounds);

    public void DrawRectangle(Color color, Rectangle bounds, int thickness = 1) => this.Add(Op.DrawRectangle, color, bounds, thickness);

    public void FillEllipse(Color color, Rectangle bounds) => this.Add(Op.FillEllipse, color, bounds);

    public void DrawEllipse(Color color, Rectangle bounds, int thickness = 1) => this.Add(Op.DrawEllipse, color, bounds, thickness);

    public void FillRoundedRectangle(Color color, Rectangle bounds, int radius) => this.Add(Op.FillRoundedRectangle, color, bounds, radius);

    public void DrawRoundedRectangle(Color color, Rectangle bounds, int radius, int thickness = 1) => this.Add(Op.DrawRoundedRectangle, color, bounds, radius, thickness);

    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness = 1) => this.DrawLine(color, x1, y1, x2, y2, thickness, DashStyle.Solid);

    public void DrawLine(Color color, int x1, int y1, int x2, int y2, int thickness, DashStyle dashStyle)
        => page._commands.Add(new Command {
          Op = Op.Line, A = color, R = new Rectangle(x1 + origin.X, y1 + origin.Y, x2 + origin.X, y2 + origin.Y), I0 = thickness, I1 = (int)dashStyle,
        });

    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment = ContentAlignment.TopLeft) {
      if (string.IsNullOrEmpty(text))
        return;

      page._commands.Add(new Command { Op = Op.Text, A = color, R = this.Move(bounds), I0 = (int)alignment, Font = font, Text = text });
    }

    public void DrawText(string text, Font font, Color color, Rectangle bounds, ContentAlignment alignment, TextTrimming trimming, Matrix3x2 transform) {
      if (string.IsNullOrEmpty(text))
        return;

      var moved = Matrix3x2.CreateTranslation(-origin.X, -origin.Y) * transform * Matrix3x2.CreateTranslation(origin.X, origin.Y);
      page._commands.Add(new Command { Op = Op.MappedText, A = color, R = this.Move(bounds), I0 = (int)alignment, I1 = (int)trimming, Font = font, Text = text, Extra = moved });
    }

    public void DrawTextRotated(string text, Font font, Color color, Rectangle bounds, bool clockwise) {
      if (!string.IsNullOrEmpty(text))
        page._commands.Add(new Command { Op = Op.TurnedText, A = color, R = this.Move(bounds), I0 = clockwise ? 1 : 0, Font = font, Text = text });
    }

    public Size MeasureText(string text, Font font) => string.IsNullOrEmpty(text) ? Size.Empty : measure(text, font);

    public void DrawImage(IImage image, Rectangle bounds) {
      ArgumentNullException.ThrowIfNull(image);
      page._commands.Add(new Command { Op = Op.Image, R = this.Move(bounds), I0 = -1, Image = image });
    }

    public void DrawImage(IImage image, Rectangle bounds, ImageScaling scaling) {
      ArgumentNullException.ThrowIfNull(image);
      page._commands.Add(new Command { Op = Op.Image, R = this.Move(bounds), I0 = (int)scaling, Image = image });
    }

    public void PushClip(Rectangle bounds) {
      this.Add(Op.PushClip, default, bounds);
      ++_depth;
    }

    public void PushClip(ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
      this.AddPath(Op.PushPath, default, points, (int)fillMode, DashStyle.Solid, new Figures(figureLengths.ToArray()));
      ++_depth;
    }

    public void FillPath(Color color, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate)
        => this.AddPath(Op.FillPath, color, points, (int)fillMode, DashStyle.Solid, new Figures(figureLengths.ToArray()));

    public void FillPath(in PixelPattern pattern, ReadOnlySpan<Point> points, ReadOnlySpan<int> figureLengths, FillMode fillMode = FillMode.Alternate) {
      var transform = pattern.Transform * Matrix3x2.CreateTranslation(origin.X, origin.Y);
      this.AddPath(Op.FillPath, default, points, (int)fillMode, DashStyle.Solid, new PatternFigures(figureLengths.ToArray(), pattern, transform));
    }

    public void PopClip() {
      if (_depth == 0)
        return;

      page._commands.Add(new Command { Op = Op.PopClip });
      --_depth;
    }

    public void FillGradient(Color start, Color end, Rectangle bounds, GradientDirection direction, int radius = 0)
        => page._commands.Add(new Command { Op = Op.Gradient, A = start, B = end, R = this.Move(bounds), I0 = (int)direction, I1 = radius });

    public void DrawShadow(Rectangle shape, int radius, Point offset, int blur, Color color)
        => page._commands.Add(new Command { Op = Op.Shadow, A = color, R = this.Move(shape), I0 = radius, I1 = offset.X, I2 = offset.Y, I3 = blur });

    public void DrawPolyline(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
      if (points.Length >= 2)
        this.AddPath(Op.Polyline, color, points, thickness, dashStyle);
    }

    public void DrawPolygon(Color color, ReadOnlySpan<Point> points, int thickness = 1, DashStyle dashStyle = DashStyle.Solid) {
      if (points.Length >= 2)
        this.AddPath(Op.Polygon, color, points, thickness, dashStyle);
    }

    public void FillPolygon(Color color, ReadOnlySpan<Point> points) {
      if (points.Length >= 3)
        this.AddPath(Op.FillPolygon, color, points, 0, DashStyle.Solid);
    }

    public void DrawBezier(Color color, Point start, Point control1, Point control2, Point end, int thickness = 1, DashStyle dashStyle = DashStyle.Solid)
        => this.AddPath(Op.Bezier, color, [start, control1, control2, end], thickness, dashStyle);

    private void AddPath(Op op, Color color, ReadOnlySpan<Point> points, int thickness, DashStyle dashStyle, object? extra = null) {
      var start = page._points.Count;
      foreach (var p in points)
        page._points.Add(new Point(p.X + origin.X, p.Y + origin.Y));

      page._commands.Add(new Command { Op = op, A = color, I0 = start, I1 = points.Length, I2 = thickness, I3 = (int)dashStyle, Extra = extra });
    }
  }
}
