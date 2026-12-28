using System.Drawing;

namespace Hawkynt.NativeForms.Charting;

/// <summary>
/// The hierarchy a layout pass reads from the series of an area: the <see cref="ChartNode"/>s of one series by
/// their parents, plain points side by side, and with several series one node per series above its points.
/// </summary>
internal sealed class ChartTree {
  internal sealed class Node {
    public int Series, Point = -1, Depth;
    public double Value;
    public string Name = string.Empty;
    public Color Color;
    public Node? Parent;
    public readonly List<Node> Children = [];
  }

  /// <summary>The unseen node above the top ones.</summary>
  public Node Root { get; } = new();

  /// <summary>How many levels there are below <see cref="Root"/>.</summary>
  public int Levels { get; private set; }

  public ChartTree(ChartRenderContext context, Func<ChartRenderContext, ChartSeries, int, string> nameOf) {
    var chart = context.Chart!;
    var all = context.Series;
    for (var s = 0; s < all.Count; ++s) {
      var series = all[s];
      var top = this.Root;
      if (all.Count > 1) {
        top = new() { Series = s, Parent = this.Root, Name = series.LegendText ?? series.Name, Color = series.EffectiveColor };
        this.Root.Children.Add(top);
      }

      this.AddPoints(context, series, s, top, nameOf);
    }

    Prune(this.Root);
    var single = all.Count == 1 ? TopLevel(all[0]) : null;

    // One node above all others is the whole: the colours start below it.
    var colored = this.Root;
    while (single is not null && colored.Children.Count == 1 && colored.Children[0].Children.Count > 0)
      colored = colored.Children[0];
    this.Paint(chart, this.Root, colored, single, 0);
  }

  private void AddPoints(ChartRenderContext context, ChartSeries series, int s, Node top, Func<ChartRenderContext, ChartSeries, int, string> nameOf) {
    var points = series.Points.Items;
    var nodes = new Node?[points.Count];
    var byId = new Dictionary<string, int>(StringComparer.Ordinal);
    for (var i = 0; i < points.Count; ++i) {
      var point = points[i];
      if (point is ChartNode { Id.Length: > 0 } named)
        byId.TryAdd(named.Id, i);
      if (!point.IsEmpty)
        nodes[i] = new() { Series = s, Point = i, Name = nameOf(context, series, i), Color = point.Color, Value = point.Hidden || !double.IsFinite(point.Y) ? 0 : Math.Abs(point.Y) };
    }

    for (var i = 0; i < points.Count; ++i) {
      if (nodes[i] is not { } node)
        continue;

      var above = ParentOf(points, byId, i);
      var parent = above >= 0 ? nodes[above] : null;
      if (parent is not null && !Loops(points, byId, i)) {
        node.Parent = parent;
        parent.Children.Add(node);
      } else {
        node.Parent = top;
        top.Children.Add(node);
      }

      if (points[i].Hidden)
        node.Value = -1;
    }
  }

  /// <summary>The indices of the points of a series on the top level, below the one that holds all others if there is one.</summary>
  public static List<int> TopLevel(ChartSeries series) {
    var points = series.Points.Items;
    var byId = new Dictionary<string, int>(StringComparer.Ordinal);
    for (var i = 0; i < points.Count; ++i)
      if (points[i] is ChartNode { Id.Length: > 0 } named)
        byId.TryAdd(named.Id, i);

    var level = new List<int>();
    var parent = -1;
    while (true) {
      level.Clear();
      for (var i = 0; i < points.Count; ++i)
        if (!points[i].IsEmpty && (Loops(points, byId, i) ? -1 : ParentOf(points, byId, i)) == parent)
          level.Add(i);
      if (level.Count != 1 || !HasChildren(level[0]))
        return level;

      parent = level[0];
    }

    bool HasChildren(int index) {
      for (var i = 0; i < points.Count; ++i)
        if (i != index && ParentOf(points, byId, i) == index)
          return true;

      return false;
    }
  }

  private static int ParentOf(List<ChartPoint> points, Dictionary<string, int> byId, int index)
    => points[index] is ChartNode { ParentId.Length: > 0 } node && byId.TryGetValue(node.ParentId, out var parent) && !points[parent].IsEmpty ? parent : -1;

  /// <summary>Whether following the parents of a point never reaches the top.</summary>
  private static bool Loops(List<ChartPoint> points, Dictionary<string, int> byId, int index) {
    var steps = 0;
    for (var at = ParentOf(points, byId, index); at >= 0; at = ParentOf(points, byId, at))
      if (++steps > points.Count)
        return true;

    return false;
  }

  /// <summary>Sums the values up and drops what is empty or hidden.</summary>
  private static void Prune(Node node) {
    for (var i = node.Children.Count - 1; i >= 0; --i) {
      var child = node.Children[i];
      if (child.Value >= 0)
        Prune(child);
      if (child.Value <= 0)
        node.Children.RemoveAt(i);
    }

    if (node.Children.Count == 0)
      return;

    var sum = 0d;
    foreach (var child in node.Children)
      sum += child.Value;
    node.Value = sum;
  }

  /// <summary>Colours the nodes: the palette on the level of the legend (hidden nodes keep their place in it), paler below.</summary>
  private void Paint(Chart chart, Node node, Node colored, List<int>? single, int depth) {
    this.Levels = Math.Max(this.Levels, depth);
    node.Depth = depth;
    foreach (var child in node.Children) {
      if (child.Color.IsEmpty)
        child.Color = ReferenceEquals(node, colored) ? chart.PaletteColor(single?.IndexOf(child.Point) is { } place and >= 0 ? place : child.Point < 0 ? child.Series : child.Point)
          : node.Color.IsEmpty ? ShapeRenderer.Mix(chart.BackColor, chart.Theme.ControlText, 0.3)
          : ShapeRenderer.Mix(node.Color, chart.BackColor, 0.16);
      this.Paint(chart, child, colored, single, depth + 1);
    }
  }
}
