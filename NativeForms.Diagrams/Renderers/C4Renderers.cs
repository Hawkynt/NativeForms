using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws the people and systems of the C4 model. A node of the group <c>Person</c> or the shape <see cref="DiagramNodeShape.Actor"/> is a person.</summary>
public sealed class C4ContextRenderer : DiagramRenderer {
  internal static readonly C4ContextRenderer Default = new();

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.C4Context;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) => C4Chart.Layout(context, C4Chart.Group.Person);

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>Draws the applications and stores a system consists of, with a frame around those of one <see cref="DiagramNode.Group"/>.</summary>
public sealed class C4ContainerRenderer : DiagramRenderer {
  internal static readonly C4ContainerRenderer Default = new();

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.C4Container;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) => C4Chart.Layout(context, C4Chart.Group.System);

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>Draws the components of an application, each with its technology, which is its <see cref="DiagramNode.Group"/>.</summary>
public sealed class C4ComponentRenderer : DiagramRenderer {
  internal static readonly C4ComponentRenderer Default = new();

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.C4Component;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) => C4Chart.Layout(context, C4Chart.Group.Technology);

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>Draws containers on the machines they run on, which are their <see cref="DiagramNode.Group"/>.</summary>
public sealed class C4DeploymentRenderer : DiagramRenderer {
  internal static readonly C4DeploymentRenderer Default = new();

  /// <summary>The direction the machines follow each other in.</summary>
  public LayeredGraphDirection Direction { get; init; } = LayeredGraphDirection.LeftRight;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.C4Deployment;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) => C4Chart.Layout(context, C4Chart.Group.Machine, this.Direction);

  /// <inheritdoc/>
  public override void GetLegendItems(DiagramLayoutContext context, IList<DiagramLegendItem> items) { }
}

/// <summary>What the diagrams of the C4 model share: boxes with name, technology and description, and labelled arrows.</summary>
internal static class C4Chart {
  /// <summary>What the group of a node means.</summary>
  internal enum Group : byte {
    Person,
    System,
    Technology,
    Machine,
  }

  private const float _WidestText = 190, _Least = 120, _Head = 26;

  public static void Layout(DiagramLayoutContext context, Group meaning, LayeredGraphDirection direction = LayeredGraphDirection.TopDown) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var bold = context.Measure("X", context.BoldFont).Height;
    var nodes = context.NodesOf(context.Diagram.Edges);
    var graph = new BoxGraph(context) { FrameHeader = bold + 8 };
    var frames = new Dictionary<string, int>(StringComparer.Ordinal);
    if (meaning is Group.System or Group.Machine)
      foreach (var node in nodes)
        if (node.Group is { Length: > 0 } group && !frames.ContainsKey(group))
          frames.Add(group, graph.AddFrame(null, null, nameWidth: context.Measure(group, context.BoldFont).Width));

    var texts = new Compartments[nodes.Count];
    for (var i = 0; i < texts.Length; ++i) {
      var node = nodes[i];
      var text = texts[i] = new(context);
      foreach (var line in context.Wrap(node.Text, context.BoldFont, _WidestText))
        text.Add(line, context.BoldFont);
      if (meaning == Group.Technology && node.Group is { Length: > 0 } technology)
        text.Add($"[{technology}]", context.SmallFont);
      if (!string.IsNullOrEmpty(node.Description))
        foreach (var line in context.Wrap(node.Description, context.Font, _WidestText))
          text.Add(line);

      var size = text.Size;
      size = new(Math.Max(_Least, size.Width + 4), size.Height + 8);
      if (IsPerson(node))
        size.Height += _Head;
      else if (node.Shape == DiagramNodeShape.Cylinder)
        size.Height += DiagramShapes.TextBox(node.Shape, new(0, 0, 100, 100)).Y;
      graph.Add(node, node.Id, size, node.Position, frame: node.Group is { } name && frames.TryGetValue(name, out var frame) ? frame : -1);
    }

    graph.ConnectEdges();
    graph.Arrange(direction);

    var inside = context.Tint(context.LineColor, 0.08);
    foreach (var index in frames.Values)
      if (graph.Frames[index].Bounds is { IsEmpty: false } box)
        scene.Rectangle(box, inside, context.LineColor, 1.5f, meaning == Group.Machine ? DashStyle.Solid : DashStyle.Dash);

    foreach (ref readonly var link in graph.Links) {
      var edge = (DiagramEdge)link.Element;
      graph.Draw(link, edge.Color ?? context.LineColor, end: DiagramArrow.Filled);
    }

    // The names of the frames stand over the arrows that lead into them.
    foreach (var (name, index) in frames) {
      var box = graph.Frames[index].Bounds;
      if (box.IsEmpty)
        continue;

      var header = new RectangleF(box.X + 6, box.Y + 4, Math.Min(box.Width - 12, context.Measure(name, context.BoldFont).Width + 4), bold);
      scene.Rectangle(header, inside);
      scene.Text(name, context.BoldFont, context.Ink, header);
      context.Occupy(header);
    }

    for (var i = 0; i < texts.Length; ++i) {
      var node = nodes[i];
      var box = graph.Boxes[i].Bounds;
      context.Inks(node.Color, context.Palette(0), out var fill, out var stroke, out var ink);
      scene.Element = node;
      if (IsPerson(node)) {
        scene.Rounded(box, 12, fill, stroke, 1.5f);
        Person(scene, new(box.X + box.Width / 2, box.Y + 7), stroke);
        box = RectangleF.FromLTRB(box.X, box.Y + _Head, box.Right, box.Bottom);
      } else if (node.Shape == DiagramNodeShape.Cylinder) {
        DiagramShapes.Draw(scene, node.Shape, box, fill, stroke);
        box = DiagramShapes.TextBox(node.Shape, box);
      } else
        scene.Rounded(box, 4, fill, stroke, 1.5f);

      texts[i].Write(box, ink);
    }

    scene.Element = null;
    graph.OccupyBoxes();
    graph.LabelLinks();

    bool IsPerson(DiagramNode node) => node.Shape == DiagramNodeShape.Actor || meaning == Group.Person && string.Equals(node.Group, "Person", StringComparison.OrdinalIgnoreCase);
  }

  /// <summary>Draws a head and shoulders below a point.</summary>
  private static void Person(DiagramScene scene, PointF top, Color color) {
    scene.Circle(new(top.X, top.Y + 5), 5, color);
    scene.Arc(new(top.X, top.Y + 21), 10, 9, 180, 180);
    scene.EndPolygon(color);
  }
}
