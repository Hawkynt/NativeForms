using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

// Axes that cross inside the plot, end in arrows, shade every second step or leave ranges out, and areas in line.
public partial class Chart {
  /// <summary>The areas, or <see langword="null"/> while there is only the implicit one.</summary>
  internal List<ChartArea>? AreasOrNull => _areas?.Items;

  /// <summary>Works out the automatic ranges and steps of the axes again. They follow the data anyway; code written for Windows Forms asks for it.</summary>
  public void ResetAutoValues() => this.ModelChanged();

  #region Areas in line

  private void AlignAreas(Font font) {
    if (_areas is not { Count: > 1 } areas)
      return;

    this.AlignAreas(areas.Items, ChartAreaAlignmentOrientations.Vertical, font);
    this.AlignAreas(areas.Items, ChartAreaAlignmentOrientations.Horizontal, font);
  }

  private void AlignAreas(List<ChartArea> areas, ChartAreaAlignmentOrientations orientation, Font font) {
    var across = orientation == ChartAreaAlignmentOrientations.Vertical;
    foreach (var area in areas)
      if (area.Visible && area.AlignedWith(orientation, ChartAreaAlignmentStyles.Position) is { Visible: true } master && !ReferenceEquals(master.AlignedWith(orientation, ChartAreaAlignmentStyles.Position), area)) {
        var (bounds, outer) = (area.Context.Bounds, master.Context.Bounds);
        var moved = across ? bounds with { X = outer.X, Width = outer.Width } : bounds with { Y = outer.Y, Height = outer.Height };
        if (moved != bounds)
          this.LayoutAgain(area, moved, font);
      }

    // The plot of the group is what all of them have room for.
    foreach (var master in areas) {
      if (!master.Visible || !master.Context.UsesAxes || master.AlignedWith(orientation, ChartAreaAlignmentStyles.PlotPosition) is not null)
        continue;

      var (start, end) = Edges(master, across);
      var differ = false;
      foreach (var area in areas)
        if (area.Visible && area.Context.UsesAxes && ReferenceEquals(area.AlignedWith(orientation, ChartAreaAlignmentStyles.PlotPosition), master)) {
          var (from, to) = Edges(area, across);
          differ |= from != start || to != end;
          (start, end) = (Math.Max(start, from), Math.Min(end, to));
        }

      if (!differ || end - start < 2)
        continue;

      foreach (var area in areas)
        if (area.Visible && area.Context.UsesAxes && (ReferenceEquals(area, master) || ReferenceEquals(area.AlignedWith(orientation, ChartAreaAlignmentStyles.PlotPosition), master))) {
          if (across)
            area.PlotAcross = (start, end);
          else
            area.PlotDown = (start, end);
          this.LayoutAgain(area, area.Context.Bounds, font);
          area.PlotAcross = null;
        }
    }

    // Kept until now, so that lining up side by side does not undo what is over each other.
    if (!across)
      foreach (var area in areas)
        area.PlotDown = null;

    static (int, int) Edges(ChartArea area, bool across) => across ? (area.Context.PlotArea.Left, area.Context.PlotArea.Right) : (area.Context.PlotArea.Top, area.Context.PlotArea.Bottom);
  }

  private void LayoutAgain(ChartArea area, Rectangle bounds, Font font) {
    for (var g = 0; g < area.Context.GroupCount; ++g)
      foreach (var series in area.Context.Groups[g].Series)
        series.Geometry.Reset();
    this.LayoutInside(area, bounds, font);
  }

  #endregion

  #region Crossing axes

  /// <summary>The axis across another one.</summary>
  private static ChartAxis Across(ChartRenderContext context, ChartAxis axis) => axis.IsXAxis ? context.YAxis : context.Area!.XAxis;

  /// <summary>About how far from its edge an axis runs inside the plot, as long as the plot is not known.</summary>
  private static int CrossingRoom(ChartRenderContext context, ChartAxis axis, Rectangle bounds) {
    var other = Across(context, axis);
    if (double.IsNaN(other.Crossing) || !axis.IsMarksNextToAxis)
      return 0;

    var share = other.PlaceOf(CrossingPlace(context, other), other.Layout.Min, other.Layout.Max);
    if (other.IsXAxis && context.FirstCategoryOnTop && context.IsHorizontal)
      share = 1 - share;
    if (axis.Layout.Edge is AxisEdge.Right or AxisEdge.Top)
      share = 1 - share;
    return (int)(Math.Clamp(share, 0, 1) * 0.8 * (IsLevel(axis) ? bounds.Height : bounds.Width));
  }

  private static double CrossingPlace(ChartRenderContext context, ChartAxis axis) {
    var layout = axis.Layout;
    return axis.Crossing switch {
      double.MinValue => layout.Min,
      double.MaxValue => layout.Max,
      var value => Math.Clamp(PlaceOf(context, axis, value), layout.Min, layout.Max),
    };
  }

  /// <summary>Works out where the line of an axis and its marks run.</summary>
  private static void PlaceLine(ChartRenderContext context, ChartAxis axis) {
    var layout = axis.Layout;
    var plot = context.PlotArea;
    layout.Line = layout.Marks = layout.Edge switch {
      AxisEdge.Left => plot.Left,
      AxisEdge.Right => plot.Right,
      AxisEdge.Top => plot.Top,
      _ => plot.Bottom,
    };
    var other = Across(context, axis);
    if (double.IsNaN(other.Crossing))
      return;

    layout.Line = PixelOf(context, other, CrossingPlace(context, other));
    if (axis.IsMarksNextToAxis)
      layout.Marks = layout.Line;
  }

  #endregion

  #region Painting

  /// <summary>How long the arrow of an axis is beyond the plot.</summary>
  private int ArrowRoom(ChartAxis axis) => axis.ArrowStyle switch {
    ChartAxisArrowStyle.None => 0,
    ChartAxisArrowStyle.SharpTriangle => this.Scale(16),
    _ => this.Scale(12),
  };

  /// <summary>The line of an axis and what it ends in.</summary>
  private void PaintLine(IGraphics g, ChartRenderContext context, ChartAxis axis, Color color, int width) {
    var plot = context.PlotArea;
    var (level, line) = (IsLevel(axis), axis.Layout.Line);
    if (level)
      g.DrawLine(color, plot.Left, line, plot.Right, line, width, ToDash(axis.LineDashStyle));
    else
      g.DrawLine(color, line, plot.Top, line, plot.Bottom, width, ToDash(axis.LineDashStyle));
    if (axis.ArrowStyle == ChartAxisArrowStyle.None)
      return;

    // From the end with the high values outwards.
    var forward = PixelOf(context, axis, axis.Layout.Max) >= PixelOf(context, axis, axis.Layout.Min) ? 1 : -1;
    var end = level ? forward > 0 ? plot.Right : plot.Left : forward > 0 ? plot.Bottom : plot.Top;
    int length = this.ArrowRoom(axis) - this.Scale(2), half = this.Scale(5), start = end + forward * this.Scale(2);
    Line(end, 0, start + forward * (axis.ArrowStyle == ChartAxisArrowStyle.Lines ? length - this.Scale(2) : length / 3), 0);
    if (axis.ArrowStyle == ChartAxisArrowStyle.Lines) {
      Line(start, -half, start + forward * (length - this.Scale(2)), 0);
      Line(start, half, start + forward * (length - this.Scale(2)), 0);
      return;
    }

    var notch = axis.ArrowStyle == ChartAxisArrowStyle.SharpTriangle ? length / 3 : 0;
    g.FillPolygon(color, [At(start, -half), At(start + forward * (length - this.Scale(2)), 0), At(start, half), At(start + forward * notch, 0)]);

    Point At(int along, int across) => level ? new(along, line + across) : new(line + across, along);

    void Line(int along, int across, int toAlong, int toAcross) {
      Point from = At(along, across), to = At(toAlong, toAcross);
      g.DrawLine(color, from.X, from.Y, to.X, to.Y, width);
    }
  }

  /// <summary>Shades every second step of an axis.</summary>
  private void PaintInterlaced(IGraphics g, ITheme theme, ChartRenderContext context, ChartAxis axis) {
    if (!axis.IsInterlaced || !axis.Layout.Shown)
      return;

    var plot = context.PlotArea;
    var layout = axis.Layout;
    var back = context.Area!.BackColor;
    var color = !axis.InterlacedColor.IsEmpty ? axis.InterlacedColor
      : back.IsEmpty ? Blend(theme.GridLine, this.BackColor.IsEmpty ? theme.ControlBackground : this.BackColor)
      : Color.FromArgb(back.A, back.R * 4 / 5, back.G * 4 / 5, back.B * 4 / 5);
    if (layout.Segments is not null) {
      for (var i = 0; i < layout.Count; i += 2)
        Band(layout.Pixels[i], i + 1 < layout.Count ? layout.Pixels[i + 1] : PixelOf(context, axis, layout.Max));
      return;
    }

    var half = layout.Slots > 0 ? 0.5 : 0;
    var second = false;
    for (var walk = ChartIntervals.Walk(axis, axis.MajorGrid); walk.MoveNext(); second = !second)
      if (!second && axis.ScaleType != ChartScaleType.Logarithmic)
        Band(PixelOf(context, axis, walk.Current - half), PixelOf(context, axis, Math.Min(layout.Max, walk.Current - half + walk.Distance)));
    if (axis.ScaleType == ChartScaleType.Logarithmic)
      for (var i = 0; i < layout.Count; i += 2)
        Band(layout.Pixels[i], i + 1 < layout.Count ? layout.Pixels[i + 1] : PixelOf(context, axis, layout.Max));

    void Band(int from, int to) {
      if (from > to)
        (from, to) = (to, from);
      var box = Rectangle.Intersect(plot, IsLevel(axis) ? new(from, plot.Y, to - from, plot.Height) : new(plot.X, from, plot.Width, to - from));
      if (box is { Width: > 0, Height: > 0 })
        g.FillRectangle(color, box);
    }
  }

  private const int BreakPoints = 64;

  /// <summary>Tears the plot open where an axis leaves values out.</summary>
  private void PaintBreaks(IGraphics g, ITheme theme, ChartRenderContext context, ChartAxis axis) {
    if (axis.Layout.Segments is not { } segments || axis.Breaks is not { } style)
      return;

    var plot = context.PlotArea;
    var level = IsLevel(axis);
    var (start, end) = level ? (plot.Top, plot.Bottom) : (plot.Left, plot.Right);
    var back = this.BackColor.IsEmpty ? theme.ControlBackground : this.BackColor;
    var color = style.LineColor.IsEmpty ? theme.ControlText : style.LineColor;
    var width = this.Scale(style.LineWidth);
    var dash = ToDash(style.LineDashStyle);
    Span<Point> hole = stackalloc Point[BreakPoints * 2];
    for (var i = 1; i < segments.Length; ++i) {
      int first = PixelOf(context, axis, segments[i - 1].Max), second = PixelOf(context, axis, segments[i].Min);
      var step = style.BreakLineStyle switch {
        ChartBreakLineStyle.Wave => this.Scale(10),
        ChartBreakLineStyle.Ragged => this.Scale(7),
        _ => end - start,
      };
      step = Math.Max(1, Math.Max(step, (end - start) / (BreakPoints - 2) + 1));
      var count = 0;
      for (var at = start; count < BreakPoints; at += step) {
        var last = at >= end;
        var away = style.BreakLineStyle switch {
          ChartBreakLineStyle.Wave => count % 4 is 1 ? this.Scale(2) : count % 4 is 3 ? -this.Scale(2) : 0,
          // The same tear every time.
          ChartBreakLineStyle.Ragged => this.Scale((int)((uint)(count * 7919 + i * 104729) * 2654435761u >> 29) - 3),
          _ => 0,
        };
        hole[count] = At(Math.Min(at, end), first + away);
        hole[BreakPoints * 2 - 1 - count] = At(Math.Min(at, end), second + away);
        ++count;
        if (last)
          break;
      }

      // The way back follows the way there without the unused middle.
      hole[(BreakPoints * 2 - count)..].CopyTo(hole[count..]);
      if (first != second)
        g.FillPolygon(back, hole[..(count * 2)]);
      if (style.BreakLineStyle == ChartBreakLineStyle.None)
        continue;

      for (var p = 1; p < count; ++p) {
        g.DrawLine(color, hole[p - 1].X, hole[p - 1].Y, hole[p].X, hole[p].Y, width, dash);
        if (first != second)
          g.DrawLine(color, hole[count + p - 1].X, hole[count + p - 1].Y, hole[count + p].X, hole[count + p].Y, width, dash);
      }
    }

    Point At(int along, int across) => level ? new(across, along) : new(along, across);
  }

  #endregion
}
