using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws the devices of a network as symbols. A node with the <see cref="DiagramNode.Shape"/> of a device is that
/// device; without a shape of its own its name decides: one that contains <c>router</c>, <c>switch</c>, <c>firewall</c>,
/// <c>server</c>, <c>PC</c> and the like gets that symbol.
/// </summary>
public sealed class NetworkTopologyRenderer : DiagramRenderer {
  internal static readonly NetworkTopologyRenderer Default = new();

  private const float _WidestName = 120, _Beside = 6, _Apart = 26, _Ring = 112, _Level = 96;

  /// <summary>How the devices stand.</summary>
  public NetworkLayout Arrangement { get; init; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.NetworkTopology;

  private struct Device {
    public DiagramNode Node;
    public DiagramNodeShape Shape;
    public SizeF Size, Name;

    /// <summary>The middle of the symbol.</summary>
    public PointF At;

    public readonly RectangleF Box => new(this.At.X - this.Size.Width / 2, this.At.Y - this.Size.Height / 2, this.Size.Width, this.Size.Height);

    /// <summary>The width the symbol and the name below it take.</summary>
    public readonly float Width => Math.Max(this.Size.Width, this.Name.Width);
  }

  private readonly record struct Cable(DiagramEdge Edge, int From, int To);

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var nodes = context.NodesOf(context.Diagram.Edges);
    if (nodes.Count == 0)
      return;

    var devices = new Device[nodes.Count];
    var index = new Dictionary<DiagramNode, int>(devices.Length);
    var placed = false;
    for (var i = 0; i < devices.Length; ++i) {
      var node = nodes[i];
      var shape = ShapeOf(node);
      var name = context.Measure(node.Text);
      index.Add(node, i);
      devices[i] = new() { Node = node, Shape = shape, Size = DiagramShapes.Around(shape, new(16, 20)), Name = new(Math.Min(name.Width, _WidestName), name.Height) };
      placed |= node.Position != PointF.Empty;
    }

    var cables = new List<Cable>(context.Diagram.Edges.Count);
    foreach (var edge in context.Diagram.Edges)
      if (edge.Source.Length > 0 && edge.Target.Length > 0)
        cables.Add(new(edge, index[context.Node(edge.Source)], index[context.Node(edge.Target)]));

    switch (this.Arrangement) {
      case NetworkLayout.Ring or NetworkLayout.Mesh or NetworkLayout.FullMesh:
        OnCircle(devices);
        break;
      case NetworkLayout.Bus:
        AlongBus(devices);
        break;
      case NetworkLayout.Tree:
        AsTree(devices, cables);
        break;
      case NetworkLayout.Hybrid:
        ByLinks(context, devices, cables);
        break;
      default:
        AsStar(devices, cables);
        break;
    }

    if (placed)
      for (var i = 0; i < devices.Length; ++i) {
        ref var device = ref devices[i];
        if (device.Node.Position == PointF.Empty)
          continue;

        var box = new SizeF(device.Width, device.Size.Height + device.Name.Height + 4);
        var at = context.Place(device.Node.Position, box);
        device.At = new(at.X + box.Width / 2, at.Y + device.Size.Height / 2);
      }

    this.Draw(context, devices, cables);
  }

  private static DiagramNodeShape ShapeOf(DiagramNode node) {
    if (node.Shape != DiagramNodeShape.RoundedRectangle)
      return node.Shape == DiagramNodeShape.Cylinder ? DiagramNodeShape.Database : node.Shape;

    foreach (var (word, shape) in _words)
      if (Contains(node.Text, word))
        return shape;
    return DiagramNodeShape.Circle;
  }

  private static readonly (string Word, DiagramNodeShape Shape)[] _words = [
    ("load balancer", DiagramNodeShape.LoadBalancer), ("firewall", DiagramNodeShape.Firewall), ("router", DiagramNodeShape.Router),
    ("switch", DiagramNodeShape.Switch), ("hub", DiagramNodeShape.Hub), ("database", DiagramNodeShape.Database), ("server", DiagramNodeShape.Server),
    ("workstation", DiagramNodeShape.Workstation), ("computer", DiagramNodeShape.Workstation), ("laptop", DiagramNodeShape.Workstation),
    ("pc", DiagramNodeShape.Workstation), ("cloud", DiagramNodeShape.Cloud), ("internet", DiagramNodeShape.Cloud),
  ];

  /// <summary>Whether a word begins somewhere in a text: a PC is one in "PC 3", not in "UPC".</summary>
  private static bool Contains(string text, string word) {
    for (var at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(word, at + 1, StringComparison.OrdinalIgnoreCase))
      if (word.Length > 3 || (at == 0 || !char.IsLetter(text[at - 1])) && (at + word.Length == text.Length || !char.IsLetter(text[at + word.Length]) || text[at + word.Length] is 's'))
        return true;
    return false;
  }

  #region Places

  private static void OnCircle(Device[] devices) {
    var around = 0f;
    foreach (ref readonly var device in devices.AsSpan())
      around += Math.Max(device.Width, 60) + _Apart;
    var radius = devices.Length == 1 ? 0 : Math.Max(90, around / MathF.Tau);
    for (var i = 0; i < devices.Length; ++i)
      devices[i].At = OnCircle(radius, i / (double)devices.Length);
  }

  /// <summary>A point on a circle about the origin; <paramref name="turn"/> goes from 0 at the top clockwise to 1.</summary>
  private static PointF OnCircle(float radius, double turn) {
    var (sin, cos) = Math.SinCos((turn - 0.25) * Math.Tau);
    return new((float)(radius * cos), (float)(radius * sin));
  }

  private static void AlongBus(Device[] devices) {
    // Neighbours stand on different sides, so only every other one is in the way.
    Span<float> right = [0, 0];
    var x = 0f;
    for (var i = 0; i < devices.Length; ++i) {
      ref var device = ref devices[i];
      var side = i % 2;
      x = Math.Max(x + 44, right[side] + device.Width / 2);
      device.At = new(x, side == 0 ? -34 - device.Name.Height - device.Size.Height / 2 : 40 + device.Size.Height / 2);
      right[side] = x + device.Width / 2 + _Apart;
    }
  }

  /// <summary>What hangs below what: each device below the one it was first reached from.</summary>
  private static (List<int>[] Children, List<int> Order) Reach(Device[] devices, List<Cable> cables, int root) {
    var neighbours = new List<int>[devices.Length];
    var children = new List<int>[devices.Length];
    for (var i = 0; i < devices.Length; ++i)
      (neighbours[i], children[i]) = ([], []);
    foreach (var cable in cables) {
      neighbours[cable.From].Add(cable.To);
      neighbours[cable.To].Add(cable.From);
    }

    var order = new List<int>(devices.Length) { root };
    var seen = new bool[devices.Length];
    seen[root] = true;
    for (int next = 0, rest = 0; order.Count < devices.Length || next < order.Count; ) {
      if (next == order.Count) {
        // What no cable leads to stands around the root as well.
        while (seen[rest])
          ++rest;
        seen[rest] = true;
        children[root].Add(rest);
        order.Add(rest);
      }

      var at = order[next++];
      foreach (var other in neighbours[at])
        if (!seen[other]) {
          seen[other] = true;
          children[at].Add(other);
          order.Add(other);
        }
    }

    return (children, order);
  }

  private static void AsStar(Device[] devices, List<Cable> cables) {
    var links = new int[devices.Length];
    foreach (var cable in cables)
      if (cable.From != cable.To) {
        ++links[cable.From];
        ++links[cable.To];
      }

    var hub = 0;
    for (var i = 1; i < links.Length; ++i)
      if (links[i] > links[hub])
        hub = i;

    var (children, order) = Reach(devices, cables, hub);
    // A device takes a part of the circle for all that hang on it, at least enough for itself.
    var room = new float[devices.Length];
    var depth = new int[devices.Length];
    foreach (var at in order)
      foreach (var child in children[at])
        depth[child] = depth[at] + 1;
    for (var i = order.Count - 1; i >= 0; --i) {
      var at = order[i];
      var inside = 0f;
      foreach (var child in children[at])
        inside += room[child];
      room[at] = Math.Max(inside, (Math.Max(devices[at].Width, 60) + _Apart) / Math.Max(1, depth[at]));
    }

    var whole = SumOf(children[hub]);
    if (whole <= 0)
      return;

    // Rooms are widths on the first ring, so together they are its length; the first device stands at the top.
    var ring = Math.Max(_Ring, whole / MathF.Tau);
    var begins = new double[devices.Length];
    var shares = new double[devices.Length];
    begins[hub] = -room[children[hub][0]] / whole / 2;
    shares[hub] = 1;
    foreach (var at in order) {
      var turn = begins[at];
      var sum = SumOf(children[at]);
      foreach (var child in children[at]) {
        shares[child] = shares[at] * room[child] / sum;
        begins[child] = turn;
        devices[child].At = OnCircle(ring * depth[child], turn + shares[child] / 2);
        turn += shares[child];
      }
    }

    float SumOf(List<int> items) {
      var sum = 0f;
      foreach (var item in items)
        sum += room[item];
      return sum;
    }
  }

  private static void AsTree(Device[] devices, List<Cable> cables) {
    var (children, order) = Reach(devices, cables, 0);
    var room = new float[devices.Length];
    for (var i = order.Count - 1; i >= 0; --i) {
      var at = order[i];
      var inside = 0f;
      foreach (var child in children[at])
        inside += room[child];
      room[at] = Math.Max(inside, SideWidth(devices[at]) + _Apart);
    }

    var lefts = new float[devices.Length];
    foreach (var at in order) {
      var inside = 0f;
      foreach (var child in children[at])
        inside += room[child];
      var left = lefts[at] + (room[at] - inside) / 2;
      foreach (var child in children[at]) {
        lefts[child] = left;
        devices[child].At.Y = devices[at].At.Y + _Level;
        left += room[child];
      }
    }

    // A device stands above the middle of what hangs on it.
    for (var i = order.Count - 1; i >= 0; --i) {
      var at = order[i];
      devices[at].At.X = children[at].Count > 0
        ? (devices[children[at][0]].At.X + devices[children[at][^1]].At.X) / 2
        : lefts[at] + (room[at] - SideWidth(devices[at])) / 2 + devices[at].Size.Width / 2;
    }

    static float SideWidth(in Device device) => device.Size.Width + _Beside + device.Name.Width;
  }

  private static void ByLinks(DiagramLayoutContext context, Device[] devices, List<Cable> cables) {
    var names = new SizeF[devices.Length];
    for (var i = 0; i < names.Length; ++i)
      names[i] = devices[i].Name;
    var links = new List<(int, int, float)>(cables.Count);
    foreach (var cable in cables)
      links.Add((cable.From, cable.To, context.Measure(cable.Edge.Label, context.SmallFont).Width));
    var places = NetworkRenderer.Arrange(names, 24, links);
    for (var i = 0; i < places.Length; ++i)
      devices[i].At = places[i];
  }

  #endregion

  private void Draw(DiagramLayoutContext context, Device[] devices, List<Cable> cables) {
    var scene = context.Scene;
    var arrangement = this.Arrangement;
    if (arrangement == NetworkLayout.FullMesh) {
      var linked = new HashSet<(int, int)>(cables.Count);
      foreach (var cable in cables)
        linked.Add((Math.Min(cable.From, cable.To), Math.Max(cable.From, cable.To)));
      for (var i = 0; i < devices.Length; ++i)
        for (var j = i + 1; j < devices.Length; ++j)
          if (!linked.Contains((i, j)))
            scene.Line(devices[i].At, devices[j].At, context.FaintColor);
    }

    if (arrangement == NetworkLayout.Bus) {
      float left = float.MaxValue, right = float.MinValue;
      foreach (ref readonly var device in devices.AsSpan()) {
        left = Math.Min(left, device.At.X);
        right = Math.Max(right, device.At.X);
        scene.Line(new(device.At.X, 0), device.At, context.LineColor, 1.5f);
      }

      scene.Line(new(left - 30, 0), new(right + 30, 0), context.LineColor, 6);
    }

    var routes = new PointF[cables.Count][];
    var between = new Dictionary<(int, int), int>();
    for (var i = 0; i < routes.Length; ++i) {
      var (edge, from, to) = cables[i];
      var pair = (Math.Min(from, to), Math.Max(from, to));
      var nth = between.GetValueOrDefault(pair);
      between[pair] = nth + 1;
      var route = routes[i] = Route(devices[from], devices[to], from == to, nth, arrangement == NetworkLayout.Bus);
      scene.Element = edge;
      scene.Line(route, edge.Color ?? context.LineColor, context.WidthOf(edge), end: edge.Directed ? DiagramArrow.Filled : DiagramArrow.None);
      context.Cross(route);
    }

    foreach (ref readonly var device in devices.AsSpan()) {
      var node = device.Node;
      var box = device.Box;
      context.Inks(node.Color, context.ColorOf(node), out var fill, out var stroke, out _);
      scene.Element = node;
      DiagramShapes.Draw(scene, device.Shape, box, fill, stroke);
      context.Occupy(box);
      var beside = arrangement == NetworkLayout.Tree && node.Position == PointF.Empty;
      var above = arrangement == NetworkLayout.Bus && device.At.Y < 0;
      var name = beside
        ? new RectangleF(box.Right + _Beside, device.At.Y - device.Name.Height / 2, device.Name.Width, device.Name.Height)
        : new RectangleF(device.At.X - device.Name.Width / 2, above ? box.Y - 3 - device.Name.Height : box.Bottom + 3, device.Name.Width, device.Name.Height);
      context.Name(node.Text, name);
      context.Occupy(name);
    }

    scene.Element = null;
    for (var i = 0; i < routes.Length; ++i)
      context.LabelEdge(cables[i].Edge, cables[i].Edge.Label, routes[i]);
  }

  private static PointF[] Route(in Device from, in Device to, bool loop, int nth, bool overBus) {
    if (loop) {
      var box = from.Box;
      var reach = 16 + 8 * nth;
      return [new(box.Right, from.At.Y + 5), new(box.Right + reach, from.At.Y + 5), new(box.Right + reach, box.Y - reach), new(from.At.X, box.Y - reach), new(from.At.X, box.Y)];
    }

    if (overBus)
      return [Meet(from, new(from.At.X, 0)), new(from.At.X, 0), new(to.At.X, 0), Meet(to, new(to.At.X, 0))];

    // More than one cable between two devices run side by side.
    var aside = (nth + 1) / 2 * 9 * ((nth & 1) == 0 ? -1 : 1);
    var distance = Math.Max(1, DiagramScene.Distance(from.At, to.At));
    var turned = from.At.X > to.At.X || from.At.X == to.At.X && from.At.Y > to.At.Y ? -1 : 1;
    var shift = new SizeF(-(to.At.Y - from.At.Y) / distance * aside * turned, (to.At.X - from.At.X) / distance * aside * turned);
    PointF start = from.At + shift, end = to.At + shift;
    return [DiagramShapes.Border(from.Shape, from.Box, start, end), DiagramShapes.Border(to.Shape, to.Box, end, start)];

    static PointF Meet(in Device device, PointF outside) => DiagramShapes.Border(device.Shape, device.Box, device.At, outside);
  }
}
