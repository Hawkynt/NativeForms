using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// Sets as circles. A <see cref="ChartType.Venn"/> diagram shows two or three equal ones with every overlap; an
/// <see cref="ChartType.EulerDiagram"/> sizes circles and overlaps by their values and leaves out the overlaps there are
/// none of. A set is a point, or a series by its first point; a <see cref="SetOverlap"/> says what sets share.
/// </summary>
public sealed class SetDiagramRenderer : ShapeRenderer {
  /// <summary>Equal circles, every overlap.</summary>
  public static SetDiagramRenderer Venn { get; } = new(ChartType.Venn);

  /// <summary>Areas by value.</summary>
  public static SetDiagramRenderer EulerDiagram { get; } = new(ChartType.EulerDiagram);

  private const int _MostSets = 12;

  private record struct Set(int Series, int Point, string Name, double Value, Color Color) {
    public double X, Y, Radius;
  }

  private SetDiagramRenderer(ChartType type) => this.ChartType = type;

  /// <inheritdoc/>
  public override ChartType ChartType { get; }

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <summary>None: every set has its name beside it.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var sets = Sets(context, this.ChartType == ChartType.Venn ? 3 : _MostSets);
    if (sets.Length == 0)
      return;

    if (this.ChartType == ChartType.Venn)
      Arrange(sets);
    else
      Relax(context, sets);
    this.Draw(context, shapes, sets);
  }

  private static Set[] Sets(ChartRenderContext context, int most) {
    var sets = new List<Set>();
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var several = false;
      foreach (var point in series.Points.Items)
        several |= point is not SetOverlap && !string.IsNullOrEmpty(point.AxisLabel);
      for (var i = 0; i < series.Points.Count && sets.Count < most; ++i) {
        var point = series.Points.Items[i];
        if (point is SetOverlap || !IsShown(point) || point.Y <= 0)
          continue;

        sets.Add(new(s, i, several ? point.AxisLabel ?? string.Empty : series.Name, point.Y, several ? PieRenderer.SliceColor(series, i) : point.Color.IsEmpty ? series.EffectiveColor : point.Color));
        if (!several)
          break;
      }
    }

    return [.. sets];
  }

  private static int Find(Set[] sets, string name) {
    for (var i = 0; i < sets.Length; ++i)
      if (sets[i].Name == name)
        return i;
    return -1;
  }

  /// <summary>Circles of radius 1 whose middles are 1.1 apart.</summary>
  private static void Arrange(Set[] sets) {
    const double apart = 1.1;
    for (var i = 0; i < sets.Length; ++i) {
      sets[i].Radius = 1;
      var angle = (sets.Length == 2 ? 180 + 180 * i : -90 + 120.0 * i) * Math.PI / 180;
      var distance = sets.Length == 1 ? 0 : sets.Length == 2 ? apart / 2 : apart / Math.Sqrt(3);
      (sets[i].X, sets[i].Y) = (distance * Math.Cos(angle), distance * Math.Sin(angle));
    }
  }

  /// <summary>Moves circles by their areas until the pairs are as far apart as their overlaps ask.</summary>
  private static void Relax(ChartRenderContext context, Set[] sets) {
    var count = sets.Length;
    var most = 0d;
    foreach (var set in sets)
      most = Math.Max(most, set.Value);
    for (var i = 0; i < count; ++i) {
      sets[i].Radius = Math.Sqrt(sets[i].Value / most);
      var angle = (-90 + 360.0 * i / count) * Math.PI / 180;
      (sets[i].X, sets[i].Y) = (Math.Cos(angle), Math.Sin(angle));
    }

    var shared = new double[count * count];
    foreach (var series in context.Series)
      foreach (var point in series.Points.Items)
        if (point is SetOverlap overlap && IsShown(point) && point.Y > 0)
          foreach (var a in overlap.Sets)
            foreach (var b in overlap.Sets) {
              int i = Find(sets, a), k = Find(sets, b);
              if (i >= 0 && k >= 0 && i != k)
                shared[i * count + k] = Math.Max(shared[i * count + k], point.Y);
            }

    var wanted = new double[count * count];
    for (var i = 0; i < count; ++i)
      for (var k = 0; k < count; ++k)
        if (i != k)
          wanted[i * count + k] = Distance(sets[i].Radius, sets[k].Radius, shared[i * count + k] / most * Math.PI);

    for (var step = 0; step < 600; ++step) {
      // Sets nothing holds together drift to the middle in the first half.
      if (step < 300)
        for (var i = 0; i < count; ++i)
          (sets[i].X, sets[i].Y) = (sets[i].X * 0.99, sets[i].Y * 0.99);
      for (var i = 0; i < count; ++i)
        for (var k = i + 1; k < count; ++k) {
          double dx = sets[k].X - sets[i].X, dy = sets[k].Y - sets[i].Y, now = Math.Sqrt(dx * dx + dy * dy);
          var target = wanted[i * count + k];
          if (shared[i * count + k] <= 0 && now >= target)
            continue;

          if (now < 1e-6)
            (dx, dy, now) = (1e-3 * (i + 1), 1e-3, 1e-3);
          var move = (target - now) / now * 0.25;
          (sets[i].X, sets[i].Y) = (sets[i].X - dx * move, sets[i].Y - dy * move);
          (sets[k].X, sets[k].Y) = (sets[k].X + dx * move, sets[k].Y + dy * move);
        }
    }
  }

  /// <summary>How far apart two circles are whose overlap has the area <paramref name="area"/>; a little apart for none.</summary>
  internal static double Distance(double a, double b, double area) {
    if (area <= 0)
      return (a + b) * 1.04;

    var small = Math.Min(a, b);
    double low = Math.Abs(a - b), high = a + b;
    if (area >= Math.PI * small * small)
      return low * 0.94;

    for (var i = 0; i < 50; ++i) {
      var middle = (low + high) / 2;
      if (Lens(a, b, middle) > area)
        low = middle;
      else
        high = middle;
    }

    return low;
  }

  /// <summary>The area two circles share.</summary>
  internal static double Lens(double a, double b, double distance) {
    if (distance >= a + b)
      return 0;
    if (distance <= Math.Abs(a - b))
      return Math.PI * Math.Min(a, b) * Math.Min(a, b);

    double x = (distance * distance + a * a - b * b) / (2 * distance), y = distance - x;
    return a * a * Math.Acos(Math.Clamp(x / a, -1, 1)) - x * Math.Sqrt(Math.Max(0, a * a - x * x))
      + b * b * Math.Acos(Math.Clamp(y / b, -1, 1)) - y * Math.Sqrt(Math.Max(0, b * b - y * y));
  }

  private void Draw(ChartRenderContext context, ChartShapes shapes, Set[] sets) {
    var font = context.Chart!.Font;
    double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
    var names = 0;
    foreach (var set in sets) {
      left = Math.Min(left, set.X - set.Radius);
      right = Math.Max(right, set.X + set.Radius);
      top = Math.Min(top, set.Y - set.Radius);
      bottom = Math.Max(bottom, set.Y + set.Radius);
      names = Math.Max(names, context.MeasureText(set.Name, font).Width);
    }

    var bounds = context.Bounds;
    var line = context.MeasureText("0", font).Height;
    var gap = context.Scale(4);
    // Room for the names: above and below, and a little at the sides.
    var margin = line + gap;
    var scale = Math.Min((bounds.Width - margin * 2) / (right - left), (bounds.Height - margin * 2) / (bottom - top));
    if (scale <= 0)
      return;

    double middleX = bounds.X + bounds.Width / 2.0 - (left + right) / 2 * scale, middleY = bounds.Y + bounds.Height / 2.0 - (top + bottom) / 2 * scale;
    context.PlotArea = new((int)(middleX + left * scale), (int)(middleY + top * scale), (int)((right - left) * scale), (int)((bottom - top) * scale));
    for (var i = 0; i < sets.Length; ++i)
      (sets[i].X, sets[i].Y, sets[i].Radius) = (middleX + sets[i].X * scale, middleY + sets[i].Y * scale, sets[i].Radius * scale);

    // Large ones first, so a set inside another stays on top.
    var order = new int[sets.Length];
    for (var i = 0; i < order.Length; ++i)
      order[i] = i;
    Array.Sort(order, (a, b) => sets[b].Radius != sets[a].Radius ? sets[b].Radius.CompareTo(sets[a].Radius) : a.CompareTo(b));
    foreach (var i in order) {
      ref readonly var set = ref sets[i];
      shapes.Circle(set.Series, set.Point, new((int)Math.Round(set.X), (int)Math.Round(set.Y)), Math.Max(1, (int)Math.Round(set.Radius)), Color.FromArgb(context.Theme.IsHighContrast ? 60 : 90, set.Color), set.Color, context.Scale(2));
    }

    Span<bool> inside = stackalloc bool[sets.Length];
    for (var i = 0; i < sets.Length; ++i) {
      ref readonly var set = ref sets[i];
      this.Name(context, shapes, sets, i, line, gap);
      if (!WantsLabel(context, context.Series[set.Series], context.Series[set.Series].Points.Items[set.Point]))
        continue;

      inside.Clear();
      inside[i] = true;
      this.Value(context, shapes, sets, inside, set.Series, set.Point);
    }

    for (var s = 0; s < context.Series.Count; ++s)
      for (var p = 0; p < context.Series[s].Points.Count; ++p) {
        if (context.Series[s].Points.Items[p] is not SetOverlap overlap || !IsShown(overlap))
          continue;

        inside.Clear();
        var known = overlap.Sets.Count > 0;
        foreach (var name in overlap.Sets) {
          var index = Find(sets, name);
          if (index < 0)
            known = false;
          else
            inside[index] = true;
        }

        if (known)
          this.Value(context, shapes, sets, inside, s, p);
      }
  }

  /// <summary>A name outside its circle, on the side away from the others.</summary>
  private void Name(ChartRenderContext context, ChartShapes shapes, Set[] sets, int index, int line, int gap) {
    ref readonly var set = ref sets[index];
    var font = context.Chart!.Font;
    var size = context.MeasureText(set.Name, font);
    var bounds = context.Bounds;
    Rectangle best = default;
    var least = double.MaxValue;
    for (var step = 0; step < 24; ++step) {
      // From the top, right and left in turn.
      var angle = (-90 + (step + 1) / 2 * 15 * (step % 2 == 0 ? 1 : -1)) * Math.PI / 180;
      double cos = Math.Cos(angle), sin = Math.Sin(angle);
      double x = set.X + (set.Radius + gap) * cos + size.Width / 2.0 * (cos - 1), y = set.Y + (set.Radius + gap) * sin + size.Height / 2.0 * (sin - 1);
      var box = new Rectangle((int)Math.Clamp(x, bounds.X, Math.Max(bounds.X, bounds.Right - size.Width)), (int)Math.Clamp(y, bounds.Y, Math.Max(bounds.Y, bounds.Bottom - size.Height)), size.Width, size.Height);
      var cost = step * 0.02;
      for (var k = 0; k < sets.Length; ++k)
        cost += Covered(box, sets[k]) * (k == index ? 1 : 2);
      if (cost >= least)
        continue;

      least = cost;
      best = box;
    }

    // A set inside another has its name in it.
    if (least > 1.2)
      best = new((int)(set.X - size.Width / 2.0), (int)(set.Y - set.Radius + gap), size.Width, line);
    shapes.Text(set.Name, font, context.Theme.ControlText, best);
  }

  /// <summary>How much of a box a circle covers, by its corners and middle: 0 to 1.</summary>
  private static double Covered(Rectangle box, in Set set) {
    var hits = 0;
    foreach (var corner in (ReadOnlySpan<Point>)[box.Location, new(box.Right, box.Y), new(box.X, box.Bottom), new(box.Right, box.Bottom), new(box.X + box.Width / 2, box.Y + box.Height / 2)]) {
      double dx = corner.X - set.X, dy = corner.Y - set.Y;
      if (dx * dx + dy * dy < set.Radius * set.Radius)
        ++hits;
    }

    return hits / 5.0;
  }

  /// <summary>A value in the middle of what is in all of the sets of <paramref name="inside"/> and none of the others.</summary>
  private void Value(ChartRenderContext context, ChartShapes shapes, Set[] sets, ReadOnlySpan<bool> inside, int series, int point) {
    double best = 0, atX = 0, atY = 0;
    var plot = context.PlotArea;
    const int steps = 48;
    for (var row = 0; row <= steps; ++row)
      for (var column = 0; column <= steps; ++column) {
        double x = plot.X + plot.Width * column / (double)steps, y = plot.Y + plot.Height * row / (double)steps, room = double.MaxValue;
        for (var i = 0; i < sets.Length; ++i) {
          double dx = x - sets[i].X, dy = y - sets[i].Y;
          var depth = sets[i].Radius - Math.Sqrt(dx * dx + dy * dy);
          room = Math.Min(room, inside[i] ? depth : -depth);
        }

        // Of equal places the one nearest the middle of the first.
        if (room > best + 1e-6)
          (best, atX, atY) = (room, x, y);
      }

    if (best <= 0)
      return;

    var owner = context.Series[series];
    var text = context.Chart!.FormatLabel(owner, point, double.NaN);
    var font = owner.Geometry.LabelFont;
    var size = context.MeasureText(text, font);
    var radius = Math.Max(3, (int)best);
    if (owner.Points.Items[point] is SetOverlap)
      shapes.Hit(series, point, new((int)atX - radius, (int)atY - radius, radius * 2, radius * 2), new Point((int)atX, (int)(atY + size.Height / 2.0 + 3)));
    if (size.Width <= best * 2.2)
      shapes.Text(text, font, LabelInk(context, owner), new((int)(atX - size.Width / 2.0), (int)(atY - size.Height / 2.0), size.Width, size.Height));
  }
}
