using System.Drawing;
using Microsoft.Msagl.Core.Geometry.Curves;
using Microsoft.Msagl.Core.Layout;
using Microsoft.Msagl.Layout.Layered;
using MsaglPoint = Microsoft.Msagl.Core.Geometry.Point;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="LayeredGraphLayout"/> against MSAGL's Sugiyama layout (MIT) as the oracle: on a fixed set of
/// reference graphs both layouts are drawn and their edge crossings counted geometrically, and ours may
/// not exceed the oracle's by more than 10 %.
/// </summary>
[TestFixture]
internal sealed class LayeredGraphLayoutOracleTests {
  private const float _Width = 80, _Height = 40, _Separation = 40;

  /// <summary>The reference graphs: random DAGs of growing size and density, a graph with cycles, a tree with cross links.</summary>
  private static IEnumerable<(string Name, int Nodes, (int From, int To)[] Edges)> ReferenceGraphs() {
    var seed = 100;
    foreach (var (nodes, edges) in new[] { (12, 16), (16, 24), (20, 30), (24, 36), (30, 45), (30, 60), (40, 60), (40, 80), (50, 75), (60, 90) })
      yield return ($"dag{nodes}x{edges}", nodes, LayeredGraphLayoutTests.RandomDag(nodes, edges, seed++));

    var cyclic = LayeredGraphLayoutTests.RandomDag(30, 45, 7).ToList();
    cyclic.AddRange([(20, 2), (25, 5), (29, 0)]);
    yield return ("cyclic30", 30, [.. cyclic]);

    var tree = new List<(int, int)>();
    for (var i = 1; i < 31; ++i)
      tree.Add(((i - 1) / 2, i));

    tree.AddRange([(3, 12), (4, 20), (5, 9), (8, 26), (1, 28)]);
    yield return ("tree31", 31, [.. tree]);
  }

  [Test]
  public void The_crossings_stay_within_ten_percent_of_the_oracle() {
    long ours = 0, oracle = 0;
    var report = new List<string>();
    foreach (var (name, nodes, edges) in ReferenceGraphs()) {
      var a = CountOurs(nodes, edges);
      var b = CountOracle(nodes, edges);
      report.Add($"{name}: ours {a}, oracle {b}");
      ours += a;
      oracle += b;
    }

    TestContext.Out.WriteLine(string.Join(Environment.NewLine, report));
    TestContext.Out.WriteLine($"total: ours {ours}, oracle {oracle}");
    Assert.That(ours, Is.LessThanOrEqualTo(Math.Ceiling(oracle * 1.1)), string.Join("; ", report));
  }

  private static long CountOurs(int nodes, (int From, int To)[] edges) {
    var graph = LayeredGraphLayoutTests.Graph(nodes, edges, new SizeF(_Width, _Height));
    new LayeredGraphLayout { NodeSeparation = _Separation, RankSeparation = _Separation, EdgeSeparation = _Separation / 2 }.Arrange(graph);
    var polylines = new List<(int Source, int Target, List<PointF> Points)>();
    foreach (var edge in graph.Edges) {
      var points = new List<PointF> { Centre(graph.Nodes[edge.Source]) };
      if (edge.Route is { } route)
        points.AddRange(route);

      points.Add(Centre(graph.Nodes[edge.Target]));
      polylines.Add((edge.Source, edge.Target, points));
    }

    return Crossings(polylines);

    static PointF Centre(GraphLayoutNode node) => new(node.Position.X + (node.Size.Width / 2), node.Position.Y + (node.Size.Height / 2));
  }

  private static long CountOracle(int nodes, (int From, int To)[] edges) {
    var graph = new GeometryGraph();
    var msaglNodes = new Node[nodes];
    for (var i = 0; i < nodes; ++i) {
      msaglNodes[i] = new Node(CurveFactory.CreateRectangle(_Width, _Height, new MsaglPoint(0, 0)), i);
      graph.Nodes.Add(msaglNodes[i]);
    }

    var msaglEdges = new List<Edge>();
    foreach (var (from, to) in edges) {
      var edge = new Edge(msaglNodes[from], msaglNodes[to]);
      graph.Edges.Add(edge);
      msaglEdges.Add(edge);
    }

    var settings = new SugiyamaLayoutSettings { NodeSeparation = _Separation, LayerSeparation = _Separation };
    new LayeredLayout(graph, settings).Run();

    var polylines = new List<(int Source, int Target, List<PointF> Points)>();
    for (var i = 0; i < edges.Length; ++i) {
      var curve = msaglEdges[i].Curve;
      var points = new List<PointF>();
      const int samples = 48;
      for (var s = 0; s <= samples; ++s) {
        var p = curve[curve.ParStart + ((curve.ParEnd - curve.ParStart) * s / samples)];
        points.Add(new PointF((float)p.X, (float)p.Y));
      }

      polylines.Add((edges[i].From, edges[i].To, points));
    }

    return Crossings(polylines);
  }

  /// <summary>Counts proper crossings between edges that share no node.</summary>
  private static long Crossings(List<(int Source, int Target, List<PointF> Points)> polylines) {
    long count = 0;
    for (var i = 0; i < polylines.Count; ++i)
      for (var j = i + 1; j < polylines.Count; ++j) {
        var (s1, t1, p1) = polylines[i];
        var (s2, t2, p2) = polylines[j];
        if (s1 == s2 || s1 == t2 || t1 == s2 || t1 == t2)
          continue;

        for (var a = 1; a < p1.Count; ++a)
          for (var b = 1; b < p2.Count; ++b)
            if (SegmentsCross(p1[a - 1], p1[a], p2[b - 1], p2[b]))
              ++count;
      }

    return count;
  }

  private static bool SegmentsCross(PointF a, PointF b, PointF c, PointF d) {
    static double Cross(PointF o, PointF p, PointF q) => ((double)(p.X - o.X) * (q.Y - o.Y)) - ((double)(p.Y - o.Y) * (q.X - o.X));
    var d1 = Cross(c, d, a);
    var d2 = Cross(c, d, b);
    var d3 = Cross(a, b, c);
    var d4 = Cross(a, b, d);

    // Half-open on the second end, so a crossing exactly at a sample point counts once.
    return ((d1 > 0 && d2 <= 0) || (d1 < 0 && d2 >= 0)) && ((d3 > 0 && d4 <= 0) || (d3 < 0 && d4 >= 0));
  }
}
