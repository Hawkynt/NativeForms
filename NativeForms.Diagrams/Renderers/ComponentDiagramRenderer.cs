using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws components with the interfaces they offer (balls, right) and need (sockets, left), and what depends on what.</summary>
public sealed class ComponentDiagramRenderer : DiagramRenderer {
  internal static readonly ComponentDiagramRenderer Default = new();

  private const float _Arm = 14, _Ball = 5;

  /// <summary>The least width of a component; a longer text makes it wider.</summary>
  public float NodeWidth { get; set; }

  /// <summary>The least height of a component; more text makes it higher.</summary>
  public float NodeHeight { get; set; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.ComponentDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var graph = new BoxGraph(context);
    var texts = new List<Compartments>();
    var line = context.Measure("X", context.SmallFont).Height + 4;
    foreach (var component in context.Diagram.Components) {
      var text = new Compartments(context);
      text.AddHead(component.Stereotype, component.Text);
      texts.Add(text);
      var size = text.Size;
      var rows = Math.Max(component.ProvidedInterfaces.Count, component.RequiredInterfaces.Count);
      var side = Math.Max(Widest(component.ProvidedInterfaces), Widest(component.RequiredInterfaces));
      graph.Add(
          component, component.Id, DiagramShapes.AtLeast(DiagramNodeShape.Component, new(size.Width + 44, Math.Max(size.Height + 10, rows * line + 8)), this.NodeWidth, this.NodeHeight), component.Position, DiagramNodeShape.Component,
          margin: rows == 0 ? 0 : _Arm + 2 * _Ball + 4 + side);
    }

    graph.ConnectEdges();
    graph.Arrange();
    foreach (ref readonly var link in graph.Links)
      graph.Draw(link, ((DiagramEdge)link.Element).Color ?? context.LineColor, dashed: true, end: DiagramArrow.Open);

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      ref readonly var box = ref graph.Boxes[i];
      if (box.Element is not DiagramComponent component) {
        graph.DrawImplied(box, (DiagramNode)box.Element);
        continue;
      }

      var bounds = box.Bounds;
      scene.Element = component;
      context.Inks(component.Color, context.Palette(0), out var fill, out var stroke, out var ink);
      scene.Rectangle(bounds, fill, stroke, 1.5f);
      texts[i].Write(bounds, ink);
      DiagramShapes.ComponentMark(scene, bounds, fill, ink);

      var y = bounds.Y + (bounds.Height - component.ProvidedInterfaces.Count * line) / 2;
      foreach (var name in component.ProvidedInterfaces) {
        var middle = y + line / 2;
        var ball = bounds.Right + _Arm + _Ball;
        scene.Line(new(bounds.Right, middle), new(ball - _Ball, middle), context.LineColor);
        scene.Circle(new(ball, middle), _Ball, context.Background, context.LineColor, 1.5f);
        Name(name, new(ball + _Ball + 4, y, context.Measure(name, context.SmallFont).Width, line), ContentAlignment.MiddleLeft);
        y += line;
      }

      y = bounds.Y + (bounds.Height - component.RequiredInterfaces.Count * line) / 2;
      foreach (var name in component.RequiredInterfaces) {
        var middle = y + line / 2;
        var socket = bounds.Left - _Arm - _Ball;
        scene.Line(new(bounds.Left, middle), new(socket + _Ball, middle), context.LineColor);
        scene.Arc(new(socket, middle), _Ball, _Ball, -90, 180);
        scene.EndLine(context.LineColor, 1.5f);
        var width = context.Measure(name, context.SmallFont).Width;
        Name(name, new(socket - 4 - width, y, width, line), ContentAlignment.MiddleRight);
        y += line;
      }
    }

    scene.Element = null;
    graph.OccupyBoxes();
    graph.LabelLinks();

    void Name(string name, RectangleF box, ContentAlignment alignment) {
      scene.Text(name, context.SmallFont, context.Muted, box, alignment);
      context.Occupy(box);
    }

    float Widest(DiagramCollection<string> names) {
      var width = 0f;
      foreach (var name in names)
        width = Math.Max(width, context.Measure(name, context.SmallFont).Width);
      return width;
    }
  }
}
