using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

// Axis labels that keep each other's room: turned, in two rows, wrapped or smaller. The order of the attempts is that
// of DataVisualization's Axis (THIRD-PARTY-NOTICE.DataVisualization.txt); unlike there, labels that fit in no way
// keep their look, and those in the way of another are left out.
public partial class Chart {
  /// <summary>One way to lay the labels of an axis out.</summary>
  private readonly record struct LabelLook(Font Font, int Angle = 0, bool Staggered = false, bool Wrapped = false);

  /// <summary>
  /// Chooses the look of an axis' labels and measures them. <paramref name="limit"/> is the room beside the plot they may
  /// take at most; <see cref="ChartRenderContext.PlotArea"/> already has the extent the axis runs along.
  /// </summary>
  private void FitLabels(ChartRenderContext context, ChartAxis axis, Font font, int limit) {
    var layout = axis.Layout;
    var style = axis.LabelStyle;
    var plain = new LabelLook(style.Font ?? font, style.Angle, style.IsStaggered);
    layout.Font = plain.Font;
    layout.Fitted = false;
    if (!style.Enabled) {
      layout.Angle = 0;
      layout.Staggered = false;
      layout.Lines = null;
      layout.LabelBounds.AsSpan(0, layout.Count).Clear();
      return;
    }

    for (var i = 0; i < layout.Count; ++i)
      layout.Pixels[i] = axis.IsXAxis ? context.XToPixel(layout.Values[i]) : context.YToPixel(layout.Values[i], axis.AxisType);
    layout.Fitted = axis.IsLabelAutoFit && plain.Angle == 0 && !plain.Staggered && axis.LabelAutoFitStyle != ChartLabelAutoFitStyles.None && this.Fit(context, axis, plain.Font, limit);
    if (!layout.Fitted)
      this.Apply(axis, plain, context.PlotArea.Width);
  }

  /// <summary>The largest labels auto-fit may make: those of the other axes, where all have to be alike.</summary>
  private float _labelSize = float.MaxValue;

  /// <summary>The size of the smallest labels auto-fit made in an area, or 0 where all are alike.</summary>
  private static float SmallestLabels(ChartArea area) {
    float smallest = float.MaxValue, largest = 0;
    foreach (var axis in (ReadOnlySpan<ChartAxis?>)[area.XAxis, area.YAxis, area.Y2Axis, area.SecondX])
      if (axis is { Layout: { Shown: true, Font: var font }, IsLabelAutoFit: true, LabelStyle.Enabled: true }) {
        smallest = Math.Min(smallest, font.SizeInPoints);
        largest = Math.Max(largest, font.SizeInPoints);
      }

    return smallest < largest ? smallest : 0;
  }

  /// <summary>Tries one look after another and keeps the first that fits; <see langword="false"/> when none does.</summary>
  private bool Fit(ChartRenderContext context, ChartAxis axis, Font font, int limit) {
    var allowed = axis.LabelAutoFitStyle;
    var smallest = (float)Math.Min(axis.LabelAutoFitMinFontSize, axis.LabelAutoFitMaxFontSize);
    var largest = (float)Math.Max(axis.LabelAutoFitMinFontSize, axis.LabelAutoFitMaxFontSize);
    var size = Math.Min(_labelSize, allowed.HasFlag(ChartLabelAutoFitStyles.IncreaseFont) ? largest : font.SizeInPoints);
    var shrinks = allowed.HasFlag(ChartLabelAutoFitStyles.DecreaseFont);
    var middle = (smallest + largest) / 2;
    var level = axis.Layout.Edge is AxisEdge.Bottom or AxisEdge.Top;

    if (Try(size))
      return true;
    while (shrinks && size > middle)
      if (Try(size = Math.Max(middle, size - 0.5f)))
        return true;

    for (;;) {
      if (level && allowed.HasFlag(ChartLabelAutoFitStyles.StaggeredLabels) && Try(size, staggered: true))
        return true;
      if (allowed.HasFlag(ChartLabelAutoFitStyles.WordWrap) && Try(size, wrapped: true))
        return true;
      if (level) {
        var step = allowed.HasFlag(ChartLabelAutoFitStyles.LabelsAngleStep30) ? 30
          : allowed.HasFlag(ChartLabelAutoFitStyles.LabelsAngleStep45) ? 45
          : allowed.HasFlag(ChartLabelAutoFitStyles.LabelsAngleStep90) ? 90 : 0;
        for (var angle = step; angle is > 0 and <= 90; angle += step)
          if (Try(size, angle == 90 ? -90 : angle))
            return true;
      }

      if (!shrinks || size <= smallest)
        return false;
      size = Math.Max(smallest, size - 0.5f);
      if (Try(size))
        return true;
    }

    bool Try(float points, int angle = 0, bool staggered = false, bool wrapped = false) {
      this.Apply(axis, new(points == font.SizeInPoints ? font : new(font.Family, points, font.Style), angle, staggered, wrapped), context.PlotArea.Width);
      return this.LabelsFit(axis, context.PlotArea, limit);
    }
  }

  /// <summary>Gives the axis' labels a look and measures them: <see cref="AxisLayout.LabelBounds"/> gets their unturned sizes.</summary>
  private void Apply(ChartAxis axis, LabelLook look, int extent) {
    var layout = axis.Layout;
    layout.Font = look.Font;
    layout.Angle = look.Angle;
    layout.Staggered = look.Staggered;
    layout.Lines = null;
    var width = 0;
    if (look.Wrapped) {
      // A level axis gives a label the distance to the next one, an upright one the line the longest word needs.
      width = layout.Edge is AxisEdge.Bottom or AxisEdge.Top ? Spacing(layout, extent) - this.Scale(4) : 1;
      layout.Lines = new string[layout.Count][];
    }

    for (var i = 0; i < layout.Count; ++i) {
      var label = layout.Labels[i];
      if (layout.Lines is { } lines && label.Contains(' ', StringComparison.Ordinal)) {
        var wrapped = lines[i] = [.. TextWrapper.Wrap(label, width, text => this.Measure(text, look.Font).Width)];
        var block = Size.Empty;
        foreach (var line in wrapped) {
          var one = this.Measure(line, look.Font);
          block = new(Math.Max(block.Width, one.Width), block.Height + one.Height);
        }

        layout.LabelBounds[i] = new(Point.Empty, block);
      } else
        layout.LabelBounds[i] = new(Point.Empty, this.Measure(label, look.Font));
    }
  }

  /// <summary>Cuts level labels beside the plot that no look brought down to <paramref name="limit"/>; the paint ends them with an ellipsis.</summary>
  private static void CutLabels(AxisLayout layout, int limit) {
    layout.Cut = layout.Angle == 0 && LabelRoom(layout) > limit;
    if (!layout.Cut)
      return;

    foreach (ref var label in layout.LabelBounds.AsSpan(0, layout.Count))
      label.Width = Math.Min(label.Width, Math.Max(1, limit));
  }

  /// <summary>Whether every label finds its place without touching another and within the room there is.</summary>
  private bool LabelsFit(ChartAxis axis, Rectangle plot, int limit) {
    var layout = axis.Layout;
    var (before, after) = Overhang(layout, plot);
    // The plot gives way to labels that hang over its ends, which brings the others closer together.
    var share = layout.Edge is AxisEdge.Bottom or AxisEdge.Top ? Math.Max(0, plot.Width - before - after) / (double)Math.Max(1, plot.Width) : 1;
    int last = -1, lastButOne = -1;
    for (var i = 0; i < layout.Count; ++i) {
      if (layout.LabelBounds[i].Size.IsEmpty)
        continue;

      var previous = layout.Staggered ? lastButOne : last;
      if (previous >= 0 && !this.Apart(layout, i, previous, Math.Abs(layout.Pixels[i] - layout.Pixels[previous]) * share))
        return false;
      (lastButOne, last) = (last, i);
    }

    return LabelRoom(layout) <= limit;
  }

  /// <summary>
  /// Leaves out numbers that do not fit in even steps (2, 5, 10 …), as they count: 1, 6, 11 instead
  /// of as many small numbers as there is room for and then fewer large ones.
  /// </summary>
  private void ThinNumbers(AxisLayout layout) {
    if (layout.Fitted || layout.Count < 3 || !double.TryParse(layout.Labels[0], out _) || !double.TryParse(layout.Labels[layout.Count - 1], out _))
      return;

    var (step, turn) = (1, 0);
    while (step < layout.Count && !Fits(step))
      step = turn++ % 3 == 1 ? step / 2 * 5 : step * 2;
    for (var i = 0; i < layout.Count; ++i)
      if (i % step != 0)
        layout.LabelBounds[i] = Rectangle.Empty;
    return;

    bool Fits(int by) {
      var rows = layout.Staggered ? 2 * by : by;
      for (var i = rows; i < layout.Count; i += by)
        if (!this.Apart(layout, i, i - rows, Math.Abs(layout.Pixels[i] - layout.Pixels[i - rows])))
          return false;
      return true;
    }
  }

  /// <summary>Whether two labels whose ticks are <paramref name="distance"/> apart leave a gap between them.</summary>
  private bool Apart(AxisLayout layout, int label, int other, double distance) {
    Size a = layout.LabelBounds[label].Size, b = layout.LabelBounds[other].Size;
    var gap = this.Scale(4) / 2;
    if (layout.Edge is AxisEdge.Left or AxisEdge.Right)
      return distance >= (Turned(a, layout.Angle).Height + Turned(b, layout.Angle).Height) / 2 + gap;

    // Turned labels run beside each other: what counts is the distance between their lines.
    return layout.Angle == 0
      ? distance >= (a.Width + b.Width) / 2 + gap
      : distance * Math.Abs(Math.Sin(layout.Angle * Math.PI / 180)) >= Math.Max(a.Height, b.Height);
  }

  /// <summary>How far the turned labels of a level axis hang over the start and the end of the plot.</summary>
  private static (int Before, int After) Overhang(AxisLayout layout, Rectangle plot) {
    if (layout.Angle == 0 || layout.Edge is AxisEdge.Left or AxisEdge.Right)
      return default;

    int before = 0, after = 0;
    for (var i = 0; i < layout.Count; ++i) {
      if (layout.LabelBounds[i].Size.IsEmpty)
        continue;
      var box = LabelBox(layout, new(layout.Pixels[i], 0), layout.LabelBounds[i].Size);
      before = Math.Max(before, plot.Left - box.Left);
      after = Math.Max(after, box.Right - plot.Right);
    }

    return (before, after);
  }

  /// <summary>The room the labels need beside the plot: their height under or over it, their width at its sides.</summary>
  private static int LabelRoom(AxisLayout layout) {
    var room = 0;
    for (var i = 0; i < layout.Count; ++i) {
      var box = Turned(layout.LabelBounds[i].Size, layout.Angle);
      room = Math.Max(room, layout.Edge is AxisEdge.Left or AxisEdge.Right ? box.Width : box.Height);
    }

    return layout.Staggered ? room * 2 : room;
  }

  /// <summary>The smallest distance between two ticks, or the whole extent when there is one at most.</summary>
  private static int Spacing(AxisLayout layout, int extent) {
    var spacing = extent;
    for (var i = 1; i < layout.Count; ++i)
      spacing = Math.Min(spacing, Math.Abs(layout.Pixels[i] - layout.Pixels[i - 1]));
    return spacing;
  }

  /// <summary>The box around a text turned by <paramref name="angle"/> degrees.</summary>
  internal static Size Turned(Size size, int angle) {
    if (angle == 0)
      return size;
    if (angle is 90 or -90)
      return new(size.Height, size.Width);

    var (sine, cosine) = Math.SinCos(Math.Abs(angle) * Math.PI / 180);
    return new((int)Math.Ceiling(size.Width * cosine + size.Height * sine), (int)Math.Ceiling(size.Width * sine + size.Height * cosine));
  }

  /// <summary>
  /// Where a label goes whose tick ends at <paramref name="tick"/>: centred on it, or, turned by less than a quarter, with
  /// the end of its text nearer to the axis there.
  /// </summary>
  private static Rectangle LabelBox(AxisLayout layout, Point tick, Size size) {
    var angle = layout.Angle;
    var box = Turned(size, angle);
    var (sine, cosine) = angle is 0 or 90 or -90 ? (0, 0) : Math.SinCos(Math.Abs(angle) * Math.PI / 180);
    var along = (int)Math.Round(size.Width * cosine / 2) * Math.Sign(angle);
    var across = (int)Math.Round(size.Width * sine / 2) * Math.Sign(angle);
    return layout.Edge switch {
      AxisEdge.Left => new(tick.X - box.Width, tick.Y - across - box.Height / 2, box.Width, box.Height),
      AxisEdge.Right => new(tick.X, tick.Y + across - box.Height / 2, box.Width, box.Height),
      AxisEdge.Top => new(tick.X - along - box.Width / 2, tick.Y - box.Height, box.Width, box.Height),
      _ => new(tick.X + along - box.Width / 2, tick.Y, box.Width, box.Height),
    };
  }

  /// <summary>Paints one label where the layout put it.</summary>
  private static void PaintLabel(IGraphics g, AxisLayout layout, int index, Color color) {
    var box = layout.LabelBounds[index];
    var text = layout.Labels[index];
    var trimming = layout.Cut ? TextTrimming.Ellipsis : TextTrimming.None;
    switch (layout.Angle) {
      case 0 when layout.Lines is { } broken && broken[index] is { Length: > 1 } lines:
        var height = box.Height / lines.Length;
        for (var i = 0; i < lines.Length; ++i)
          g.DrawText(lines[i], layout.Font, color, new(box.X, box.Y + i * height, box.Width, height), ContentAlignment.MiddleCenter, trimming);
        break;
      case 0 when layout.Cut:
        g.DrawText(text, layout.Font, color, box, ContentAlignment.MiddleCenter, trimming);
        break;
      default:
        PaintTurned(g, text, layout.Font, color, box, layout.Angle);
        break;
    }
  }

  /// <summary>Paints a text turned by <paramref name="angle"/> degrees in the box around it.</summary>
  internal static void PaintTurned(IGraphics g, string text, Font font, Color color, Rectangle box, int angle) {
    switch (angle) {
      case 0:
        g.DrawText(text, font, color, box, ContentAlignment.MiddleCenter);
        break;
      case 90 or -90:
        g.DrawTextRotated(text, font, color, box, angle > 0);
        break;
      default:
        // Around the centre of its box, which is the centre of the text; the box it is drawn in is large enough for any turn.
        var center = new System.Numerics.Vector2(box.X + box.Width / 2f, box.Y + box.Height / 2f);
        var room = box.Width + box.Height;
        g.DrawText(text, font, color, new((int)center.X - room / 2, (int)center.Y - room / 2, room, room), ContentAlignment.MiddleCenter, TextTrimming.None,
          System.Numerics.Matrix3x2.CreateRotation(angle * MathF.PI / 180, center));
        break;
    }
  }
}
