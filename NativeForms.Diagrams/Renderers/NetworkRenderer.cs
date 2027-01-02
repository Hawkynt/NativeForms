using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws nodes as circles that push each other apart while their edges hold them together. The simulation is converted
/// from d3-force (links, repulsion, collision, a pull to the middle); it starts from d3's spiral and draws no random
/// numbers, so the same data always gives the same picture.
/// </summary>
public sealed class NetworkRenderer : DiagramRenderer {
  internal static readonly NetworkRenderer Default = new();

  private const double _AlphaMin = 0.001;
  private const double _VelocityKept = 0.6;
  private const double _Repulsion = -420;
  private const double _Centering = 0.06;
  private const float _WidestLabel = 150;

  /// <summary>The radius of the smallest node.</summary>
  public float MinNodeSize { get; set; } = 8;

  /// <summary>The radius of the largest node.</summary>
  public float MaxNodeSize { get; set; } = 22;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Network;

  private struct Body {
    public double X, Y, Vx, Vy, Reach;
    public float Radius, LabelWidth, LabelHeight;
    public int Links;
    public bool Fixed;
  }

  private readonly record struct Spring(int Source, int Target, double Length);

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var nodes = context.NodesOf(context.Diagram.Edges);
    if (nodes.Count == 0)
      return;

    var bodies = new Body[nodes.Count];
    var index = new Dictionary<DiagramNode, int>(nodes.Count);
    var radii = NodeSizes.Radii(nodes, this.MinNodeSize, this.MaxNodeSize);
    var anyFixed = false;
    for (var i = 0; i < bodies.Length; ++i) {
      index.Add(nodes[i], i);
      bodies[i] = Start(i, radii[i], context.Measure(nodes[i].Text));
      anyFixed |= nodes[i].Position != PointF.Empty;
    }

    double middleX = 0, middleY = 0;
    if (anyFixed) {
      middleX = context.Viewport.Width / 2;
      middleY = context.Viewport.Height / 2;
      for (var i = 0; i < bodies.Length; ++i) {
        ref var body = ref bodies[i];
        body.X += middleX;
        body.Y += middleY;
        if (nodes[i].Position == PointF.Empty)
          continue;

        var box = new SizeF(Math.Max(2 * body.Radius, body.LabelWidth), 2 * body.Radius + body.LabelHeight + 2);
        var at = context.Place(nodes[i].Position, box);
        body.X = at.X + box.Width / 2;
        body.Y = at.Y + body.Radius;
        body.Fixed = true;
      }
    }

    var springs = new List<Spring>();
    var edges = new List<(DiagramEdge Edge, int Source, int Target)>();
    foreach (var edge in context.Diagram.Edges) {
      if (edge.Source.Length == 0 || edge.Target.Length == 0)
        continue;

      var source = index[context.Node(edge.Source)];
      var target = index[context.Node(edge.Target)];
      edges.Add((edge, source, target));
      if (source == target)
        continue;

      ++bodies[source].Links;
      ++bodies[target].Links;
      var label = string.IsNullOrEmpty(edge.Label) ? 0 : context.Measure(edge.Label, context.SmallFont).Width;
      springs.Add(new(source, target, bodies[source].Radius + bodies[target].Radius + 55 + label));
    }

    Simulate(bodies, springs, middleX, middleY);
    Separate(bodies);
    this.Draw(context, nodes, bodies, edges);
  }

  /// <summary>Places boxes of a size, with their names below, by the links between them; the result is the middle of each box.</summary>
  internal static PointF[] Arrange(ReadOnlySpan<SizeF> names, float radius, List<(int Source, int Target, float LabelWidth)> links) {
    var bodies = new Body[names.Length];
    for (var i = 0; i < bodies.Length; ++i)
      bodies[i] = Start(i, radius, names[i]);

    var springs = new List<Spring>(links.Count);
    foreach (var (source, target, width) in links) {
      if (source == target)
        continue;

      ++bodies[source].Links;
      ++bodies[target].Links;
      springs.Add(new(source, target, 2 * radius + 55 + width));
    }

    Simulate(bodies, springs, 0, 0);
    Separate(bodies);
    var places = new PointF[bodies.Length];
    for (var i = 0; i < places.Length; ++i)
      places[i] = new((float)bodies[i].X, (float)bodies[i].Y);
    return places;
  }

  /// <summary>A body at its place on d3's spiral.</summary>
  private static Body Start(int index, float radius, SizeF label) {
    var way = 10 * Math.Sqrt(0.5 + index);
    var (sin, cos) = Math.SinCos(index * Math.PI * (3 - Math.Sqrt(5)));
    return new() { Radius = radius, LabelWidth = Math.Min(_WidestLabel, label.Width), LabelHeight = label.Height, Reach = radius + 14, X = way * cos, Y = way * sin };
  }

  private static void Simulate(Body[] bodies, List<Spring> springs, double middleX, double middleY) {
    // Every step compares all pairs, so large graphs take fewer, larger steps.
    var steps = (int)Math.Clamp(60_000_000L / ((long)bodies.Length * bodies.Length + 1), 30, 300);
    var decay = 1 - Math.Pow(_AlphaMin, 1d / steps);
    var alpha = 1d;
    for (var step = 0; step < steps; ++step) {
      alpha -= alpha * decay;
      foreach (var spring in springs) {
        ref var a = ref bodies[spring.Source];
        ref var b = ref bodies[spring.Target];
        double x = Nudge(b.X + b.Vx - a.X - a.Vx, spring.Target), y = Nudge(b.Y + b.Vy - a.Y - a.Vy, spring.Source);
        var length = Math.Sqrt(x * x + y * y);
        length = (length - spring.Length) / length * alpha / Math.Min(a.Links, b.Links);
        x *= length;
        y *= length;
        var part = a.Links / (double)(a.Links + b.Links);
        b.Vx -= x * part;
        b.Vy -= y * part;
        a.Vx += x * (1 - part);
        a.Vy += y * (1 - part);
      }

      for (var i = 0; i < bodies.Length; ++i) {
        ref var a = ref bodies[i];
        a.Vx += (middleX - a.X) * _Centering * alpha;
        a.Vy += (middleY - a.Y) * _Centering * alpha;
        for (var j = i + 1; j < bodies.Length; ++j) {
          ref var b = ref bodies[j];
          double x = Nudge(b.X - a.X, j), y = Nudge(b.Y - a.Y, i);
          var square = Math.Max(1, x * x + y * y);
          var push = _Repulsion * alpha / square;
          a.Vx += x * push;
          a.Vy += y * push;
          b.Vx -= x * push;
          b.Vy -= y * push;

          var reach = a.Reach + b.Reach;
          if (square >= reach * reach)
            continue;

          var distance = Math.Sqrt(square);
          var apart = (reach - distance) / distance;
          var share = b.Reach * b.Reach / (a.Reach * a.Reach + b.Reach * b.Reach);
          a.Vx -= x * apart * share;
          a.Vy -= y * apart * share;
          b.Vx += x * apart * (1 - share);
          b.Vy += y * apart * (1 - share);
        }
      }

      for (var i = 0; i < bodies.Length; ++i) {
        ref var body = ref bodies[i];
        if (body.Fixed) {
          body.Vx = body.Vy = 0;
          continue;
        }

        body.X += body.Vx *= _VelocityKept;
        body.Y += body.Vy *= _VelocityKept;
      }
    }
  }

  // Two nodes at one place have no direction to part in; d3 rolls dice, this takes a fixed one.
  private static double Nudge(double difference, int index) => difference != 0 ? difference : ((index & 1) == 0 ? 1e-6 : -1e-6) * (index + 1);

  /// <summary>Moves circles with their names off each other.</summary>
  private static void Separate(Body[] bodies) {
    var rounds = (int)Math.Clamp(20_000_000L / ((long)bodies.Length * bodies.Length + 1), 10, 100);
    for (var round = 0; round < rounds; ++round) {
      var moved = false;
      for (var i = 0; i < bodies.Length; ++i)
        for (var j = i + 1; j < bodies.Length; ++j) {
          ref var a = ref bodies[i];
          ref var b = ref bodies[j];
          if (a.Fixed && b.Fixed)
            continue;

          var boxA = Cover(a);
          var boxB = Cover(b);
          double x = Math.Min(boxA.Right, boxB.Right) - Math.Max(boxA.Left, boxB.Left) + 6;
          double y = Math.Min(boxA.Bottom, boxB.Bottom) - Math.Max(boxA.Top, boxB.Top) + 4;
          if (x <= 0 || y <= 0)
            continue;

          moved = true;
          var shareA = a.Fixed ? 0 : b.Fixed ? 1 : 0.5;
          if (x < y) {
            var way = a.X <= b.X ? 1 : -1;
            a.X -= way * x * shareA;
            b.X += way * x * (1 - shareA);
          } else {
            var way = a.Y <= b.Y ? 1 : -1;
            a.Y -= way * y * shareA;
            b.Y += way * y * (1 - shareA);
          }
        }

      if (!moved)
        return;
    }
  }

  private static RectangleF Cover(in Body body) {
    var half = Math.Max(body.Radius, body.LabelWidth / 2);
    return new((float)body.X - half, (float)body.Y - body.Radius, 2 * half, 2 * body.Radius + 2 + body.LabelHeight);
  }

  private void Draw(DiagramLayoutContext context, List<DiagramNode> nodes, Body[] bodies, List<(DiagramEdge Edge, int Source, int Target)> edges) {
    var scene = context.Scene;
    var between = new Dictionary<(int, int), int>();
    var labels = new List<(DiagramEdge Edge, PointF[] Route)>();
    foreach (var (edge, source, target) in edges) {
      var pair = source < target ? (source, target) : (target, source);
      var nth = between.GetValueOrDefault(pair);
      between[pair] = nth + 1;
      var route = Route(bodies[source], bodies[target], source == target, nth, source < target);
      scene.Element = edge;
      scene.Line(route, edge.Color ?? context.LineColor, context.WidthOf(edge), end: edge.Directed ? DiagramArrow.Filled : DiagramArrow.None);
      context.Cross(route);
      if (!string.IsNullOrEmpty(edge.Label))
        labels.Add((edge, route));
    }

    for (var i = 0; i < bodies.Length; ++i) {
      ref readonly var body = ref bodies[i];
      var color = context.ColorOf(nodes[i]);
      var center = new PointF((float)body.X, (float)body.Y);
      scene.Element = nodes[i];
      scene.Circle(center, body.Radius, color, context.Outline(color), 1.5f);
      context.Name(nodes[i].Text, NameBox(body));
      context.Occupy(Cover(body));
    }

    foreach (var (edge, route) in labels)
      context.LabelEdge(edge, edge.Label, route);
    scene.Element = null;
  }

  /// <summary>The way between two circles: straight for the first edge of a pair, bent to alternating sides for the others, a loop at one node.</summary>
  private static PointF[] Route(in Body source, in Body target, bool loop, int nth, bool forward) {
    PointF from = new((float)source.X, (float)source.Y), to = new((float)target.X, (float)target.Y);
    if (loop) {
      var radius = source.Radius;
      var points = new PointF[17];
      for (var i = 0; i < points.Length; ++i)
        points[i] = DiagramScene.Bezier(
            new(from.X - radius * 0.6f, from.Y - radius * 0.8f), new(from.X - radius * 2, from.Y - radius * 3 - 10 * nth),
            new(from.X + radius * 2, from.Y - radius * 3 - 10 * nth), new(from.X + radius * 0.6f, from.Y - radius * 0.8f), i / 16f);
      return points;
    }

    if (nth == 0)
      return [Meet(source, to), Meet(target, from)];

    var distance = Math.Max(1, DiagramScene.Distance(from, to));
    var bow = ((nth + 1) / 2 * 28) * ((nth & 1) == 0 ? -1 : 1) * (forward ? 1 : -1) / distance;
    var side = new PointF((from.X + to.X) / 2 - (to.Y - from.Y) * bow, (from.Y + to.Y) / 2 + (to.X - from.X) * bow);
    var start = Meet(source, side);
    var end = Meet(target, side);
    var bent = new PointF[17];
    for (var i = 0; i < bent.Length; ++i)
      bent[i] = DiagramScene.Bezier(start, side, side, end, i / 16f);
    return bent;
  }

  /// <summary>Where a line from outside ends: at the circle, or at the name below it when it comes from there.</summary>
  private static PointF Meet(in Body body, PointF outside) {
    var center = new PointF((float)body.X, (float)body.Y);
    var circle = DiagramShapes.Border(DiagramNodeShape.Circle, Box(body), center, outside);
    var name = NameBox(body);
    var met = name.Contains(outside) ? center : DiagramShapes.Border(DiagramNodeShape.Rectangle, name, center, outside);
    return met != center && DiagramScene.Distance(met, outside) < DiagramScene.Distance(circle, outside) ? met : circle;
  }

  private static RectangleF NameBox(in Body body) => new((float)body.X - body.LabelWidth / 2, (float)body.Y + body.Radius + 2, body.LabelWidth, body.LabelHeight);

  private static RectangleF Box(in Body body) => new((float)body.X - body.Radius, (float)body.Y - body.Radius, 2 * body.Radius, 2 * body.Radius);
}
