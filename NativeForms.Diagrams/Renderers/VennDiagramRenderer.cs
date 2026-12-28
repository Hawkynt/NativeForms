using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws sets as circles that overlap. Once an intersection has a value, circles are as large as their sets and overlaps
/// about as large as what they share; before that all pairs overlap alike. The circles are placed by what the charts'
/// Venn and Euler types use.
/// </summary>
public sealed class VennDiagramRenderer : DiagramRenderer {
  internal static readonly VennDiagramRenderer Default = new();

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.VennDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var sets = new List<DiagramSet>();
    var index = new Dictionary<string, int>(StringComparer.Ordinal);
    foreach (var set in context.Diagram.Sets)
      if (index.TryAdd(set.Id, sets.Count))
        sets.Add(set);
    if (sets.Count == 0)
      return;

    var discs = new CircleSets.Disc[sets.Count];
    var measured = Relax(context, sets, index, discs);
    double left = double.MaxValue, top = double.MaxValue, right = double.MinValue, bottom = double.MinValue;
    foreach (var disc in discs) {
      left = Math.Min(left, disc.X - disc.Radius);
      right = Math.Max(right, disc.X + disc.Radius);
      top = Math.Min(top, disc.Y - disc.Radius);
      bottom = Math.Max(bottom, disc.Y + disc.Radius);
    }

    // Room for a line of text above and below.
    var line = context.Measure("0", context.BoldFont).Height;
    var scale = Math.Max(40, Math.Min(context.Viewport.Width / (right - left), (context.Viewport.Height - 3 * line) / (bottom - top)));
    for (var i = 0; i < discs.Length; ++i)
      (discs[i].X, discs[i].Y, discs[i].Radius) = (discs[i].X * scale, discs[i].Y * scale, discs[i].Radius * scale);
    var bounds = RectangleF.FromLTRB((float)(left * scale), (float)(top * scale), (float)(right * scale), (float)(bottom * scale));

    // Large ones first, so a set inside another stays on top.
    var order = new int[discs.Length];
    for (var i = 0; i < order.Length; ++i)
      order[i] = i;
    Array.Sort(order, (a, b) => discs[b].Radius != discs[a].Radius ? discs[b].Radius.CompareTo(discs[a].Radius) : a.CompareTo(b));
    var scene = context.Scene;
    foreach (var i in order) {
      var color = sets[i].Color ?? context.Palette(i);
      context.Band(color, out var fill, out _);
      scene.Element = sets[i];
      scene.Circle(new((float)discs[i].X, (float)discs[i].Y), (float)discs[i].Radius, fill, context.Visible(color), 2);
    }

    var inside = new bool[discs.Length];
    foreach (var common in context.Diagram.SetIntersections) {
      Array.Clear(inside);
      var known = common.SetIds.Count > 0;
      foreach (var id in common.SetIds)
        if (index.TryGetValue(id, out var set))
          inside[set] = true;
        else
          known = false;

      // Circles cannot show every mix of sets; what has no place of its own is not written into another's.
      var place = known ? Deepest(discs, inside, bounds) : default;
      if (place.Radius <= 0)
        continue;

      var half = (float)(place.Radius * 0.7);
      var spot = new RectangleF((float)place.X - half, (float)place.Y - half, 2 * half, 2 * half);
      scene.Element = common;
      scene.HitArea(spot);
      if (common.Text is not { } text)
        continue;

      var lines = context.Wrap(text, context.Font, Math.Max(2 * half, 40));
      var size = context.Measure(lines, context.Font);
      var box = new RectangleF((float)place.X - size.Width / 2, (float)place.Y - size.Height / 2, size.Width, size.Height);
      context.Write(lines, context.Font, context.Ink, box);
      context.Occupy(box);
    }

    for (var i = 0; i < discs.Length; ++i) {
      Array.Clear(inside);
      inside[i] = true;
      var place = Deepest(discs, inside, bounds);
      var lines = context.Wrap(sets[i].Text, context.BoldFont, Math.Max(80, (float)(place.Radius * 1.7)));
      var number = measured ? DiagramNode.Number(sets[i].Size) : null;
      SizeF name = context.Measure(lines, context.BoldFont), below = context.Measure(number, context.Font);
      float width = Math.Max(name.Width, below.Width), height = name.Height + below.Height;
      RectangleF box;
      if (Math.Sqrt(width * width + height * height) / 2 <= place.Radius)
        box = new((float)place.X - width / 2, (float)place.Y - height / 2, width, height);
      else {
        // Outside the circle, on the side away from the middle of all.
        var isAbove = discs[i].Y < bounds.Y + bounds.Height / 2;
        box = new((float)discs[i].X - width / 2, (float)(isAbove ? discs[i].Y - discs[i].Radius - height - 3 : discs[i].Y + discs[i].Radius + 3), width, height);
      }

      scene.Element = sets[i];
      context.Write(lines, context.BoldFont, context.Ink, box with { Height = name.Height });
      if (number is not null)
        scene.Text(number, context.Font, context.Muted, new(box.X, box.Y + name.Height, box.Width, below.Height));
    }

    scene.Element = null;
  }

  private static CircleSets.Disc Deepest(CircleSets.Disc[] discs, bool[] inside, RectangleF bounds)
    => CircleSets.Deepest(discs, inside, bounds.X, bounds.Y, bounds.Width, bounds.Height);

  /// <summary>Places the circles; says whether they are as large as their sets.</summary>
  private static bool Relax(DiagramLayoutContext context, List<DiagramSet> sets, Dictionary<string, int> index, CircleSets.Disc[] discs) {
    var count = sets.Count;
    var shared = new double[count * count];
    var measured = false;
    foreach (var common in context.Diagram.SetIntersections)
      if (common.Value > 0 && double.IsFinite(common.Value))
        foreach (var a in common.SetIds)
          foreach (var b in common.SetIds)
            if (index.TryGetValue(a, out var i) && index.TryGetValue(b, out var k) && i != k) {
              shared[i * count + k] = Math.Max(shared[i * count + k], common.Value);
              measured = true;
            }

    var values = new double[count];
    for (var i = 0; i < count; ++i) {
      values[i] = sets[i].Size;
      measured &= values[i] > 0 && double.IsFinite(values[i]);
    }

    if (measured)
      CircleSets.Relax(discs, values, shared);
    else
      CircleSets.Arrange(discs);
    return measured;
  }

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) {
    ArgumentNullException.ThrowIfNull(context);
    ArgumentNullException.ThrowIfNull(items);
    for (var i = 0; i < context.Diagram.Sets.Count; ++i)
      items.Add(new(context.Diagram.Sets[i].Text, context.Diagram.Sets[i].Color ?? context.Palette(i)));
  }
}
