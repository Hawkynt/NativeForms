using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using System.Text;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>Draws classes with their fields and methods. A base stands above what derives from it, a whole above its parts.</summary>
public sealed class ClassDiagramRenderer : DiagramRenderer {
  internal static readonly ClassDiagramRenderer Default = new();

  /// <summary>The least width of a class; a longer text makes it wider.</summary>
  public float NodeWidth { get; set; }

  /// <summary>The least height of the part with the name.</summary>
  public float HeaderHeight { get; set; }

  /// <summary>The least height of a field or method.</summary>
  public float RowHeight { get; set; }

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.ClassDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    Layout(context, this.Box);
  }

  private Compartments Box(DiagramLayoutContext context, DiagramClassNode node) {
    var box = new Compartments(context) { Width = this.NodeWidth, HeadHeight = this.HeaderHeight, RowHeight = this.RowHeight };
    var isAbstract = string.Equals(node.Stereotype, "abstract", StringComparison.OrdinalIgnoreCase);
    box.AddHead(node.Stereotype, node.Text, isAbstract ? context.BoldFont.WithStyle(context.BoldFont.Style | FontStyle.Italic) : null);
    foreach (var (members, isMethod) in (ReadOnlySpan<(DiagramCollection<DiagramClassMember>, bool)>)[(node.Fields, false), (node.Methods, true)]) {
      if (members.Count == 0)
        continue;

      box.Rule();
      foreach (var member in members) {
        box.Add(TextOf(member, isMethod), member.IsAbstract ? context.Font.WithStyle(context.Font.Style | FontStyle.Italic) : null, underlined: member.IsStatic);
      }
    }

    return box;
  }

  private static string TextOf(DiagramClassMember member, bool isMethod) {
    var text = new StringBuilder();
    text.Append(member.Visibility switch {
      DiagramVisibility.Private => '-',
      DiagramVisibility.Protected => '#',
      DiagramVisibility.Internal or DiagramVisibility.Package => '~',
      _ => '+',
    }).Append(' ').Append(member.Name);
    if (isMethod && !member.Name.Contains('('))
      text.Append('(').Append(member.Parameters).Append(')');
    if (!string.IsNullOrEmpty(member.Type))
      text.Append(": ").Append(member.Type);
    return text.ToString();
  }

  /// <summary>Lays out <see cref="DiagramControl.ClassNodes"/> as boxes of one kind with their relations.</summary>
  internal static void Layout(DiagramLayoutContext context, Func<DiagramLayoutContext, DiagramClassNode, Compartments> make) {
    var graph = new BoxGraph(context);
    var boxes = new List<Compartments>();
    foreach (var node in context.Diagram.ClassNodes) {
      var box = make(context, node);
      boxes.Add(box);
      graph.Add(node, node.Id, box.Size, node.Position);
    }

    foreach (var relation in context.Diagram.ClassRelations)
      graph.Connect(
          relation, relation.From, relation.To, string.IsNullOrEmpty(relation.Label) && relation.RelationType == DiagramRelationType.Usage ? "«use»" : relation.Label,
          backwards: relation.RelationType is not (DiagramRelationType.Association or DiagramRelationType.Dependency or DiagramRelationType.Usage));
    graph.Arrange();

    foreach (ref readonly var link in graph.Links) {
      var type = ((DiagramClassRelation)link.Element).RelationType;
      graph.Draw(link, context.LineColor, dashed: type is DiagramRelationType.Implementation or DiagramRelationType.Realization or DiagramRelationType.Dependency or DiagramRelationType.Usage, end: HeadOf(type));
    }

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      ref readonly var box = ref graph.Boxes[i];
      if (i >= boxes.Count) {
        graph.DrawImplied(box, (DiagramNode)box.Element);
        continue;
      }

      context.Scene.Element = box.Element;
      boxes[i].Draw(box.Bounds, ((DiagramClassNode)box.Element).Color, context.Palette(0));
    }

    graph.OccupyBoxes();
    foreach (ref readonly var link in graph.Links) {
      var relation = (DiagramClassRelation)link.Element;
      context.LabelEnd(relation, relation.FromMultiplicity, link.Route, atStart: true);
      context.LabelEnd(relation, relation.ToMultiplicity, link.Route, atStart: false, DiagramScene.HeadLength(HeadOf(relation.RelationType), 1.5f));
    }

    graph.LabelLinks();
    context.Scene.Element = null;
  }

  private static DiagramArrow HeadOf(DiagramRelationType type) => type switch {
    DiagramRelationType.Inheritance or DiagramRelationType.Implementation or DiagramRelationType.Realization => DiagramArrow.Triangle,
    DiagramRelationType.Aggregation => DiagramArrow.Diamond,
    DiagramRelationType.Composition => DiagramArrow.FilledDiamond,
    DiagramRelationType.Dependency or DiagramRelationType.Usage => DiagramArrow.Open,
    _ => DiagramArrow.None,
  };
}

/// <summary>Draws objects: the name and class underlined, the fields with their values.</summary>
public sealed class ObjectDiagramRenderer : DiagramRenderer {
  internal static readonly ObjectDiagramRenderer Default = new();

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.ObjectDiagram;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    ClassDiagramRenderer.Layout(context, static (context, node) => {
      var box = new Compartments(context);
      box.AddHead(node.Stereotype, node.ClassName is null ? node.Id : $"{node.Id} : {node.ClassName}", underlined: true);
      if (node.Fields.Count > 0)
        box.Rule();
      foreach (var field in node.Fields)
        box.Add(string.IsNullOrEmpty(field.Type) ? field.Name : $"{field.Name} = {field.Type}");
      return box;
    });
  }
}
