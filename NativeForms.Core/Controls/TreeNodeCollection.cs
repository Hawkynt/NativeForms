using System.Collections;

namespace Hawkynt.NativeForms;

/// <summary>
/// The children of a <see cref="TreeNode"/> (or the roots of a <see cref="TreeView"/> or
/// <see cref="TreeListView"/>). Every structural change re-parents the affected subtree and tells the
/// owning control — if one is attached — to re-flatten its visible rows and repaint. Fully usable
/// before any control or backend exists.
/// </summary>
public sealed partial class TreeNodeCollection : IReadOnlyList<TreeNode> {
  private readonly List<TreeNode> _items = [];
  private readonly TreeNode? _ownerNode;
  private readonly ITreeNodeHost? _ownerHost;

  /// <summary>Creates the child collection of a node.</summary>
  internal TreeNodeCollection(TreeNode ownerNode) => _ownerNode = ownerNode;

  /// <summary>Creates the root collection of a hosting control.</summary>
  internal TreeNodeCollection(ITreeNodeHost ownerHost) => _ownerHost = ownerHost;

  /// <summary>The number of direct children.</summary>
  public int Count => _items.Count;

  /// <summary>
  /// The child at the given index. Assigning one puts <paramref name="value"/> in the place of the node there, which
  /// leaves the collection with its subtree, as WinForms does.
  /// </summary>
  /// <exception cref="ArgumentException">The assigned node already lives in a collection.</exception>
  public TreeNode this[int index] {
    get => _items[index];
    set {
      ArgumentNullException.ThrowIfNull(value);
      if (ReferenceEquals(_items[index], value))
        return;
      if (value.OwnerCollection is not null)
        throw new ArgumentException("The node is already part of a collection; remove it first.", nameof(value));

      Detach(_items[index]);
      _items[index] = value;
      this.Attach(value, index);
      this.Host?.OnStructureChanged();
    }
  }

  /// <summary>
  /// The first child whose <see cref="TreeNode.Name"/> is <paramref name="key"/>, ignoring case, or
  /// <see langword="null"/> when none is, or the key is empty.
  /// </summary>
  public TreeNode? this[string? key] => this.IndexOfKey(key) is var index and >= 0 ? _items[index] : null;

  /// <summary>Always <see langword="false"/>: a node collection can be changed, as WinForms'.</summary>
  public bool IsReadOnly => false;

  /// <summary>The control this collection is (indirectly) attached to, or <see langword="null"/>.</summary>
  internal ITreeNodeHost? Host => _ownerNode is null ? _ownerHost : _ownerNode.Host;

  /// <summary>Appends a new node with the given label and returns it.</summary>
  public TreeNode Add(string text) => this.Add(new TreeNode(text));

  /// <summary>Appends a new node with the given key (<see cref="TreeNode.Name"/>) and label and returns it.</summary>
  public TreeNode Add(string? key, string text) => this.Add(new TreeNode(text) { Name = key! });

  /// <summary>Appends a new node with the given key, label and image index and returns it.</summary>
  public TreeNode Add(string? key, string text, int imageIndex) => this.Add(new TreeNode(text) { Name = key!, ImageIndex = imageIndex });

  /// <summary>Appends a new node with the given key, label, image and selected image index and returns it.</summary>
  public TreeNode Add(string? key, string text, int imageIndex, int selectedImageIndex)
    => this.Add(new TreeNode(text) { Name = key!, ImageIndex = imageIndex, SelectedImageIndex = selectedImageIndex });

  /// <summary>Appends a new node with the given key, label and image key and returns it.</summary>
  public TreeNode Add(string? key, string text, string? imageKey) => this.Add(new TreeNode(text) { Name = key!, ImageKey = imageKey });

  /// <summary>Appends a new node with the given key, label, image key and selected image key and returns it.</summary>
  public TreeNode Add(string? key, string text, string? imageKey, string? selectedImageKey)
    => this.Add(new TreeNode(text) { Name = key!, ImageKey = imageKey, SelectedImageKey = selectedImageKey });

  /// <summary>Appends a node and returns it.</summary>
  /// <exception cref="ArgumentException">The node already lives in a collection.</exception>
  public TreeNode Add(TreeNode node) {
    this.Insert(_items.Count, node);
    return node;
  }

  /// <summary>Appends several nodes.</summary>
  public void AddRange(IEnumerable<TreeNode> nodes) {
    ArgumentNullException.ThrowIfNull(nodes);
    foreach (var node in nodes)
      this.Add(node);
  }

  /// <summary>Inserts a node at the given index.</summary>
  /// <exception cref="ArgumentException">The node already lives in a collection.</exception>
  public void Insert(int index, TreeNode node) {
    ArgumentNullException.ThrowIfNull(node);
    if (node.OwnerCollection is not null)
      throw new ArgumentException("The node is already part of a collection; remove it first.", nameof(node));

    // A sorted tree puts the node at its place among its siblings, after any it ties with, as WinForms' AddSorted.
    if (this.Host is TreeView { Sorted: true } tree) {
      if (node.HasChildren)
        node.Nodes.SortDeep(tree.CompareNodes);
      index = this.SortedIndex(node, tree.CompareNodes);
    }

    _items.Insert(index, node);
    this.Attach(node, index);
    this.ReindexFrom(index);
    this.Host?.OnStructureChanged();
  }

  /// <summary>Inserts a new node with the given label at the given index and returns it.</summary>
  public TreeNode Insert(int index, string text) => this.InsertNew(index, new TreeNode(text));

  /// <summary>Inserts a new node with the given key and label at the given index and returns it.</summary>
  public TreeNode Insert(int index, string? key, string text) => this.InsertNew(index, new TreeNode(text) { Name = key! });

  /// <summary>Inserts a new node with the given key, label and image index at the given index and returns it.</summary>
  public TreeNode Insert(int index, string? key, string text, int imageIndex)
    => this.InsertNew(index, new TreeNode(text) { Name = key!, ImageIndex = imageIndex });

  /// <summary>Inserts a new node with the given key, label, image and selected image index at the given index and returns it.</summary>
  public TreeNode Insert(int index, string? key, string text, int imageIndex, int selectedImageIndex)
    => this.InsertNew(index, new TreeNode(text) { Name = key!, ImageIndex = imageIndex, SelectedImageIndex = selectedImageIndex });

  /// <summary>Inserts a new node with the given key, label and image key at the given index and returns it.</summary>
  public TreeNode Insert(int index, string? key, string text, string? imageKey)
    => this.InsertNew(index, new TreeNode(text) { Name = key!, ImageKey = imageKey });

  /// <summary>Inserts a new node with the given key, label, image key and selected image key at the given index and returns it.</summary>
  public TreeNode Insert(int index, string? key, string text, string? imageKey, string? selectedImageKey)
    => this.InsertNew(index, new TreeNode(text) { Name = key!, ImageKey = imageKey, SelectedImageKey = selectedImageKey });

  /// <summary>Where <paramref name="node"/> goes among these sorted siblings: after the last that does not come after it.</summary>
  private int SortedIndex(TreeNode node, Comparison<TreeNode> compare) {
    int low = 0, high = _items.Count;
    if (high > 0 && compare(_items[high - 1], node) <= 0)
      return high;

    while (low < high) {
      var middle = (low + high) / 2;
      if (compare(_items[middle], node) <= 0)
        low = middle + 1;
      else
        high = middle;
    }

    return low;
  }

  /// <summary>
  /// Sorts these nodes and every level below them. Nodes that compare equal end up in reverse order, as WinForms'
  /// selection sort leaves them.
  /// </summary>
  internal void SortDeep(Comparison<TreeNode> compare) {
    if (_items.Count > 1) {
      _items.Sort((x, y) => compare(x, y) is var order and not 0 ? order : y.SiblingIndex.CompareTo(x.SiblingIndex));
      this.ReindexFrom(0);
    }

    for (var i = 0; i < _items.Count; ++i)
      if (_items[i].HasChildren)
        _items[i].Nodes.SortDeep(compare);
  }

  private TreeNode InsertNew(int index, TreeNode node) {
    this.Insert(index, node);
    return node;
  }

  private void Attach(TreeNode node, int index) {
    node.OwnerCollection = this;
    node.SiblingIndex = index;
    node.Parent = _ownerNode;
    node.SetHost(this.Host);
  }

  /// <summary>Removes a node (and its subtree) if present.</summary>
  public bool Remove(TreeNode node) {
    ArgumentNullException.ThrowIfNull(node);
    if (!ReferenceEquals(node.OwnerCollection, this))
      return false;

    this.RemoveAt(node.SiblingIndex);
    return true;
  }

  /// <summary>Removes the node at the given index (and its subtree).</summary>
  public void RemoveAt(int index) {
    var host = this.Host;
    Detach(_items[index]);
    _items.RemoveAt(index);
    this.ReindexFrom(index);
    host?.OnStructureChanged();
    host?.OnNodeRemoved(this, index, _ownerNode);
  }

  /// <summary>Removes all children (and their subtrees).</summary>
  public void Clear() {
    if (_items.Count == 0)
      return;

    var host = this.Host;
    for (var i = 0; i < _items.Count; ++i)
      Detach(_items[i]);

    _items.Clear();
    host?.OnStructureChanged();
  }

  /// <summary>The index of the node among its siblings, or -1 if it is not a direct child.</summary>
  public int IndexOf(TreeNode node) => ReferenceEquals(node.OwnerCollection, this) ? node.SiblingIndex : -1;

  /// <summary>Whether the node is a direct child of this collection.</summary>
  public bool Contains(TreeNode node) => node is not null && ReferenceEquals(node.OwnerCollection, this);

  /// <summary>
  /// The index of the first child whose <see cref="TreeNode.Name"/> is <paramref name="key"/>, ignoring case, or -1
  /// when none is, or the key is empty.
  /// </summary>
  public int IndexOfKey(string? key) {
    if (string.IsNullOrEmpty(key))
      return -1;

    for (var i = 0; i < _items.Count; ++i)
      if (string.Equals(_items[i].Name, key, StringComparison.OrdinalIgnoreCase))
        return i;

    return -1;
  }

  /// <summary>Whether a child has the key <paramref name="key"/>, ignoring case.</summary>
  public bool ContainsKey(string? key) => this.IndexOfKey(key) >= 0;

  /// <summary>Removes the first child with the key <paramref name="key"/> (and its subtree); an unknown key does nothing.</summary>
  public void RemoveByKey(string? key) {
    var index = this.IndexOfKey(key);
    if (index >= 0)
      this.RemoveAt(index);
  }

  /// <summary>
  /// The nodes whose <see cref="TreeNode.Name"/> is <paramref name="key"/>, ignoring case: this collection's first,
  /// then, with <paramref name="searchAllChildren"/>, each child's subtree in turn, as WinForms' <c>Find</c>.
  /// </summary>
  /// <exception cref="ArgumentNullException">The key is <see langword="null"/> or empty.</exception>
  public TreeNode[] Find(string key, bool searchAllChildren) {
    if (string.IsNullOrEmpty(key))
      throw new ArgumentNullException(nameof(key), "The key to find may not be null or empty.");

    List<TreeNode> found = [];
    this.FindInto(key, searchAllChildren, found);
    return [.. found];
  }

  private void FindInto(string key, bool searchAllChildren, List<TreeNode> found) {
    for (var i = 0; i < _items.Count; ++i)
      if (string.Equals(_items[i].Name, key, StringComparison.OrdinalIgnoreCase))
        found.Add(_items[i]);

    if (!searchAllChildren)
      return;

    for (var i = 0; i < _items.Count; ++i)
      if (_items[i].HasChildren)
        _items[i].Nodes.FindInto(key, true, found);
  }

  /// <summary>Copies the children into <paramref name="array"/>, starting at <paramref name="index"/>.</summary>
  public void CopyTo(Array array, int index) {
    ArgumentNullException.ThrowIfNull(array);
    ((ICollection)_items).CopyTo(array, index);
  }

  /// <inheritdoc/>
  public IEnumerator<TreeNode> GetEnumerator() => _items.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  /// <summary>Appends this collection's nodes and, below every expanded one, its subtree — the paint order.</summary>
  internal void FlattenVisibleInto(List<TreeNode> rows) {
    for (var i = 0; i < _items.Count; ++i) {
      var node = _items[i];
      rows.Add(node);
      if (node.IsExpanded && node.HasChildren)
        node.Nodes.FlattenVisibleInto(rows);
    }
  }

  private static void Detach(TreeNode node) {
    node.OwnerCollection = null;
    node.SiblingIndex = -1;
    node.Parent = null;
    node.SetHost(null);
  }

  private void ReindexFrom(int index) {
    for (var i = index; i < _items.Count; ++i)
      _items[i].SiblingIndex = i;
  }
}
