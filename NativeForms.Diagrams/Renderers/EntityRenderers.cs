using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws entities as tables of their columns and relationships with crow's feet.</summary>
public sealed class EntityRelationshipRenderer : DiagramRenderer {
  internal static readonly EntityRelationshipRenderer Default = new();

  /// <summary>The direction relationships lead in.</summary>
  public LayeredGraphDirection Direction { get; init; } = LayeredGraphDirection.LeftRight;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.EntityRelationship;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var graph = new BoxGraph(context) { RankGap = 64 };
    var texts = new List<Compartments>();
    foreach (var entity in context.Diagram.Entities) {
      var text = new Compartments(context);
      text.AddHead(null, entity.Text);
      if (entity.Attributes.Count > 0)
        text.Rule();
      foreach (var column in entity.Attributes)
        text.Add(
            column.IsNullable ? column.Name : $"{column.Name} *", column.IsPrimaryKey ? context.BoldFont : null,
            (column.IsPrimaryKey, column.IsForeignKey, column.IsUnique) switch { (true, true, _) => "PK FK", (true, _, _) => "PK", (_, true, _) => "FK", (_, _, true) => "U", _ => null },
            column.DataType);
      texts.Add(text);
      graph.Add(entity, entity.Id, text.Size, entity.Position);
    }

    foreach (var relationship in context.Diagram.Relationships)
      graph.Connect(relationship, relationship.From, relationship.To, relationship.Label);
    graph.Arrange(this.Direction);

    foreach (ref readonly var link in graph.Links) {
      if (link.Route.Length < 2)
        continue;

      var relationship = (DiagramRelationship)link.Element;
      graph.Draw(link, context.LineColor);
      context.Scene.Element = relationship;
      Foot(context, link.Route[0], link.Route[1], relationship.FromCardinality);
      Foot(context, link.Route[^1], link.Route[^2], relationship.ToCardinality);
    }

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      ref readonly var box = ref graph.Boxes[i];
      if (i >= texts.Count) {
        graph.DrawImplied(box, (DiagramNode)box.Element);
        continue;
      }

      context.Scene.Element = box.Element;
      texts[i].Draw(box.Bounds, ((DiagramEntity)box.Element).Color, context.Palette(0));
    }

    context.Scene.Element = null;
    graph.OccupyBoxes();
    graph.LabelLinks();
  }

  /// <summary>Draws how many take part at an end of a line.</summary>
  private static void Foot(DiagramLayoutContext context, PointF tip, PointF next, DiagramCardinality cardinality) {
    var length = DiagramScene.Distance(tip, next);
    if (length <= 0)
      return;

    var scene = context.Scene;
    var color = context.LineColor;
    float dx = (next.X - tip.X) / length, dy = (next.Y - tip.Y) / length;
    PointF At(float along, float across) => new(tip.X + dx * along - dy * across, tip.Y + dy * along + dx * across);
    void Bar(float along) => scene.Line(At(along, -5), At(along, 5), color, 1.5f);
    void Ring(float along) => scene.Circle(At(along, 0), 4, context.Background, color, 1.5f);
    void Crow() => scene.Line([At(0, -6), At(10, 0), At(0, 6)], color, 1.5f);

    switch (cardinality) {
      case DiagramCardinality.One:
        Bar(6);
        Bar(10);
        break;
      case DiagramCardinality.ZeroOrOne:
        Bar(6);
        Ring(13);
        break;
      case DiagramCardinality.Many:
        Crow();
        break;
      case DiagramCardinality.OneOrMore:
        Crow();
        Bar(13);
        break;
      default:
        Crow();
        Ring(14);
        break;
    }
  }
}

/// <summary>Draws processes, stores and outsiders with the data that flows between them.</summary>
public sealed class DataFlowRenderer : DiagramRenderer {
  internal static readonly DataFlowRenderer Default = new();

  private const float _WidestText = 110;

  /// <summary>The direction the data flows in.</summary>
  public LayeredGraphDirection Direction { get; init; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.DataFlow;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var scene = context.Scene;
    var graph = new BoxGraph(context);
    var texts = new List<(List<string> Name, string? Number, float Mark)>();
    foreach (var element in context.Diagram.DataFlowElements) {
      var shape = element.ElementType switch {
        DiagramDFDType.Process => DiagramNodeShape.Circle,
        DiagramDFDType.DataStore => DiagramNodeShape.DataStore,
        DiagramDFDType.ExternalEntity => DiagramNodeShape.Rectangle,
        _ => DiagramNodeShape.RoundedRectangle,
      };
      var name = context.Wrap(element.Text, context.Font, _WidestText);
      var number = element.ProcessNumber == 0 ? null : element.ElementType switch {
        DiagramDFDType.Process => $"{element.ProcessNumber}",
        DiagramDFDType.DataStore => $"D{element.ProcessNumber}",
        _ => null,
      };
      var mark = context.Measure(number, context.SmallFont);
      var text = context.Measure(name, context.Font);
      if (shape == DiagramNodeShape.Circle)
        text.Height += mark.Height;
      else if (number is not null)
        text.Width += mark.Width + 14;
      texts.Add((name, number, shape == DiagramNodeShape.Circle ? mark.Height : mark.Width + 14));
      graph.Add(element, element.Id, DiagramShapes.Around(shape, text), element.Position, shape);
    }

    graph.ConnectEdges();
    graph.Arrange(this.Direction);
    foreach (ref readonly var link in graph.Links)
      graph.Draw(link, ((DiagramEdge)link.Element).Color ?? context.LineColor, end: DiagramArrow.Filled);

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      ref readonly var box = ref graph.Boxes[i];
      if (box.Element is not DiagramDataFlowElement element) {
        graph.DrawImplied(box, (DiagramNode)box.Element);
        continue;
      }

      // The processes are what the diagram is about; stores and outsiders step back.
      context.Inks(element.Color, element.ElementType == DiagramDFDType.Process ? context.Palette(0) : context.LineColor, out var fill, out var stroke, out var ink);
      scene.Element = element;
      DiagramShapes.Draw(scene, box.Shape, box.Bounds, fill, stroke);
      var (name, number, mark) = texts[i];
      var at = box.Bounds;
      if (number is not null && box.Shape == DiagramNodeShape.Circle) {
        var top = at.Y + (at.Height - context.Measure(name, context.Font).Height - mark) / 2;
        scene.Text(number, context.SmallFont, element.Color is null ? context.Muted : ink, new(at.X, top, at.Width, mark));
        at = RectangleF.FromLTRB(at.X, at.Y + mark, at.Right, at.Bottom);
      } else if (number is not null) {
        scene.Text(number, context.SmallFont, element.Color is null ? context.Muted : ink, new(at.X, at.Y, mark, at.Height));
        scene.Line(new(at.X + mark, at.Y), new(at.X + mark, at.Bottom), stroke);
        at = RectangleF.FromLTRB(at.X + mark, at.Y, at.Right, at.Bottom);
      }

      context.Write(name, context.Font, ink, at);
    }

    scene.Element = null;
    graph.OccupyBoxes();
    graph.LabelLinks();
  }
}
