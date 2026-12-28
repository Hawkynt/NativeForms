using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;
using Brush = Hawkynt.NativeForms.WinForms.Drawing.Brush;
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;

namespace Hawkynt.NativeForms.Charting.WinForms;

/// <summary>
/// The base of a chart renderer that paints with GDI+ (<see cref="Graphics"/>): what
/// <c>System.Windows.Forms.Charting.ChartRenderer</c> is to an <c>AdvancedChart</c>. The chart draws axes, titles and
/// legend; <see cref="Render(GraphicsChartRenderContext)"/> draws the data into the plot, with the ranges the original
/// would have measured. Set an instance as the chart's <c>CustomRenderer</c>, or register it for a type with
/// <see cref="ChartRenderers.Register(ChartType, ChartRenderer)"/>.
/// </summary>
/// <remarks>For a new renderer derive from <see cref="ChartRenderer"/>: it lays out once and repaints without allocating.</remarks>
public abstract class GraphicsChartRenderer : ChartRenderer {
  /// <summary>The renderer registered for a type, or one that stands for the toolkit's own: what the original's <c>GetRenderer</c> returns.</summary>
  public static GraphicsChartRenderer Registered(ChartType type) => ChartRenderers.Get(type) as GraphicsChartRenderer ?? new RegisteredRenderer(type);

  private sealed class RegisteredRenderer(ChartType type) : BuiltInRenderer(type);

  /// <summary>Draws the data.</summary>
  public abstract void Render(GraphicsChartRenderContext context);

  /// <summary>The legend items of the chart: one per series, unless overridden.</summary>
  public virtual IList<LegendItem> GetLegendItems(Chart chart) {
    ArgumentNullException.ThrowIfNull(chart);
    var items = new List<LegendItem>();
    foreach (var series in chart.Series)
      if (series.IsVisibleInLegend)
        items.Add(new() {
          Text = series.LegendText ?? series.Name,
          Color = series.EffectiveColor,
          SymbolType = this._GetSymbolType(),
          Visible = series.Visible,
          ShowMarker = series.HasMarkers,
          MarkerStyle = series.MarkerStyle,
          Tag = series,
        });
    return items;
  }

  /// <summary>What lies at a point, for code that asks the renderer; the chart goes by <see cref="GraphicsChartRenderContext.RegisterHitTestRect"/>.</summary>
  public virtual ChartHitTestResult? HitTest(GraphicsChartRenderContext context, PointF point) => null;

  /// <summary>The symbol the legend shows for a series.</summary>
  protected virtual LegendSymbolType _GetSymbolType() => LegendSymbolType.Rectangle;

  /// <summary>Whether the renderer draws and measures as in the original, not through one of the toolkit's.</summary>
  internal virtual bool PaintsByItself => true;

  internal sealed override ChartOrientation AxisOrientation => this.PaintsByItself ? ChartOrientation.Vertical : this.DefaultOrientation;

  internal sealed override bool DrawsWithoutSeries => this.PaintsByItself;

  internal sealed override bool AnimatesItself => this.PaintsByItself;

  internal sealed override bool KeysWholeChart => true;

  internal sealed override void AddLegendItems(Chart chart, IList<LegendItem> items) {
    foreach (var item in this.GetLegendItems(chart)) {
      item.Series ??= item.Tag as ChartSeries;
      items.Add(item);
    }
  }

  internal sealed override void AdjustRanges(ChartRenderContext context) {
    if (this.PaintsByItself)
      OriginalRanges.Apply(context);
  }

  /// <inheritdoc/>
  public override void Layout(ChartRenderContext context) { }

  /// <inheritdoc/>
  public sealed override void Render(ChartRenderContext context, IGraphics graphics) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(graphics);
    var chart = context.Chart!;
    var clips = this.PaintsByItself;
    if (clips)
      graphics.PushClip(context.PlotArea);
    using (var g = new Graphics(graphics)) {
      var own = this.CreateContext(context, g);
      this.Render(own);
      var rects = ChartCompanion.Of(chart).HitRects;
      rects.Clear();
      foreach (var (key, rect) in own.HitTestRects)
        if (!(own.Known?.TryGetValue(key, out var known) == true && known == rect))
          rects[key] = rect;
    }

    if (clips)
      graphics.PopClip();
  }

  private GraphicsChartRenderContext CreateContext(ChartRenderContext context, Graphics graphics) {
    var chart = context.Chart!;
    var progress = chart.AnimationProgress;
    return new() {
      Toolkit = context,
      Graphics = graphics,
      Chart = chart,
      TotalBounds = new(0, 0, chart.Width, chart.Height),
      PlotArea = context.PlotArea,
      XAxis = context.XAxis,
      YAxis = context.YAxis,
      Y2Axis = context.Y2Axis,
      XMin = context.XMin,
      XMax = context.XMax,
      YMin = context.YMin,
      YMax = context.YMax,
      Y2Min = context.Y2Min,
      Y2Max = context.Y2Max,
      Series = [.. context.Series],
      HighlightedSeriesIndex = chart.HoveredPoint is { } hovered ? chart.IndexOf(hovered.Series) : null,
      ShowDataLabels = context.ShowDataLabels,
      DataLabelPosition = context.DataLabelPosition,
      AnimationProgress = 1 - Math.Pow(1 - progress, 3),
    };
  }

  /// <inheritdoc/>
  public override ChartHitTestResult? HitTest(ChartRenderContext context, Point location) {
    ArgumentNullException.ThrowIfNull(context);
    var chart = context.Chart!;
    foreach (var (key, rect) in ChartCompanion.Of(chart).HitRects) {
      if (key is not ChartPoint point || !rect.Contains(location))
        continue;

      foreach (var series in context.Series)
        if (series.Points.IndexOf(point) is >= 0 and var index)
          return new() {
            ElementType = ChartHitTestElement.DataPoint,
            Series = series,
            SeriesIndex = chart.IndexOf(series),
            PointIndex = index,
            DataPoint = point,
            ChartArea = context.Area,
          };
    }

    return null;
  }

  #region Helpers

  // Maximum pixel coordinate to prevent overflow in GDI+ operations
  private const float MaxPixelCoordinate = 1e6f;
  private const float MinPixelCoordinate = -1e6f;

  /// <summary>Clamps a pixel coordinate to a safe range to prevent GDI+ overflow.</summary>
  private static float ClampPixel(float value) {
    if (float.IsNaN(value) || float.IsInfinity(value))
      return 0;
    return Math.Max(MinPixelCoordinate, Math.Min(MaxPixelCoordinate, value));
  }

  /// <summary>Converts a data value to a pixel coordinate.</summary>
  protected static float ValueToPixelX(GraphicsChartRenderContext ctx, double value) {
    if (double.IsNaN(value) || double.IsInfinity(value))
      return ctx.PlotArea.Left;

    var position = ctx.XAxis.ValueToPosition(value, ctx.XMin, ctx.XMax);
    if (double.IsNaN(position) || double.IsInfinity(position))
      return ctx.PlotArea.Left;

    return ClampPixel(ctx.PlotArea.Left + (float)position * ctx.PlotArea.Width);
  }

  /// <summary>Converts a data value to a pixel coordinate.</summary>
  protected static float ValueToPixelY(GraphicsChartRenderContext ctx, double value) {
    if (double.IsNaN(value) || double.IsInfinity(value))
      return ctx.PlotArea.Bottom;

    var position = ctx.YAxis.ValueToPosition(value, ctx.YMin, ctx.YMax);
    if (double.IsNaN(position) || double.IsInfinity(position))
      return ctx.PlotArea.Bottom;

    return ClampPixel(ctx.PlotArea.Bottom - (float)position * ctx.PlotArea.Height);
  }

  /// <summary>Converts a pixel coordinate to a data value.</summary>
  protected static double PixelToValueX(GraphicsChartRenderContext ctx, float pixel) {
    var position = (pixel - ctx.PlotArea.Left) / ctx.PlotArea.Width;
    return ctx.XAxis.PositionToValue(position, ctx.XMin, ctx.XMax);
  }

  /// <summary>Converts a pixel coordinate to a data value.</summary>
  protected static double PixelToValueY(GraphicsChartRenderContext ctx, float pixel) {
    var position = (ctx.PlotArea.Bottom - pixel) / ctx.PlotArea.Height;
    return ctx.YAxis.PositionToValue(position, ctx.YMin, ctx.YMax);
  }

  /// <summary>Draws a marker at the specified point.</summary>
  protected static void DrawMarker(Graphics g, PointF point, ChartMarkerStyle style, int size, Color color, Color? borderColor = null) {
    var halfSize = size / 2f;

    using var brush = new SolidBrush(color);
    using var pen = new Pen(borderColor ?? color, 1);

    switch (style) {
      case ChartMarkerStyle.Circle:
        g.FillEllipse(brush, point.X - halfSize, point.Y - halfSize, size, size);
        if (borderColor.HasValue)
          g.DrawEllipse(pen, point.X - halfSize, point.Y - halfSize, size, size);
        break;

      case ChartMarkerStyle.Square:
        g.FillRectangle(brush, point.X - halfSize, point.Y - halfSize, size, size);
        if (borderColor.HasValue)
          g.DrawRectangle(pen, point.X - halfSize, point.Y - halfSize, size, size);
        break;

      case ChartMarkerStyle.Diamond:
        using (var path = new GraphicsPath()) {
          path.AddPolygon(new[] {
            new PointF(point.X, point.Y - halfSize),
            new PointF(point.X + halfSize, point.Y),
            new PointF(point.X, point.Y + halfSize),
            new PointF(point.X - halfSize, point.Y)
          });
          g.FillPath(brush, path);
          if (borderColor.HasValue)
            g.DrawPath(pen, path);
        }
        break;

      case ChartMarkerStyle.Triangle:
        using (var path = new GraphicsPath()) {
          path.AddPolygon(new[] {
            new PointF(point.X, point.Y - halfSize),
            new PointF(point.X + halfSize, point.Y + halfSize),
            new PointF(point.X - halfSize, point.Y + halfSize)
          });
          g.FillPath(brush, path);
          if (borderColor.HasValue)
            g.DrawPath(pen, path);
        }
        break;

      case ChartMarkerStyle.InvertedTriangle:
        using (var path = new GraphicsPath()) {
          path.AddPolygon(new[] {
            new PointF(point.X, point.Y + halfSize),
            new PointF(point.X + halfSize, point.Y - halfSize),
            new PointF(point.X - halfSize, point.Y - halfSize)
          });
          g.FillPath(brush, path);
          if (borderColor.HasValue)
            g.DrawPath(pen, path);
        }
        break;

      case ChartMarkerStyle.Cross:
        using (var crossPen = new Pen(color, 2)) {
          g.DrawLine(crossPen, point.X - halfSize, point.Y, point.X + halfSize, point.Y);
          g.DrawLine(crossPen, point.X, point.Y - halfSize, point.X, point.Y + halfSize);
        }
        break;

      case ChartMarkerStyle.Plus:
        using (var crossPen = new Pen(color, 2)) {
          g.DrawLine(crossPen, point.X - halfSize, point.Y, point.X + halfSize, point.Y);
          g.DrawLine(crossPen, point.X, point.Y - halfSize, point.X, point.Y + halfSize);
        }
        break;

      case ChartMarkerStyle.Star:
        DrawStar(g, brush, point, halfSize, 5);
        break;

      case ChartMarkerStyle.Pentagon:
        DrawPolygon(g, brush, point, halfSize, 5);
        break;

      case ChartMarkerStyle.Hexagon:
        DrawPolygon(g, brush, point, halfSize, 6);
        break;
    }
  }

  /// <summary>Draws a regular polygon.</summary>
  protected static void DrawPolygon(Graphics g, Brush brush, PointF center, float radius, int sides) {
    var points = new PointF[sides];
    var angleStep = Math.PI * 2 / sides;
    var startAngle = -Math.PI / 2;

    for (var i = 0; i < sides; ++i) {
      var angle = startAngle + i * angleStep;
      points[i] = new PointF(
        center.X + (float)(radius * Math.Cos(angle)),
        center.Y + (float)(radius * Math.Sin(angle))
      );
    }

    g.FillPolygon(brush, points);
  }

  /// <summary>Draws a star shape.</summary>
  protected static void DrawStar(Graphics g, Brush brush, PointF center, float radius, int points) {
    var vertices = new PointF[points * 2];
    var angleStep = Math.PI / points;
    var innerRadius = radius * 0.4f;
    var startAngle = -Math.PI / 2;

    for (var i = 0; i < points * 2; ++i) {
      var angle = startAngle + i * angleStep;
      var r = i % 2 == 0 ? radius : innerRadius;
      vertices[i] = new PointF(
        center.X + (float)(r * Math.Cos(angle)),
        center.Y + (float)(r * Math.Sin(angle))
      );
    }

    g.FillPolygon(brush, vertices);
  }

  /// <summary>Gets the DashStyle for a ChartLineStyle.</summary>
  protected static DashStyle GetDashStyle(ChartLineStyle style) => style switch {
    ChartLineStyle.Dash => DashStyle.Dash,
    ChartLineStyle.Dot => DashStyle.Dot,
    ChartLineStyle.DashDot => DashStyle.DashDot,
    ChartLineStyle.DashDotDot => DashStyle.DashDotDot,
    _ => DashStyle.Solid
  };

  /// <summary>Draws a data label at the specified position.</summary>
  protected static void DrawDataLabel(Graphics g, string? text, PointF position, Font font, Color color, ChartDataLabelPosition labelPosition = ChartDataLabelPosition.Top) {
    if (string.IsNullOrEmpty(text))
      return;

    var size = g.MeasureString(text, font);
    var x = position.X - size.Width / 2;
    var y = position.Y;

    switch (labelPosition) {
      case ChartDataLabelPosition.Top:
        y = position.Y - size.Height - 4;
        break;
      case ChartDataLabelPosition.Bottom:
        y = position.Y + 4;
        break;
      case ChartDataLabelPosition.Left:
        x = position.X - size.Width - 4;
        y = position.Y - size.Height / 2;
        break;
      case ChartDataLabelPosition.Right:
        x = position.X + 4;
        y = position.Y - size.Height / 2;
        break;
      case ChartDataLabelPosition.Center:
        y = position.Y - size.Height / 2;
        break;
    }

    using var brush = new SolidBrush(color);
    g.DrawString(text, font, brush, x, y);
  }

  /// <summary>Calculates the bar width for bar/column charts.</summary>
  protected static float CalculateBarWidth(GraphicsChartRenderContext ctx, int seriesCount, int categoryCount, float groupGap = 0.2f, float barGap = 0.05f) {
    var totalWidth = ctx.PlotArea.Width / categoryCount;
    var groupWidth = totalWidth * (1 - groupGap);
    return groupWidth / seriesCount * (1 - barGap);
  }

  /// <summary>Creates a color with modified alpha.</summary>
  protected new static Color WithAlpha(Color color, int alpha)
    => Color.FromArgb(alpha, color);

  /// <summary>Lightens a color.</summary>
  protected new static Color Lighten(Color color, float factor = 0.3f) {
    var r = (int)(color.R + (255 - color.R) * factor);
    var g = (int)(color.G + (255 - color.G) * factor);
    var b = (int)(color.B + (255 - color.B) * factor);
    return Color.FromArgb(color.A, Math.Min(255, r), Math.Min(255, g), Math.Min(255, b));
  }

  /// <summary>Darkens a color.</summary>
  protected new static Color Darken(Color color, float factor = 0.3f) {
    var r = (int)(color.R * (1 - factor));
    var g = (int)(color.G * (1 - factor));
    var b = (int)(color.B * (1 - factor));
    return Color.FromArgb(color.A, Math.Max(0, r), Math.Max(0, g), Math.Max(0, b));
  }

  /// <summary>Creates a gradient brush.</summary>
  protected static LinearGradientBrush CreateGradientBrush(RectangleF rect, Color color1, Color color2, LinearGradientMode mode)
    => new(rect, color1, color2, mode);

  /// <summary>Draws a rounded rectangle.</summary>
  protected static void DrawRoundedRectangle(Graphics g, Pen pen, RectangleF rect, float radius) {
    using var path = CreateRoundedRectanglePath(rect, radius);
    g.DrawPath(pen, path);
  }

  /// <summary>Fills a rounded rectangle.</summary>
  protected static void FillRoundedRectangle(Graphics g, Brush brush, RectangleF rect, float radius) {
    using var path = CreateRoundedRectanglePath(rect, radius);
    g.FillPath(brush, path);
  }

  /// <summary>Creates a rounded rectangle path.</summary>
  protected static GraphicsPath CreateRoundedRectanglePath(RectangleF rect, float radius) {
    var path = new GraphicsPath();

    // Check for minimum valid dimensions to prevent GDI+ exceptions
    if (rect.Width < 1 || rect.Height < 1) {
      // Return an empty path for invalid dimensions
      return path;
    }

    var diameter = radius * 2;

    if (diameter > rect.Width)
      diameter = rect.Width;
    if (diameter > rect.Height)
      diameter = rect.Height;

    // Ensure diameter is at least 1 to prevent AddArc exceptions
    if (diameter < 1)
      diameter = 1;

    path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
    path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
    path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
    path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
    path.CloseFigure();

    return path;
  }

  /// <summary>Interpolates between two colors.</summary>
  protected static Color InterpolateColor(Color color1, Color color2, double t) {
    t = Math.Max(0, Math.Min(1, t));
    return Color.FromArgb(
      (int)(color1.A + (color2.A - color1.A) * t),
      (int)(color1.R + (color2.R - color1.R) * t),
      (int)(color1.G + (color2.G - color1.G) * t),
      (int)(color1.B + (color2.B - color1.B) * t)
    );
  }

  /// <summary>Gets a color from a gradient scale.</summary>
  protected static Color GetGradientColor(double value, double min, double max, Color lowColor, Color highColor) {
    if (Math.Abs(max - min) < double.Epsilon)
      return lowColor;

    var t = (value - min) / (max - min);
    return InterpolateColor(lowColor, highColor, t);
  }

  /// <summary>Gets a color from a multi-stop gradient.</summary>
  protected static Color GetGradientColor(double value, double min, double max, params (double position, Color color)[] stops) {
    if (stops.Length == 0)
      return Color.Black;
    if (stops.Length == 1)
      return stops[0].color;

    var t = Math.Abs(max - min) < double.Epsilon ? 0 : (value - min) / (max - min);
    t = Math.Max(0, Math.Min(1, t));

    for (var i = 0; i < stops.Length - 1; ++i) {
      if (t >= stops[i].position && t <= stops[i + 1].position) {
        var localT = (t - stops[i].position) / (stops[i + 1].position - stops[i].position);
        return InterpolateColor(stops[i].color, stops[i + 1].color, localT);
      }
    }

    return t <= stops[0].position ? stops[0].color : stops[stops.Length - 1].color;
  }

  #endregion
}
