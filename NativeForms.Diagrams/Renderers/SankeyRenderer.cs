using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws quantities that flow through stages. The placement is converted from d3-sankey: nodes stand in the column of
/// their longest way from a source, those nothing leaves in the last one, and six passes move each to where its links
/// point. Links that close a circle do not count for the columns and run back.
/// </summary>
public sealed class SankeyRenderer : DiagramRenderer {
  internal static readonly SankeyRenderer Default = new();

  private const int _Iterations = 6;

  /// <summary>The width of a node.</summary>
  public float NodeWidth { get; set; } = 16;

  /// <summary>The gap between two nodes of a column; smaller where many have to share it.</summary>
  public float NodePadding { get; set; } = 12;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Sankey;

  private sealed class Node(DiagramNode data, int index) {
    public readonly DiagramNode Data = data;
    public readonly int Index = index;
    public readonly List<Link> Out = [], In = [];
    public double Value, Top, Bottom;
    public int Layer, Forward;
    public float Left;
    public byte Mark;
  }

  private sealed class Link(DiagramSankeyLink data, Node source, Node target, int index) {
    public readonly DiagramSankeyLink Data = data;
    public readonly Node Source = source, Target = target;
    public readonly int Index = index;
    public double Width, SourceY, TargetY;
    public bool Closing;
  }

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var nodes = new List<Node>();
    var links = new List<Link>();
    Read(context, nodes, links);
    if (nodes.Count == 0)
      return;

    FindCircles(nodes);
    var columns = Columns(nodes);
    var room = context.Viewport;
    float before = 0, after = 0;
    foreach (var node in nodes) {
      var width = context.Measure(node.Data.Text).Width + 6;
      if (node.Layer == 0 && columns.Length > 1)
        before = Math.Max(before, width);
      else if (node.Layer == columns.Length - 1)
        after = Math.Max(after, width);
    }

    before = Math.Min(before, room.Width / 4);
    after = Math.Min(after, room.Width / 4);
    var step = columns.Length > 1 ? Math.Max(this.NodeWidth, (room.Width - before - after - this.NodeWidth) / (columns.Length - 1)) : 0;
    foreach (var node in nodes)
      node.Left = before + node.Layer * step;

    var crowd = 1;
    foreach (var column in columns)
      crowd = Math.Max(crowd, column.Count);
    var padding = Math.Min(this.NodePadding, room.Height * 0.5 / Math.Max(1, crowd - 1));
    Breadths(columns, links, room.Height, padding);

    foreach (var link in links)
      this.Draw(context, link);
    foreach (var node in nodes)
      this.Draw(context, node, node.Layer == 0 && columns.Length > 1, node.Layer == columns.Length - 1 ? after : step - this.NodeWidth, before);
  }

  private static void Read(DiagramLayoutContext context, List<Node> nodes, List<Link> links) {
    var known = new Dictionary<DiagramNode, Node>();
    foreach (var data in context.Diagram.SankeyLinks) {
      if (!(data.Value > 0) || !double.IsFinite(data.Value) || data.Source.Length == 0 || data.Target.Length == 0 || data.Source == data.Target)
        continue;

      var link = new Link(data, Find(data.Source), Find(data.Target), links.Count);
      link.Source.Out.Add(link);
      link.Target.In.Add(link);
      links.Add(link);
    }

    foreach (var node in nodes)
      node.Value = Math.Max(Sum(node.Out), Sum(node.In));

    Node Find(string id) {
      var data = context.Node(id);
      if (!known.TryGetValue(data, out var node)) {
        known.Add(data, node = new(data, nodes.Count));
        nodes.Add(node);
      }

      return node;
    }
  }

  private static double Sum(List<Link> links) {
    var sum = 0d;
    foreach (var link in links)
      sum += link.Data.Value;
    return sum;
  }

  /// <summary>Marks the links that lead back to a node they came from.</summary>
  private static void FindCircles(List<Node> nodes) {
    var way = new Stack<(Node Node, int Next)>();
    // From the sources first: a circle then closes where it was entered.
    for (var pass = 0; pass < 2; ++pass)
      foreach (var start in nodes) {
        if (start.Mark != 0 || pass == 0 && start.In.Count > 0)
          continue;

        start.Mark = 1;
        way.Push((start, 0));
        while (way.TryPop(out var at)) {
          if (at.Next == at.Node.Out.Count) {
            at.Node.Mark = 2;
            continue;
          }

          way.Push((at.Node, at.Next + 1));
          var link = at.Node.Out[at.Next];
          if (link.Target.Mark == 1)
            link.Closing = true;
          else if (link.Target.Mark == 0) {
            link.Target.Mark = 1;
            way.Push((link.Target, 0));
          }
        }
      }
  }

  private static List<Node>[] Columns(List<Node> nodes) {
    var waiting = new Queue<Node>();
    foreach (var node in nodes) {
      foreach (var link in node.In)
        node.Forward += link.Closing ? 0 : 1;
      if (node.Forward == 0)
        waiting.Enqueue(node);
    }

    var last = 0;
    while (waiting.TryDequeue(out var node)) {
      last = Math.Max(last, node.Layer);
      foreach (var link in node.Out) {
        if (link.Closing)
          continue;

        link.Target.Layer = Math.Max(link.Target.Layer, node.Layer + 1);
        if (--link.Target.Forward == 0)
          waiting.Enqueue(link.Target);
      }
    }

    var columns = new List<Node>[last + 1];
    for (var i = 0; i < columns.Length; ++i)
      columns[i] = [];
    foreach (var node in nodes) {
      var ends = true;
      foreach (var link in node.Out)
        ends &= link.Closing;
      if (ends)
        node.Layer = last;
      columns[node.Layer].Add(node);
    }

    return columns;
  }

  #region Placement along the columns

  private static void Breadths(List<Node>[] columns, List<Link> links, double height, double padding) {
    var scale = double.MaxValue;
    foreach (var column in columns) {
      var sum = 0d;
      foreach (var node in column)
        sum += node.Value;
      if (sum > 0)
        scale = Math.Min(scale, (height - (column.Count - 1) * padding) / sum);
    }

    foreach (var link in links)
      link.Width = link.Data.Value * scale;

    foreach (var column in columns) {
      var y = 0d;
      foreach (var node in column) {
        node.Top = y;
        node.Bottom = y + node.Value * scale;
        y = node.Bottom + padding;
      }

      y = (height - y + padding) / (column.Count + 1);
      for (var i = 0; i < column.Count; ++i) {
        column[i].Top += y * (i + 1);
        column[i].Bottom += y * (i + 1);
      }
    }

    foreach (var column in columns)
      foreach (var node in column)
        SortLinks(node);

    for (var i = 0; i < _Iterations; ++i) {
      var alpha = Math.Pow(0.99, i);
      var beta = Math.Max(1 - alpha, (i + 1) / (double)_Iterations);
      for (var c = columns.Length - 2; c >= 0; --c)
        Relax(columns[c], toTargets: true, alpha, beta, height, padding);
      for (var c = 1; c < columns.Length; ++c)
        Relax(columns[c], toTargets: false, alpha, beta, height, padding);
    }

    foreach (var column in columns)
      foreach (var node in column) {
        double y0 = node.Top, y1 = node.Top;
        foreach (var link in node.Out) {
          link.SourceY = y0 + link.Width / 2;
          y0 += link.Width;
        }

        foreach (var link in node.In) {
          link.TargetY = y1 + link.Width / 2;
          y1 += link.Width;
        }
      }
  }

  private static void Relax(List<Node> column, bool toTargets, double alpha, double beta, double height, double padding) {
    foreach (var node in column) {
      double y = 0, weight = 0;
      foreach (var link in toTargets ? node.Out : node.In) {
        var span = link.Target.Layer - link.Source.Layer;
        if (link.Closing || span <= 0)
          continue;

        var v = link.Data.Value * span;
        y += (toTargets ? IdealSourceTop(link, padding) : IdealTargetTop(link, padding)) * v;
        weight += v;
      }

      if (!(weight > 0))
        continue;

      var move = (y / weight - node.Top) * alpha;
      node.Top += move;
      node.Bottom += move;
      foreach (var link in node.In)
        link.Source.Out.Sort(_byTarget);
      foreach (var link in node.Out)
        link.Target.In.Sort(_bySource);
    }

    column.Sort(static (a, b) => a.Top != b.Top ? a.Top.CompareTo(b.Top) : a.Index.CompareTo(b.Index));
    var middle = column.Count >> 1;
    PushUp(column, column[middle].Top - padding, middle - 1, beta, padding);
    PushDown(column, column[middle].Bottom + padding, middle + 1, beta, padding);
    PushUp(column, height, column.Count - 1, beta, padding);
    PushDown(column, 0, 0, beta, padding);
  }

  private static readonly Comparison<Link> _byTarget = static (a, b) => a.Target.Top != b.Target.Top ? a.Target.Top.CompareTo(b.Target.Top) : a.Index.CompareTo(b.Index);
  private static readonly Comparison<Link> _bySource = static (a, b) => a.Source.Top != b.Source.Top ? a.Source.Top.CompareTo(b.Source.Top) : a.Index.CompareTo(b.Index);

  private static void SortLinks(Node node) {
    node.Out.Sort(_byTarget);
    node.In.Sort(_bySource);
  }

  private static void PushDown(List<Node> nodes, double y, int from, double alpha, double padding) {
    for (var i = from; i < nodes.Count; ++i) {
      var move = (y - nodes[i].Top) * alpha;
      if (move > 1e-6) {
        nodes[i].Top += move;
        nodes[i].Bottom += move;
      }

      y = nodes[i].Bottom + padding;
    }
  }

  private static void PushUp(List<Node> nodes, double y, int from, double alpha, double padding) {
    for (var i = from; i >= 0; --i) {
      var move = (nodes[i].Bottom - y) * alpha;
      if (move > 1e-6) {
        nodes[i].Top -= move;
        nodes[i].Bottom -= move;
      }

      y = nodes[i].Top - padding;
    }
  }

  /// <summary>The top of the target at which a link would run level.</summary>
  private static double IdealTargetTop(Link link, double padding) {
    var y = link.Source.Top - (link.Source.Out.Count - 1) * padding / 2;
    foreach (var other in link.Source.Out) {
      if (ReferenceEquals(other.Target, link.Target))
        break;
      y += other.Width + padding;
    }

    foreach (var other in link.Target.In) {
      if (ReferenceEquals(other.Source, link.Source))
        break;
      y -= other.Width;
    }

    return y;
  }

  /// <summary>The top of the source at which a link would run level.</summary>
  private static double IdealSourceTop(Link link, double padding) {
    var y = link.Target.Top - (link.Target.In.Count - 1) * padding / 2;
    foreach (var other in link.Target.In) {
      if (ReferenceEquals(other.Source, link.Source))
        break;
      y += other.Width + padding;
    }

    foreach (var other in link.Source.Out) {
      if (ReferenceEquals(other.Target, link.Target))
        break;
      y -= other.Width;
    }

    return y;
  }

  #endregion

  private void Draw(DiagramLayoutContext context, Link link) {
    var from = new PointF(link.Source.Left + this.NodeWidth, (float)link.SourceY);
    var to = new PointF(link.Target.Left, (float)link.TargetY);
    var half = Math.Max(0.5f, (float)link.Width / 2);
    var reach = to.X > from.X ? (to.X - from.X) / 2 : Math.Max(40, (from.X - to.X) / 3);
    context.Band(link.Data.Color ?? ColorOf(context, link.Source), out var fill, out var stroke);
    context.Scene.Element = link.Data;
    context.Scene.Curve(new(from.X, from.Y - half), new(from.X + reach, from.Y - half), new(to.X - reach, to.Y - half), new(to.X, to.Y - half));
    context.Scene.Curve(new(to.X, to.Y + half), new(to.X - reach, to.Y + half), new(from.X + reach, from.Y + half), new(from.X, from.Y + half));
    context.Scene.EndPolygon(fill, stroke);
    context.Scene.Element = null;
  }

  private void Draw(DiagramLayoutContext context, Node node, bool labelBefore, float after, float before) {
    var color = ColorOf(context, node);
    var box = new RectangleF(node.Left, (float)node.Top, this.NodeWidth, Math.Max(1, (float)(node.Bottom - node.Top)));
    context.Scene.Element = node.Data;
    context.Scene.Rectangle(box, color, context.Outline(color));
    var height = context.Measure(node.Data.Text).Height;
    var y = box.Y + (box.Height - height) / 2;
    if (labelBefore)
      context.Scene.Text(node.Data.Text, context.Font, context.Ink, new(0, y, before - 4, height), ContentAlignment.MiddleRight);
    else
      context.Scene.Text(node.Data.Text, context.Font, context.Ink, new(box.Right + 4, y, Math.Max(1, after - 4), height), ContentAlignment.MiddleLeft);
    context.Scene.Element = null;
  }

  private static Color ColorOf(DiagramLayoutContext context, Node node) => node.Data.Color ?? (node.Data.Group is { Length: > 0 } ? context.ColorOf(node.Data) : context.Palette(node.Index));
}
