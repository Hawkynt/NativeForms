using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>Where a label may stand beside its point.</summary>
[Flags]
public enum ChartLabelAlignmentStyles {
  /// <summary>Above.</summary>
  Top = 1,

  /// <summary>Below.</summary>
  Bottom = 2,

  /// <summary>To the right.</summary>
  Right = 4,

  /// <summary>To the left.</summary>
  Left = 8,

  /// <summary>Above to the left.</summary>
  TopLeft = 16,

  /// <summary>Above to the right.</summary>
  TopRight = 32,

  /// <summary>Below to the left.</summary>
  BottomLeft = 64,

  /// <summary>Below to the right.</summary>
  BottomRight = 128,

  /// <summary>On the point.</summary>
  Center = 256,
}

/// <summary>What marks a label that had to move away from its point.</summary>
public enum ChartLabelCalloutStyle {
  /// <summary>Only the line to the point.</summary>
  None,

  /// <summary>A line along the side towards the point.</summary>
  Underlined,

  /// <summary>A box around the text.</summary>
  Box,
}

/// <summary>Whether a moved label may leave the plot.</summary>
public enum ChartLabelOutsidePlotAreaStyle {
  /// <summary>Anywhere in the chart.</summary>
  Yes,

  /// <summary>Not at all.</summary>
  No,

  /// <summary>With less than half of it.</summary>
  Partial,
}

/// <summary>
/// How value labels make room for each other (<see cref="ChartSeries.SmartLabelStyle"/>): one that would cover another
/// label or a marker is moved around its point, step by step farther away, and left out where no place is free.
/// </summary>
public class ChartSmartLabelStyle : ChartElement {
  internal static readonly ChartSmartLabelStyle Default = new();

  internal const ChartLabelAlignmentStyles AllDirections = ChartLabelAlignmentStyles.Top | ChartLabelAlignmentStyles.Bottom | ChartLabelAlignmentStyles.Left | ChartLabelAlignmentStyles.Right
    | ChartLabelAlignmentStyles.TopLeft | ChartLabelAlignmentStyles.TopRight | ChartLabelAlignmentStyles.BottomLeft | ChartLabelAlignmentStyles.BottomRight;

  private void Set<T>(ref T storage, T value) {
    if (EqualityComparer<T>.Default.Equals(storage, value))
      return;

    storage = value;
    this.Changed();
  }

  /// <summary>Whether labels are moved at all.</summary>
  public bool Enabled {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>Whether a label may cover markers.</summary>
  public bool IsMarkerOverlappingAllowed {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>Whether a label without a free place is left out; otherwise it stays where it was.</summary>
  public bool IsOverlappedHidden {
    get => field;
    set => this.Set(ref field, value);
  } = true;

  /// <summary>The sides of the point a label may move to; every one but the point itself unless set.</summary>
  public ChartLabelAlignmentStyles MovingDirection {
    get => field;
    set {
      if (value == 0)
        throw new ArgumentException("A label needs a direction to move to; switch Enabled off instead.", nameof(value));

      this.Set(ref field, value);
    }
  } = AllDirections;

  /// <summary>How far a label moves at least, in pixels at 96 dpi.</summary>
  public double MinMovingDistance {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      this.Set(ref field, value);
    }
  }

  /// <summary>How far a label moves at most, in pixels at 96 dpi.</summary>
  public double MaxMovingDistance {
    get => field;
    set {
      ArgumentOutOfRangeException.ThrowIfNegative(value);
      this.Set(ref field, value);
    }
  } = 30;

  /// <summary>Whether a label may leave the plot.</summary>
  public ChartLabelOutsidePlotAreaStyle AllowOutsidePlotArea {
    get => field;
    set => this.Set(ref field, value);
  } = ChartLabelOutsidePlotAreaStyle.Partial;

  /// <summary>What marks a label that moved away.</summary>
  public ChartLabelCalloutStyle CalloutStyle {
    get => field;
    set => this.Set(ref field, value);
  } = ChartLabelCalloutStyle.Underlined;

  /// <summary>The colour of the line to the point; <see cref="Color.Empty"/> (the default) takes the theme's text colour.</summary>
  public Color CalloutLineColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>How the line to the point is broken.</summary>
  public ChartLineStyle CalloutLineDashStyle {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The colour in a <see cref="ChartLabelCalloutStyle.Box"/>; <see cref="Color.Empty"/> (the default) paints none.</summary>
  public Color CalloutBackColor {
    get => field;
    set => this.Set(ref field, value);
  }

  /// <summary>The width of the line to the point in pixels at 96 dpi.</summary>
  public int CalloutLineWidth {
    get => field;
    set => this.Set(ref field, Math.Max(0, value));
  } = 1;

  /// <summary>What stands at the point's end of the line.</summary>
  public ChartLineCapStyle CalloutLineAnchorCapStyle {
    get => field;
    set => this.Set(ref field, value);
  } = ChartLineCapStyle.Arrow;
}

/// <summary>The boxes labels must not cover, in a grid, so that a label asks only its neighbours. Lives for a layout pass.</summary>
internal sealed class LabelObstacles {
  private const int Cell = 64;

  private readonly Dictionary<(int X, int Y), List<int>> _cells = [];
  private readonly List<Rectangle> _boxes = [];

  public void Add(Rectangle box) {
    if (box.Width <= 0 || box.Height <= 0)
      return;

    _boxes.Add(box);
    for (var y = box.Top / Cell; y <= (box.Bottom - 1) / Cell; ++y)
      for (var x = box.Left / Cell; x <= (box.Right - 1) / Cell; ++x) {
        if (!_cells.TryGetValue((x, y), out var list))
          _cells[(x, y)] = list = [];
        list.Add(_boxes.Count - 1);
      }
  }

  /// <summary>Whether a box covers more than <paramref name="allowed"/> of the others (0 or 1).</summary>
  public bool Covers(Rectangle box, int allowed) {
    var known = -1;
    for (var y = box.Top / Cell; y <= (box.Bottom - 1) / Cell; ++y)
      for (var x = box.Left / Cell; x <= (box.Right - 1) / Cell; ++x)
        if (_cells.TryGetValue((x, y), out var list))
          foreach (var i in list) {
            if (i == known || !_boxes[i].IntersectsWith(box))
              continue;
            if (allowed == 0 || known >= 0)
              return true;

            known = i;
          }

    return false;
  }
}

/// <summary>
/// Moves labels to free places, ported from DataVisualization's SmartLabel (THIRD-PARTY-NOTICE.DataVisualization.txt):
/// the same order of sides, the same steps and limits.
/// </summary>
internal static class LabelArranger {
  private static readonly ChartLabelAlignmentStyles[] _sides = [
    ChartLabelAlignmentStyles.Top, ChartLabelAlignmentStyles.Bottom, ChartLabelAlignmentStyles.Left, ChartLabelAlignmentStyles.Right,
    ChartLabelAlignmentStyles.TopLeft, ChartLabelAlignmentStyles.TopRight, ChartLabelAlignmentStyles.BottomLeft, ChartLabelAlignmentStyles.BottomRight,
    ChartLabelAlignmentStyles.Center,
  ];

  /// <summary>Arranges the labels of an area; <see langword="null"/> when it has none to arrange.</summary>
  public static LabelObstacles? Arrange(Chart chart, ChartRenderContext context) {
    var wanted = false;
    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].Series)
        wanted |= series.Geometry.LabelCount > 0 && series.SmartLabelsOrDefault.Enabled;
    if (!wanted)
      return null;

    var taken = new LabelObstacles();
    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].Series) {
        var geometry = series.Geometry;
        var style = series.SmartLabelsOrDefault;
        if (!style.Enabled)
          continue;

        if (!style.IsMarkerOverlappingAllowed)
          AddMarkers(chart, series, taken);
        for (var i = 0; i < geometry.LabelCount; ++i)
          if (geometry.LabelAnchors[i] == SeriesGeometry.Fixed)
            taken.Add(geometry.LabelBounds[i]);
      }

    for (var g = 0; g < context.GroupCount; ++g)
      foreach (var series in context.Groups[g].Series)
        if (series.Geometry.LabelCount > 0 && series.SmartLabelsOrDefault is { Enabled: true } style)
          Arrange(chart, context, series, style, taken);
    return taken;
  }

  private static void AddMarkers(Chart chart, ChartSeries series, LabelObstacles taken) {
    var geometry = series.Geometry;
    var type = series.EffectiveType(chart);
    for (var i = 0; i < geometry.MarkerCount; ++i) {
      if (geometry.Rects[i] is { IsEmpty: false } box) {
        if (type == ChartType.Bubble)
          taken.Add(box);
        continue; // a bar, whose label may lie on it
      }

      var point = series.Points.Items[geometry.MarkerPoints[i]];
      if ((point.MarkerStyle ?? (series.HasMarkers ? series.MarkerStyle : type == ChartType.Scatter ? ChartMarkerStyle.Circle : ChartMarkerStyle.None)) == ChartMarkerStyle.None)
        continue;

      var size = chart.Scaled(point.MarkerSize);
      taken.Add(new(geometry.Markers[i].X - size / 2, geometry.Markers[i].Y - size / 2, size, size));
    }
  }

  private static void Arrange(Chart chart, ChartRenderContext context, ChartSeries series, ChartSmartLabelStyle style, LabelObstacles taken) {
    var geometry = series.Geometry;
    var kept = 0;
    for (var i = 0; i < geometry.LabelCount; ++i) {
      var (box, anchor) = (geometry.LabelBounds[i], geometry.LabelAnchors[i]);
      var moved = default(LabelCallout);
      if (anchor != SeriesGeometry.Fixed) {
        var marker = new SizeF(chart.Scaled(series.MarkerSize), chart.Scaled(series.MarkerSize));
        var placement = series.Points.Items[geometry.LabelPoints[i]].LabelPlacement;
        var onPoint = placement == ChartLabelPlacement.Center || placement == ChartLabelPlacement.Auto && context.ShowDataLabels && context.DataLabelPosition == ChartDataLabelPosition.Center;
        if (Collides(chart, context.PlotArea, style, box, onPoint, taken, null)) {
          if (!Move(chart, context.PlotArea, style, ref box, anchor, marker, 0, taken, null, out var side, out var distance)) {
            if (style.IsOverlappedHidden)
              continue;
          } else if (distance > 0 || side is ChartLabelAlignmentStyles.TopLeft or ChartLabelAlignmentStyles.TopRight or ChartLabelAlignmentStyles.BottomLeft or ChartLabelAlignmentStyles.BottomRight)
            moved = new(side, anchor);
        }

        taken.Add(box);
      }

      geometry.MoveLabel(i, kept++, box, moved);
    }

    geometry.LabelCount = kept;
  }

  /// <summary>Whether a label must not stand at <paramref name="box"/>.</summary>
  public static bool Collides(Chart chart, Rectangle? plot, ChartSmartLabelStyle style, Rectangle box, bool onPoint, LabelObstacles? taken, LabelObstacles? others) {
    if (box.X < 0 || box.Y < 0 || box.Right > chart.Extent.Width || box.Bottom > chart.Extent.Height)
      return true;
    if (plot is { } inside && style.AllowOutsidePlotArea switch {
      ChartLabelOutsidePlotAreaStyle.Partial => !inside.Contains(box.X + box.Width / 2, box.Y + box.Height / 2),
      ChartLabelOutsidePlotAreaStyle.No => !inside.Contains(box),
      _ => false,
    })
      return true;

    // On its point a label covers the marker of that, and no more.
    var allowed = onPoint && !style.IsMarkerOverlappingAllowed ? 1 : 0;
    return taken?.Covers(box, others is null ? allowed : 0) == true || others?.Covers(box, allowed) == true;
  }

  /// <summary>Finds the free place nearest to the point; <see langword="false"/> leaves <paramref name="box"/> as it was.</summary>
  public static bool Move(Chart chart, Rectangle? plot, ChartSmartLabelStyle style, ref Rectangle box, Point anchor, SizeF marker, double extra, LabelObstacles? taken, LabelObstacles? others,
      out ChartLabelAlignmentStyles side, out double distance) {
    var least = Math.Min(style.MinMovingDistance, style.MaxMovingDistance) + extra;
    var most = Math.Max(style.MinMovingDistance, style.MaxMovingDistance) + extra;
    for (distance = least; distance <= most; distance += 2) {
      // The step makes the marker larger on both sides, and a label keeps a little more than half of it away.
      var away = (int)Math.Round((marker.Height + 2 * chart.Scaled(1) * distance) / 1.75);
      foreach (var candidate in _sides) {
        if ((style.MovingDirection & candidate) == 0 || candidate == ChartLabelAlignmentStyles.Center && distance != least)
          continue;

        var place = Beside(candidate, anchor, away, box.Size);
        if (Collides(chart, plot, style, place, candidate == ChartLabelAlignmentStyles.Center, taken, others))
          continue;

        (box, side) = (place, candidate);
        return true;
      }
    }

    side = default;
    return false;
  }

  private static Rectangle Beside(ChartLabelAlignmentStyles side, Point anchor, int away, Size size) => new(
    side switch {
      ChartLabelAlignmentStyles.Left or ChartLabelAlignmentStyles.TopLeft or ChartLabelAlignmentStyles.BottomLeft => anchor.X - away - size.Width,
      ChartLabelAlignmentStyles.Right or ChartLabelAlignmentStyles.TopRight or ChartLabelAlignmentStyles.BottomRight => anchor.X + away,
      _ => anchor.X - size.Width / 2,
    },
    side switch {
      ChartLabelAlignmentStyles.Top or ChartLabelAlignmentStyles.TopLeft or ChartLabelAlignmentStyles.TopRight => anchor.Y - away - size.Height,
      ChartLabelAlignmentStyles.Bottom or ChartLabelAlignmentStyles.BottomLeft or ChartLabelAlignmentStyles.BottomRight => anchor.Y + away,
      _ => anchor.Y - size.Height / 2,
    },
    size.Width, size.Height);

  /// <summary>The line from a moved label to its point, and what marks the label. Allocates nothing.</summary>
  public static void PaintCallout(Hawkynt.NativeForms.Drawing.IGraphics g, Chart chart, ChartSmartLabelStyle style, Rectangle box, LabelCallout moved) {
    if (style.CalloutLineWidth <= 0)
      return;

    var color = style.CalloutLineColor.IsEmpty ? chart.Theme.ControlText : style.CalloutLineColor;
    var (width, dash) = (chart.Scaled(style.CalloutLineWidth), Chart.ToDash(style.CalloutLineDashStyle));
    var (side, anchor) = (moved.Side, moved.Anchor);
    // The end of the line at the label, before the box gets its room.
    var end = new Point(
      side switch {
        ChartLabelAlignmentStyles.Left or ChartLabelAlignmentStyles.TopLeft or ChartLabelAlignmentStyles.BottomLeft => box.Right,
        ChartLabelAlignmentStyles.Right or ChartLabelAlignmentStyles.TopRight or ChartLabelAlignmentStyles.BottomRight => box.Left,
        _ => box.X + box.Width / 2,
      },
      side switch {
        ChartLabelAlignmentStyles.Top => box.Bottom,
        ChartLabelAlignmentStyles.Bottom => box.Top,
        ChartLabelAlignmentStyles.Left or ChartLabelAlignmentStyles.Right or ChartLabelAlignmentStyles.Center => box.Y + box.Height / 2,
        _ => style.CalloutStyle == ChartLabelCalloutStyle.Underlined ? box.Bottom : box.Y + box.Height / 2,
      });
    switch (style.CalloutStyle) {
      case ChartLabelCalloutStyle.Box: {
        var frame = Rectangle.Inflate(box, chart.Scaled(2), 0);
        if (!style.CalloutBackColor.IsEmpty)
          g.FillRectangle(style.CalloutBackColor, frame);
        SurfacePainter.Frame(g, frame, color, width, style.CalloutLineDashStyle);
        break;
      }
      case ChartLabelCalloutStyle.Underlined:
        switch (side) {
          case ChartLabelAlignmentStyles.Right:
            g.DrawLine(color, box.Left, box.Top, box.Left, box.Bottom, width, dash);
            break;
          case ChartLabelAlignmentStyles.Left:
            g.DrawLine(color, box.Right, box.Top, box.Right, box.Bottom, width, dash);
            break;
          case ChartLabelAlignmentStyles.Bottom:
            g.DrawLine(color, box.Left, box.Top, box.Right, box.Top, width, dash);
            break;
          default:
            g.DrawLine(color, box.Left, box.Bottom, box.Right, box.Bottom, width, dash);
            break;
        }

        break;
    }

    g.DrawLine(color, anchor.X, anchor.Y, end.X, end.Y, width, dash);
    ShapePainter.Cap(g, chart, color, anchor, end, style.CalloutLineAnchorCapStyle, style.CalloutLineWidth);
  }
}

/// <summary>Where a label that moved away stands from its point; without a side it did not.</summary>
internal readonly record struct LabelCallout(ChartLabelAlignmentStyles Side, Point Anchor);
