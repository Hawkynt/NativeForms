using System.Drawing;
using System.Globalization;

namespace Hawkynt.NativeForms.Diagrams;

/// <summary>A node of a network, arc, flow chart, state or architecture diagram.</summary>
public sealed class DiagramNode : DiagramElement {
  /// <summary>Creates a node without a name.</summary>
  public DiagramNode() { }

  /// <summary>Creates a node; without a <paramref name="label"/> it shows its <paramref name="id"/>.</summary>
  public DiagramNode(string id, string? label = null, double size = 1) {
    this.Id = id;
    this.Label = label;
    this.Size = size;
  }

  /// <summary>What edges and links refer to the node by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text of the node; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  /// <summary>How large the node is drawn among the others where the type sizes its nodes.</summary>
  public double Size { get; set => this.Set(ref field, value); } = 1;

  /// <summary>The node's own colour; <see langword="null"/> takes the colour of its <see cref="Group"/>.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Where the node stands, in percent of the plot (0 to 100 along both axes); empty lets the diagram place it.</summary>
  public PointF Position { get; set => this.Set(ref field, value); }

  /// <summary>What the node belongs to: nodes of a group share a colour, which the legend names.</summary>
  public string? Group { get; set => this.Set(ref field, value); }

  /// <summary>A sentence about the node, which the C4 types write below its name.</summary>
  public string? Description { get; set => this.Set(ref field, value); }

  /// <summary>The outline of the node where the type draws one.</summary>
  public DiagramNodeShape Shape { get; set => this.Set(ref field, value); } = DiagramNodeShape.RoundedRectangle;

  internal string Text => this.Label ?? this.Id;

  internal override string? Describe() => this.Size == 1 ? this.Text : $"{this.Text}\n{Number(this.Size)}";

  internal static string Number(double value) => value.ToString("#,0.##", CultureInfo.CurrentCulture);

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}

/// <summary>A connection between two nodes.</summary>
public sealed class DiagramEdge : DiagramElement {
  /// <summary>Creates an edge that connects nothing yet.</summary>
  public DiagramEdge() { }

  /// <summary>Creates an edge between the nodes of two ids.</summary>
  public DiagramEdge(string source, string target, double weight = 1, bool directed = false) {
    this.Source = source;
    this.Target = target;
    this.Weight = weight;
    this.Directed = directed;
  }

  /// <summary>The <see cref="DiagramNode.Id"/> the edge starts at.</summary>
  public string Source { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The <see cref="DiagramNode.Id"/> the edge ends at.</summary>
  public string Target { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>How strong the connection is; heavier edges are drawn thicker.</summary>
  public double Weight { get; set => this.Set(ref field, value); } = 1;

  /// <summary>Whether an arrowhead marks the target.</summary>
  public bool Directed { get; set => this.Set(ref field, value); }

  /// <summary>The edge's own colour.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>The text on the edge.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  internal override DiagramHitTestElement Kind => DiagramHitTestElement.Edge;

  internal override string? Describe() {
    var ends = $"{this.Source} → {this.Target}";
    if (!string.IsNullOrEmpty(this.Label))
      ends = $"{this.Label}\n{ends}";
    return this.Weight == 1 ? ends : $"{ends}\n{DiagramNode.Number(this.Weight)}";
  }

  /// <inheritdoc/>
  public override string ToString() => $"{this.Source} → {this.Target}";
}

/// <summary>A quantity that flows from one node to another, in Sankey and chord diagrams.</summary>
public sealed class DiagramSankeyLink : DiagramElement {
  /// <summary>Creates a link that connects nothing yet.</summary>
  public DiagramSankeyLink() { }

  /// <summary>Creates a link of a value between the nodes of two ids.</summary>
  public DiagramSankeyLink(string source, string target, double value) {
    this.Source = source;
    this.Target = target;
    this.Value = value;
  }

  /// <summary>The id of the node the quantity leaves.</summary>
  public string Source { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The id of the node the quantity reaches.</summary>
  public string Target { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The quantity; links of zero or less are not drawn.</summary>
  public double Value { get; set => this.Set(ref field, value); }

  /// <summary>The link's own colour; <see langword="null"/> takes the colour of the source.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>What the tip calls the link.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  internal override DiagramHitTestElement Kind => DiagramHitTestElement.Link;

  internal override string? Describe() {
    var text = $"{this.Source} → {this.Target}\n{DiagramNode.Number(this.Value)}";
    return string.IsNullOrEmpty(this.Label) ? text : $"{this.Label}\n{text}";
  }

  /// <inheritdoc/>
  public override string ToString() => $"{this.Source} → {this.Target}: {DiagramNode.Number(this.Value)}";
}

/// <summary>
/// A node of a tree, dendrogram, organization chart, mind map or any other hierarchy. A child names its parent
/// in <see cref="ParentId"/> or stands in the parent's <see cref="Children"/>; both may be mixed.
/// </summary>
public sealed class DiagramHierarchyNode : DiagramElement {
  /// <summary>Creates a node without a name.</summary>
  public DiagramHierarchyNode() { }

  /// <summary>Creates a node below the node of <paramref name="parentId"/>, or a root without one.</summary>
  public DiagramHierarchyNode(string id, string? label = null, string? parentId = null, double value = 0) {
    this.Id = id;
    this.Label = label;
    this.ParentId = parentId;
    this.Value = value;
  }

  /// <summary>Creates a node of a value.</summary>
  public DiagramHierarchyNode(string id, string? label, double value, string? parentId = null) : this(id, label, parentId, value) { }

  /// <summary>What children refer to the node by.</summary>
  public string Id { get; set => this.Set(ref field, value ?? string.Empty); } = string.Empty;

  /// <summary>The text of the node; <see langword="null"/> shows <see cref="Id"/>.</summary>
  public string? Label { get; set => this.Set(ref field, value); }

  /// <summary>The <see cref="Id"/> of the node above, or <see langword="null"/> for a root.</summary>
  public string? ParentId { get; set => this.Set(ref field, value); }

  /// <summary>The size of the node where the type draws one.</summary>
  public double Value { get; set => this.Set(ref field, value); }

  /// <summary>The node's own colour.</summary>
  public Color? Color { get; set => this.Set(ref field, value); }

  /// <summary>Nodes below this one that need no <see cref="ParentId"/>.</summary>
  public DiagramCollection<DiagramHierarchyNode> Children => field ??= new(this.Owner);

  internal string Text => this.Label ?? this.Id;

  internal override void Attach(DiagramControl? owner) {
    base.Attach(owner);
    this.Children.Attach(owner);
  }

  internal override string? Describe() => this.Value == 0 ? this.Text : $"{this.Text}\n{DiagramNode.Number(this.Value)}";

  /// <inheritdoc/>
  public override string ToString() => this.Text;
}
