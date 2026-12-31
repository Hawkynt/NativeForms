using System.Collections;
using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A titled cluster of a <see cref="GraphView"/>: a frame drawn behind the nodes whose
/// <see cref="GraphNode.Group"/> it is (and behind its child groups), which collapses into a single box —
/// edges to its members then end at that box.
/// </summary>
public sealed partial class GraphGroup {
  /// <summary>Creates a group.</summary>
  /// <param name="id">A key the application chooses.</param>
  /// <param name="title">The caption drawn in the frame's header.</param>
  public GraphGroup(string id, string? title = null) {
    this.Id = id ?? string.Empty;
    this.Title = title ?? this.Id;
  }

  /// <summary>The view this group belongs to, or <see langword="null"/> while detached.</summary>
  public GraphView? View { get; internal set; }

  /// <summary>A key the application chooses.</summary>
  public string Id { get; }

  /// <summary>The caption drawn in the frame's header.</summary>
  public string Title {
    get => field;
    set {
      if (field == value)
        return;

      field = value ?? string.Empty;
      this.View?.OnItemChanged(geometry: false);
    }
  }

  /// <summary>The group this one is nested in, or <see langword="null"/>.</summary>
  /// <exception cref="ArgumentException">The assignment would make the group its own ancestor.</exception>
  public GraphGroup? Parent {
    get => field;
    set {
      if (ReferenceEquals(field, value))
        return;

      for (var ancestor = value; ancestor is not null; ancestor = ancestor.Parent)
        if (ReferenceEquals(ancestor, this))
          throw new ArgumentException("A group cannot be nested in itself.", nameof(value));

      field = value;
      this.View?.OnItemChanged(geometry: true);
    }
  }

  /// <summary>The frame's tint; <see cref="Color.Empty"/> (the default) uses the theme accent.</summary>
  public Color Color {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.View?.OnItemChanged(geometry: false);
    }
  }

  /// <summary>Whether the group is shown as one box with its members hidden.</summary>
  public bool IsCollapsed {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      this.View?.OnGroupCollapsedChanged(this);
    }
  }

  /// <summary>Arbitrary caller data.</summary>
  public object? Tag { get; set; }

  /// <summary>The frame in graph units: around its members while expanded, the collapsed box otherwise.
  /// Empty while the group has no members or is detached.</summary>
  public RectangleF Bounds => this.View?.GroupBounds(this) ?? RectangleF.Empty;

  /// <summary>Whether this group is <paramref name="other"/> or nested in it at any depth.</summary>
  public bool IsWithin(GraphGroup other) {
    for (var group = this; group is not null; group = group.Parent)
      if (ReferenceEquals(group, other))
        return true;

    return false;
  }

  /// <summary>The outermost collapsed group among this one and its ancestors, or <see langword="null"/>.</summary>
  internal GraphGroup? CollapsedAncestor() {
    GraphGroup? outermost = null;
    for (var group = this; group is not null; group = group.Parent)
      if (group.IsCollapsed)
        outermost = group;

    return outermost;
  }

  /// <summary>The cached frame computed during the last geometry pass.</summary>
  internal RectangleF CachedBounds { get; set; }

  /// <summary>The nesting depth: 0 for a top-level group.</summary>
  internal int Depth {
    get {
      var depth = 0;
      for (var group = this.Parent; group is not null; group = group.Parent)
        ++depth;

      return depth;
    }
  }
}

/// <summary>The groups of a <see cref="GraphView"/>.</summary>
public sealed partial class GraphGroupCollection : IReadOnlyList<GraphGroup> {
  private readonly GraphView _owner;
  private readonly List<GraphGroup> _items = [];

  internal GraphGroupCollection(GraphView owner) => _owner = owner;

  /// <summary>The number of groups.</summary>
  public int Count => _items.Count;

  /// <summary>The group at the given index.</summary>
  public GraphGroup this[int index] => _items[index];

  /// <summary>Adds a group and returns it.</summary>
  /// <exception cref="ArgumentException">The group already belongs to a view.</exception>
  public GraphGroup Add(GraphGroup group) {
    ArgumentNullException.ThrowIfNull(group);
    if (group.View is not null)
      throw new ArgumentException("The group already belongs to a view.", nameof(group));

    group.View = _owner;
    _items.Add(group);
    _owner.OnItemChanged(geometry: true);
    return group;
  }

  /// <summary>Creates a group, adds it and returns it.</summary>
  public GraphGroup Add(string id, string title, GraphGroup? parent = null)
      => this.Add(new GraphGroup(id, title) { Parent = parent });

  /// <summary>Removes a group; its members and child groups move to its parent.</summary>
  public bool Remove(GraphGroup group) {
    if (group is null || !ReferenceEquals(group.View, _owner) || !_items.Remove(group))
      return false;

    foreach (var node in _owner.Nodes)
      if (ReferenceEquals(node.Group, group))
        node.Group = group.Parent;

    foreach (var child in _items)
      if (ReferenceEquals(child.Parent, group))
        child.Parent = group.Parent;

    group.View = null;
    _owner.OnItemChanged(geometry: true);
    return true;
  }

  /// <summary>The first group with the given id, or <see langword="null"/>.</summary>
  public GraphGroup? Find(string id) {
    foreach (var group in _items)
      if (group.Id == id)
        return group;

    return null;
  }

  /// <inheritdoc/>
  public List<GraphGroup>.Enumerator GetEnumerator() => _items.GetEnumerator();

  IEnumerator<GraphGroup> IEnumerable<GraphGroup>.GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
}
