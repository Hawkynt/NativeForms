using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// One box of a <see cref="GraphView"/>: a card with a header (icon, title, accent colour), a column of
/// input ports on the left and output ports on the right, and optional body text below them. Positions
/// and sizes are in graph units (logical pixels at 100 % zoom).
/// </summary>
public sealed partial class GraphNode {
  /// <summary>Creates a node.</summary>
  /// <param name="id">A key the application chooses; <see cref="GraphNodeCollection.Find"/> looks nodes up by it.</param>
  /// <param name="title">The header caption.</param>
  public GraphNode(string id, string? title = null) {
    this.Id = id ?? string.Empty;
    this.Title = title ?? this.Id;
    this.Ports = new GraphPortCollection(this);
  }

  /// <summary>The view this node belongs to, or <see langword="null"/> while detached.</summary>
  public GraphView? View { get; internal set; }

  /// <summary>A key the application chooses, unique within its view by convention.</summary>
  public string Id { get; }

  /// <summary>The header caption.</summary>
  public string Title {
    get => field;
    set {
      if (field == value)
        return;

      field = value ?? string.Empty;
      this.Changed(geometry: false);
    }
  }

  /// <summary>The icon drawn at the left of the header, or <see langword="null"/>.</summary>
  public IImage? Icon {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.Changed(geometry: false);
    }
  }

  /// <summary>The header's accent colour; <see cref="Color.Empty"/> (the default) uses the theme accent.</summary>
  public Color Accent {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed(geometry: false);
    }
  }

  /// <summary>Text drawn below the ports, one line per <c>\n</c>, or <see langword="null"/>.</summary>
  public string? BodyText {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.BodyLines = CountLines(value);
      this.Changed(geometry: true);
    }
  }

  /// <summary>The number of lines of <see cref="BodyText"/>.</summary>
  internal int BodyLines { get; private set; }

  /// <summary>The node's input and output ports.</summary>
  public GraphPortCollection Ports { get; }

  /// <summary>The top-left corner in graph units.</summary>
  public PointF Position {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed(geometry: true);
    }
  }

  /// <summary>The size in graph units; <see cref="SizeF.Empty"/> (the default) sizes the node from its
  /// header, port rows and body lines, <see cref="GraphView.DefaultNodeWidth"/> wide.</summary>
  public SizeF Size {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed(geometry: true);
    }
  }

  /// <summary>The group this node is drawn inside, or <see langword="null"/>.</summary>
  public GraphGroup? Group {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      field = value;
      this.Changed(geometry: true);
    }
  }

  /// <summary>The hover tip, or <see langword="null"/> for none.</summary>
  public string? ToolTipText { get; set; }

  /// <summary>Arbitrary caller data.</summary>
  public object? Tag { get; set; }

  /// <summary>Whether the node is selected. Setting it on a node in a view raises
  /// <see cref="GraphView.SelectionChanged"/>.</summary>
  public bool Selected {
    get => this.IsSelectedFlag;
    set {
      if (this.View is { } view)
        view.SetSelected(this, value);
      else
        this.IsSelectedFlag = value;
    }
  }

  /// <summary>Whether the node is part of the path set by <see cref="GraphView.HighlightPath"/>.</summary>
  public bool IsHighlighted { get; internal set; }

  /// <summary>Whether the node is on screen: no group it sits in is collapsed.</summary>
  public bool IsVisible => this.Group?.CollapsedAncestor() is null;

  /// <summary>The node's rectangle in graph units.</summary>
  public RectangleF Bounds => new(this.Position, this.EffectiveSize);

  internal bool IsSelectedFlag { get; set; }

  /// <summary>The size actually used: <see cref="Size"/>, or the automatic one.</summary>
  internal SizeF EffectiveSize {
    get {
      if (this.Size.Width > 0 && this.Size.Height > 0)
        return this.Size;

      var rows = Math.Max(this.Ports.InputCount, this.Ports.OutputCount);
      var height = GraphView.HeaderHeight + (rows * GraphView.PortRowHeight) + (this.BodyLines * GraphView.BodyLineHeight) + GraphView.NodePadding;
      var width = this.View?.DefaultNodeWidth ?? GraphView.DefaultNodeWidthValue;
      return new SizeF(this.Size.Width > 0 ? this.Size.Width : width, this.Size.Height > 0 ? this.Size.Height : height);
    }
  }

  /// <summary>The centre of a port's dot in graph units.</summary>
  public PointF GetPortLocation(GraphPort port) {
    ArgumentNullException.ThrowIfNull(port);
    if (!ReferenceEquals(port.Node, this))
      throw new ArgumentException("The port belongs to another node.", nameof(port));

    var size = this.EffectiveSize;
    var y = this.Position.Y + GraphView.HeaderHeight + (port.Row * GraphView.PortRowHeight) + (GraphView.PortRowHeight / 2f);
    var x = port.Direction == GraphPortDirection.Input ? this.Position.X : this.Position.X + size.Width;
    return new PointF(x, y);
  }

  internal void Changed(bool geometry) => this.View?.OnItemChanged(geometry);

  private static int CountLines(string? text) {
    if (string.IsNullOrEmpty(text))
      return 0;

    var lines = 1;
    foreach (var c in text)
      if (c == '\n')
        ++lines;

    return lines;
  }
}

/// <summary>The nodes of a <see cref="GraphView"/>, in paint order (later nodes are drawn on top).</summary>
public sealed partial class GraphNodeCollection : IReadOnlyList<GraphNode> {
  private readonly GraphView _owner;
  private readonly List<GraphNode> _items = [];
  private Dictionary<string, GraphNode>? _byId;

  internal GraphNodeCollection(GraphView owner) => _owner = owner;

  /// <summary>The number of nodes.</summary>
  public int Count => _items.Count;

  /// <summary>The node at the given index.</summary>
  public GraphNode this[int index] => _items[index];

  /// <summary>Adds a node and returns it.</summary>
  /// <exception cref="ArgumentException">The node already belongs to a view.</exception>
  public GraphNode Add(GraphNode node) {
    ArgumentNullException.ThrowIfNull(node);
    if (node.View is not null)
      throw new ArgumentException("The node already belongs to a view.", nameof(node));

    node.View = _owner;
    _items.Add(node);
    _byId?.TryAdd(node.Id, node);
    _owner.OnItemChanged(geometry: true);
    return node;
  }

  /// <summary>Creates a node with the given id and title, adds it at <paramref name="position"/> and returns it.</summary>
  public GraphNode Add(string id, string title, PointF position = default)
      => this.Add(new GraphNode(id, title) { Position = position });

  /// <summary>Adds several nodes.</summary>
  public void AddRange(params GraphNode[] nodes) {
    ArgumentNullException.ThrowIfNull(nodes);
    foreach (var node in nodes)
      this.Add(node);
  }

  /// <summary>Removes a node together with every edge attached to it.</summary>
  public bool Remove(GraphNode node) {
    if (node is null || !ReferenceEquals(node.View, _owner) || !_items.Remove(node))
      return false;

    _owner.Edges.RemoveAttachedTo(node);
    if (_byId is { } byId && byId.TryGetValue(node.Id, out var indexed) && ReferenceEquals(indexed, node))
      _byId = null;

    var wasSelected = node.IsSelectedFlag;
    node.IsSelectedFlag = false;
    node.IsHighlighted = false;
    node.View = null;
    _owner.OnNodeRemoved(node, wasSelected);
    return true;
  }

  /// <summary>Removes every node and every edge.</summary>
  public void Clear() {
    if (_items.Count == 0)
      return;

    _owner.Edges.Clear();
    var hadSelection = false;
    foreach (var node in _items) {
      hadSelection |= node.IsSelectedFlag;
      node.IsSelectedFlag = false;
      node.IsHighlighted = false;
      node.View = null;
    }

    _items.Clear();
    _byId = null;
    _owner.OnNodesCleared(hadSelection);
  }

  /// <summary>The first node with the given <see cref="GraphNode.Id"/>, or <see langword="null"/>.</summary>
  public GraphNode? Find(string id) {
    if (_byId is null) {
      _byId = new Dictionary<string, GraphNode>(_items.Count, StringComparer.Ordinal);
      foreach (var item in _items)
        _byId.TryAdd(item.Id, item);
    }

    return _byId.TryGetValue(id, out var node) ? node : null;
  }

  /// <summary>Whether the node is in this collection.</summary>
  public bool Contains(GraphNode node) => node is not null && ReferenceEquals(node.View, _owner);

  /// <summary>The index of the node, or -1.</summary>
  public int IndexOf(GraphNode node) => _items.IndexOf(node);

  /// <inheritdoc/>
  public List<GraphNode>.Enumerator GetEnumerator() => _items.GetEnumerator();

  IEnumerator<GraphNode> IEnumerable<GraphNode>.GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
}
