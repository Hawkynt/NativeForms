using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

public partial class Chart {
  private ChartPaintEventArgs? _paintArgs;

  /// <inheritdoc/>
  protected override void OnPaint(PaintEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    var g = e.Graphics;
    this.EnsureLayout(g);
    this.BeginAnimation();
    var theme = this.Theme;
    var client = new Rectangle(Point.Empty, this.Extent);
    var borderWidth = this.Scale(this.BorderlineWidth);
    var borderColor = this.BorderlineColor.IsEmpty ? theme.Border : this.BorderlineColor;
    var skinned = _look?.Skin is { SkinStyle: not ChartBorderSkinStyle.None };
    if (skinned)
      BorderSkinPainter.Paint(g, _look!.Skin!, client, SkinRadius * (float)this.DpiScale, (float)this.DpiScale, this.BackColor, _look.Surface, borderColor, borderWidth);
    else
      SurfacePainter.Fill(g, this, client, this.BackColor, _look?.Surface);
    this.RaisePaint(this.PrePaint, g, this, client);

    if (_areas is { Count: > 0 } areas) {
      foreach (var area in areas.Items)
        if (area.Visible)
          this.PaintArea(g, theme, area);
    } else
      this.PaintArea(g, theme, this.ImplicitArea);

    this.PaintTitles(g, theme);
    if (_legends is { Count: > 0 } legends) {
      foreach (var legend in legends.Items)
        this.PaintLegend(g, theme, legend);
    } else if (_implicitLegend is { } implicitLegend && this.ShowLegend)
      this.PaintLegend(g, theme, implicitLegend);

    this.PaintAnnotations(g);
    if (borderWidth > 0 && !skinned) {
      var width = borderWidth;
      var frame = new Rectangle(width / 2, width / 2, Math.Max(0, this.Extent.Width - width), Math.Max(0, this.Extent.Height - width));
      Span<Point> corners = [frame.Location, new(frame.Right, frame.Top), new(frame.Right, frame.Bottom), new(frame.Left, frame.Bottom)];
      g.DrawPolygon(borderColor, corners, width, ToDash(this.BorderlineDashStyle));
    }

    this.RaisePaint(this.PostPaint, g, this, client);
  }

  private void RaisePaint(EventHandler<ChartPaintEventArgs>? handler, IGraphics g, object element, Rectangle bounds)
    => handler?.Invoke(this, (_paintArgs ??= new(this)).Reset(g, element, bounds));

  private void RaiseSeriesPaint(EventHandler<ChartPaintEventArgs>? handler, IGraphics g, ChartRenderContext context, RendererGroup group) {
    if (handler is null)
      return;

    foreach (var series in group.Series)
      this.RaisePaint(handler, g, series, context.PlotArea);
  }

  private void PaintTitles(IGraphics g, ITheme theme) {
    if (!_titleBounds.IsEmpty)
      g.DrawText(this.Title, this.EffectiveTitleFont, this.TitleColor.IsEmpty ? theme.ControlText : this.TitleColor, _titleBounds, ContentAlignment.MiddleCenter, TextTrimming.Ellipsis);
    if (!_subtitleBounds.IsEmpty)
      g.DrawText(this.Subtitle, this.SubtitleFont ?? this.Font, this.SubtitleColor.IsEmpty ? theme.DisabledText : this.SubtitleColor, _subtitleBounds, ContentAlignment.MiddleCenter, TextTrimming.Ellipsis);

    if (_titles is null)
      return;

    foreach (var title in _titles.Items) {
      if (title.Bounds.IsEmpty)
        continue;

      this.RaisePaint(this.PrePaint, g, title, title.Bounds);
      this.PaintSurface(g, title, title.Bounds, title.BackColor, title.BorderColor.IsEmpty ? theme.Border : title.BorderColor, this.Scale(title.BorderWidth));
      if (title.Surface is { ShadowOffset: not 0 } shadow && title.BackColor.A == 0 && !shadow.Fills) {
        // Without a surface the letters cast the shadow, in a mixed colour as text need not be translucent.
        var offset = this.ScaleOffset(shadow.ShadowOffset);
        var color = SurfacePainter.Mix(this.BackColor, Color.FromArgb(255, shadow.ShadowColor), shadow.ShadowColor.A / 255.0);
        DrawTitle(g, title, color, title.Bounds with { X = title.Bounds.X + offset, Y = title.Bounds.Y + offset });
      }

      DrawTitle(g, title, title.ForeColor.IsEmpty ? theme.ControlText : title.ForeColor, title.Bounds);
      this.RaisePaint(this.PostPaint, g, title, title.Bounds);
    }
  }

  /// <summary>The shadow, the fill and the frame behind an element.</summary>
  private void PaintSurface(IGraphics g, ChartSurfaceElement element, Rectangle bounds, Color back, Color border, int borderWidth)
    => SurfacePainter.Paint(g, this, bounds, back, element.Surface, border, borderWidth, element.Surface is { } surface ? this.ScaleOffset(surface.ShadowOffset) : 0);

  private int ScaleOffset(int offset) => Math.Sign(offset) * this.Scale(Math.Abs(offset));

  private void PaintArea(IGraphics g, ITheme theme, ChartArea area) {
    var context = area.Context;
    var plot = context.PlotArea;
    if (plot.IsEmpty)
      return;

    if (context.Scene is { } scene) {
      this.PaintScene(g, theme, area, scene);
      return;
    }

    this.PaintSurface(g, area, context.UsesAxes ? plot : context.Bounds, area.BackColor, default, 0);
    this.RaisePaint(this.PrePaint, g, area, plot);

    if (context.UsesAxes) {
      this.PaintInterlaced(g, theme, context, area.XAxis);
      this.PaintInterlaced(g, theme, context, area.YAxis);
      this.PaintInterlaced(g, theme, context, area.Y2Axis);
      if (area.SecondX is { } x2)
        this.PaintInterlaced(g, theme, context, x2);
      PaintGrid(g, theme, context, area.XAxis);
      PaintGrid(g, theme, context, area.YAxis);
      if (area.Y2Axis.Layout.Shown && !area.YAxis.MajorGrid.Enabled)
        PaintGrid(g, theme, context, area.Y2Axis);
      if (context.SplitsX && !area.XAxis.MajorGrid.Enabled)
        PaintGrid(g, theme, context, area.X2Axis);
      this.PaintStrips(g, theme, context, area.XAxis);
      this.PaintStrips(g, theme, context, area.YAxis);
      this.PaintStrips(g, theme, context, area.Y2Axis);
      if (area.SecondX is { } other)
        this.PaintStrips(g, theme, context, other);
    }

    // Markers on the edge of the plot stay whole; data beyond a fixed axis range is cut off.
    var overhang = context.IsZoomed ? 0 : this.Scale(8);
    var slides = context.UsesAxes && this.IsSliding;
    if (slides)
      g.PushClip(plot);
    var reach = context.UsesAxes ? Rectangle.Intersect(Rectangle.Inflate(plot, overhang, overhang), context.Bounds) : context.Bounds;
    var data = this.Animated(g, context);
    for (var i = 0; i < context.GroupCount; ++i) {
      // Handlers draw outside the clip, as over the room above a bar.
      this.RaiseSeriesPaint(this.PrePaint, g, context, context.Groups[i]);
      g.PushClip(reach);
      var renderer = context.Use(i);
      renderer.Render(context, renderer.AnimatesItself ? g : data);
      g.PopClip();
      this.RaiseSeriesPaint(this.PostPaint, g, context, context.Groups[i]);
    }

    for (var i = 0; i < context.GroupCount; ++i)
      foreach (var series in context.Groups[i].Series)
        ChartRenderer.DrawLabels(context, data, series);
    if (slides)
      g.PopClip();

    if (!context.UsesAxes) {
      this.RaisePaint(this.PostPaint, g, area, plot);
      return;
    }

    this.PaintBreaks(g, theme, context, area.YAxis);
    this.PaintBreaks(g, theme, context, area.Y2Axis);
    this.PaintCursors(g, context);

    if (area.BorderWidth > 0)
      SurfacePainter.Frame(g, plot, area.BorderColor.IsEmpty ? theme.Border : area.BorderColor, this.Scale(area.BorderWidth), area.BorderDashStyle);

    this.PaintAxis(g, theme, context, area.XAxis);
    this.PaintAxis(g, theme, context, area.YAxis);
    this.PaintAxis(g, theme, context, area.Y2Axis);
    if (area.SecondX is { } secondX)
      this.PaintAxis(g, theme, context, secondX);
    this.PaintBars(g, theme, context);
    this.RaisePaint(this.PostPaint, g, area, plot);
    if (this.EnableCrosshair && _pointerInside && !this.IsStill && plot.Contains(_pointer)) {
      g.DrawLine(theme.DisabledText, _pointer.X, plot.Top, _pointer.X, plot.Bottom, 1, DashStyle.Dash);
      g.DrawLine(theme.DisabledText, plot.Left, _pointer.Y, plot.Right, _pointer.Y, 1, DashStyle.Dash);
    }
  }

  /// <summary>Draws the strip lines of an axis; without a surface it draws nothing and tells the one at a point.</summary>
  private ChartStripLine? PaintStrips(IGraphics? g, ITheme theme, ChartRenderContext context, ChartAxis axis, Point at = default) {
    if (axis.Layout.Off || axis.Strips is not { Count: > 0 } strips || axis.AxisType == ChartAxisType.Secondary && !axis.Layout.Shown)
      return null;

    ChartStripLine? found = null;

    var (min, max) = axis.IsXAxis ? (context.For(axis).XMin, context.XMax) : axis.AxisType == ChartAxisType.Secondary ? (context.Y2Min, context.Y2Max) : (context.YMin, context.YMax);
    g?.PushClip(context.PlotArea);
    foreach (var strip in strips.Items) {
      // Categories have no calendar.
      var unit = axis.Layout.Slots > 0 ? ChartIntervalType.Number : strip.IntervalType;
      var offsetUnit = strip.IntervalOffsetType is ChartIntervalType.Auto or ChartIntervalType.NotSet ? unit : strip.IntervalOffsetType;
      var repeats = strip.Interval > 0;
      var dated = repeats && ChartIntervals.IsDate(unit) && ChartIntervals.Holds(min);
      if (!dated)
        unit = ChartIntervalType.Number;

      // From the band that may still reach into the range; dates start where their unit does.
      var place = !repeats ? 0
        : dated ? ChartIntervals.Align(min - Width(min) - Moved(min) - ChartIntervals.Step(min, strip.Interval, unit), strip.Interval, unit)
        : Math.Floor((min - strip.StripWidth - strip.IntervalOffset) / strip.Interval) * strip.Interval;
      for (var drawn = 0; drawn < ChartIntervals.Limit; ++drawn, place += ChartIntervals.Step(place, strip.Interval, unit)) {
        var start = place + Moved(place);
        if (start > max + 1)
          break;

        var width = Width(start);
        if (start + width >= min && StripBand(context, axis, start, width) is { Width: >= 0, Height: >= 0 } band)
          if (g is not null)
            this.PaintStrip(g, theme, context, axis, strip, band, width);
          else if ((width > 0 ? band : Rectangle.Inflate(band, band.Width == 0 ? HitSlack : 0, band.Height == 0 ? HitSlack : 0)).Contains(at))
            found = strip;
        if (!repeats)
          break;
      }

      double Moved(double at) => axis.Layout.Slots > 0 ? strip.IntervalOffset : ChartIntervals.Step(at, strip.IntervalOffset, repeats ? offsetUnit : ChartIntervalType.Number);
      double Width(double at) => axis.Layout.Slots > 0 ? strip.StripWidth : ChartIntervals.Step(at, strip.StripWidth, strip.StripWidthType);
    }

    g?.PopClip();
    return found;
  }

  /// <summary>How far beside a line of the plot a point still counts as on it.</summary>
  private const int HitSlack = 2;

  /// <summary>A band across the plot, or a line without a width; a negative size is out of reach.</summary>
  private static Rectangle StripBand(ChartRenderContext context, ChartAxis axis, double start, double size) {
    var plot = context.PlotArea;
    var upright = axis.IsXAxis != context.IsHorizontal;
    int from = Pixel(start), to = size > 0 ? Pixel(start + size) : from;
    if (from > to)
      (from, to) = (to, from);

    // Far ends of a band outside the axis range stay near the plot.
    from = Math.Max(from, (upright ? plot.Left : plot.Top) - 100);
    to = Math.Min(to, (upright ? plot.Right : plot.Bottom) + 100);
    return upright ? new(from, plot.Top, to - from, plot.Height) : new(plot.Left, from, plot.Width, to - from);

    int Pixel(double value) => axis.IsXAxis ? context.For(axis).XToPixel(context.IsCategorical ? context.SlotOfValue(value) : value) : context.YToPixel(value, axis.AxisType);
  }

  private void PaintStrip(IGraphics g, ITheme theme, ChartRenderContext context, ChartAxis axis, ChartStripLine strip, Rectangle band, double size) {
    var plot = context.PlotArea;
    var upright = axis.IsXAxis != context.IsHorizontal;
    var (from, to) = upright ? (band.Left, band.Right) : (band.Top, band.Bottom);
    if (size > 0)
      SurfacePainter.Fill(g, this, band, strip.BackColor.IsEmpty && strip.Surface is not { Fills: true } ? ShapeRenderer.SurfaceOf(context) : strip.BackColor, strip.Surface);
    if (strip.BorderWidth > 0 && (size <= 0 || !strip.BorderColor.IsEmpty)) {
      var color = strip.BorderColor.IsEmpty ? theme.ControlText : strip.BorderColor;
      var width = this.Scale(strip.BorderWidth);
      var dash = ToDash(strip.BorderDashStyle);
      DrawGridLine(g, color, width, dash, plot, upright, from);
      if (to > from)
        DrawGridLine(g, color, width, dash, plot, upright, to);
    }

    if (strip.Text.Length == 0)
      return;

    var gap = this.Scale(4);
    var alignment = strip.TextAlignment;
    if (size <= 0 && upright) {
      // On the side of the line with more room.
      var right = from < plot.X + plot.Width / 2;
      band = right ? new(from + gap, plot.Top + gap, plot.Right - from - gap, plot.Height) : new(plot.Left, plot.Top + gap, from - gap - plot.Left, plot.Height);
      alignment = right ? ContentAlignment.TopLeft : ContentAlignment.TopRight;
    } else if (size <= 0) {
      var over = from > plot.Y + plot.Height / 4;
      band = over ? new(plot.Left + gap, plot.Top, plot.Width - gap * 2, from - 1 - plot.Top) : new(plot.Left + gap, from + 2, plot.Width - gap * 2, plot.Bottom - from - 2);
      alignment = ((int)strip.TextAlignment % 3, over) switch {
        (0, true) => ContentAlignment.BottomLeft,
        (1, true) => ContentAlignment.BottomCenter,
        (_, true) => ContentAlignment.BottomRight,
        (0, _) => ContentAlignment.TopLeft,
        (1, _) => ContentAlignment.TopCenter,
        _ => ContentAlignment.TopRight,
      };
    } else
      band = Rectangle.Intersect(Rectangle.Inflate(band, -gap, -1), plot);

    if (band.Width <= 0 || band.Height <= 0)
      return;

    var font = strip.Font ?? this.Font;
    var fore = strip.ForeColor.IsEmpty ? theme.ControlText : strip.ForeColor;
    if (strip.TextOrientation is not (ChartTextOrientation.Rotated90 or ChartTextOrientation.Rotated270)) {
      g.DrawText(strip.Text, font, fore, band, alignment, TextTrimming.Ellipsis);
      return;
    }

    // Turned text is centred in its box, so the box is as large as the text and stands where the alignment says.
    var text = g.MeasureText(strip.Text, font);
    int width90 = Math.Min(band.Width, text.Height), height90 = Math.Min(band.Height, text.Width);
    g.DrawTextRotated(strip.Text, font, fore, new(band.X + (band.Width - width90) * ((int)alignment % 3) / 2, band.Y + (band.Height - height90) * ((int)alignment / 3) / 2, width90, height90),
      strip.TextOrientation == ChartTextOrientation.Rotated90);
  }

  private void PaintGrid(IGraphics g, ITheme theme, ChartRenderContext context, ChartAxis axis) {
    this.PaintMinorGrid(g, theme, context, axis);
    this.PaintMajorGrid(g, theme, context, axis);
  }

  /// <summary>Draws the minor lines; without a surface it draws nothing and tells whether one is at a pixel.</summary>
  private bool PaintMinorGrid(IGraphics? g, ITheme theme, ChartRenderContext context, ChartAxis axis, Point at = default) {
    var layout = axis.Layout;
    if (layout.Off || !layout.Shown && axis.IsXAxis)
      return false;

    var plot = context.PlotArea;
    var along = layout.Edge is AxisEdge.Bottom or AxisEdge.Top;
    var minor = axis.MinorGrid;
    if (minor.Enabled && layout.Interval > 0 && axis.ScaleType != ChartScaleType.Logarithmic) {
      var color = minor.LineColor.IsEmpty ? Blend(theme.GridLine, this.BackColor) : minor.LineColor;
      for (var walk = MinorWalk(axis, minor); walk.MoveNext();)
        if (DrawGridLine(g, color, this.Scale(minor.LineWidth), minor.Dash, plot, along, PixelOf(context, axis, walk.Current), at))
          return true;
    }

    return false;
  }

  /// <summary>Draws the major lines; without a surface it draws nothing and tells whether one is at a pixel.</summary>
  private bool PaintMajorGrid(IGraphics? g, ITheme theme, ChartRenderContext context, ChartAxis axis, Point at = default) {
    var layout = axis.Layout;
    var major = axis.MajorGrid;
    if (!major.Enabled || layout.Off || !layout.Shown && axis.IsXAxis)
      return false;

    var plot = context.PlotArea;
    var along = layout.Edge is AxisEdge.Bottom or AxisEdge.Top;

    var lineColor = major.LineColor.IsEmpty ? theme.GridLine : major.LineColor;
    var width = this.Scale(major.LineWidth);
    if (axis.Custom is { } labels && labels.Draw(ChartGridTickTypes.Gridline)) {
      foreach (var label in labels.Items)
        if ((label.GridTicks & ChartGridTickTypes.Gridline) != 0)
          if (DrawGridLine(g, lineColor, width, major.Dash, plot, along, PixelOf(context, axis, PlaceOf(context, axis, label.Center)), at))
            return true;
      return false;
    }

    if ((layout.OwnLabels || major.HasOwnInterval) && axis.ScaleType != ChartScaleType.Logarithmic && layout.Slots == 0) {
      for (var walk = ChartIntervals.Walk(axis, major); walk.MoveNext();)
        if (DrawGridLine(g, lineColor, width, major.Dash, plot, along, PixelOf(context, axis, walk.Current), at))
          return true;
      return false;
    }

    if (axis.IsXAxis && context.For(axis).IsCategorical) {
      // Between the slots rather than through the bars.
      var step = major.Interval >= 1 ? (int)Math.Min(context.CategoryCount, Math.Round(major.Interval)) : 1;
      for (var slot = 0; slot <= context.CategoryCount; slot += step)
        if (DrawGridLine(g, lineColor, width, major.Dash, plot, along, context.XToPixel(slot - 0.5), at))
          return true;
      return false;
    }

    for (var i = 0; i < layout.Count; ++i)
      if (DrawGridLine(g, lineColor, width, major.Dash, plot, along, layout.Pixels[i], at))
        return true;
    return false;
  }

  private static int PixelOf(ChartRenderContext context, ChartAxis axis, double value) => axis.IsXAxis ? context.For(axis).XToPixel(value) : context.YToPixel(value, axis.AxisType);

  /// <summary>The values between the major ones: a fifth of their distance, or a shorter unit of the calendar.</summary>
  private static TickWalk MinorWalk(ChartAxis axis, ChartIntervalElement minor) {
    var layout = axis.Layout;
    if (minor.HasOwnInterval)
      return ChartIntervals.Walk(axis, minor);
    if (!ChartIntervals.IsDate(layout.IntervalType))
      return new(layout, layout.Interval / 5, ChartIntervalType.Number, ChartIntervals.Start(axis, null), ChartIntervalType.Number);

    var (size, type) = ChartIntervals.Automatic(layout.Min, layout.Min + (layout.Max - layout.Min) / 4, layout.ValueType == ChartValueType.Date);
    return new(layout, size, type, 0, type);
  }

  /// <summary>Draws the marks of an axis; without a surface it draws nothing and tells whether one is at a point.</summary>
  private bool PaintTicks(IGraphics? g, ChartRenderContext context, ChartAxis axis, ChartTickMark? mark, bool major, Color lineColor, Point at = default) {
    var (outside, inside) = this.TickLength(axis, mark, major);
    if (outside + inside == 0 || !major && axis.Layout.Slots > 0)
      return false;

    var layout = axis.Layout;
    var color = mark is null || mark.LineColor.IsEmpty ? lineColor : mark.LineColor;
    var width = this.Scale(mark?.LineWidth ?? axis.LineWidth);
    var dash = mark?.Dash ?? DashStyle.Solid;
    if (major && axis.Custom is { } labels && labels.Draw(ChartGridTickTypes.TickMark)) {
      foreach (var label in labels.Items)
        if ((label.GridTicks & ChartGridTickTypes.TickMark) != 0 && PlaceOf(context, axis, label.Center) is var place && place >= layout.Min && place <= layout.Max)
          if (DrawTick(g, layout.Marks, layout.Edge, PixelOf(context, axis, place), outside, inside, color, width, dash, at))
            return true;
      return false;
    }

    if (axis.ScaleType == ChartScaleType.Logarithmic || major && !layout.OwnLabels && mark is not { HasOwnInterval: true }) {
      if (major)
        for (var i = 0; i < layout.Count; ++i)
          if (DrawTick(g, layout.Marks, layout.Edge, layout.Pixels[i], outside, inside, color, width, dash, at))
            return true;
      return false;
    }

    for (var walk = major ? ChartIntervals.Walk(axis, mark) : MinorWalk(axis, mark!); walk.MoveNext();)
      if (DrawTick(g, layout.Marks, layout.Edge, PixelOf(context, axis, walk.Current), outside, inside, color, width, dash, at))
        return true;
    return false;
  }

  private static bool DrawTick(IGraphics? g, int line, AxisEdge edge, int pixel, int outside, int inside, Color color, int width, DashStyle dash, Point at) {
    if (g is null)
      return edge switch {
        AxisEdge.Left => Near(at.Y, at.X, line - outside, line + inside),
        AxisEdge.Right => Near(at.Y, at.X, line - inside, line + outside),
        AxisEdge.Top => Near(at.X, at.Y, line - outside, line + inside),
        _ => Near(at.X, at.Y, line - inside, line + outside),
      };

    switch (edge) {
      case AxisEdge.Left:
        g.DrawLine(color, line - outside, pixel, line + inside, pixel, width, dash);
        break;
      case AxisEdge.Right:
        g.DrawLine(color, line - inside, pixel, line + outside, pixel, width, dash);
        break;
      case AxisEdge.Top:
        g.DrawLine(color, pixel, line - outside, pixel, line + inside, width, dash);
        break;
      default:
        g.DrawLine(color, pixel, line - inside, pixel, line + outside, width, dash);
        break;
    }

    return false;

    bool Near(int along, int across, int from, int to) => Math.Abs(along - pixel) <= HitSlack && across >= from && across <= to;
  }

  /// <summary>Draws a line across the plot; without a surface it draws nothing and tells whether the line is at a point.</summary>
  private static bool DrawGridLine(IGraphics? g, Color color, int width, DashStyle dash, Rectangle plot, bool along, int pixel, Point at = default) {
    if (g is null)
      return Math.Abs(pixel - (along ? at.X : at.Y)) <= HitSlack;

    if (along) {
      if (pixel >= plot.Left && pixel <= plot.Right)
        g.DrawLine(color, pixel, plot.Top, pixel, plot.Bottom, width, dash);
    } else if (pixel >= plot.Top && pixel <= plot.Bottom)
      g.DrawLine(color, plot.Left, pixel, plot.Right, pixel, width, dash);
    return false;
  }

  private void PaintAxis(IGraphics g, ITheme theme, ChartRenderContext context, ChartAxis axis) {
    var layout = axis.Layout;
    if (!layout.Shown)
      return;

    var lineColor = axis.LineColor.IsEmpty ? theme.Border : axis.LineColor;
    var width = this.Scale(axis.LineWidth);
    this.PaintLine(g, context, axis, lineColor, width);

    var labelColor = axis.LabelStyle.ForeColor.IsEmpty ? theme.ControlText : axis.LabelStyle.ForeColor;
    this.PaintTicks(g, context, axis, axis.MinorMark, false, lineColor);
    this.PaintTicks(g, context, axis, axis.MajorMark, true, lineColor);
    for (var i = 0; i < layout.Count; ++i)
      if (!layout.LabelBounds[i].IsEmpty)
        PaintLabel(g, layout, i, CustomLabelAt(context, axis, layout.Values[i]) is { ForeColor: { IsEmpty: false } own } ? own : labelColor);
    this.PaintCustomRows(g, axis, labelColor, lineColor);

    if (!layout.TitleBounds.IsEmpty) {
      var alignment = layout.Edge switch {
        AxisEdge.Left => ContentAlignment.MiddleLeft,
        AxisEdge.Right => ContentAlignment.MiddleRight,
        _ => axis.TitleAlignment switch {
          ChartAlignment.Near => ContentAlignment.MiddleLeft,
          ChartAlignment.Far => ContentAlignment.MiddleRight,
          _ => ContentAlignment.MiddleCenter,
        },
      };
      g.DrawText(axis.Title, axis.TitleFont ?? this.Font, axis.TitleColor.IsEmpty ? theme.ControlText : axis.TitleColor, layout.TitleBounds, alignment, TextTrimming.Ellipsis);
    }
  }

  /// <summary>Halfway between two colours: a faded symbol, a minor grid line.</summary>
  private static Color Blend(Color color, Color background)
    => Color.FromArgb(255, (color.R + background.R) / 2, (color.G + background.G) / 2, (color.B + background.B) / 2);

  internal static DashStyle ToDash(ChartLineStyle style) => style switch {
    ChartLineStyle.Dash => DashStyle.Dash,
    ChartLineStyle.Dot => DashStyle.Dot,
    ChartLineStyle.DashDot => DashStyle.DashDot,
    ChartLineStyle.DashDotDot => DashStyle.DashDotDot,
    _ => DashStyle.Solid,
  };
}
