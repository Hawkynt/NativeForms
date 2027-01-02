using System.Drawing;

namespace Hawkynt.NativeForms.Demo;

internal sealed partial class Autopilot {
  /// <summary>The Diagram page: wire two ports by a real drag, move a node, and zoom with the wheel.</summary>
  private void DriveDiagram() {
    Section("Diagram");
    this.SelectTab("Diagram");
    this.Settle(80);
    var graph = _form.Part<GraphView>("diagram.graph");

    this.Check("GraphView: dragging from an output to a compatible input adds an edge", () => {
      var (from, to, before) = this.Read(() => {
        var blur = graph.Nodes.Find("blur")!;
        var decode = graph.Nodes.Find("decode")!;
        var output = decode.Ports.Find("image")!;
        var input = blur.Ports.Find("image")!;
        return (ClientPoint(graph, decode.GetPortLocation(output)), ClientPoint(graph, blur.GetPortLocation(input)), graph.Edges.Count);
      });

      this.Drag(graph, from, to);

      var after = this.Read(() => graph.Edges.Count);
      this.Expect("edge count", after, before + 1);
      this.ExpectTrue("the new edge joins decode.image to blur.image", this.Read(() => {
        var edge = graph.Edges[^1];
        return edge.Source.Id == "decode" && edge.Target.Id == "blur";
      }));
    });

    this.Check("GraphView: an incompatible drop is refused", () => {
      var (from, to, before) = this.Read(() => {
        var read = graph.Nodes.Find("read")!;
        var log = graph.Nodes.Find("log")!;
        return (ClientPoint(graph, read.GetPortLocation(read.Ports.Find("bytes")!)), ClientPoint(graph, log.GetPortLocation(log.Ports.Find("metadata")!)), graph.Edges.Count);
      });

      this.Drag(graph, from, to);

      this.Expect("edge count", this.Read(() => graph.Edges.Count), before);
    });

    this.Check("GraphView: dragging a node moves it", () => {
      var (grip, before) = this.Read(() => {
        var preview = graph.Nodes.Find("preview")!;
        return (ClientPoint(graph, new PointF(preview.Position.X + 60, preview.Position.Y + 12)), preview.Position);
      });

      this.Drag(graph, grip, new Point(grip.X + 40, grip.Y + 60));

      var after = this.Read(() => graph.Nodes.Find("preview")!.Position);
      this.ExpectChanged("the node position", before, after);
    });

    this.Check("GraphView: the wheel zooms", () => {
      var before = this.Read(() => graph.Zoom);
      this.Wheel(graph, 300, 300, 2);
      this.ExpectChanged("the zoom", before, this.Read(() => graph.Zoom));
      this.Do(graph.FitToContent);
    });

    static Point ClientPoint(GraphView view, PointF graph) {
      var p = view.GraphToClient(graph);
      return new Point((int)Math.Round(p.X), (int)Math.Round(p.Y));
    }
  }
}
