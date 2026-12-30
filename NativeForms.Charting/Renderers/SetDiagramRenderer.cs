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

  private readonly record struct Set(int Series, int Point, string Name, double Value, Color Color);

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

    var discs = new CircleSets.Disc[sets.Length];
    if (this.ChartType == ChartType.Venn)
      CircleSets.Arrange(discs);
    else
      Relax(context, sets, discs);
    this.Draw(context, shapes, sets, discs);
  }

  private static Set[] Sets(ChartRenderContext context, int most) {
    var sets = new List<Set>();
    for (var s = 0; s < context.Series.Count; ++s) {
      var series = context.Series[s];
      var several = false;
      foreach (var point in series.Points.Items)
        several |= point is not SetOverlap && !string.IsNullOrEmpty(point.ShownAxisLabel);
      for (var i = 0; i < series.Points.Count && sets.Count < most; ++i) {
        var point = series.Points.Items[i];
        if (point is SetOverlap || !IsShown(point) || point.Y <= 0)
          continue;

        sets.Add(new(s, i, several ? point.ShownAxisLabel ?? string.Empty : series.Name, point.Y, several ? PieRenderer.SliceColor(series, i) : point.Color.IsEmpty ? series.EffectiveColor : point.Color));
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

  /// <summary>Places circles as large as their values, with overlaps as large as what the pairs share.</summary>
  private static void Relax(ChartRenderContext context, Set[] sets, CircleSets.Disc[] discs) {
    var count = sets.Length;
    var values = new double[count];
    for (var i = 0; i < count; ++i)
      values[i] = sets[i].Value;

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

    CircleSets.Relax(discs, values, shared);
  }

  private void Draw(ChartRenderContext context, ChartShapes shapes, Set[] sets, CircleSets.Disc[] discs) {
    var font = context.Chart!.Font;
    double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
    var names = 0;
    foreach (var disc in discs) {
      left = Math.Min(left, disc.X - disc.Radius);
      right = Math.Max(right, disc.X + disc.Radius);
      top = Math.Min(top, disc.Y - disc.Radius);
      bottom = Math.Max(bottom, disc.Y + disc.Radius);
    }

    foreach (var set in sets)
      names = Math.Max(names, context.MeasureText(set.Name, font).Width);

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
    for (var i = 0; i < discs.Length; ++i)
      (discs[i].X, discs[i].Y, discs[i].Radius) = (middleX + discs[i].X * scale, middleY + discs[i].Y * scale, discs[i].Radius * scale);

    // Large ones first, so a set inside another stays on top.
    var order = new int[sets.Length];
    for (var i = 0; i < order.Length; ++i)
      order[i] = i;
    Array.Sort(order, (a, b) => discs[b].Radius != discs[a].Radius ? discs[b].Radius.CompareTo(discs[a].Radius) : a.CompareTo(b));
    foreach (var i in order) {
      ref readonly var set = ref sets[i];
      ref readonly var disc = ref discs[i];
      shapes.Circle(set.Series, set.Point, new((int)Math.Round(disc.X), (int)Math.Round(disc.Y)), Math.Max(1, (int)Math.Round(disc.Radius)), Color.FromArgb(context.Theme.IsHighContrast ? 60 : 90, set.Color), set.Color, context.Scale(2));
    }

    Span<bool> inside = stackalloc bool[sets.Length];
    for (var i = 0; i < sets.Length; ++i) {
      ref readonly var set = ref sets[i];
      this.Name(context, shapes, set.Name, discs, i, line, gap);
      if (!WantsLabel(context, context.Series[set.Series], context.Series[set.Series].Points.Items[set.Point]))
        continue;

      inside.Clear();
      inside[i] = true;
      this.Value(context, shapes, discs, inside, set.Series, set.Point);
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
          this.Value(context, shapes, discs, inside, s, p);
      }
  }

  /// <summary>A name outside its circle, on the side away from the others.</summary>
  private void Name(ChartRenderContext context, ChartShapes shapes, string name, CircleSets.Disc[] sets, int index, int line, int gap) {
    ref readonly var set = ref sets[index];
    var font = context.Chart!.Font;
    var size = context.MeasureText(name, font);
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
    shapes.Text(name, font, context.Theme.ControlText, best);
  }

  /// <summary>How much of a box a circle covers, by its corners and middle: 0 to 1.</summary>
  private static double Covered(Rectangle box, in CircleSets.Disc set) {
    var hits = 0;
    foreach (var corner in (ReadOnlySpan<Point>)[box.Location, new(box.Right, box.Y), new(box.X, box.Bottom), new(box.Right, box.Bottom), new(box.X + box.Width / 2, box.Y + box.Height / 2)]) {
      double dx = corner.X - set.X, dy = corner.Y - set.Y;
      if (dx * dx + dy * dy < set.Radius * set.Radius)
        ++hits;
    }

    return hits / 5.0;
  }

  /// <summary>A value in the middle of what is in all of the sets of <paramref name="inside"/> and none of the others.</summary>
  private void Value(ChartRenderContext context, ChartShapes shapes, CircleSets.Disc[] sets, ReadOnlySpan<bool> inside, int series, int point) {
    var plot = context.PlotArea;
    var place = CircleSets.Deepest(sets, inside, plot.X, plot.Y, plot.Width, plot.Height);
    double best = place.Radius, atX = place.X, atY = place.Y;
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
