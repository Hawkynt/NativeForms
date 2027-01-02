using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws actors, the use cases they take part in and the frames of the systems. People stand on the left, other
/// systems on the right. An edge labelled <c>include</c> or <c>extend</c> is a dashed arrow.
/// </summary>
public sealed class UseCaseDiagramRenderer : DiagramRenderer {
  internal static readonly UseCaseDiagramRenderer Default = new();

  private const float _WidestText = 130;

  /// <summary>The least width of a use case; a longer text makes it wider.</summary>
  public float NodeWidth { get; set; }

  /// <summary>The least height of a use case; more text makes it higher.</summary>
  public float NodeHeight { get; set; }

  /// <summary>The height of the figure of a person.</summary>
  public float ActorHeight { get; set; } = DiagramShapes.FigureHeight;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.UseCaseDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var header = context.Measure("X", context.BoldFont).Height + 6;
    var graph = new BoxGraph(context) { Slanted = true, NodeGap = 22, RankGap = 40, FrameHeader = header };
    var names = new List<string>();
    var texts = new List<(List<string> Name, List<string> Points)>();
    var sides = new Dictionary<string, bool>(StringComparer.Ordinal);
    foreach (var actor in context.Diagram.Actors) {
      var name = context.Wrap(actor.Text, context.Font, _WidestText);
      var shape = actor.IsSystem ? DiagramNodeShape.Rectangle : DiagramNodeShape.Actor;
      texts.Add((name, []));
      sides.TryAdd(actor.Id, actor.IsSystem);
      if (actor.IsSystem)
        name.Insert(0, "«system»");
      graph.Add(actor, actor.Id, DiagramShapes.Around(shape, context.Measure(name, context.Font), this.ActorHeight), actor.Position, shape);
    }

    foreach (var useCase in context.Diagram.UseCases) {
      var frame = -1;
      if (useCase.SystemBoundary is { Length: > 0 } boundary) {
        frame = names.IndexOf(boundary);
        if (frame < 0) {
          names.Add(boundary);
          frame = graph.AddFrame(null, null, nameWidth: context.Measure(boundary, context.BoldFont).Width);
        }
      }

      var name = context.Wrap(useCase.Text, context.Font, _WidestText);
      List<string> points = [];
      if (useCase.ExtensionPoints.Count > 0)
        points.Add("extension points");
      points.AddRange(useCase.ExtensionPoints);
      texts.Add((name, points));
      SizeF size = context.Measure(name, context.Font), more = context.Measure(points, context.SmallFont);
      graph.Add(useCase, useCase.Id, DiagramShapes.AtLeast(DiagramNodeShape.UseCase, DiagramShapes.Around(DiagramNodeShape.UseCase, new(Math.Max(size.Width, more.Width), size.Height + more.Height)), this.NodeWidth, this.NodeHeight), useCase.Position, DiagramNodeShape.UseCase, frame);
    }

    foreach (var edge in context.Diagram.Edges) {
      var fromSystem = sides.TryGetValue(edge.Source, out var source) && source;
      var toPerson = sides.TryGetValue(edge.Target, out var target) && !target && !sides.ContainsKey(edge.Source);
      graph.Connect(edge, edge.Source, edge.Target, IsDependency(edge) ? Compartments.Guillemets(edge.Label!) : edge.Label, backwards: fromSystem || toPerson);
    }

    KeepOutside(graph);
    graph.Arrange(LayeredGraphDirection.LeftRight);
    for (var i = 0; i < graph.Frames.Length; ++i) {
      var box = graph.Frames[i].Bounds;
      scene.Rectangle(box, context.Tint(context.Ink, 0.03), context.FaintColor, 1.5f);
      scene.Text(names[i], context.BoldFont, context.Ink, new(box.X + 4, box.Y + 6, box.Width - 8, header));
      context.Occupy(new(box.X, box.Y, box.Width, header + 6));
    }

    foreach (ref readonly var link in graph.Links) {
      var edge = (DiagramEdge)link.Element;
      var depends = IsDependency(edge);
      graph.Draw(link, edge.Color ?? context.LineColor, dashed: depends, end: depends ? DiagramArrow.Open : edge.Directed ? sides.ContainsKey(edge.Source) == sides.ContainsKey(edge.Target) ? DiagramArrow.Triangle : DiagramArrow.Open : DiagramArrow.None);
    }

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      ref readonly var box = ref graph.Boxes[i];
      if (i >= texts.Count) {
        graph.DrawImplied(box, (DiagramNode)box.Element);
        continue;
      }

      context.Inks(null, context.Palette(0), out var fill, out var stroke, out var ink);
      scene.Element = box.Element;
      DiagramShapes.Draw(scene, box.Shape, box.Bounds, fill, stroke, figure: this.ActorHeight);
      var (name, points) = texts[i];
      var at = DiagramShapes.TextBox(box.Shape, box.Bounds, this.ActorHeight);
      if (points.Count == 0) {
        context.Write(name, context.Font, ink, at);
        continue;
      }

      float above = context.Measure(name, context.Font).Height, below = context.Measure(points, context.SmallFont).Height;
      var y = at.Y + (at.Height - above - below) / 2;
      context.Write(name, context.Font, ink, new(at.X, y, at.Width, above));
      context.Write(points, context.SmallFont, context.Muted, new(at.X, y + above, at.Width, below));
    }

    scene.Element = null;
    graph.OccupyBoxes();
    graph.LabelLinks();
  }

  /// <summary>Has people stand before all use cases and other systems after them, whether an edge says so or not.</summary>
  private static void KeepOutside(BoxGraph graph) {
    var hasBefore = new bool[graph.Boxes.Length];
    var hasAfter = new bool[graph.Boxes.Length];
    foreach (ref readonly var link in graph.Links) {
      var (first, then) = link.Backwards ? (link.To, link.From) : (link.From, link.To);
      if (first != then)
        hasAfter[first] = hasBefore[then] = true;
    }

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      if (graph.Boxes[i].Element is not DiagramActor actor || (actor.IsSystem ? hasAfter[i] : hasBefore[i]))
        continue;

      for (var j = 0; j < graph.Boxes.Length; ++j)
        if (graph.Boxes[j].Element is DiagramUseCase && !(actor.IsSystem ? hasAfter[j] : hasBefore[j]))
          graph.PutBefore(actor.IsSystem ? j : i, actor.IsSystem ? i : j);
    }
  }

  private static bool IsDependency(DiagramEdge edge)
    => edge.Label?.Trim('«', '»', '<', '>', ' ') is { } word
        && (word.StartsWith("include", StringComparison.OrdinalIgnoreCase) || word.StartsWith("extend", StringComparison.OrdinalIgnoreCase));
}
