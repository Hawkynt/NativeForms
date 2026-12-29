using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting;

// Custom labels: the first row goes through the layout of the automatic labels, further ones get rows of their own beyond it.
public partial class Chart {
  /// <summary>The place of a value written in the terms of the application: categories and indexed points count from 1.</summary>
  private static double PlaceOf(ChartRenderContext context, ChartAxis axis, double value) => axis.IsXAxis && context.IsCategorical ? context.SlotOfValue(value) : value;

  /// <summary>Puts the custom labels of the first row in the place of the automatic ones; <see langword="false"/> when there are none.</summary>
  private static bool CustomTicks(ChartRenderContext context, ChartAxis axis) {
    if (axis.Custom is not { ReplaceAutomatic: true } labels)
      return false;

    var layout = axis.Layout;
    layout.OwnLabels = true;
    layout.HasCustomLabels = true;
    var last = double.NegativeInfinity;
    // Ordered along the axis, as the labels' distances are taken from one to the next.
    while (true) {
      ChartCustomLabel? next = null;
      foreach (var label in labels.Items)
        if (label.RowIndex == 0 && label.Center > last && (next is null || label.Center < next.Center))
          next = label;
      if (next is null)
        break;

      last = next.Center;
      var place = PlaceOf(context, axis, last);
      if (place >= layout.Min - 1e-9 && place <= layout.Max + 1e-9)
        layout.Add(place, next.Text);
    }

    return true;
  }

  /// <summary>The first row's label at a place of the axis.</summary>
  private static ChartCustomLabel? CustomLabelAt(ChartRenderContext context, ChartAxis axis, double place) {
    if (axis.Layout.HasCustomLabels)
      foreach (var label in axis.Custom!.Items)
        if (label.RowIndex == 0 && PlaceOf(context, axis, label.Center) == place)
          return label;
    return null;
  }

  /// <summary>How thick a row of labels beyond the first is.</summary>
  private int CustomRow(ChartAxis axis, Font font) => this.Measure("0", axis.LabelStyle.Font ?? font).Height + this.Scale(4);

  /// <summary>The room the rows beyond the first take.</summary>
  private int CustomRoom(ChartAxis axis, Font font) => axis.Custom is { Count: > 0 } labels && axis.LabelStyle.Enabled ? labels.OuterRows * this.CustomRow(axis, font) : 0;

  /// <summary>Places the labels beyond the first row, <paramref name="away"/> pixels from the plot; returns the room of all of them.</summary>
  private Rectangle LayoutCustomRows(ChartRenderContext context, ChartAxis axis, Font font, int away) {
    var union = Rectangle.Empty;
    if (axis.Custom is not { Count: > 0 } labels)
      return union;

    var layout = axis.Layout;
    var plot = context.PlotArea;
    var row = this.CustomRow(axis, font);
    foreach (var label in labels.Items) {
      label.Bounds = Rectangle.Empty;
      double from = PlaceOf(context, axis, Math.Min(label.FromPosition, label.ToPosition)), to = PlaceOf(context, axis, Math.Max(label.FromPosition, label.ToPosition));
      if (label.RowIndex == 0 || !axis.LabelStyle.Enabled || to < layout.Min || from > layout.Max)
        continue;

      int a = PixelOf(context, axis, Math.Max(from, layout.Min)), b = PixelOf(context, axis, Math.Min(to, layout.Max));
      var (start, length) = (Math.Min(a, b), Math.Max(1, Math.Abs(b - a)));
      var distance = away + (label.RowIndex - 1) * row;
      label.Bounds = layout.Edge switch {
        AxisEdge.Left => new(plot.Left - distance - row, start, row, length),
        AxisEdge.Right => new(plot.Right + distance, start, row, length),
        AxisEdge.Top => new(start, plot.Top - distance - row, length, row),
        _ => new(start, plot.Bottom + distance, length, row),
      };
      union = union.IsEmpty ? label.Bounds : Rectangle.Union(union, label.Bounds);
    }

    return union;
  }

  private void PaintCustomRows(IGraphics g, ChartAxis axis, Color textColor, Color lineColor) {
    if (axis.Custom is not { } labels)
      return;

    var font = axis.LabelStyle.Font ?? this.Font;
    foreach (var label in labels.Items) {
      var box = label.Bounds;
      if (box.IsEmpty)
        continue;

      var level = axis.Layout.Edge is AxisEdge.Bottom or AxisEdge.Top;
      var color = label.MarkColor.IsEmpty ? lineColor : label.MarkColor;
      if (label.LabelMark == ChartLabelMarkStyle.Box)
        g.DrawRectangle(color, box);
      else if (label.LabelMark != ChartLabelMarkStyle.None) {
        // From the side of the axis to the middle of the row.
        var (near, middle) = axis.Layout.Edge switch {
          AxisEdge.Left => (box.Right - 1, box.X + box.Width / 2),
          AxisEdge.Right => (box.X, box.X + box.Width / 2),
          AxisEdge.Top => (box.Bottom - 1, box.Y + box.Height / 2),
          _ => (box.Y, box.Y + box.Height / 2),
        };
        var (start, end) = level ? (box.X, box.Right - 1) : (box.Y, box.Bottom - 1);
        Line(near, middle, start, start);
        Line(near, middle, end, end);
        if (label.LabelMark == ChartLabelMarkStyle.LineSideMark) {
          var text = Math.Min(end - start, g.MeasureText(label.Text, font).Width + this.Scale(4));
          var gap = (start + end - text) / 2;
          Line(middle, middle, start, gap);
          Line(middle, middle, gap + text, end);
        }

        void Line(int acrossFrom, int acrossTo, int alongFrom, int alongTo) {
          if (level)
            g.DrawLine(color, alongFrom, acrossFrom, alongTo, acrossTo);
          else
            g.DrawLine(color, acrossFrom, alongFrom, acrossTo, alongTo);
        }
      }

      var fore = label.ForeColor.IsEmpty ? textColor : label.ForeColor;
      if (level)
        g.DrawText(label.Text, font, fore, box, ContentAlignment.MiddleCenter, TextTrimming.Ellipsis);
      else
        g.DrawTextRotated(label.Text, font, fore, box, clockwise: false);
    }
  }

  /// <summary>What of an axis lies at a point: its title, a label or the axis itself.</summary>
  private ChartHitTestResult HitAxis(ChartRenderContext context, ChartAxis axis, Point location) {
    var layout = axis.Layout;
    var custom = CustomLabelAt(context, axis, location);
    var label = custom is not null;
    for (var i = 0; !label && i < layout.Count; ++i)
      label = layout.LabelBounds[i].Contains(location);
    var title = layout.TitleBounds.Contains(location);
    var major = !label && !title && this.PaintTicks(null, context, axis, axis.MajorMark, true, default, location);
    var minor = !label && !title && !major && this.PaintTicks(null, context, axis, axis.MinorMark, false, default, location);
    return new() {
      ElementType = title ? ChartHitTestElement.AxisTitle : label ? ChartHitTestElement.AxisLabel : major || minor ? ChartHitTestElement.TickMarks : ChartHitTestElement.Axis,
      Axis = axis,
      ChartArea = context.Area,
      Object = custom ?? (major ? axis.MajorMark : minor ? axis.MinorMark : null) ?? (object)axis,
    };
  }

  /// <summary>The custom label the pointer rests on, when it has a tip.</summary>
  private ChartElement? _hotLabel;

  /// <summary>The custom label at a point of the chart, in any row.</summary>
  private static ChartCustomLabel? CustomLabelAt(ChartRenderContext context, ChartAxis axis, Point location) {
    if (axis.Custom is not { } labels || !axis.Layout.Shown)
      return null;

    foreach (var label in labels.Items)
      if (label.Bounds.Contains(location))
        return label;
    if (axis.Layout.HasCustomLabels)
      for (var i = 0; i < axis.Layout.Count; ++i)
        if (axis.Layout.LabelBounds[i].Contains(location))
          return CustomLabelAt(context, axis, axis.Layout.Values[i]);
    return null;
  }
}
