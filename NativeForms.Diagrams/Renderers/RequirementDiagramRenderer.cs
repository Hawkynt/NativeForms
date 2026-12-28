using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>
/// Draws requirements with their id, text, risk and verification. What a requirement rests on stands above it, and so
/// does a requirement above what satisfies or verifies it.
/// </summary>
public sealed class RequirementDiagramRenderer : DiagramRenderer {
  internal static readonly RequirementDiagramRenderer Default = new();

  private const float _WidestText = 210;

  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.Requirement;

  /// <inheritdoc/>
  public override void Layout(DiagramLayoutContext context) {
    ArgumentNullException.ThrowIfNull(context);
    var graph = new BoxGraph(context);
    var boxes = new List<Compartments>();
    foreach (var requirement in context.Diagram.Requirements) {
      var box = new Compartments(context);
      box.AddHead(NameOf(requirement.Type), requirement.Heading);
      box.Rule();
      box.Add(requirement.Id, mark: "Id");
      if (!string.IsNullOrEmpty(requirement.Text)) {
        var mark = "Text";
        foreach (var line in context.Wrap(requirement.Text, context.Font, _WidestText)) {
          box.Add(line, mark: mark);
          mark = null;
        }
      }

      if (!string.IsNullOrEmpty(requirement.Risk))
        box.Add(requirement.Risk, mark: "Risk");
      if (!string.IsNullOrEmpty(requirement.VerifyMethod))
        box.Add(requirement.VerifyMethod, mark: "Verified by");
      boxes.Add(box);
      graph.Add(requirement, requirement.Id, box.Size, requirement.Position);
    }

    foreach (var relation in context.Diagram.RequirementRelations)
      graph.Connect(
          relation, relation.From, relation.To,
          relation.Type == DiagramRequirementRelationType.Contains ? null : Compartments.Guillemets(NameOf(relation.Type)),
          backwards: relation.Type != DiagramRequirementRelationType.Contains);
    graph.Arrange();

    foreach (ref readonly var link in graph.Links)
      if (((DiagramRequirementRelation)link.Element).Type == DiagramRequirementRelationType.Contains)
        graph.Draw(link, context.LineColor, start: DiagramArrow.FilledDiamond);
      else
        graph.Draw(link, context.LineColor, dashed: true, end: DiagramArrow.Open);

    for (var i = 0; i < graph.Boxes.Length; ++i) {
      ref readonly var box = ref graph.Boxes[i];
      if (i >= boxes.Count) {
        graph.DrawImplied(box, (DiagramNode)box.Element);
        continue;
      }

      context.Scene.Element = box.Element;
      boxes[i].Draw(box.Bounds, ((DiagramRequirement)box.Element).Color, context.Palette(0));
    }

    context.Scene.Element = null;
    graph.OccupyBoxes();
    graph.LabelLinks();
  }

  private static string NameOf(DiagramRequirementType type) => type switch {
    DiagramRequirementType.FunctionalReq => "functional requirement",
    DiagramRequirementType.PerformanceReq => "performance requirement",
    DiagramRequirementType.InterfaceReq => "interface requirement",
    DiagramRequirementType.DesignConstraint => "design constraint",
    _ => "requirement",
  };

  private static string NameOf(DiagramRequirementRelationType type) => type switch {
    DiagramRequirementRelationType.Copies => "copies",
    DiagramRequirementRelationType.Derives => "derives",
    DiagramRequirementRelationType.Refines => "refines",
    DiagramRequirementRelationType.Traces => "traces",
    DiagramRequirementRelationType.Satisfies => "satisfies",
    DiagramRequirementRelationType.Verifies => "verifies",
    _ => "contains",
  };
}
