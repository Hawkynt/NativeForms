using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>The way an arrow is drawn.</summary>
public enum ChartArrowAnnotationStyle : byte {
  /// <summary>A head at the start.</summary>
  Simple,

  /// <summary>A head at each end.</summary>
  DoubleArrow,

  /// <summary>A head at the start and a notched tail.</summary>
  Tailed,
}

/// <summary>How a callout points at its anchor.</summary>
public enum ChartCalloutStyle : byte {
  /// <summary>The text underlined, with a line to the anchor.</summary>
  SimpleLine,

  /// <summary>A rectangle with a line to the anchor.</summary>
  Borderline,

  /// <summary>A cloud with bubbles to the anchor.</summary>
  Cloud,

  /// <summary>A rectangle with a tip.</summary>
  Rectangle,

  /// <summary>A rounded rectangle with a tip.</summary>
  RoundedRectangle,

  /// <summary>An ellipse with a tip.</summary>
  Ellipse,

  /// <summary>A rectangle whose sides run to the anchor.</summary>
  Perspective,
}

/// <summary>A text.</summary>
public class TextAnnotation : ChartAnnotation {
  private List<string> _lines = [];
  private Font _font;
  private int _lineHeight;
  private Rectangle _textBox;

  /// <summary>An empty text.</summary>
  public TextAnnotation() { }

  /// <summary>The text; <c>\n</c> breaks a line, whether it is a line feed or written out.</summary>
  public string Text {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  private string Written => this.Text.ReplaceLineEndings("\n").Replace("\\n", "\n", StringComparison.Ordinal);

  /// <summary>The room around the text in percent of the chart.</summary>
  private protected virtual (double Left, double Top, double Right, double Bottom) Spacing(Chart chart, double width, double height, double scale) {
    double x = 300.0 / chart.Width, y = 300.0 / chart.Height;
    return (x, y, x, y);
  }

  /// <summary>Whether a single line may use half of the spacing.</summary>
  private protected virtual bool SavesSpacing => false;

  internal override (double Width, double Height) ContentSize(Chart chart) {
    var text = this.Written;
    if (text.AsSpan().Trim().IsEmpty)
      return (double.NaN, double.NaN);

    var font = this.Font ?? chart.Font;
    int width = 0, height = 0, count = 0;
    foreach (var line in text.Split('\n')) {
      // DataVisualization measures a letter more, so that the text never breaks in its own size.
      var size = chart.Measure(count++ == 0 ? "W" + line : line.Length == 0 ? " " : line, font);
      (width, height) = (Math.Max(width, size.Width), Math.Max(height, size.Height));
    }

    double w = width * 100.0 / chart.Width, h = height * count * 104.0 / chart.Height;
    var (left, top, right, bottom) = this.Spacing(chart, w, h, 25);
    return (w + left + right, h + top + bottom);
  }

  internal override void Shape(Chart chart) {
    var box = this.Box;
    var (left, top, right, bottom) = this.Spacing(chart, box.Width * 100.0 / chart.Width, box.Height * 100.0 / chart.Height, 50);
    var text = this.Written;
    if (this.SavesSpacing && !text.Contains('\n', StringComparison.Ordinal)) {
      if (Vertical(this.Alignment) == 1)
        (top, bottom) = (top / 2, bottom / 2);
      if (Horizontal(this.Alignment) == 1)
        (left, right) = (left / 2, right / 2);
    }

    _font = this.Font ?? chart.Font;
    int l = (int)Math.Round(left * chart.Width / 100), t = (int)Math.Round(top * chart.Height / 100);
    _textBox = new(box.X + l, box.Y + t, Math.Max(0, box.Width - l - (int)Math.Round(right * chart.Width / 100)), Math.Max(0, box.Height - t - (int)Math.Round(bottom * chart.Height / 100)));
    _lineHeight = chart.Measure("W", _font).Height;
    _lines = text.Length == 0 ? [] : TextWrapper.Wrap(text, _textBox.Width, line => chart.Measure(line, _font).Width);
  }

  /// <summary>The room the lines of the text take.</summary>
  private protected Rectangle TextBounds(Chart chart) {
    var width = 0;
    foreach (var line in _lines)
      width = Math.Max(width, chart.Measure(line, _font).Width);
    int height = _lineHeight * _lines.Count, x = Horizontal(this.Alignment), y = Vertical(this.Alignment);
    return Rectangle.Intersect(_textBox, new(_textBox.X + (_textBox.Width - width) * x / 2, _textBox.Y + (_textBox.Height - height) * y / 2, width, height));
  }

  internal override void Paint(IGraphics g, Chart chart) => this.PaintText(g, chart);

  private protected void PaintText(IGraphics g, Chart chart) {
    if (_lines.Count == 0)
      return;

    var color = this.ForeColor.IsEmpty ? chart.Theme.ControlText : this.ForeColor;
    var light = SurfacePainter.Mix(Color.White, color, 0.3);
    var dark = SurfacePainter.Mix(color, Color.Black, 0.8);
    var step = chart.Scaled(1);
    switch (this.TextStyle) {
      case ChartTextStyle.Shadow: {
        var shadow = this.ShadowOffset == 0 ? dark : SurfacePainter.Mix(this.Behind(chart), Color.FromArgb(255, this.ShadowColor), this.ShadowColor.A / 255.0);
        var offset = this.ShadowOffset == 0 ? step : chart.ScaledOffset(this.ShadowOffset);
        this.Lines(g, shadow, offset, offset);
        break;
      }
      case ChartTextStyle.Emboss:
        this.Lines(g, dark, step, step);
        this.Lines(g, light, -step, -step);
        break;
      case ChartTextStyle.Embed:
        this.Lines(g, dark, -step, -step);
        this.Lines(g, light, step, step);
        break;
      case ChartTextStyle.Frame:
        this.Lines(g, color, -step, 0);
        this.Lines(g, color, step, 0);
        this.Lines(g, color, 0, -step);
        this.Lines(g, color, 0, step);
        color = this.Behind(chart);
        break;
    }

    this.Lines(g, color, 0, 0);
  }

  private Color Behind(Chart chart) => this.BackColor.A == 0 ? chart.BackColor : Color.FromArgb(255, this.BackColor);

  private void Lines(IGraphics g, Color color, int dx, int dy) {
    var y = _textBox.Y + Math.Max(0, (_textBox.Height - _lineHeight * _lines.Count) * Vertical(this.Alignment) / 2);
    var alignment = Horizontal(this.Alignment) switch {
      0 => ContentAlignment.MiddleLeft,
      1 => ContentAlignment.MiddleCenter,
      _ => ContentAlignment.MiddleRight,
    };
    foreach (var line in _lines) {
      if (line.Length > 0)
        g.DrawText(line, _font, color, new(_textBox.X + dx, y + dy, _textBox.Width, _lineHeight), alignment, TextTrimming.Ellipsis);
      y += _lineHeight;
    }
  }

  /// <summary>0 at the left, 1 in the middle, 2 at the right.</summary>
  internal static int Horizontal(ContentAlignment alignment) => alignment switch {
    ContentAlignment.TopLeft or ContentAlignment.MiddleLeft or ContentAlignment.BottomLeft => 0,
    ContentAlignment.TopCenter or ContentAlignment.MiddleCenter or ContentAlignment.BottomCenter => 1,
    _ => 2,
  };

  /// <summary>0 at the top, 1 in the middle, 2 at the bottom.</summary>
  internal static int Vertical(ContentAlignment alignment) => alignment switch {
    ContentAlignment.TopLeft or ContentAlignment.TopCenter or ContentAlignment.TopRight => 0,
    ContentAlignment.MiddleLeft or ContentAlignment.MiddleCenter or ContentAlignment.MiddleRight => 1,
    _ => 2,
  };
}

/// <summary>A text in a rectangle.</summary>
public class RectangleAnnotation : TextAnnotation {
  /// <summary>An empty rectangle.</summary>
  public RectangleAnnotation() { }

  internal override void Paint(IGraphics g, Chart chart) {
    this.PaintBox(g, chart, true);
    this.PaintText(g, chart);
  }

  /// <summary>The surface of the rectangle.</summary>
  private protected void PaintBox(IGraphics g, Chart chart, bool shadow) {
    var box = this.Box;
    if (box.Width <= 0 || box.Height <= 0)
      return;

    SurfacePainter.Paint(g, chart, box, this.BackColor, this.Surface, ShapePainter.LineColor(chart, this), chart.Scaled(this.LineWidth), shadow ? chart.ScaledOffset(this.ShadowOffset) : 0);
  }
}

/// <summary>An image over the chart, in its own size unless one is set.</summary>
public class ImageAnnotation : ChartAnnotation {
  /// <summary>An annotation without an image, which draws nothing.</summary>
  public ImageAnnotation() { }

  /// <summary>The image: a name in <see cref="Chart.Images"/> or the path of a file.</summary>
  public string Image {
    get => field;
    set => this.Set(ref field, value ?? string.Empty);
  } = string.Empty;

  /// <summary>The colour of the image that is left out; <see cref="Color.Empty"/> (the default) for none.</summary>
  public Color ImageTransparentColor {
    get => field;
    set => this.Look(ref field, value);
  }

  /// <summary>How the image fills the annotation; an unscaled one lies at <see cref="ChartAnnotation.Alignment"/>.</summary>
  public ChartImageWrapMode ImageWrapMode {
    get => field;
    set => this.Look(ref field, value);
  } = ChartImageWrapMode.Scaled;

  internal override (double Width, double Height) ContentSize(Chart chart)
    => chart.Picture(this.Image, this.ImageTransparentColor) is { } picture
      ? (chart.Scaled(picture.Width) * 100.0 / chart.Extent.Width, chart.Scaled(picture.Height) * 100.0 / chart.Extent.Height)
      : (double.NaN, double.NaN);

  internal override void Paint(IGraphics g, Chart chart) => ImagePainter.Fill(g, chart, this.Box, this.Image, this.ImageTransparentColor, this.ImageWrapMode,
    (TextAnnotation.Vertical(this.Alignment), TextAnnotation.Horizontal(this.Alignment)) switch {
      (0, 0) => ChartImageAlignmentStyle.TopLeft,
      (0, 1) => ChartImageAlignmentStyle.Top,
      (0, _) => ChartImageAlignmentStyle.TopRight,
      (1, 0) => ChartImageAlignmentStyle.Left,
      (1, 1) => ChartImageAlignmentStyle.Center,
      (1, _) => ChartImageAlignmentStyle.Right,
      (_, 0) => ChartImageAlignmentStyle.BottomLeft,
      (_, 1) => ChartImageAlignmentStyle.Bottom,
      _ => ChartImageAlignmentStyle.BottomRight,
    });
}

/// <summary>A text in an ellipse.</summary>
public class EllipseAnnotation : TextAnnotation {
  private Point[] _outline = [];

  /// <summary>An empty ellipse.</summary>
  public EllipseAnnotation() { }

  internal override void Shape(Chart chart) {
    base.Shape(chart);
    _outline = ShapePainter.Ellipse(this.Box);
  }

  internal override bool Covers(Point location) => ShapePainter.Inside(_outline, location);

  internal override void Paint(IGraphics g, Chart chart) {
    var box = this.Box;
    if (this.Surface is not { Fills: true } && this.LineDashStyle == ChartLineStyle.Solid && this.ShadowOffset == 0) {
      if (this.BackColor.A > 0)
        g.FillEllipse(this.BackColor, box);
      if (this.LineWidth > 0)
        g.DrawEllipse(ShapePainter.LineColor(chart, this), box, chart.Scaled(this.LineWidth));
    } else
      ShapePainter.Paint(g, chart, this, _outline);
    this.PaintText(g, chart);
  }
}

/// <summary>A text in a frame of its own (<see cref="ChartBorderSkin"/>).</summary>
public class Border3DAnnotation : RectangleAnnotation {
  /// <summary>A framed text.</summary>
  public Border3DAnnotation() => this.BorderSkin = new() { Parent = this, SkinStyle = ChartBorderSkinStyle.Emboss, PageColor = Color.Empty };

  /// <summary>The frame.</summary>
  public ChartBorderSkin BorderSkin {
    get => field;
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (field == value)
        return;

      value.Parent = this;
      field = value;
      this.Changed();
    }
  }

  private protected override (double Left, double Top, double Right, double Bottom) Spacing(Chart chart, double width, double height, double scale) {
    if (this.BorderSkin.SkinStyle == ChartBorderSkinStyle.None)
      return base.Spacing(chart, width, height, scale);

    // The frame's room in percent of the annotation, as DataVisualization takes it, and a little air.
    var whole = new Rectangle(0, 0, chart.Width, chart.Height);
    var inside = BorderSkinPainter.Inside(this.BorderSkin.SkinStyle, whole, chart.SkinCorner);
    return (inside.X * 100.0 / whole.Width + 1, inside.Y * 100.0 / whole.Height + 1, (whole.Right - inside.Right) * 100.0 / whole.Width + 1, (whole.Bottom - inside.Bottom) * 100.0 / whole.Height + 1);
  }

  internal override void Paint(IGraphics g, Chart chart) {
    if (this.BorderSkin.SkinStyle == ChartBorderSkinStyle.None)
      this.PaintBox(g, chart, true);
    else
      BorderSkinPainter.Paint(g, this.BorderSkin, this.Box, chart.SkinCorner, chart.SkinCorner / Chart.SkinRadius, this.BackColor, this.Surface, ShapePainter.LineColor(chart, this), chart.Scaled(this.LineWidth));
    this.PaintText(g, chart);
  }
}

/// <summary>A text that points at its anchor.</summary>
public class CalloutAnnotation : RectangleAnnotation {
  private readonly List<Point[]> _shapes = [];

  /// <summary>An empty callout.</summary>
  public CalloutAnnotation() => (this.AnchorOffsetX, this.AnchorOffsetY, this.AnchorAlignment) = (3, 3, ContentAlignment.BottomLeft);

  /// <summary>How it points at the anchor.</summary>
  public ChartCalloutStyle CalloutStyle {
    get => field;
    set => this.Set(ref field, value);
  } = ChartCalloutStyle.Rectangle;

  /// <summary>What stands at the anchor's end of the line of <see cref="ChartCalloutStyle.SimpleLine"/> and <see cref="ChartCalloutStyle.Borderline"/>.</summary>
  public ChartLineCapStyle CalloutAnchorCap {
    get => field;
    set => this.Set(ref field, value);
  } = ChartLineCapStyle.Arrow;

  private bool IsRound => this.CalloutStyle is ChartCalloutStyle.Cloud or ChartCalloutStyle.Ellipse or ChartCalloutStyle.RoundedRectangle;

  private protected override bool SavesSpacing => this.IsRound;

  private protected override (double Left, double Top, double Right, double Bottom) Spacing(Chart chart, double width, double height, double scale) {
    if (!this.IsRound)
      return base.Spacing(chart, width, height, scale);

    var share = this.CalloutStyle == ChartCalloutStyle.RoundedRectangle ? 1 : 4;
    double x = share * (width > 25 ? Math.Max(1, width / scale) : 1), y = share * (height > 25 ? Math.Max(1, height / scale) : 1);
    return (x, y, x, y);
  }

  internal override void Shape(Chart chart) {
    base.Shape(chart);
    _shapes.Clear();
    var box = this.Box;
    if (box.Width <= 0 || box.Height <= 0)
      return;

    var points = this.HasAnchor && !Rectangle.Inflate(box, 1, 1).Contains(Point.Round(this.AnchorAt));
    var anchor = points ? Point.Round(this.AnchorAt) : default;
    switch (this.CalloutStyle) {
      case ChartCalloutStyle.Ellipse:
      case ChartCalloutStyle.RoundedRectangle: {
        var outline = this.CalloutStyle == ChartCalloutStyle.Ellipse ? ShapePainter.Ellipse(box, 36) : ShapePainter.Rounded(box, Math.Min(box.Width, box.Height) / 5f);
        if (points)
          outline[Nearest(outline, anchor)] = anchor;
        _shapes.Add(outline);
        break;
      }
      case ChartCalloutStyle.Rectangle:
        _shapes.Add(points ? CalloutShapes.Tip(box, anchor) : [box.Location, new(box.Right, box.Top), new(box.Right, box.Bottom), new(box.Left, box.Bottom)]);
        break;
      case ChartCalloutStyle.Perspective:
        if (points)
          CalloutShapes.Sides(_shapes, box, anchor);
        break;
      case ChartCalloutStyle.Cloud:
        if (points)
          CalloutShapes.Bubbles(_shapes, box, anchor);
        _shapes.Add(CalloutShapes.Cloud(box));
        break;
      default: {
        if (this.CalloutStyle == ChartCalloutStyle.SimpleLine)
          box = Rectangle.Inflate(this.TextBounds(chart), chart.Scaled(2), chart.Scaled(2));
        if (points)
          _shapes.Add([anchor, new(Side(anchor.X, box.Left, box.Right), Side(anchor.Y, box.Top, box.Bottom))]);
        if (this.CalloutStyle == ChartCalloutStyle.SimpleLine)
          _shapes.Add(!points || anchor.Y > box.Bottom ? [new(box.Left, box.Bottom), new(box.Right, box.Bottom)]
            : anchor.Y < box.Top ? [box.Location, new(box.Right, box.Top)]
            : anchor.X < box.Left ? [box.Location, new(box.Left, box.Bottom)]
            : [new(box.Right, box.Top), new(box.Right, box.Bottom)]);
        break;
      }
    }

    static int Side(int at, int low, int high) => at < low ? low : at > high ? high : (low + high) / 2;
  }

  private static int Nearest(Point[] outline, Point to) {
    var nearest = 0;
    var best = long.MaxValue;
    for (var i = 0; i < outline.Length; ++i) {
      long dx = outline[i].X - to.X, dy = outline[i].Y - to.Y;
      if (dx * dx + dy * dy is var distance && distance < best)
        (best, nearest) = (distance, i);
    }

    return nearest;
  }

  internal override bool Covers(Point location) {
    if (this.Box.Contains(location))
      return true;

    foreach (var shape in _shapes)
      if (shape.Length == 2 ? ShapePainter.Near(shape, location, this.LineWidth + 2) : ShapePainter.Inside(shape, location))
        return true;
    return false;
  }

  internal override void Paint(IGraphics g, Chart chart) {
    switch (this.CalloutStyle) {
      case ChartCalloutStyle.Perspective: {
        this.PaintBox(g, chart, false);
        this.PaintText(g, chart);
        var back = this.BackColor.IsEmpty ? Color.White : this.BackColor;
        for (var i = 0; i < _shapes.Count; ++i)
          ShapePainter.Paint(g, chart, this, _shapes[i], SurfacePainter.Mix(back, Color.FromArgb(back.A, 0, 0, 0), IsLevel(_shapes[i]) ? 0.1 : 0.3), false);
        return;
      }
      case ChartCalloutStyle.Cloud: {
        foreach (var shape in _shapes)
          ShapePainter.Paint(g, chart, this, shape, lineWidth: Math.Min(1, this.LineWidth));
        CalloutShapes.PaintFolds(g, this.Box, ShapePainter.LineColor(chart, this), chart.Scaled(Math.Min(1, this.LineWidth)));
        break;
      }
      case ChartCalloutStyle.SimpleLine:
      case ChartCalloutStyle.Borderline:
        if (this.CalloutStyle == ChartCalloutStyle.Borderline)
          this.PaintBox(g, chart, true);
        for (var i = 0; i < _shapes.Count; ++i)
          ShapePainter.PaintLine(g, chart, this, _shapes[i][0], _shapes[i][1], i == 0 && this.HasAnchor ? this.CalloutAnchorCap : ChartLineCapStyle.None, ChartLineCapStyle.None);
        break;
      default:
        foreach (var shape in _shapes)
          ShapePainter.Paint(g, chart, this, shape);
        break;
    }

    this.PaintText(g, chart);

    // The side above or below the box is the lighter one.
    static bool IsLevel(Point[] shape) => shape[0].Y == shape[1].Y;
  }
}

/// <summary>A line from its place over its size, which may be negative.</summary>
public class LineAnnotation : ChartAnnotation {
  private protected PointF From, To;

  /// <summary>A line.</summary>
  public LineAnnotation() => this.AnchorAlignment = ContentAlignment.TopLeft;

  /// <summary>What stands at its start.</summary>
  public ChartLineCapStyle StartCap {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>What stands at its end.</summary>
  public ChartLineCapStyle EndCap {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether it runs on in both directions to the edges of the chart.</summary>
  public bool IsInfinite {
    get => field;
    set => this.Set(ref field, value);
  }

  internal override bool IsLine => true;

  internal override void Shape(Chart chart) {
    (this.From, this.To) = (this.Place.Location, new(this.Place.Right, this.Place.Bottom));
    if (!this.IsInfinite)
      return;

    float dx = this.To.X - this.From.X, dy = this.To.Y - this.From.Y;
    if (Math.Abs(dx) < 0.5f)
      (this.From.Y, this.To.Y) = dy < 0 ? (chart.Height, 0) : (0, chart.Height);
    else if (Math.Abs(dy) < 0.5f)
      (this.From.X, this.To.X) = dx < 0 ? (chart.Width, 0) : (0, chart.Width);
    else {
      PointF top = new(this.From.X - this.From.Y * dx / dy, 0), bottom = new(this.From.X + (chart.Height - this.From.Y) * dx / dy, chart.Height);
      (this.From, this.To) = dy > 0 ? (top, bottom) : (bottom, top);
    }
  }

  internal override bool Covers(Point location) => ShapePainter.Near([Point.Round(this.From), Point.Round(this.To)], location, this.LineWidth + 2);

  internal override void Paint(IGraphics g, Chart chart) => ShapePainter.PaintLine(g, chart, this, Point.Round(this.From), Point.Round(this.To), this.StartCap, this.EndCap);
}

/// <summary>An upright line.</summary>
public class VerticalLineAnnotation : LineAnnotation {
  /// <summary>An upright line.</summary>
  public VerticalLineAnnotation() { }

  internal override (double Width, double Height) ContentSize(Chart chart) => (0, double.NaN);

  // An infinite line needs no more than its place across.
  internal override void CompletePlace() {
    if (!this.IsInfinite)
      return;

    if (!float.IsFinite(this.Place.Y))
      this.Place.Y = 0;
    if (!float.IsFinite(this.Place.Height) || this.Place.Height == 0)
      this.Place.Height = 1;
  }

  internal override void Shape(Chart chart) {
    this.Place.Width = 0;
    base.Shape(chart);
  }
}

/// <summary>A level line.</summary>
public class HorizontalLineAnnotation : LineAnnotation {
  /// <summary>A level line.</summary>
  public HorizontalLineAnnotation() { }

  internal override (double Width, double Height) ContentSize(Chart chart) => (double.NaN, 0);

  internal override void CompletePlace() {
    if (!this.IsInfinite)
      return;

    if (!float.IsFinite(this.Place.X))
      this.Place.X = 0;
    if (!float.IsFinite(this.Place.Width) || this.Place.Width == 0)
      this.Place.Width = 1;
  }

  internal override void Shape(Chart chart) {
    this.Place.Height = 0;
    base.Shape(chart);
  }
}

/// <summary>A thick arrow from its place, where the head is, over its size, which may be negative.</summary>
public class ArrowAnnotation : ChartAnnotation {
  private Point[] _outline = [];

  /// <summary>An arrow.</summary>
  public ArrowAnnotation() => this.AnchorAlignment = ContentAlignment.TopLeft;

  /// <summary>How it is drawn.</summary>
  public ChartArrowAnnotationStyle ArrowStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Half the width of its shaft in pixels at 96 dpi.</summary>
  public int ArrowSize {
    get => field;
    set => this.Set(ref field, Math.Clamp(value, 1, 100));
  } = 5;

  internal override bool IsLine => true;

  internal override void Shape(Chart chart) {
    float dx = this.Place.Width, dy = this.Place.Height, half = chart.Scaled(this.ArrowSize), head = half * 2.1f;
    var length = MathF.Sqrt(dx * dx + dy * dy);
    if (length <= 0) {
      _outline = [];
      return;
    }

    ReadOnlySpan<PointF> shape = this.ArrowStyle switch {
      ChartArrowAnnotationStyle.DoubleArrow => [default, new(head, -head), new(head, -half), new(length - head, -half), new(length - head, -head), new(length, 0), new(length - head, head), new(length - head, half), new(head, half), new(head, head)],
      ChartArrowAnnotationStyle.Tailed => [default, new(head, -head), new(head, -half), new(length, -head), new(length - head, 0), new(length, head), new(head, half), new(head, head)],
      _ => [default, new(head, -head), new(head, -half), new(length, -half), new(length, half), new(head, half), new(head, head)],
    };
    _outline = new Point[shape.Length];
    float cos = dx / length, sin = dy / length;
    for (var i = 0; i < shape.Length; ++i)
      _outline[i] = Point.Round(new PointF(this.Place.X + shape[i].X * cos - shape[i].Y * sin, this.Place.Y + shape[i].X * sin + shape[i].Y * cos));
  }

  internal override bool Covers(Point location) => ShapePainter.Inside(_outline, location);

  internal override void Paint(IGraphics g, Chart chart) => ShapePainter.Paint(g, chart, this, _outline);
}

/// <summary>A point of an annotation's path, in percent of its size.</summary>
public class AnnotationPathPoint : ChartElement {
  /// <summary>A point at the upper left corner.</summary>
  public AnnotationPathPoint() { }

  /// <summary>A point.</summary>
  public AnnotationPathPoint(float x, float y) => (this.X, this.Y) = (x, y);

  /// <summary>A point of a kind: 0 starts a figure, 1 ends a line, 3 is one of the three points of a curve; 128 more closes the figure.</summary>
  public AnnotationPathPoint(float x, float y, byte type) : this(x, y) => this.PointType = type;

  /// <summary>How far from the left edge, 0 to 100.</summary>
  public float X {
    get => field;
    set {
      field = value;
      this.Changed();
    }
  }

  /// <summary>How far from the upper edge, 0 to 100.</summary>
  public float Y {
    get => field;
    set {
      field = value;
      this.Changed();
    }
  }

  /// <summary>The kind of the point: 0 starts a figure, 1 ends a line, 3 is one of the three points of a curve; 128 more closes the figure.</summary>
  public byte PointType {
    get => field;
    set {
      field = value;
      this.Changed();
    }
  } = 1;

  /// <inheritdoc/>
  private protected override void Changed() => this.Chart?.AnnotationsChanged();
}

/// <summary>A line through points of its own, which are in percent of its size.</summary>
public class PolylineAnnotation : ChartAnnotation {
  private protected Point[] Outline = [];
  private protected readonly List<int> Figures = [];

  /// <summary>A line without points.</summary>
  public PolylineAnnotation() => this.PathPoints = new(this);

  /// <summary>The points.</summary>
  public ChartElementCollection<AnnotationPathPoint> PathPoints { get; }

  /// <summary>What stands at its start.</summary>
  public ChartLineCapStyle StartCap {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>What stands at its end.</summary>
  public ChartLineCapStyle EndCap {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether placing it with the mouse follows the pointer, rather than taking a point at every click.</summary>
  public bool IsFreeDrawPlacement { get; set; }

  /// <summary>Whether the user can drag single points, while it is selected.</summary>
  public bool AllowPathEditing { get; set; }

  /// <summary>Replaces the points by those of a path; the kinds are those of <see cref="AnnotationPathPoint.PointType"/>.</summary>
  public void SetPath(ReadOnlySpan<PointF> points, ReadOnlySpan<byte> types) {
    if (points.Length != types.Length)
      throw new ArgumentException("Every point needs a kind.", nameof(types));

    this.PathPoints.Clear();
    this.AddPath(points, types);
  }

  /// <summary>Appends the points of a path, as a figure of their own or joined to the last one by a line, if that is not closed.</summary>
  public void AddPath(ReadOnlySpan<PointF> points, ReadOnlySpan<byte> types, bool connect = false) {
    if (points.Length != types.Length)
      throw new ArgumentException("Every point needs a kind.", nameof(types));

    var joined = connect && this.PathPoints is [.., { PointType: < 128 }];
    for (var i = 0; i < points.Length; ++i)
      this.PathPoints.Add(new(points[i].X, points[i].Y, i == 0 && joined ? (byte)(types[i] | 1) : types[i]));
  }

  /// <inheritdoc/>
  public override void EndPlacement() {
    this.FitToPath();
    base.EndPlacement();
  }

  /// <summary>Takes the place of the points as its own, so that they run from 0 to 100 again.</summary>
  private void FitToPath() {
    this.Chart?.UpdateLayout();
    var points = this.PathPoints.Items;
    if (points.Count < 2 || this.Chart is not { Width: > 0, Height: > 0 } chart || !this.IsPlaced)
      return;

    float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
    foreach (var point in points)
      (left, top, right, bottom) = (Math.Min(left, point.X), Math.Min(top, point.Y), Math.Max(right, point.X), Math.Max(bottom, point.Y));
    if (right <= left || bottom <= top)
      return;

    var place = this.Place;
    chart.Put(this, new(place.X + left * place.Width / 100, place.Y + top * place.Height / 100, (right - left) * place.Width / 100, (bottom - top) * place.Height / 100), new(float.NaN, float.NaN), false);
    foreach (var point in points)
      (point.X, point.Y) = ((point.X - left) * 100 / (right - left), (point.Y - top) * 100 / (bottom - top));
  }

  internal override void Shape(Chart chart) {
    this.Figures.Clear();
    var points = this.PathPoints.Items;
    var outline = new List<Point>(points.Count);
    for (var i = 0; i < points.Count; ++i) {
      if (i == 0 || (points[i].PointType & 7) == 0)
        this.Figures.Add(outline.Count);
      if ((points[i].PointType & 7) == 3 && i > 0 && i + 2 < points.Count) {
        PointF a = At(points[i - 1]), b = At(points[i]), c = At(points[i + 1]), d = At(points[i + 2]);
        for (var step = 1; step <= 12; ++step)
          outline.Add(Point.Round(CalloutShapes.Bezier(a, b, c, d, step / 12f)));
        i += 2;
      } else
        outline.Add(Point.Round(At(points[i])));

      if ((points[i].PointType & 128) != 0)
        outline.Add(outline[this.Figures[^1]]);
    }

    this.Outline = [.. outline];

    PointF At(AnnotationPathPoint point) => new(this.Place.X + point.X * this.Place.Width / 100, this.Place.Y + point.Y * this.Place.Height / 100);
  }

  /// <summary>The points of a figure.</summary>
  private protected Span<Point> Figure(int index) => this.Outline.AsSpan()[this.Figures[index]..(index + 1 < this.Figures.Count ? this.Figures[index + 1] : this.Outline.Length)];

  internal override bool Covers(Point location) {
    for (var i = 0; i < this.Figures.Count; ++i)
      if (ShapePainter.Near(this.Figure(i), location, this.LineWidth + 2))
        return true;
    return false;
  }

  internal override void Paint(IGraphics g, Chart chart) {
    for (var i = 0; i < this.Figures.Count; ++i)
      ShapePainter.PaintLine(g, chart, this, this.Figure(i), i == 0 ? this.StartCap : ChartLineCapStyle.None, i == this.Figures.Count - 1 ? this.EndCap : ChartLineCapStyle.None);
  }
}

/// <summary>A shape with corners of its own, which are in percent of its size.</summary>
public class PolygonAnnotation : PolylineAnnotation {
  /// <summary>A shape without corners.</summary>
  public PolygonAnnotation() { }

  internal override bool Covers(Point location) {
    for (var i = 0; i < this.Figures.Count; ++i)
      if (ShapePainter.Inside(this.Figure(i), location))
        return true;
    return false;
  }

  internal override void Paint(IGraphics g, Chart chart) {
    for (var i = 0; i < this.Figures.Count; ++i)
      ShapePainter.Paint(g, chart, this, this.Figure(i));
  }
}

/// <summary>Annotations that are placed, selected and moved as one; their places are in percent of the group. It draws nothing itself.</summary>
public class ChartAnnotationGroup : ChartAnnotation {
  /// <summary>An empty group.</summary>
  public ChartAnnotationGroup() => this.Annotations = new(this, static () => new TextAnnotation());

  /// <summary>The annotations of the group.</summary>
  public ChartNamedElementCollection<ChartAnnotation> Annotations { get; }

  internal override void Paint(IGraphics g, Chart chart) {
    foreach (var annotation in this.Annotations.Items)
      chart.PaintAnnotation(g, annotation);
  }

  internal override bool Covers(Point location) {
    foreach (var annotation in this.Annotations.Items)
      if (annotation.Visible && annotation.IsPlaced && annotation.Covers(location))
        return true;
    return false;
  }
}
