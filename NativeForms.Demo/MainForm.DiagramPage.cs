using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Demo;

internal sealed partial class MainForm {
  /// <summary>
  /// The Diagram page (#186): a <see cref="GraphView"/> holding a small image pipeline. Typed ports only
  /// connect to ports of the same type, a group collapses, the minimap shows the whole graph, and the
  /// button traces the path from the file to the preview.
  /// </summary>
  private TabPage BuildDiagramPage() {
    var page = new TabPage("Diagram") { ImageIndex = _IconPurple };
    var hint = new Label {
      Bounds = new(16, 12, 760, 18),
      Text = "Drag from a port to a port of the same type to connect · wheel zooms · drag empty space pans · Delete removes",
    };
    var trace = new Button { Text = "Trace path", Bounds = new(800, 8, 110, 26) };
    var fit = new Button { Text = "Fit", Bounds = new(916, 8, 70, 26) };
    var graph = new GraphView {
      Bounds = new(16, 40, 970, 500),
      Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
      ShowMinimap = true,
    };

    var read = graph.Nodes.Add("read", "Read file", new PointF(20, 40));
    read.ToolTipText = "Reads the bytes of a file";
    var readBytes = read.Ports.AddOutput("bytes", "byte[]");
    read.BodyText = "photo.png";

    var decode = graph.Nodes.Add("decode", "Decode", new PointF(250, 40));
    decode.Accent = Color.SeaGreen;
    var decodeIn = decode.Ports.AddInput("data", "byte[]");
    var decodeOut = decode.Ports.AddOutput("image", "Image");
    decode.Ports.AddOutput("metadata", "Exif");

    var resize = graph.Nodes.Add("resize", "Resize", new PointF(500, 20));
    resize.Accent = Color.DarkOrange;
    var resizeIn = resize.Ports.AddInput("image", "Image");
    resize.Ports.AddInput("width", "int");
    var resizeOut = resize.Ports.AddOutput("image", "Image");

    var blur = graph.Nodes.Add("blur", "Blur", new PointF(500, 170));
    blur.Accent = Color.DarkOrange;
    blur.Ports.AddInput("image", "Image");
    blur.Ports.AddOutput("image", "Image");

    var preview = graph.Nodes.Add("preview", "Preview", new PointF(750, 60));
    preview.Accent = Color.MediumPurple;
    var previewIn = preview.Ports.AddInput("image", "Image");

    var log = graph.Nodes.Add("log", "Log", new PointF(250, 260));
    log.Accent = Color.SlateGray;
    log.Ports.AddInput("metadata", "Exif");

    var filters = graph.Groups.Add("filters", "Filters");
    resize.Group = filters;
    blur.Group = filters;

    var e1 = graph.Edges.Add(readBytes, decodeIn);
    var e2 = graph.Edges.Add(decodeOut, resizeIn);
    var e3 = graph.Edges.Add(resizeOut, previewIn);
    e1.Label = "stream";
    var note = graph.Edges.Add(read, log);
    note.LineStyle = DashStyle.Dash;
    note.Label = "on error";

    graph.EdgeCreated += (_, e) => this.SetStatus($"GraphView: connected {e.Edge.Source.Title}.{e.Edge.SourcePort?.Name} → {e.Edge.Target.Title}.{e.Edge.TargetPort?.Name}.");
    graph.NodeActivated += (_, e) => this.SetStatus($"GraphView: activated {e.Node.Title}.");
    graph.SelectionChanged += (_, _) => this.SetStatus($"GraphView: {graph.SelectedNodes.Count} node(s), {graph.SelectedEdges.Count} edge(s) selected.");
    trace.Click += (_, _) => {
      if (graph.IsHighlightActive)
        graph.ClearHighlight();
      else
        graph.HighlightPath([read, decode, resize, preview], [e1, e2, e3]);
    };
    fit.Click += (_, _) => graph.FitToContent();

    page.Controls.AddRange(hint, trace, fit, graph);
    this.Publish("diagram.graph", graph);
    return page;
  }
}
