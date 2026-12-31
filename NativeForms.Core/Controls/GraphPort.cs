using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>Which way data flows through a <see cref="GraphPort"/>.</summary>
public enum GraphPortDirection {
  /// <summary>An input: edges end here. Drawn on the node's left side.</summary>
  Input,

  /// <summary>An output: edges start here. Drawn on the node's right side.</summary>
  Output,
}

/// <summary>How many edges may meet at a <see cref="GraphPort"/>.</summary>
public enum GraphPortMultiplicity {
  /// <summary>Any number of edges.</summary>
  Multiple,

  /// <summary>At most one edge: the default connection rule refuses a second.</summary>
  Single,
}

/// <summary>
/// A connection point on a <see cref="GraphNode"/>: a named input or output with a type tag that decides,
/// together with <see cref="GraphView.CanConnect"/>, which ports may be wired together.
/// </summary>
public sealed partial class GraphPort {
  /// <summary>Creates a port.</summary>
  /// <param name="name">The caption drawn next to the port dot.</param>
  /// <param name="direction">Whether edges end (input) or start (output) here.</param>
  /// <param name="typeTag">What flows through the port; ports with different tags do not connect by default.</param>
  public GraphPort(string name, GraphPortDirection direction, string? typeTag = null) {
    this.Name = name ?? string.Empty;
    this.Direction = direction;
    this.TypeTag = typeTag;
  }

  /// <summary>The node this port belongs to, or <see langword="null"/> while detached.</summary>
  public GraphNode? Node { get; internal set; }

  /// <summary>The caption drawn next to the port dot.</summary>
  public string Name {
    get => field;
    set {
      if (field == value)
        return;

      field = value ?? string.Empty;
      this.Node?.Changed(geometry: false);
    }
  }

  /// <summary>Whether edges end (input) or start (output) here.</summary>
  public GraphPortDirection Direction { get; }

  /// <summary>What flows through the port (a type name, a channel kind), or <see langword="null"/> for anything.
  /// The default connection rule only joins ports whose tags are equal or where either tag is <see langword="null"/>.</summary>
  public string? TypeTag { get; set; }

  /// <summary>How many edges may meet here. Defaults to <see cref="GraphPortMultiplicity.Multiple"/>.</summary>
  public GraphPortMultiplicity Multiplicity { get; set; }

  /// <summary>The hover tip; when empty the tip shows the name and the type tag.</summary>
  public string? ToolTipText { get; set; }

  /// <summary>Arbitrary caller data.</summary>
  public object? Tag { get; set; }

  /// <summary>How many edges of the node's view end or start here.</summary>
  internal int EdgeCount { get; set; }

  /// <summary>This port's row among the ports of the same direction on its node.</summary>
  internal int Row { get; set; }
}

/// <summary>The ports of a <see cref="GraphNode"/>, inputs and outputs in the order they were added.</summary>
public sealed partial class GraphPortCollection : IReadOnlyList<GraphPort> {
  private readonly GraphNode _owner;
  private readonly List<GraphPort> _items = [];

  internal GraphPortCollection(GraphNode owner) => _owner = owner;

  /// <summary>The number of ports.</summary>
  public int Count => _items.Count;

  /// <summary>The port at the given index.</summary>
  public GraphPort this[int index] => _items[index];

  /// <summary>The number of input ports.</summary>
  public int InputCount { get; private set; }

  /// <summary>The number of output ports.</summary>
  public int OutputCount { get; private set; }

  /// <summary>Adds a port and returns it.</summary>
  /// <exception cref="ArgumentException">The port already belongs to a node.</exception>
  public GraphPort Add(GraphPort port) {
    ArgumentNullException.ThrowIfNull(port);
    if (port.Node is not null)
      throw new ArgumentException("The port already belongs to a node.", nameof(port));

    port.Node = _owner;
    _items.Add(port);
    this.Renumber();
    _owner.Changed(geometry: true);
    return port;
  }

  /// <summary>Adds an input port and returns it.</summary>
  public GraphPort AddInput(string name, string? typeTag = null) => this.Add(new GraphPort(name, GraphPortDirection.Input, typeTag));

  /// <summary>Adds an output port and returns it.</summary>
  public GraphPort AddOutput(string name, string? typeTag = null) => this.Add(new GraphPort(name, GraphPortDirection.Output, typeTag));

  /// <summary>Removes a port, and every edge attached to it when the node is in a <see cref="GraphView"/>.</summary>
  public bool Remove(GraphPort port) {
    if (!_items.Remove(port))
      return false;

    _owner.View?.Edges.RemoveAttachedTo(port);
    port.Node = null;
    this.Renumber();
    _owner.Changed(geometry: true);
    return true;
  }

  /// <summary>The first port with the given name, or <see langword="null"/>.</summary>
  public GraphPort? Find(string name) {
    foreach (var port in _items)
      if (port.Name == name)
        return port;

    return null;
  }

  /// <summary>The index of the port, or -1.</summary>
  public int IndexOf(GraphPort port) => _items.IndexOf(port);

  private void Renumber() {
    int inputs = 0, outputs = 0;
    foreach (var port in _items)
      port.Row = port.Direction == GraphPortDirection.Input ? inputs++ : outputs++;

    this.InputCount = inputs;
    this.OutputCount = outputs;
  }

  /// <inheritdoc/>
  public List<GraphPort>.Enumerator GetEnumerator() => _items.GetEnumerator();

  IEnumerator<GraphPort> IEnumerable<GraphPort>.GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
}
