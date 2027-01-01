using System.Drawing;

namespace Hawkynt.NativeForms.Diagrams.Renderers;

/// <summary>What the diagrams made of <see cref="DiagramControl.Nodes"/> and <see cref="DiagramControl.Edges"/> share: flow, state, activity, communication.</summary>
internal sealed class NodeChart {
  private const float _WidestText = 150;
  private const float _Beside = 6;

  private readonly DiagramLayoutContext _context;
  private readonly List<string>[] _texts;
  private readonly List<DiagramNode> _nodes;

  public BoxGraph Graph { get; }

  public IReadOnlyList<DiagramNode> Nodes => _nodes;

  /// <summary>How the edges of the diagram end.</summary>
  public DiagramArrow Arrow { get; init; } = DiagramArrow.Filled;

  /// <summary>Whether every edge has a head, not only those that ask for one.</summary>
  public bool AlwaysDirected { get; init; }

  /// <summary>Whether the names of nodes that are no symbols are underlined.</summary>
  public bool Underlined { get; init; }

  /// <summary>The least size of the nodes that are no symbols.</summary>
  public SizeF Least { get; init; }

  /// <summary>The colour of nodes without one of their own; by default their group's.</summary>
  public Func<DiagramNode, Color>? ColorOf { get; init; }

  /// <summary>What is written on an edge; its label by default.</summary>
  public Func<DiagramEdge, string?>? LabelOf { get; init; }

  public NodeChart(DiagramLayoutContext context, BoxGraph? graph = null) {
    _context = context;
    this.Graph = graph ?? new(context);
    _nodes = context.NodesOf(context.Diagram.Edges);
    _texts = new List<string>[_nodes.Count];
  }

  /// <summary>Adds the nodes, each around its text or with it beside, and the edges, and places them.</summary>
  public void Arrange(LayeredGraphDirection direction = LayeredGraphDirection.TopDown, Func<DiagramNode, int>? laneOf = null, float[]? laneWidths = null, SizeF extra = default) {
    for (var i = 0; i < _texts.Length; ++i) {
      var node = _nodes[i];
      var symbol = DiagramShapes.IsSymbol(node.Shape);
      // A symbol speaks for itself; only a name of its own is written beside it.
      _texts[i] = symbol && string.IsNullOrEmpty(node.Label) ? [] : _context.Wrap(node.Text, _context.Font, _WidestText);
      var text = _context.Measure(_texts[i], _context.Font);
      if (!symbol)
        text += extra;
      this.Graph.Add(
          node, node.Id, DiagramShapes.AtLeast(node.Shape, DiagramShapes.Around(node.Shape, text), this.Least.Width, this.Least.Height), node.Position, node.Shape,
          margin: symbol && _texts[i].Count > 0 ? text.Width + _Beside : 0, lane: laneOf?.Invoke(node) ?? 0);
    }

    foreach (var edge in _context.Diagram.Edges)
      this.Graph.Connect(edge, edge.Source, edge.Target, this.Label(edge));
    this.Graph.Arrange(direction, laneWidths);
  }

  private string? Label(DiagramEdge edge) => this.LabelOf is { } of ? of(edge) : edge.Label;

  /// <summary>Draws edges, nodes and labels. <paramref name="draw"/> may draw a node in its own way and returns where its text stands.</summary>
  public void Draw(Func<DiagramNode, RectangleF, RectangleF?>? draw = null) {
    var scene = _context.Scene;
    foreach (ref readonly var link in this.Graph.Links) {
      var edge = (DiagramEdge)link.Element;
      this.Graph.Draw(link, edge.Color ?? _context.LineColor, _context.WidthOf(edge), end: this.AlwaysDirected || edge.Directed ? this.Arrow : DiagramArrow.None);
    }

    var boxes = this.Graph.Boxes;
    for (var i = 0; i < boxes.Length; ++i) {
      var node = _nodes[i];
      var box = boxes[i].Bounds;
      _context.Occupy(box);
      this.InksOf(node, out var fill, out var stroke, out var ink);
      scene.Element = node;
      var symbol = DiagramShapes.IsSymbol(node.Shape);
      if (draw?.Invoke(node, box) is { } own)
        _context.Write(_texts[i], _context.Font, ink, own, underlined: this.Underlined);
      else {
        DiagramShapes.Draw(scene, node.Shape, box, fill, stroke);
        if (!symbol)
          _context.Write(_texts[i], _context.Font, node.Shape == DiagramNodeShape.Actor ? _context.Ink : ink, DiagramShapes.TextBox(node.Shape, box), underlined: this.Underlined);
        else if (_texts[i].Count > 0) {
          var size = _context.Measure(_texts[i], _context.Font);
          var beside = new RectangleF(box.Right + _Beside, box.Y + (box.Height - size.Height) / 2, size.Width, size.Height);
          scene.Element = null;
          scene.Rectangle(beside, _context.Background);
          scene.Element = node;
          _context.Write(_texts[i], _context.Font, _context.Ink, beside);
          _context.Occupy(beside);
        }
      }
    }

    scene.Element = null;
    this.Graph.LabelLinks();
  }

  /// <summary>How a node is filled, outlined and written on.</summary>
  public void InksOf(DiagramNode node, out Color fill, out Color stroke, out Color ink)
    => _context.Inks(node.Color, this.ColorOf?.Invoke(node) ?? (node.Group is { Length: > 0 } ? _context.ColorOf(node) : _context.Palette(0)), out fill, out stroke, out ink);
}
