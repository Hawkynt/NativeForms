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
public class SankeyDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.SankeyRenderer _inner = new() { NodeWidth = 20, NodePadding = 10 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public SankeyDiagramRenderer() : base(DiagramType.Sankey) => this.Inner = _inner;

  /// <summary>The width of a node.</summary>
  public float NodeWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The gap between two nodes of a column.</summary>
  public float NodePadding {
    get => _inner.NodePadding;
    set {
      if (_inner.NodePadding == value)
        return;

      _inner.NodePadding = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.Chord"/>.</summary>
public class ChordDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.ChordRenderer _inner = new() { GroupGap = 3 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public ChordDiagramRenderer() : base(DiagramType.Chord) => this.Inner = _inner;

  /// <summary>The gap between two members, in degrees.</summary>
  public float GroupGap {
    get => _inner.GroupGap;
    set {
      if (_inner.GroupGap == value)
        return;

      _inner.GroupGap = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.Arc"/>.</summary>
public class ArcDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.Arc);

/// <summary>Draws <see cref="DiagramType.Network"/>.</summary>
public class NetworkDiagramRenderer : BuiltInDiagramRenderer {
  // The original's sizes are diameters, the toolkit's radii.
  private readonly NetworkRenderer _inner = new() { MinNodeSize = 5, MaxNodeSize = 15 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public NetworkDiagramRenderer() : base(DiagramType.Network) => this.Inner = _inner;

  /// <summary>The diameter of the smallest node.</summary>
  public float MinNodeSize {
    get => _inner.MinNodeSize * 2;
    set {
      if (_inner.MinNodeSize * 2 == value)
        return;

      _inner.MinNodeSize = value / 2;
      this.Changed();
    }
  }

  /// <summary>The diameter of the largest node.</summary>
  public float MaxNodeSize {
    get => _inner.MaxNodeSize * 2;
    set {
      if (_inner.MaxNodeSize * 2 == value)
        return;

      _inner.MaxNodeSize = value / 2;
      this.Changed();
    }
  }
}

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
public class OrgChartDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.OrgChartRenderer _inner = new() { NodeWidth = 120, NodeHeight = 60, LevelGap = 40, SiblingGap = 20 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public OrgChartDiagramRenderer() : base(DiagramType.OrgChart) => this.Inner = _inner;

  /// <summary>The least width of a box.</summary>
  public float NodeWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a box.</summary>
  public float NodeHeight {
    get => _inner.NodeHeight;
    set {
      if (_inner.NodeHeight == value)
        return;

      _inner.NodeHeight = value;
      this.Changed();
    }
  }

  /// <summary>The gap between two levels.</summary>
  public float LevelSpacing {
    get => _inner.LevelGap;
    set {
      if (_inner.LevelGap == value)
        return;

      _inner.LevelGap = value;
      this.Changed();
    }
  }

  /// <summary>The gap between two boxes side by side.</summary>
  public float SiblingSpacing {
    get => _inner.SiblingGap;
    set {
      if (_inner.SiblingGap == value)
        return;

      _inner.SiblingGap = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.MindMap"/>.</summary>
public class MindMapDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.MindMapRenderer _inner = new() { RingRadius = 180, RingGap = 100 };
  private float _minRadius = 80;

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public MindMapDiagramRenderer() : base(DiagramType.MindMap) => this.Inner = _inner;

  /// <summary>How far thoughts stand from the one they belong to, before the increment of their level.</summary>
  public float MinRadius {
    get => _minRadius;
    set => this.Set(value, this.RadiusIncrement);
  }

  /// <summary>What each level adds, the first one too.</summary>
  public float RadiusIncrement {
    get => _inner.RingGap;
    set => this.Set(_minRadius, value);
  }

  private void Set(float radius, float increment) {
    if (_minRadius == radius && _inner.RingGap == increment)
      return;

    _minRadius = radius;
    _inner.RingGap = increment;
    _inner.RingRadius = radius + increment;
    this.Changed();
  }
}

/// <summary>Draws <see cref="DiagramType.WBS"/>.</summary>
public class WBSDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.WBSRenderer _inner = new() { NodeWidth = 100, NodeHeight = 50, PartGap = 15, LevelGap = 30 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public WBSDiagramRenderer() : base(DiagramType.WBS) => this.Inner = _inner;

  /// <summary>The least width of a box.</summary>
  public float NodeWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a box.</summary>
  public float NodeHeight {
    get => _inner.NodeHeight;
    set {
      if (_inner.NodeHeight == value)
        return;

      _inner.NodeHeight = value;
      this.Changed();
    }
  }

  /// <summary>The gap between two parts side by side.</summary>
  public float HorizontalSpacing {
    get => _inner.PartGap;
    set {
      if (_inner.PartGap == value)
        return;

      _inner.PartGap = value;
      this.Changed();
    }
  }

  /// <summary>The gap between a project and its parts.</summary>
  public float VerticalSpacing {
    get => _inner.LevelGap;
    set {
      if (_inner.LevelGap == value)
        return;

      _inner.LevelGap = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.Fishbone"/>.</summary>
public class FishboneDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.FishboneRenderer _inner = new() { BoneAngle = 60 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public FishboneDiagramRenderer() : base(DiagramType.Fishbone) => this.Inner = _inner;

  /// <summary>The angle between the spine and the bones, in degrees from 30 to 90.</summary>
  public float BoneAngle {
    get => _inner.BoneAngle;
    set {
      if (_inner.BoneAngle == value)
        return;

      _inner.BoneAngle = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.DecisionTree"/>.</summary>
public class DecisionTreeDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.DecisionTreeRenderer _inner = new() { DecisionSize = 40, NodeWidth = 80, NodeHeight = 30 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public DecisionTreeDiagramRenderer() : base(DiagramType.DecisionTree) => this.Inner = _inner;

  /// <summary>The least size of a decision.</summary>
  public float DecisionSize {
    get => _inner.DecisionSize;
    set {
      if (_inner.DecisionSize == value)
        return;

      _inner.DecisionSize = value;
      this.Changed();
    }
  }

  /// <summary>The least width of a outcome.</summary>
  public float OutcomeWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a outcome.</summary>
  public float OutcomeHeight {
    get => _inner.NodeHeight;
    set {
      if (_inner.NodeHeight == value)
        return;

      _inner.NodeHeight = value;
      this.Changed();
    }
  }

  /// <summary>Without effect, as in the original.</summary>
  public float VerticalSpacing { get; set; } = 50;
}

/// <summary>Draws <see cref="DiagramType.ClassDiagram"/>.</summary>
public class ClassDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.ClassDiagramRenderer _inner = new() { NodeWidth = 150, HeaderHeight = 25, RowHeight = 18 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public ClassDiagramRenderer() : base(DiagramType.ClassDiagram) => this.Inner = _inner;

  /// <summary>The least width of a class.</summary>
  public float ClassWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of the part with the name.</summary>
  public float HeaderHeight {
    get => _inner.HeaderHeight;
    set {
      if (_inner.HeaderHeight == value)
        return;

      _inner.HeaderHeight = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a field or method.</summary>
  public float MemberLineHeight {
    get => _inner.RowHeight;
    set {
      if (_inner.RowHeight == value)
        return;

      _inner.RowHeight = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.SequenceDiagram"/>.</summary>
public class SequenceDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.SequenceDiagramRenderer _inner = new() { HeaderHeight = 40, LifelineSpacing = 120, MessageSpacing = 40 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public SequenceDiagramRenderer() : base(DiagramType.SequenceDiagram) => this.Inner = _inner;

  /// <summary>The least height of the head of a lifeline.</summary>
  public float HeaderHeight {
    get => _inner.HeaderHeight;
    set {
      if (_inner.HeaderHeight == value)
        return;

      _inner.HeaderHeight = value;
      this.Changed();
    }
  }

  /// <summary>The least distance between two lifelines.</summary>
  public float LifelineSpacing {
    get => _inner.LifelineSpacing;
    set {
      if (_inner.LifelineSpacing == value)
        return;

      _inner.LifelineSpacing = value;
      this.Changed();
    }
  }

  /// <summary>The least distance between two messages.</summary>
  public float MessageSpacing {
    get => _inner.MessageSpacing;
    set {
      if (_inner.MessageSpacing == value)
        return;

      _inner.MessageSpacing = value;
      this.Changed();
    }
  }

  /// <summary>Without effect, as in the original.</summary>
  public float ActivationWidth { get; set; } = 12;
}

/// <summary>Draws <see cref="DiagramType.StateDiagram"/>.</summary>
public class StateDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.StateDiagramRenderer _inner = new() { NodeWidth = 100, NodeHeight = 50 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public StateDiagramRenderer() : base(DiagramType.StateDiagram) => this.Inner = _inner;

  /// <summary>The least width of a state.</summary>
  public float StateWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a state.</summary>
  public float StateHeight {
    get => _inner.NodeHeight;
    set {
      if (_inner.NodeHeight == value)
        return;

      _inner.NodeHeight = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.UseCaseDiagram"/>.</summary>
public class UseCaseDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.UseCaseDiagramRenderer _inner = new() { NodeWidth = 120, NodeHeight = 50, ActorHeight = 40 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public UseCaseDiagramRenderer() : base(DiagramType.UseCaseDiagram) => this.Inner = _inner;

  /// <summary>The least width of a use case.</summary>
  public float UseCaseWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a use case.</summary>
  public float UseCaseHeight {
    get => _inner.NodeHeight;
    set {
      if (_inner.NodeHeight == value)
        return;

      _inner.NodeHeight = value;
      this.Changed();
    }
  }

  /// <summary>The height of the figure of a person.</summary>
  public float ActorSize {
    get => _inner.ActorHeight;
    set {
      if (_inner.ActorHeight == value)
        return;

      _inner.ActorHeight = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.ActivityDiagram"/>.</summary>
public class ActivityDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.ActivityDiagramRenderer _inner = new() { NodeWidth = 100, NodeHeight = 40 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public ActivityDiagramRenderer() : base(DiagramType.ActivityDiagram) => this.Inner = _inner;

  /// <summary>The least width of a activity.</summary>
  public float ActivityWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a activity.</summary>
  public float ActivityHeight {
    get => _inner.NodeHeight;
    set {
      if (_inner.NodeHeight == value)
        return;

      _inner.NodeHeight = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.ComponentDiagram"/>.</summary>
public class ComponentDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.ComponentDiagramRenderer _inner = new() { NodeWidth = 120, NodeHeight = 60 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public ComponentDiagramRenderer() : base(DiagramType.ComponentDiagram) => this.Inner = _inner;

  /// <summary>The least width of a component.</summary>
  public float ComponentWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a component.</summary>
  public float ComponentHeight {
    get => _inner.NodeHeight;
    set {
      if (_inner.NodeHeight == value)
        return;

      _inner.NodeHeight = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.DeploymentDiagram"/>.</summary>
public class DeploymentDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.DeploymentDiagramRenderer _inner = new() { NodeWidth = 150, NodeHeight = 100 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public DeploymentDiagramRenderer() : base(DiagramType.DeploymentDiagram) => this.Inner = _inner;

  /// <summary>The least width of a node.</summary>
  public float NodeWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a node.</summary>
  public float NodeHeight {
    get => _inner.NodeHeight;
    set {
      if (_inner.NodeHeight == value)
        return;

      _inner.NodeHeight = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.ObjectDiagram"/>.</summary>
public class ObjectDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.ObjectDiagram);

/// <summary>Draws <see cref="DiagramType.PackageDiagram"/>.</summary>
public class PackageDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.PackageDiagramRenderer _inner = new() { NodeWidth = 120, NodeHeight = 80 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public PackageDiagramRenderer() : base(DiagramType.PackageDiagram) => this.Inner = _inner;

  /// <summary>The least width of a package.</summary>
  public float PackageWidth {
    get => _inner.NodeWidth;
    set {
      if (_inner.NodeWidth == value)
        return;

      _inner.NodeWidth = value;
      this.Changed();
    }
  }

  /// <summary>The least height of a package.</summary>
  public float PackageHeight {
    get => _inner.NodeHeight;
    set {
      if (_inner.NodeHeight == value)
        return;

      _inner.NodeHeight = value;
      this.Changed();
    }
  }
}

/// <summary>Draws <see cref="DiagramType.CommunicationDiagram"/>.</summary>
public class CommunicationDiagramRenderer() : BuiltInDiagramRenderer(DiagramType.CommunicationDiagram);

/// <summary>Draws <see cref="DiagramType.TimingDiagram"/>.</summary>
public class TimingDiagramRenderer : BuiltInDiagramRenderer {
  private readonly Diagrams.Renderers.TimingDiagramRenderer _inner = new() { RowHeight = 60 };

  /// <summary>Creates one that looks as the original does untouched.</summary>
  public TimingDiagramRenderer() : base(DiagramType.TimingDiagram) => this.Inner = _inner;

  /// <summary>The height of a row; rows move closer where they do not all fit.</summary>
  public float RowHeight {
    get => _inner.RowHeight;
    set {
      if (_inner.RowHeight == value)
        return;

      _inner.RowHeight = value;
      this.Changed();
    }
  }
}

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
