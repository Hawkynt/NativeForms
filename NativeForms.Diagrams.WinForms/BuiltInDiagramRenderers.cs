// The renderers of System.Windows.Forms.Charting.Diagrams.Renderers by their names, each the toolkit's renderer of its type.

using System.Drawing;
using Hawkynt.NativeForms.WinForms.Drawing;
using Font = Hawkynt.NativeForms.Drawing.Font;
using DashStyle = Hawkynt.NativeForms.Drawing.DashStyle;
using FontStyle = Hawkynt.NativeForms.Drawing.FontStyle;
using Graphics = Hawkynt.NativeForms.WinForms.Drawing.Graphics;

using Hawkynt.NativeForms.Diagrams.Renderers;

namespace Hawkynt.NativeForms.Diagrams.WinForms.Renderers;

/// <summary>The base of the C4 renderers, with the shapes of the model for renderers of an application's own.</summary>
public abstract class C4DiagramRendererBase : GraphicsDiagramRenderer {
  /// <summary>A renderer that draws by itself.</summary>
  protected C4DiagramRendererBase() { }

  private protected C4DiagramRendererBase(DiagramType type) : base(type) { }

  /// <summary>Draws a person: a head over a box with the name and what they do.</summary>
  protected void DrawC4Person(Graphics g, GraphicsDiagramRenderContext context, RectangleF rect, string? name, string? description, Color color) {
    var animatedRect = new RectangleF(
      rect.X + rect.Width * (1 - (float)context.AnimationProgress) / 2,
      rect.Y + rect.Height * (1 - (float)context.AnimationProgress) / 2,
      rect.Width * (float)context.AnimationProgress,
      rect.Height * (float)context.AnimationProgress
    );

    // Draw head (circle)
    var headSize = animatedRect.Width * 0.4f;
    var headRect = new RectangleF(
      animatedRect.X + (animatedRect.Width - headSize) / 2,
      animatedRect.Y + 5,
      headSize,
      headSize
    );

    using (var brush = new SolidBrush(color))
      g.FillEllipse(brush, headRect);

    // Draw body (rounded rectangle)
    var bodyRect = new RectangleF(
      animatedRect.X + 10,
      headRect.Bottom + 5,
      animatedRect.Width - 20,
      animatedRect.Height - headSize - 30
    );

    using (var brush = new SolidBrush(color))
      FillRoundedRectangle(g, brush, bodyRect, 8);

    // Draw name
    if (!string.IsNullOrEmpty(name)) {
      var font = new Font(context.Diagram.Font.Family, context.Diagram.Font.SizeInPoints * 0.9f, FontStyle.Bold);
      var nameSize = g.MeasureString(name, font);
      using var brush = new SolidBrush(Color.White);
      g.DrawString(name, font, brush, animatedRect.X + (animatedRect.Width - nameSize.Width) / 2, bodyRect.Top + 5);
    }

    // Draw description
    if (!string.IsNullOrEmpty(description)) {
      var font = new Font(context.Diagram.Font.Family, context.Diagram.Font.SizeInPoints * 0.8f);
      using var brush = new SolidBrush(Color.White);
      using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
      var descRect = new RectangleF(bodyRect.X + 5, bodyRect.Top + 25, bodyRect.Width - 10, bodyRect.Height - 30);
      g.DrawString(description, font, brush, descRect, format);
    }
  }

  /// <summary>Draws a system, container or component: name, technology and description on a rounded box.</summary>
  protected void DrawC4Container(Graphics g, GraphicsDiagramRenderContext context, RectangleF rect, string? name, string? technology, string? description, Color color) {
    var animatedRect = new RectangleF(
      rect.X + rect.Width * (1 - (float)context.AnimationProgress) / 2,
      rect.Y + rect.Height * (1 - (float)context.AnimationProgress) / 2,
      rect.Width * (float)context.AnimationProgress,
      rect.Height * (float)context.AnimationProgress
    );

    using (var brush = new SolidBrush(color))
      FillRoundedRectangle(g, brush, animatedRect, 8);

    using (var pen = new Pen(Darken(color), 2))
      DrawRoundedRectangle(g, pen, animatedRect, 8);

    var yOffset = animatedRect.Y + 10;

    // Draw name
    if (!string.IsNullOrEmpty(name)) {
      var font = new Font(context.Diagram.Font.Family, context.Diagram.Font.SizeInPoints * 1.1f, FontStyle.Bold);
      var nameSize = g.MeasureString(name, font);
      using var brush = new SolidBrush(Color.White);
      g.DrawString(name, font, brush, animatedRect.X + (animatedRect.Width - nameSize.Width) / 2, yOffset);
      yOffset += nameSize.Height + 2;
    }

    // Draw technology
    if (!string.IsNullOrEmpty(technology)) {
      var font = new Font(context.Diagram.Font.Family, context.Diagram.Font.SizeInPoints * 0.8f);
      var techText = $"[{technology}]";
      var techSize = g.MeasureString(techText, font);
      using var brush = new SolidBrush(Color.FromArgb(200, Color.White));
      g.DrawString(techText, font, brush, animatedRect.X + (animatedRect.Width - techSize.Width) / 2, yOffset);
      yOffset += techSize.Height + 5;
    }

    // Draw description
    if (!string.IsNullOrEmpty(description)) {
      var font = new Font(context.Diagram.Font.Family, context.Diagram.Font.SizeInPoints * 0.85f);
      using var brush = new SolidBrush(Color.White);
      using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
      var descRect = new RectangleF(animatedRect.X + 10, yOffset, animatedRect.Width - 20, animatedRect.Bottom - yOffset - 10);
      g.DrawString(description, font, brush, descRect, format);
    }
  }

  /// <summary>Draws the dashed frame around the parts of a system.</summary>
  protected void DrawC4SystemBoundary(Graphics g, GraphicsDiagramRenderContext context, RectangleF rect, string? name) {
    using var pen = new Pen(Color.FromArgb(150, Color.Gray), 2) { DashStyle = DashStyle.Dash };
    DrawRoundedRectangle(g, pen, rect, 8);

    if (!string.IsNullOrEmpty(name)) {
      var font = new Font(context.Diagram.Font.Family, context.Diagram.Font.SizeInPoints * 0.9f);
      using var brush = new SolidBrush(Color.Gray);
      g.DrawString(name, font, brush, rect.X + 10, rect.Y + 5);
    }
  }

  /// <summary>Draws an arrow that says what one part does with another.</summary>
  protected void DrawC4Relationship(Graphics g, PointF from, PointF to, string? label, string? technology, Font font) {
    using var pen = new Pen(Color.FromArgb(80, 80, 80), 1.5f);
    pen.EndCap = LineCap.ArrowAnchor;
    g.DrawLine(pen, from, to);

    var midPoint = new PointF((from.X + to.X) / 2, (from.Y + to.Y) / 2);

    if (!string.IsNullOrEmpty(label) || !string.IsNullOrEmpty(technology)) {
      var text = label ?? "";
      if (!string.IsNullOrEmpty(technology))
        text += $"\n[{technology}]";

      using var brush = new SolidBrush(Color.FromArgb(80, 80, 80));
      var textSize = g.MeasureString(text, font);
      g.DrawString(text, font, brush, midPoint.X - textSize.Width / 2, midPoint.Y - textSize.Height / 2);
    }
  }
}

/// <summary>Draws <see cref="DiagramType.Sankey"/>.</summary>
public class SankeyDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Sankey);

/// <summary>Draws <see cref="DiagramType.Chord"/>.</summary>
public class ChordDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Chord);

/// <summary>Draws <see cref="DiagramType.Arc"/>.</summary>
public class ArcDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Arc);

/// <summary>Draws <see cref="DiagramType.Network"/>.</summary>
public class NetworkDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Network);

/// <summary>Draws <see cref="DiagramType.Tree"/>.</summary>
public class TreeDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Tree) {
  /// <summary>The direction the tree grows in.</summary>
  public TreeOrientation Orientation {
    get => (this.Inner as TreeRenderer)?.Orientation ?? default;
    set => this.Inner = new TreeRenderer { Orientation = value };
  }
}

/// <summary>Draws <see cref="DiagramType.Dendrogram"/>.</summary>
public class DendrogramDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Dendrogram);

/// <summary>Draws <see cref="DiagramType.CirclePacking"/>.</summary>
public class CirclePackingDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.CirclePacking);

/// <summary>Draws <see cref="DiagramType.FlowChart"/>.</summary>
public class FlowChartDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.FlowChart);

/// <summary>Draws <see cref="DiagramType.OrgChart"/>.</summary>
public class OrgChartDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.OrgChart);

/// <summary>Draws <see cref="DiagramType.MindMap"/>.</summary>
public class MindMapDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.MindMap);

/// <summary>Draws <see cref="DiagramType.WBS"/>.</summary>
public class WBSDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.WBS);

/// <summary>Draws <see cref="DiagramType.Fishbone"/>.</summary>
public class FishboneDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Fishbone);

/// <summary>Draws <see cref="DiagramType.DecisionTree"/>.</summary>
public class DecisionTreeDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.DecisionTree);

/// <summary>Draws <see cref="DiagramType.ClassDiagram"/>.</summary>
public class ClassDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.ClassDiagram);

/// <summary>Draws <see cref="DiagramType.SequenceDiagram"/>.</summary>
public class SequenceDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.SequenceDiagram);

/// <summary>Draws <see cref="DiagramType.StateDiagram"/>.</summary>
public class StateDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.StateDiagram);

/// <summary>Draws <see cref="DiagramType.UseCaseDiagram"/>.</summary>
public class UseCaseDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.UseCaseDiagram);

/// <summary>Draws <see cref="DiagramType.ActivityDiagram"/>.</summary>
public class ActivityDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.ActivityDiagram);

/// <summary>Draws <see cref="DiagramType.ComponentDiagram"/>.</summary>
public class ComponentDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.ComponentDiagram);

/// <summary>Draws <see cref="DiagramType.DeploymentDiagram"/>.</summary>
public class DeploymentDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.DeploymentDiagram);

/// <summary>Draws <see cref="DiagramType.ObjectDiagram"/>.</summary>
public class ObjectDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.ObjectDiagram);

/// <summary>Draws <see cref="DiagramType.PackageDiagram"/>.</summary>
public class PackageDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.PackageDiagram);

/// <summary>Draws <see cref="DiagramType.CommunicationDiagram"/>.</summary>
public class CommunicationDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.CommunicationDiagram);

/// <summary>Draws <see cref="DiagramType.TimingDiagram"/>.</summary>
public class TimingDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.TimingDiagram);

/// <summary>Draws <see cref="DiagramType.InteractionOverview"/>.</summary>
public class InteractionOverviewDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.InteractionOverview);

/// <summary>Draws <see cref="DiagramType.EntityRelationship"/>.</summary>
public class EntityRelationshipDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.EntityRelationship);

/// <summary>Draws <see cref="DiagramType.DataFlow"/>.</summary>
public class DataFlowDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.DataFlow);

/// <summary>Draws <see cref="DiagramType.VennDiagram"/>.</summary>
public class VennDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.VennDiagram);

/// <summary>Draws <see cref="DiagramType.Matrix"/>.</summary>
public class MatrixDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Matrix);

/// <summary>Draws <see cref="DiagramType.SWOT"/>.</summary>
public class SWOTDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.SWOT);

/// <summary>Draws <see cref="DiagramType.JourneyMap"/>.</summary>
public class JourneyMapDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.JourneyMap);

/// <summary>Draws <see cref="DiagramType.BPMN"/>.</summary>
public class BPMNDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.BPMN);

/// <summary>Draws <see cref="DiagramType.Kanban"/>.</summary>
public class KanbanDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Kanban);

/// <summary>Draws <see cref="DiagramType.C4Context"/>.</summary>
public class C4ContextDiagramRenderer() : C4DiagramRendererBase(DiagramType.C4Context) {
  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.C4Context;

  /// <inheritdoc/>
  public override void Render(GraphicsDiagramRenderContext context) => PaintBuiltIn(context);
}

/// <summary>Draws <see cref="DiagramType.C4Container"/>.</summary>
public class C4ContainerDiagramRenderer() : C4DiagramRendererBase(DiagramType.C4Container) {
  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.C4Container;

  /// <inheritdoc/>
  public override void Render(GraphicsDiagramRenderContext context) => PaintBuiltIn(context);
}

/// <summary>Draws <see cref="DiagramType.C4Component"/>.</summary>
public class C4ComponentDiagramRenderer() : C4DiagramRendererBase(DiagramType.C4Component) {
  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.C4Component;

  /// <inheritdoc/>
  public override void Render(GraphicsDiagramRenderContext context) => PaintBuiltIn(context);
}

/// <summary>Draws <see cref="DiagramType.C4Deployment"/>.</summary>
public class C4DeploymentDiagramRenderer() : C4DiagramRendererBase(DiagramType.C4Deployment) {
  /// <inheritdoc/>
  public override DiagramType DiagramType => DiagramType.C4Deployment;

  /// <inheritdoc/>
  public override void Render(GraphicsDiagramRenderContext context) => PaintBuiltIn(context);
}

/// <summary>Draws <see cref="DiagramType.Gitgraph"/>.</summary>
public class GitgraphDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Gitgraph);

/// <summary>Draws <see cref="DiagramType.Requirement"/>.</summary>
public class RequirementDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Requirement);

/// <summary>Draws <see cref="DiagramType.BlockDiagram"/>.</summary>
public class BlockDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.BlockDiagram);

/// <summary>Draws <see cref="DiagramType.RackDiagram"/>.</summary>
public class RackDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.RackDiagram);

/// <summary>Draws <see cref="DiagramType.NetworkTopology"/>.</summary>
public class NetworkTopologyDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.NetworkTopology) {
  /// <summary>How the devices stand: the original's <c>Layout</c>.</summary>
  public NetworkLayout Arrangement {
    get => (this.Inner as NetworkTopologyRenderer)?.Arrangement ?? default;
    set => this.Inner = new NetworkTopologyRenderer { Arrangement = value };
  }
}

/// <summary>Draws <see cref="DiagramType.PacketDiagram"/>.</summary>
public class PacketDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.PacketDiagram);

/// <summary>Draws <see cref="DiagramType.ByteField"/>.</summary>
public class ByteFieldDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.ByteField);

/// <summary>Draws <see cref="DiagramType.Waveform"/>.</summary>
public class WaveformDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Waveform);
