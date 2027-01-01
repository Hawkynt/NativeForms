using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws machines and runtimes as boxes in space, inside each other where they say so, with the artifacts on them.</summary>
public sealed class DeploymentDiagramRenderer : DiagramRenderer {
  internal static readonly DeploymentDiagramRenderer Default = new();

  private const float _Depth = 9;

  /// <summary>The least width of a node with nothing in it; a longer text makes it wider.</summary>
  public float NodeWidth { get; set; }

  /// <summary>The least height of a node with nothing in it; more text makes it higher.</summary>
  public float NodeHeight { get; set; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.DeploymentDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var nodes = context.Diagram.DeploymentNodes;
    var parents = Parents(nodes, static node => node.Id, static node => node.ParentId);
    var order = Nesting.Order(parents);
    var isFrame = new bool[nodes.Count];
    for (var i = 0; i < isFrame.Length; ++i) {
      isFrame[i] |= nodes[i].ArtifactIds.Count > 0;
      if (parents[i] >= 0)
        isFrame[parents[i]] = true;
    }

    float small = context.Measure("X", context.SmallFont).Height, bold = context.Measure("X", context.BoldFont).Height;
    var graph = new BoxGraph(context) { FrameHeader = _Depth + small + bold + 2 };
    var frames = new int[nodes.Count];
    var texts = new List<Compartments>();
    foreach (var i in order) {
      var node = nodes[i];
      var frame = parents[i] < 0 ? -1 : frames[parents[i]];
      if (isFrame[i]) {
        frames[i] = graph.AddFrame(node, node.Id, frame, nameWidth: Math.Max(context.Measure(node.Text, context.BoldFont).Width, context.Measure(node.Stereotype, context.SmallFont).Width + 16));
        continue;
      }

      var text = new Compartments(context);
      text.AddHead(node.Stereotype, node.Text);
      texts.Add(text);
      graph.Add(node, node.Id, DiagramShapes.AtLeast(DiagramNodeShape.Rectangle, text.Size + new SizeF(_Depth + 8, _Depth + 8), this.NodeWidth, this.NodeHeight), node.Position, frame: frame);
    }

    foreach (var i in order)
      foreach (var artifact in nodes[i].ArtifactIds) {
        DiagramComponent? component = null;
        foreach (var one in context.Diagram.Components)
          if (one.Id == artifact) {
            component = one;
            break;
          }

        var text = new Compartments(context);
        text.AddHead(component is null ? "artifact" : component.Stereotype ?? "artifact", component?.Text ?? artifact, context.Font);
        texts.Add(text);
        graph.Add((DiagramElement?)component ?? nodes[i], artifact, text.Size, frame: frames[i], shape: DiagramNodeShape.Document);
      }

    graph.ConnectEdges();
    graph.Arrange();

    foreach (ref readonly var frame in graph.Frames) {
      if (frame.Bounds.IsEmpty || frame.Element is not DiagramDeploymentNode node)
        continue;

      var (front, ink) = Cuboid(node, frame.Bounds, 0.06);
      var y = front.Y + 4;
      if (!string.IsNullOrEmpty(node.Stereotype)) {
        scene.Text(Compartments.Guillemets(node.Stereotype), context.SmallFont, ink, new(front.X + 4, y, front.Width - 8, small));
        y += small;
      }

      scene.Text(node.Text, context.BoldFont, ink, new(front.X + 4, y, front.Width - 8, bold));
      context.Occupy(RectangleF.FromLTRB(front.X, front.Y, front.Right, y + bold));
    }

    foreach (ref readonly var link in graph.Links) {
      var edge = (DiagramEdge)link.Element;
      graph.Draw(link, edge.Color ?? context.LineColor, end: edge.Directed ? DiagramArrow.Open : DiagramArrow.None);
    }

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      ref readonly var box = ref graph.Boxes[i];
      if (i >= texts.Count) {
        graph.DrawImplied(box, (DiagramNode)box.Element);
        continue;
      }

      if (box.Shape != DiagramNodeShape.Document && box.Element is DiagramDeploymentNode node) {
        var (front, _) = Cuboid(node, box.Bounds, 0.18);
        texts[i].Write(front, node.Color is { } own ? DiagramLayoutContext.ContrastOn(own) : context.Ink);
        continue;
      }

      context.Inks((box.Element as DiagramComponent)?.Color, context.LineColor, out var fill, out var stroke, out var ink);
      scene.Element = box.Element;
      scene.Rectangle(box.Bounds, fill, stroke, 1.5f);
      texts[i].Write(box.Bounds, ink);
    }

    scene.Element = null;
    graph.OccupyBoxes();
    graph.LabelLinks();

    (RectangleF Front, Color Ink) Cuboid(DiagramDeploymentNode node, RectangleF box, double tint) {
      context.Inks(node.Color, context.Palette(0), out var fill, out var stroke, out var ink);
      if (node.Color is null)
        fill = context.Tint(context.Palette(0), tint);
      var front = new RectangleF(box.X, box.Y + _Depth, box.Width - _Depth, box.Height - _Depth);
      scene.Element = node;
      var side = DiagramLayoutContext.Blend(fill, stroke, 0.25);
      scene.Polygon([front.Location, new(box.X + _Depth, box.Y), new(box.Right, box.Y), new(front.Right, front.Y)], side, stroke);
      scene.Polygon([new(front.Right, front.Y), new(box.Right, box.Y), new(box.Right, box.Bottom - _Depth), new(front.Right, front.Bottom)], side, stroke);
      scene.Rectangle(front, fill, stroke, 1.5f);
      return (front, ink);
    }
  }

  /// <summary>The index of what each element stands in, or -1.</summary>
  internal static int[] Parents<T>(DiagramCollection<T> elements, Func<T, string> idOf, Func<T, string?> parentOf) where T : notnull {
    var index = new Dictionary<string, int>(StringComparer.Ordinal);
    for (var i = 0; i < elements.Count; ++i)
      index.TryAdd(idOf(elements[i]), i);

    var parents = new int[elements.Count];
    for (var i = 0; i < parents.Length; ++i)
      parents[i] = parentOf(elements[i]) is { Length: > 0 } parent && index.TryGetValue(parent, out var at) ? at : -1;
    return parents;
  }
}

/// <summary>Draws packages as folders, inside each other where they say so, and what depends on what.</summary>
public sealed class PackageDiagramRenderer : DiagramRenderer {
  internal static readonly PackageDiagramRenderer Default = new();

  /// <summary>The least width of a package with no other in it; a longer text makes it wider.</summary>
  public float NodeWidth { get; set; } = 110;

  /// <summary>The least height of such a package below its tab; more text makes it higher.</summary>
  public float NodeHeight { get; set; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.PackageDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var packages = context.Diagram.Packages;
    var parents = DeploymentDiagramRenderer.Parents(packages, static package => package.Id, static package => package.ParentId);
    var contents = new List<string>[packages.Count];
    for (var i = 0; i < contents.Length; ++i) {
      contents[i] = [];
      foreach (var name in packages[i].ContainedElements) {
        var inner = IndexOf(name);
        if (inner < 0)
          contents[i].Add(name);
        else if (parents[inner] < 0)
          parents[inner] = i;
      }
    }

    var order = Nesting.Order(parents);
    var isFrame = new bool[packages.Count];
    foreach (var parent in parents)
      if (parent >= 0)
        isFrame[parent] = true;

    var bold = context.Measure("X", context.BoldFont).Height;
    var small = context.Measure("X", context.SmallFont).Height;
    var tab = DiagramShapes.TextBox(DiagramNodeShape.Package, new(0, 0, 100, 100)).Y;
    var graph = new BoxGraph(context) { FrameHeader = tab + small + bold };
    var frames = new int[packages.Count];
    var texts = new List<Compartments>();
    foreach (var i in order) {
      var package = packages[i];
      var frame = parents[i] < 0 ? -1 : frames[parents[i]];
      if (isFrame[i]) {
        frames[i] = graph.AddFrame(package, package.Id, frame, DiagramNodeShape.Package, context.Measure(package.Text, context.BoldFont).Width);
        foreach (var name in contents[i]) {
          var inner = new Compartments(context);
          inner.Add(name);
          texts.Add(inner);
          graph.Add(package, null, inner.Size, frame: frames[i]);
        }

        continue;
      }

      var text = new Compartments(context);
      text.AddHead(package.Stereotype, package.Text);
      foreach (var name in contents[i])
        text.Add(name, context.SmallFont);
      texts.Add(text);
      var size = DiagramShapes.AtLeast(DiagramNodeShape.Package, text.Size + new SizeF(8, 8), this.NodeWidth, this.NodeHeight);
      graph.Add(package, package.Id, new(size.Width, size.Height + tab), package.Position, DiagramNodeShape.Package, frame);
    }

    graph.ConnectEdges();
    graph.Arrange();
    foreach (ref readonly var frame in graph.Frames) {
      if (frame.Bounds.IsEmpty || frame.Element is not DiagramPackage package)
        continue;

      var inks = Folder(package, frame.Bounds, 0.07);
      var y = frame.Bounds.Y + tab + 4;
      if (!string.IsNullOrEmpty(package.Stereotype)) {
        scene.Text(Compartments.Guillemets(package.Stereotype), context.SmallFont, inks, new(frame.Bounds.X + 4, y, frame.Bounds.Width - 8, small));
        y += small;
      }

      scene.Text(package.Text, context.BoldFont, inks, new(frame.Bounds.X + 4, y, frame.Bounds.Width - 8, bold));
      context.Occupy(RectangleF.FromLTRB(frame.Bounds.X, frame.Bounds.Y, frame.Bounds.Right, y + bold));
    }

    foreach (ref readonly var link in graph.Links)
      graph.Draw(link, ((DiagramEdge)link.Element).Color ?? context.LineColor, dashed: true, end: DiagramArrow.Open);

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      ref readonly var box = ref graph.Boxes[i];
      if (box.Element is not DiagramPackage package) {
        graph.DrawImplied(box, (DiagramNode)box.Element);
        continue;
      }

      if (box.Shape == DiagramNodeShape.Package) {
        var ink = Folder(package, box.Bounds, 0.18);
        texts[i].Write(DiagramShapes.TextBox(box.Shape, box.Bounds), ink);
        continue;
      }

      scene.Element = package;
      scene.Rectangle(box.Bounds, context.Background, context.FaintColor);
      texts[i].Write(box.Bounds, context.Ink);
    }

    scene.Element = null;
    graph.OccupyBoxes();
    graph.LabelLinks();

    int IndexOf(string id) {
      for (var i = 0; i < packages.Count; ++i)
        if (packages[i].Id == id)
          return i;
      return -1;
    }

    Color Folder(DiagramPackage package, RectangleF box, double tint) {
      context.Inks(package.Color, context.Palette(0), out var fill, out var stroke, out var ink);
      if (package.Color is null)
        fill = context.Tint(context.Palette(0), tint);
      scene.Element = package;
      DiagramShapes.Draw(scene, DiagramNodeShape.Package, box, fill, stroke);
      return ink;
    }
  }
}
