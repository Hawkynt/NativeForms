using System.Collections;
using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>Which ends of a <see cref="GraphEdge"/> carry an arrowhead.</summary>
[Flags]
public enum GraphArrowheads {
  /// <summary>No arrowhead.</summary>
  None = 0,

  /// <summary>An arrowhead where the edge ends (the default).</summary>
  Target = 1,

  /// <summary>An arrowhead where the edge starts.</summary>
  Source = 2,

  /// <summary>Arrowheads at both ends.</summary>
  Both = Target | Source,
}

/// <summary>
/// A directed connection of a <see cref="GraphView"/>: from an output port to an input port, or from node
/// to node when the graph has no ports (a call or dependency graph).
/// </summary>
public sealed partial class GraphEdge {
  /// <summary>Creates an edge from an output port to an input port.</summary>
  /// <exception cref="ArgumentException">A port is not attached to a node.</exception>
  public GraphEdge(GraphPort source, GraphPort target) {
    ArgumentNullException.ThrowIfNull(source);
    ArgumentNullException.ThrowIfNull(target);
    this.Source = source.Node ?? throw new ArgumentException("The port is not attached to a node.", nameof(source));
    this.Target = target.Node ?? throw new ArgumentException("The port is not attached to a node.", nameof(target));
    this.SourcePort = source;
    this.TargetPort = target;
  }

  /// <summary>Creates an edge from node to node.</summary>
  public GraphEdge(GraphNode source, GraphNode target) {
    this.Source = source ?? throw new ArgumentNullException(nameof(source));
    this.Target = target ?? throw new ArgumentNullException(nameof(target));
  }

  /// <summary>The view this edge belongs to, or <see langword="null"/> while detached.</summary>
  public GraphView? View { get; internal set; }

  /// <summary>The node the edge starts at.</summary>
  public GraphNode Source { get; }

  /// <summary>The node the edge ends at.</summary>
  public GraphNode Target { get; }

  /// <summary>The output port the edge starts at, or <see langword="null"/> for a node-to-node edge.</summary>
  public GraphPort? SourcePort { get; }

  /// <summary>The input port the edge ends at, or <see langword="null"/> for a node-to-node edge.</summary>
  public GraphPort? TargetPort { get; }

  /// <summary>Text drawn at the middle of the edge, or <see langword="null"/>.</summary>
  public string? Label {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>The stroke pattern: <see cref="DashStyle.Solid"/>, <see cref="DashStyle.Dash"/> or <see cref="DashStyle.Dot"/>.</summary>
  public DashStyle LineStyle {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>Which ends carry an arrowhead. Defaults to <see cref="GraphArrowheads.Target"/>.</summary>
  public GraphArrowheads Arrowheads {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  } = GraphArrowheads.Target;

  /// <summary>The stroke colour; <see cref="Color.Empty"/> (the default) uses the theme's text colour.</summary>
  public Color Color {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.Changed();
    }
  }

  /// <summary>
  /// The bend points between the two ends, in graph units, as a layout routed them; <see langword="null"/>
  /// or empty draws the edge directly between its ends. Dragging either end node clears it.
  /// </summary>
  public PointF[]? Route {
    get => field;
    set {
      field = value;
      this.Changed();
    }
  }

  /// <summary>The hover tip, or <see langword="null"/> for none.</summary>
  public string? ToolTipText { get; set; }

  /// <summary>Arbitrary caller data.</summary>
  public object? Tag { get; set; }

  /// <summary>Whether the edge is selected. Setting it on an edge in a view raises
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

  /// <summary>Whether the edge is part of the path set by <see cref="GraphView.HighlightPath"/>.</summary>
  public bool IsHighlighted { get; internal set; }

  internal bool IsSelectedFlag { get; set; }

  /// <summary>Whether the edge touches <paramref name="node"/> at either end.</summary>
  public bool Touches(GraphNode node) => ReferenceEquals(this.Source, node) || ReferenceEquals(this.Target, node);

  private void Changed() => this.View?.OnItemChanged(geometry: false);
}

/// <summary>The edges of a <see cref="GraphView"/>.</summary>
public sealed partial class GraphEdgeCollection : IReadOnlyList<GraphEdge> {
  private readonly GraphView _owner;
  private readonly List<GraphEdge> _items = [];

  internal GraphEdgeCollection(GraphView owner) => _owner = owner;

  /// <summary>The number of edges.</summary>
  public int Count => _items.Count;

  /// <summary>The edge at the given index.</summary>
  public GraphEdge this[int index] => _items[index];

  /// <summary>Adds an edge whose ends are nodes of this view and returns it.</summary>
  /// <exception cref="ArgumentException">The edge already belongs to a view, or an end is not in this view.</exception>
  public GraphEdge Add(GraphEdge edge) {
    ArgumentNullException.ThrowIfNull(edge);
    if (edge.View is not null)
      throw new ArgumentException("The edge already belongs to a view.", nameof(edge));
    if (!ReferenceEquals(edge.Source.View, _owner) || !ReferenceEquals(edge.Target.View, _owner))
      throw new ArgumentException("Both ends of the edge must be nodes of this view.", nameof(edge));

    edge.View = _owner;
    _items.Add(edge);
    if (edge.SourcePort is { } source)
      ++source.EdgeCount;
    if (edge.TargetPort is { } target)
      ++target.EdgeCount;

    _owner.OnItemChanged(geometry: false);
    return edge;
  }

  /// <summary>Connects an output port to an input port and returns the new edge.</summary>
  public GraphEdge Add(GraphPort source, GraphPort target) => this.Add(new GraphEdge(source, target));

  /// <summary>Connects two nodes and returns the new edge.</summary>
  public GraphEdge Add(GraphNode source, GraphNode target) => this.Add(new GraphEdge(source, target));

  /// <summary>Removes an edge.</summary>
  public bool Remove(GraphEdge edge) {
    if (edge is null || !ReferenceEquals(edge.View, _owner) || !_items.Remove(edge))
      return false;

    this.Detach(edge);
    _owner.OnItemChanged(geometry: false);
    return true;
  }

  /// <summary>Removes every edge.</summary>
  public void Clear() {
    if (_items.Count == 0)
      return;

    foreach (var edge in _items)
      this.Detach(edge);

    _items.Clear();
    _owner.OnItemChanged(geometry: false);
  }

  /// <summary>Whether an edge already joins exactly these two ports.</summary>
  public bool Contains(GraphPort source, GraphPort target) {
    foreach (var edge in _items)
      if (ReferenceEquals(edge.SourcePort, source) && ReferenceEquals(edge.TargetPort, target))
        return true;

    return false;
  }

  /// <summary>Whether the edge is in this collection.</summary>
  public bool Contains(GraphEdge edge) => edge is not null && ReferenceEquals(edge.View, _owner);

  /// <summary>The number of edges attached to the port.</summary>
  public int CountAttachedTo(GraphPort port) => port is not null && ReferenceEquals(port.Node?.View, _owner) ? port.EdgeCount : 0;

  /// <summary>The index of the edge, or -1.</summary>
  public int IndexOf(GraphEdge edge) => _items.IndexOf(edge);

  internal void RemoveAttachedTo(GraphNode node) {
    for (var i = _items.Count - 1; i >= 0; --i)
      if (_items[i].Touches(node)) {
        this.Detach(_items[i]);
        _items.RemoveAt(i);
      }
  }

  internal void RemoveAttachedTo(GraphPort port) {
    for (var i = _items.Count - 1; i >= 0; --i)
      if (ReferenceEquals(_items[i].SourcePort, port) || ReferenceEquals(_items[i].TargetPort, port)) {
        this.Detach(_items[i]);
        _items.RemoveAt(i);
      }
  }

  private void Detach(GraphEdge edge) {
    if (edge.IsSelectedFlag)
      _owner.NoteSelectionLost();

    edge.IsSelectedFlag = false;
    edge.IsHighlighted = false;
    edge.View = null;
    if (edge.SourcePort is { } source)
      --source.EdgeCount;
    if (edge.TargetPort is { } target)
      --target.EdgeCount;
  }

  /// <inheritdoc/>
  public List<GraphEdge>.Enumerator GetEnumerator() => _items.GetEnumerator();

  IEnumerator<GraphEdge> IEnumerable<GraphEdge>.GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
}
