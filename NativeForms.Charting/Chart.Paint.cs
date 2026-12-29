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
    var client = new Rectangle(0, 0, this.Width, this.Height);
    var borderWidth = this.Scale(this.BorderlineWidth);
    var borderColor = this.BorderlineColor.IsEmpty ? theme.Border : this.BorderlineColor;
    var skinned = _look?.Skin is { SkinStyle: not ChartBorderSkinStyle.None };
    if (skinned)
      BorderSkinPainter.Paint(g, _look!.Skin!, client, SkinRadius * (float)this.DpiScale, (float)this.DpiScale, this.BackColor, _look.Gradient, _look.Secondary, borderColor, borderWidth);
    else
      SurfacePainter.Fill(g, client, this.BackColor, this.BackGradientStyle, this.BackSecondaryColor);
    if (this.PrePaint is { } prePaint)
      prePaint(this, (_paintArgs ??= new(this)).Reset(g, client));

    this.PaintTitles(g, theme);
    if (_areas is { Count: > 0 } areas) {
      foreach (var area in areas.Items)
        if (area.Visible)
          this.PaintArea(g, theme, area);
    } else
      this.PaintArea(g, theme, this.ImplicitArea);

    if (_legends is { Count: > 0 } legends) {
      foreach (var legend in legends.Items)
        this.PaintLegend(g, theme, legend);
    } else if (_implicitLegend is { } implicitLegend && this.ShowLegend)
      this.PaintLegend(g, theme, implicitLegend);

    if (borderWidth > 0 && !skinned) {
      var width = borderWidth;
      var frame = new Rectangle(width / 2, width / 2, Math.Max(0, this.Width - width), Math.Max(0, this.Height - width));
      Span<Point> corners = [frame.Location, new(frame.Right, frame.Top), new(frame.Right, frame.Bottom), new(frame.Left, frame.Bottom)];
      g.DrawPolygon(borderColor, corners, width, ToDash(this.BorderlineDashStyle));
    }

    this.PostPaint?.Invoke(this, (_paintArgs ??= new(this)).Reset(g, client));
  }

  private void PaintTitles(IGraphics g, ITheme theme) {
    if (!_titleBounds.IsEmpty)
      g.DrawText(this.Title, this.TitleFont, theme.ControlText, _titleBounds, ContentAlignment.MiddleCenter, TextTrimming.Ellipsis);
    if (!_subtitleBounds.IsEmpty)
      g.DrawText(this.Subtitle, this.Font, theme.DisabledText, _subtitleBounds, ContentAlignment.MiddleCenter, TextTrimming.Ellipsis);

    if (_titles is null)
      return;

    foreach (var title in _titles.Items) {
      if (title.Bounds.IsEmpty)
        continue;

      this.PaintSurface(g, title, title.Bounds, title.BackColor, title.BorderColor.IsEmpty ? theme.Border : title.BorderColor, this.Scale(title.BorderWidth));
      if (title.Surface is { ShadowOffset: not 0 } shadow && title.BackColor.A == 0 && shadow.Gradient == ChartGradientStyle.None) {
        // Without a surface the letters cast the shadow, in a mixed colour as text need not be translucent.
        var offset = this.ScaleOffset(shadow.ShadowOffset);
        var color = SurfacePainter.Mix(this.BackColor, Color.FromArgb(255, shadow.ShadowColor), shadow.ShadowColor.A / 255.0);
        g.DrawText(title.Text, title.ResolvedFont, color, title.Bounds with { X = title.Bounds.X + offset, Y = title.Bounds.Y + offset }, title.Alignment, TextTrimming.Ellipsis);
      }

      g.DrawText(title.Text, title.ResolvedFont, title.ForeColor.IsEmpty ? theme.ControlText : title.ForeColor, title.Bounds, title.Alignment, TextTrimming.Ellipsis);
    }
  }

  /// <summary>The shadow, the fill and the frame behind an element.</summary>
  private void PaintSurface(IGraphics g, ChartSurfaceElement element, Rectangle bounds, Color back, Color border, int borderWidth)
    => SurfacePainter.Paint(g, bounds, back, element.Surface, border, borderWidth, element.Surface is { } surface ? this.ScaleOffset(surface.ShadowOffset) : 0);

  private int ScaleOffset(int offset) => Math.Sign(offset) * this.Scale(Math.Abs(offset));

  private void PaintArea(IGraphics g, ITheme theme, ChartArea area) {
    var context = area.Context;
    var plot = context.PlotArea;
    if (plot.IsEmpty)
      return;

    this.PaintSurface(g, area, context.UsesAxes ? plot : context.Bounds, area.BackColor, default, 0);

    if (context.UsesAxes) {
      PaintGrid(g, theme, context, area.XAxis);
      PaintGrid(g, theme, context, area.YAxis);
      if (area.Y2Axis.Layout.Shown && !area.YAxis.MajorGrid.Enabled)
        PaintGrid(g, theme, context, area.Y2Axis);
      this.PaintStrips(g, theme, context, area.XAxis);
      this.PaintStrips(g, theme, context, area.YAxis);
      this.PaintStrips(g, theme, context, area.Y2Axis);
    }

    // Markers on the edge of the plot stay whole; data beyond a fixed axis range is cut off.
    var overhang = this.Scale(8);
    var slides = context.UsesAxes && this.IsSliding;
    if (slides)
      g.PushClip(plot);
    g.PushClip(context.UsesAxes ? Rectangle.Intersect(Rectangle.Inflate(plot, overhang, overhang), context.Bounds) : context.Bounds);
    var data = this.Animated(g, context);
    for (var i = 0; i < context.GroupCount; ++i)
      context.Use(i).Render(context, data);

    g.PopClip();
    for (var i = 0; i < context.GroupCount; ++i)
      foreach (var series in context.Groups[i].Series)
        ChartRenderer.DrawLabels(context, data, series);
    if (slides)
      g.PopClip();

    if (!context.UsesAxes)
      return;

    if (area.BorderWidth > 0)
      SurfacePainter.Frame(g, plot, area.BorderColor.IsEmpty ? theme.Border : area.BorderColor, this.Scale(area.BorderWidth), area.BorderDashStyle);

    this.PaintAxis(g, theme, context, area.XAxis);
    this.PaintAxis(g, theme, context, area.YAxis);
    this.PaintAxis(g, theme, context, area.Y2Axis);
    if (this.EnableCrosshair && _pointerInside && plot.Contains(_pointer)) {
      g.DrawLine(theme.DisabledText, _pointer.X, plot.Top, _pointer.X, plot.Bottom, 1, DashStyle.Dash);
      g.DrawLine(theme.DisabledText, plot.Left, _pointer.Y, plot.Right, _pointer.Y, 1, DashStyle.Dash);
    }
  }

  private void PaintStrips(IGraphics g, ITheme theme, ChartRenderContext context, ChartAxis axis) {
    if (axis.Strips is not { Count: > 0 } strips || axis.AxisType == ChartAxisType.Secondary && !axis.Layout.Shown)
      return;

    var (min, max) = axis.IsXAxis ? (context.XMin, context.XMax) : axis.AxisType == ChartAxisType.Secondary ? (context.Y2Min, context.Y2Max) : (context.YMin, context.YMax);
    g.PushClip(context.PlotArea);
    foreach (var strip in strips.Items) {
      var start = strip.IntervalOffset;
      if (strip.Interval > 0)
        start += Math.Floor((min - strip.StripWidth - start) / strip.Interval) * strip.Interval;
      for (var drawn = 0; drawn < 1000 && start <= max + 1; ++drawn, start += strip.Interval) {
        if (start + strip.StripWidth >= min)
          this.PaintStrip(g, theme, context, axis, strip, start);
        if (strip.Interval <= 0)
          break;
      }
    }

    g.PopClip();
  }

  private void PaintStrip(IGraphics g, ITheme theme, ChartRenderContext context, ChartAxis axis, ChartStripLine strip, double start) {
    var plot = context.PlotArea;
    var upright = axis.IsXAxis != context.IsHorizontal;
    int from = Pixel(start), to = strip.StripWidth > 0 ? Pixel(start + strip.StripWidth) : from;
    if (from > to)
      (from, to) = (to, from);

    // Far ends of a band outside the axis range stay near the plot.
    from = Math.Max(from, (upright ? plot.Left : plot.Top) - 100);
    to = Math.Min(to, (upright ? plot.Right : plot.Bottom) + 100);
    if (to < from)
      return;

    var band = upright ? new Rectangle(from, plot.Top, to - from, plot.Height) : new Rectangle(plot.Left, from, plot.Width, to - from);
    if (strip.StripWidth > 0)
      g.FillRectangle(strip.BackColor.IsEmpty ? ShapeRenderer.SurfaceOf(context) : strip.BackColor, band);
    if (strip.BorderWidth > 0 && (strip.StripWidth <= 0 || !strip.BorderColor.IsEmpty)) {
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
    if (strip.StripWidth <= 0 && upright) {
      // On the side of the line with more room.
      var right = from < plot.X + plot.Width / 2;
      band = right ? new(from + gap, plot.Top + gap, plot.Right - from - gap, plot.Height) : new(plot.Left, plot.Top + gap, from - gap - plot.Left, plot.Height);
      alignment = right ? ContentAlignment.TopLeft : ContentAlignment.TopRight;
    } else if (strip.StripWidth <= 0) {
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

    if (band.Width > 0 && band.Height > 0)
      g.DrawText(strip.Text, strip.Font ?? this.Font, strip.ForeColor.IsEmpty ? theme.ControlText : strip.ForeColor, band, alignment, TextTrimming.Ellipsis);

    int Pixel(double value) => axis.IsXAxis ? context.XToPixel(context.IsCategorical ? context.SlotOfValue(value) : value) : context.YToPixel(value, axis.AxisType);
  }

  private void PaintGrid(IGraphics g, ITheme theme, ChartRenderContext context, ChartAxis axis) {
    var layout = axis.Layout;
    if (!layout.Shown && axis.IsXAxis)
      return;

    var plot = context.PlotArea;
    var along = layout.Edge is AxisEdge.Bottom or AxisEdge.Top;
    var minor = axis.MinorGrid;
    if (minor.Enabled && layout.Interval > 0 && axis.ScaleType != ChartScaleType.Logarithmic) {
      var step = minor.Interval > 0 ? minor.Interval : layout.Interval / 5;
      var color = minor.LineColor.IsEmpty ? Blend(theme.GridLine, this.BackColor) : minor.LineColor;
      var first = Math.Ceiling(layout.Min / step - 1e-9) * step;
      var drawn = 0;
      for (var value = first; value <= layout.Max + step * 1e-9 && drawn < 1000; value += step, ++drawn) {
        var pixel = axis.IsXAxis ? context.XToPixel(value) : context.YToPixel(value, axis.AxisType);
        DrawGridLine(g, color, this.Scale(minor.LineWidth), minor.Dash, plot, along, pixel);
      }
    }

    var major = axis.MajorGrid;
    if (!major.Enabled)
      return;

    var lineColor = major.LineColor.IsEmpty ? theme.GridLine : major.LineColor;
    var width = this.Scale(major.LineWidth);
    if (major.Interval > 0 && axis.ScaleType != ChartScaleType.Logarithmic && !context.IsCategorical) {
      var first = Math.Ceiling(layout.Min / major.Interval - 1e-9) * major.Interval;
      var drawn = 0;
      for (var value = first; value <= layout.Max + major.Interval * 1e-9 && drawn < 1000; value += major.Interval, ++drawn)
        DrawGridLine(g, lineColor, width, major.Dash, plot, along, axis.IsXAxis ? context.XToPixel(value) : context.YToPixel(value, axis.AxisType));
      return;
    }

    if (axis.IsXAxis && context.IsCategorical) {
      // Between the slots rather than through the bars.
      for (var slot = 0; slot <= context.CategoryCount; ++slot)
        DrawGridLine(g, lineColor, width, major.Dash, plot, along, context.XToPixel(slot - 0.5));
      return;
    }

    for (var i = 0; i < layout.Count; ++i)
      DrawGridLine(g, lineColor, width, major.Dash, plot, along, layout.Pixels[i]);
  }

  private static void DrawGridLine(IGraphics g, Color color, int width, DashStyle dash, Rectangle plot, bool along, int pixel) {
    if (along) {
      if (pixel >= plot.Left && pixel <= plot.Right)
        g.DrawLine(color, pixel, plot.Top, pixel, plot.Bottom, width, dash);
    } else if (pixel >= plot.Top && pixel <= plot.Bottom)
      g.DrawLine(color, plot.Left, pixel, plot.Right, pixel, width, dash);
  }

  private void PaintAxis(IGraphics g, ITheme theme, ChartRenderContext context, ChartAxis axis) {
    var layout = axis.Layout;
    if (!layout.Shown)
      return;

    var plot = context.PlotArea;
    var lineColor = axis.LineColor.IsEmpty ? theme.Border : axis.LineColor;
    var width = this.Scale(axis.LineWidth);
    var tick = this.Scale(axis.MajorTickLength);
    switch (layout.Edge) {
      case AxisEdge.Left:
        g.DrawLine(lineColor, plot.Left, plot.Top, plot.Left, plot.Bottom, width);
        break;
      case AxisEdge.Right:
        g.DrawLine(lineColor, plot.Right, plot.Top, plot.Right, plot.Bottom, width);
        break;
      case AxisEdge.Top:
        g.DrawLine(lineColor, plot.Left, plot.Top, plot.Right, plot.Top, width);
        break;
      default:
        g.DrawLine(lineColor, plot.Left, plot.Bottom, plot.Right, plot.Bottom, width);
        break;
    }

    var labelColor = axis.LabelStyle.ForeColor.IsEmpty ? theme.ControlText : axis.LabelStyle.ForeColor;
    for (var i = 0; i < layout.Count; ++i) {
      var pixel = layout.Pixels[i];
      if (tick > 0)
        switch (layout.Edge) {
          case AxisEdge.Left:
            g.DrawLine(lineColor, plot.Left - tick, pixel, plot.Left, pixel, width);
            break;
          case AxisEdge.Right:
            g.DrawLine(lineColor, plot.Right, pixel, plot.Right + tick, pixel, width);
            break;
          case AxisEdge.Top:
            g.DrawLine(lineColor, pixel, plot.Top - tick, pixel, plot.Top, width);
            break;
          default:
            g.DrawLine(lineColor, pixel, plot.Bottom, pixel, plot.Bottom + tick, width);
            break;
        }

      if (!layout.LabelBounds[i].IsEmpty)
        PaintLabel(g, layout, i, labelColor);
    }

    if (!layout.TitleBounds.IsEmpty) {
      var alignment = layout.Edge switch {
        AxisEdge.Left => ContentAlignment.MiddleLeft,
        AxisEdge.Right => ContentAlignment.MiddleRight,
        _ => ContentAlignment.MiddleCenter,
      };
      g.DrawText(axis.Title, axis.TitleFont ?? this.Font, axis.TitleColor.IsEmpty ? theme.ControlText : axis.TitleColor, layout.TitleBounds, alignment, TextTrimming.Ellipsis);
    }
  }

  private void PaintLegend(IGraphics g, ITheme theme, ChartLegend legend) {
    if (legend.Bounds.IsEmpty || legend.Items.Count == 0)
      return;

    this.PaintSurface(g, legend, legend.Bounds, legend.BackgroundColor, legend.BorderColor.IsEmpty ? theme.Border : legend.BorderColor, this.Scale(legend.BorderWidth));

    var textColor = legend.TextColor.IsEmpty ? theme.ControlText : legend.TextColor;
    foreach (var item in legend.Items) {
      if (item.Bounds.IsEmpty)
        continue;

      var hot = ReferenceEquals(item, _hotLegendItem) && legend.InteractiveHighlight;
      if (hot)
        g.FillRectangle(theme.SelectionBackground, Rectangle.Inflate(item.Bounds, this.Scale(2), this.Scale(1)));

      var color = item.Visible ? item.Color : Blend(item.Color, this.BackColor);
      var symbol = item.SymbolBounds;
      switch (item.SymbolType) {
        case LegendSymbolType.Line: {
          var middle = symbol.Top + symbol.Height / 2;
          g.DrawLine(color, symbol.Left, middle, symbol.Right, middle, this.Scale(2));
          if (item.ShowMarker)
            ChartRenderer.DrawMarker(g, new(symbol.Left + symbol.Width / 2, middle), item.MarkerStyle, Math.Min(symbol.Height, this.Scale(8)), color, Color.Empty);
          break;
        }
        case LegendSymbolType.Circle: {
          var diameter = Math.Min(symbol.Width, symbol.Height);
          g.FillEllipse(color, new(symbol.Left + (symbol.Width - diameter) / 2, symbol.Top, diameter, diameter));
          break;
        }
        default:
          g.FillRectangle(color, symbol);
          break;
      }

      g.DrawText(item.Text, legend.ResolvedFont, item.Visible ? (hot ? theme.ControlText : textColor) : theme.DisabledText, item.TextBounds, ContentAlignment.MiddleLeft, TextTrimming.Ellipsis);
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
