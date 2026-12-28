using System.Linq;
using Hawkynt.NativeForms.Diagrams;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests.Diagrams;

/// <summary>Data for every <see cref="DiagramType"/>, and a diagram on a headless form.</summary>
internal static class DiagramSamples {
  public static HeadlessCanvasPeer Realize(DiagramControl diagram, out HeadlessBackend backend) {
    backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 900, 700) };
    form.Controls.Add(diagram);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  /// <summary>A diagram with data for its type and nothing around the plot.</summary>
  public static DiagramControl Bare(DiagramType type, int width = 600, int height = 400) => new() {
    Bounds = new(0, 0, width, height),
    DiagramType = type,
    ShowLegend = false,
  };

  /// <summary>Adds data that every type finds its part in.</summary>
  public static void Fill(DiagramControl diagram) {
    diagram.Nodes.AddRange(
      new DiagramNode("start", "Start") { Shape = DiagramNodeShape.Ellipse, Group = "Control" },
      new DiagramNode("read", "Read the order", 3) { Shape = DiagramNodeShape.Parallelogram, Group = "Input" },
      new DiagramNode("ok", "Complete?", 2) { Shape = DiagramNodeShape.Diamond, Group = "Control" },
      new DiagramNode("store", "Orders") { Shape = DiagramNodeShape.Cylinder },
      new DiagramNode("end", "End") { Shape = DiagramNodeShape.Ellipse });
    diagram.Edges.AddRange(
      new DiagramEdge("start", "read", 1, directed: true),
      new DiagramEdge("read", "ok", 4, directed: true),
      new DiagramEdge("ok", "store", 2, directed: true) { Label = "yes" },
      new DiagramEdge("ok", "read", 1, directed: true) { Label = "no" },
      new DiagramEdge("store", "end", 1, directed: true));
    diagram.SankeyLinks.AddRange(
      new DiagramSankeyLink("Coal", "Power", 30),
      new DiagramSankeyLink("Gas", "Power", 20),
      new DiagramSankeyLink("Gas", "Heat", 25),
      new DiagramSankeyLink("Power", "Homes", 28),
      new DiagramSankeyLink("Power", "Industry", 22),
      new DiagramSankeyLink("Heat", "Homes", 25));
    diagram.HierarchyNodes.AddRange(
      new DiagramHierarchyNode("root", "Company"),
      new DiagramHierarchyNode("dev", "Development", "root"),
      new DiagramHierarchyNode("sales", "Sales", "root"),
      new DiagramHierarchyNode("ui", "User interface", "dev"),
      new DiagramHierarchyNode("core", "Core", "dev"),
      new DiagramHierarchyNode("eu", "Europe", "sales"));
  }
}
