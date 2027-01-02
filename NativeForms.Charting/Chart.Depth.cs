using System.Drawing;
using Hawkynt.NativeForms.Charting.Renderers;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

// 3-D areas: the rows of a scene, how it is painted and what of it lies at a point. A flat chart comes here nowhere but at the
// question whether its area has a scene.
public partial class Chart {
  /// <summary>Puts the series of an area into rows behind each other, the first one at the back.</summary>
  private void Deepen(ChartRenderContext context, ChartArea3DStyle style) {
    var scene = context.Deepen();
    double width = double.PositiveInfinity, slots = double.PositiveInfinity;
    for (var g = 0; g < context.GroupCount; ++g) {
      var renderer = context.Use(g);
      var group = context.Groups[g].Series;
      var shares = renderer.SharesDepth(context);
      var first = scene.RowCount;
      foreach (var series in group)
        RowOf(series, g, shares, first).Series.Add(series);
      for (var i = first; i < scene.RowCount; ++i)
        scene[i].LabelsInFront = shares || renderer is BarRenderer;

      if (renderer is BarRenderer)
        slots = Math.Min(slots, BarRenderer.WidthOf(context, group[0].OptionsOrDefault, shares && style.IsClustered ? BarRenderer.LanesOf(context) : 1));
      else if (context.IsCategorical)
        width = Math.Min(width, context.SlotSize * BarRenderer.PointWidth);
      else
        foreach (var series in group)
          width = Math.Min(width, Between(context, series) * BarRenderer.PointWidth);
    }

    // Bars say how deep the others are: as deep as wide.
    if (double.IsFinite(slots))
      width = slots;
    else if (!double.IsFinite(width))
      width = Length(context) / 4.0;
    width = Math.Max(width, Length(context) / 100.0);
    var depth = Math.Max(1, width * style.PointDepth / 100);
    var gap = depth * 0.8 * style.PointGapDepth / 100;
    if (Fixed(static o => o.PixelPointDepth) is > 0 and var points)
      depth = this.Scale(points);
    if (Fixed(static o => o.PixelPointGapDepth) is > 0 and var gaps)
      gap = this.Scale(gaps);
    scene.Stand(context.PlotArea, style, depth, gap, this.Scale(style.WallWidth));

    // The first series that gives a number of pixels.
    int Fixed(Func<ChartSeriesOptions, int> setting) {
      for (var i = 0; i < scene.RowCount; ++i)
        foreach (var series in scene[i].Series)
          if (setting(series.OptionsOrDefault) is > 0 and var pixels)
            return pixels;
      return 0;
    }

    ChartScene.Row RowOf(ChartSeries series, int group, bool shares, int first) {
      if (shares)
        for (var i = first; i < scene.RowCount; ++i)
          if (style.IsClustered || scene[i].Series[0].OptionsOrDefault.StackedGroupName == series.OptionsOrDefault.StackedGroupName)
            return scene[i];
      return scene.Add(group);
    }

    static int Length(ChartRenderContext context) => context.IsHorizontal ? context.PlotArea.Height : context.PlotArea.Width;

    // The least distance between two points in a row.
    static double Between(ChartRenderContext context, ChartSeries series) {
      var least = double.PositiveInfinity;
      for (var i = 1; i < series.Points.Count; ++i)
        if (Math.Abs(context.XToPixel(context.PlotX(series, i)) - context.XToPixel(context.PlotX(series, i - 1))) is > 0 and var way)
          least = Math.Min(least, way);
      return least;
    }
  }

  private void PaintScene(IGraphics g, ITheme theme, ChartArea area, ChartScene scene) {
    var context = area.Context;
    var plot = context.PlotArea;
    var surface = scene.Graphics;
    if (scene.IsLying) {
      this.PaintSurface(g, area, context.Bounds, area.BackColor, default, 0);
      this.RaisePaint(this.PrePaint, g, area, plot);
      this.PaintRow(g, context, scene, scene[0], scene.Depth, 0);
      foreach (var series in scene[0].Series)
        ChartRenderer.DrawLabels(context, this.Animated(surface.Facing(g, scene.Depth), context), series);
      this.RaisePaint(this.PostPaint, g, area, plot);
      return;
    }

    this.PaintWalls(g, theme, area, scene);
    this.RaisePaint(this.PrePaint, g, area, plot);
    var walls = surface.Wall(g);
    this.PaintInterlaced(walls, theme, context, area.XAxis);
    this.PaintInterlaced(walls, theme, context, area.YAxis);
    this.PaintInterlaced(walls, theme, context, area.Y2Axis);
    if (area.SecondX is { } x2)
      this.PaintInterlaced(walls, theme, context, x2);
    this.PaintGrid(walls, theme, context, area.XAxis);
    this.PaintGrid(walls, theme, context, area.YAxis);
    if (area.Y2Axis.Layout.Shown && !area.YAxis.MajorGrid.Enabled)
      this.PaintGrid(walls, theme, context, area.Y2Axis);
    if (context.SplitsX && !area.XAxis.MajorGrid.Enabled)
      this.PaintGrid(walls, theme, context, area.X2Axis);
    this.PaintStrips(walls, theme, context, area.XAxis);
    this.PaintStrips(walls, theme, context, area.YAxis);
    this.PaintStrips(walls, theme, context, area.Y2Axis);
    if (area.SecondX is { } other)
      this.PaintStrips(walls, theme, context, other);
    this.PaintBreaks(walls, theme, context, area.YAxis);
    this.PaintBreaks(walls, theme, context, area.Y2Axis);

    for (var i = 0; i < scene.RowCount; ++i) {
      var row = scene[scene.FromBehind ? scene.RowCount - 1 - i : i];
      foreach (var series in row.Series)
        this.RaisePaint(this.PrePaint, g, series, plot);
      this.PaintRow(g, context, scene, row, row.Back, row.Front);
      foreach (var series in row.Series)
        this.RaisePaint(this.PostPaint, g, series, plot);
    }

    // Values stay readable: no row covers those of the ones behind it.
    for (var i = 0; i < scene.RowCount; ++i) {
      var row = scene[scene.FromBehind ? scene.RowCount - 1 - i : i];
      context.Use(row);
      var data = this.Animated(surface.Facing(g, scene.LabelDepth(row)), context);
      foreach (var series in row.Series)
        ChartRenderer.DrawLabels(context, data, series);
    }

    foreach (var axis in (ReadOnlySpan<ChartAxis?>)[area.XAxis, area.YAxis, area.Y2Axis, area.SecondX])
      if (axis is not null && axis.Layout.Shown)
        this.PaintAxis(surface.Beside(g, scene.EdgeOf(axis.Layout.Edge)), theme, context, axis);
    this.RaisePaint(this.PostPaint, g, area, plot);
  }

  private void PaintRow(IGraphics g, ChartRenderContext context, ChartScene scene, ChartScene.Row row, double back, double front) {
    var renderer = context.Use(row);
    var solids = scene.Graphics.Solids(g, Math.Min(back, front), Math.Max(back, front), context.IsHorizontal);
    if (!scene.IsLying)
      solids.PushClip(context.PlotArea);
    renderer.Render(context, renderer.AnimatesItself ? solids : this.Animated(solids, context));
    solids.Flush();
  }

  /// <summary>The wall behind the plot, the one beside it and, seen from above, its floor.</summary>
  private void PaintWalls(IGraphics g, ITheme theme, ChartArea area, ChartScene scene) {
    var plot = scene.Plot;
    var color = area.BackColor.IsEmpty ? SurfacePainter.Mix(this.BackColor.IsEmpty ? theme.ControlBackground : this.BackColor, theme.GridLine, 0.2) : area.BackColor;
    if (area.Surface is { Fills: true } style && style.Gradient != ChartGradientStyle.None)
      color = SurfacePainter.Mix(color, style.Secondary.IsEmpty ? Color.White : style.Secondary, 0.5);
    var border = area.BorderWidth <= 0 ? Color.Empty : area.BorderColor.IsEmpty ? theme.Border : area.BorderColor;
    if (color.A == 0 && border.IsEmpty)
      return;

    // Walls without a width are as thin as a line, not gone.
    var wall = Math.Max(1, (int)Math.Round(scene.Wall));
    var floor = scene.HasFloor ? wall : 0;
    var behind = scene.FromBehind;
    var back = Rectangle.FromLTRB(plot.Left - (scene.WallAtLeft ? wall : 0), plot.Top, plot.Right + (scene.WallAtLeft ? 0 : wall), plot.Bottom + floor);
    Panel(back, behind ? scene.Depth : -wall, behind ? scene.Depth + wall : 0);
    Panel(scene.WallAtLeft ? new(plot.Left - wall, plot.Top, wall, plot.Height + floor) : new(plot.Right, plot.Top, wall, plot.Height + floor), 0, scene.Depth);
    if (scene.HasFloor)
      Panel(new(plot.Left, plot.Bottom, plot.Width, wall), 0, scene.Depth);

    void Panel(Rectangle bounds, double from, double to) {
      var solids = scene.Graphics.Solids(g, from, to, false);
      solids.FillRectangle(color, bounds);
      if (!border.IsEmpty)
        solids.DrawPolygon(border, [bounds.Location, new(bounds.Right, bounds.Top), new(bounds.Right, bounds.Bottom), new(bounds.Left, bounds.Bottom)], this.Scale(area.BorderWidth), ToDash(area.BorderDashStyle));
      solids.Flush();
    }
  }

  /// <summary>What of a 3-D area lies at a point, or <see langword="null"/>.</summary>
  private ChartHitTestResult? HitScene(ChartArea area, ChartScene scene, Point location) {
    var context = area.Context;
    for (var i = 0; i < scene.RowCount; ++i) {
      // From the viewer into the depth: the first thing met is the one that is seen.
      var row = scene[scene.FromBehind ? i : scene.RowCount - 1 - i];
      var (from, to) = scene.IsLying ? (scene.Depth, 0) : scene.FromBehind ? (row.Back, row.Front) : (row.Front, row.Back);
      var renderer = context.Use(row);
      var steps = Math.Clamp((int)Math.Abs(to - from), 1, 64);
      for (var step = 0; step <= steps; ++step)
        if (scene.TryUnproject(location, from + (to - from) * step / steps, out var x, out var y)
            && Math.Abs(x) < 1e6 && Math.Abs(y) < 1e6 && new Point((int)Math.Round(x), (int)Math.Round(y)) is var flat
            && (!context.IsZoomed || context.PlotArea.Contains(flat))
            && renderer.HitTest(context, flat) is { } hit)
          return hit;
    }

    for (var i = 0; i < scene.RowCount; ++i) {
      var row = scene[i];
      foreach (var series in row.Series)
        if (this.LabelAt(area, series, location, scene, scene.LabelDepth(row)) is { } label)
          return label;
    }

    if (scene.IsLying)
      return context.PlotArea.Contains(location) ? new() { ElementType = ChartHitTestElement.PlotArea, ChartArea = area, Object = area } : null;

    foreach (var axis in (ReadOnlySpan<ChartAxis?>)[area.XAxis, area.YAxis, area.Y2Axis, area.SecondX])
      if (axis is not null && axis.Layout.Shown && scene.TryFlatten(location, scene.EdgeOf(axis.Layout.Edge), out var flat) && axis.Layout.Bounds.Contains(flat))
        return this.HitAxis(context, axis, flat);

    return context.PlotArea.Contains(location) ? new() { ElementType = ChartHitTestElement.PlotArea, ChartArea = area, Object = area } : null;
  }

  /// <summary>The value label of a series at a point; those of a scene are where they were moved to.</summary>
  private ChartHitTestResult? LabelAt(ChartArea area, ChartSeries series, Point location, ChartScene? scene = null, double depth = 0) {
    var geometry = series.Geometry;
    for (var i = 0; i < geometry.LabelCount; ++i) {
      var box = geometry.LabelBounds[i];
      if (!(scene?.Move(box, depth) ?? box).Contains(location))
        continue;

      return new() {
        ElementType = ChartHitTestElement.DataPointLabel,
        Series = series,
        SeriesIndex = this.IndexOf(series),
        PointIndex = geometry.LabelPoints[i],
        DataPoint = series.Points[geometry.LabelPoints[i]],
        ChartArea = area,
      };
    }

    return null;
  }

  /// <summary>Where a place of a series shows: elsewhere only in a 3-D area.</summary>
  private static Point OnScreen(ChartRenderContext context, ChartSeries series, Point flat)
    => context.Scene is { } scene ? scene.Show(series, flat) : flat;
}
