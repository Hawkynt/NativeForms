using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Charting.Renderers;

/// <summary>
/// The names of the points (<see cref="ChartType.WordCloud"/>), the area of their letters by value, the largest in the
/// middle and the others along a spiral where there is room. Words that do not fit make all of them smaller.
/// </summary>
public sealed class WordCloudRenderer : ShapeRenderer {
  /// <summary>The renderer.</summary>
  public static WordCloudRenderer WordCloud { get; } = new();

  private WordCloudRenderer() { }

  /// <inheritdoc/>
  public override ChartType ChartType => ChartType.WordCloud;

  /// <inheritdoc/>
  public override bool UsesAxes => false;

  /// <inheritdoc/>
  public override bool SupportsMultipleSeries => false;

  /// <inheritdoc/>
  protected override bool ColorsByPoint => true;

  /// <summary>None: every word names itself.</summary>
  public override void GetLegendItems(ChartSeries series, IList<LegendItem> items) { }

  /// <inheritdoc/>
  protected override void LayoutShapes(ChartRenderContext context, ChartShapes shapes) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(shapes);
    var series = context.Series[0];
    var points = series.Points.Items;
    var bounds = context.Bounds;
    context.PlotArea = bounds;
    var order = new List<int>(points.Count);
    double least = double.PositiveInfinity, most = 0;
    for (var i = 0; i < points.Count; ++i)
      if (IsShown(points[i]) && points[i].Y > 0) {
        order.Add(i);
        least = Math.Min(least, points[i].Y);
        most = Math.Max(most, points[i].Y);
      }

    if (order.Count == 0 || bounds.Width < 8 || bounds.Height < 8)
      return;

    order.Sort((a, b) => points[a].Y != points[b].Y ? points[b].Y.CompareTo(points[a].Y) : a.CompareTo(b));
    var options = series.OptionsOrDefault;
    var family = context.Chart!.Font.Family;
    var places = new Rectangle[order.Count];
    var sizes = new float[order.Count];
    for (var shrink = 1.0; ; shrink *= 0.85) {
      var last = shrink < 0.2;
      var placed = 0;
      for (; placed < order.Count; ++placed) {
        var point = points[order[placed]];
        var share = most > least ? (Math.Sqrt(point.Y) - Math.Sqrt(least)) / (Math.Sqrt(most) - Math.Sqrt(least)) : 1;
        sizes[placed] = (float)Math.Max(6, (options.MinFontSize + (Math.Max(options.MinFontSize, options.MaxFontSize) - options.MinFontSize) * share) * shrink);
        var size = context.MeasureText(NameOf(context, series, order[placed]), new(family, sizes[placed], FontStyle.Bold));
        places[placed] = Place(places.AsSpan(0, placed), size, bounds, context.Scale(2));
        if (places[placed].IsEmpty && !last)
          break;
      }

      if (placed == order.Count)
        break;
    }

    for (var i = 0; i < order.Count; ++i) {
      if (places[i].IsEmpty)
        continue;

      var index = order[i];
      shapes.Rectangle(0, index, places[i], Color.Empty);
      shapes.Text(NameOf(context, series, index), new(family, sizes[i], FontStyle.Bold), Readable(context, this.ColorOf(series, index)), places[i]);
    }
  }

  /// <summary>The first place along a spiral from the middle, as wide for its height as the area, that no word before took.</summary>
  private static Rectangle Place(ReadOnlySpan<Rectangle> taken, Size size, Rectangle bounds, int gap) {
    // Letters without descenders leave a sixth of the line empty at both edges.
    var trim = size.Height / 6;
    double stretch = (double)bounds.Width / bounds.Height, reach = Math.Max(bounds.Width, bounds.Height);
    int x = bounds.X + bounds.Width / 2, y = bounds.Y + bounds.Height / 2;
    for (double angle = 0, radius = 0; radius < reach; angle += Math.Min(0.6, 5 / Math.Max(1, radius)), radius = angle * 1.2) {
      var box = new Rectangle(x + (int)(radius * Math.Cos(angle) * stretch) - size.Width / 2, y + (int)(radius * Math.Sin(angle)) - size.Height / 2, size.Width, size.Height);
      if (!bounds.Contains(box))
        continue;

      var tight = new Rectangle(box.X - gap, box.Y + trim, box.Width + gap * 2, box.Height - trim * 2);
      var free = true;
      foreach (var other in taken)
        if (!other.IsEmpty && tight.IntersectsWith(new(other.X, other.Y + other.Height / 6, other.Width, other.Height - other.Height / 6 * 2))) {
          free = false;
          break;
        }

      if (free)
        return box;
    }

    return default;
  }

  /// <summary>The colour, moved towards the text colour until letters in it read on the background; the text colour itself in high contrast.</summary>
  private static Color Readable(ChartRenderContext context, Color color) {
    var ink = context.Theme.ControlText;
    if (context.Theme.IsHighContrast)
      return ink;

    var back = Luminance(context.Chart!.BackColor);
    for (var share = 0.0; share < 1; share += 0.1) {
      var mixed = Mix(color, ink, share);
      var front = Luminance(mixed);
      if ((Math.Max(front, back) + 0.05) / (Math.Min(front, back) + 0.05) >= 4.5)
        return mixed;
    }

    return ink;
  }
}
