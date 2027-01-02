using System.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>
/// A single node in a <see cref="TreeView"/> or <see cref="TreeListView"/>: a label, optional icons
/// and check state, and a <see cref="Nodes"/> collection of children. Nodes are plain data until
/// their control is realized — they can be built, nested and expanded long before (or without) a
/// backend existing, exactly like their Windows Forms namesake.
/// </summary>
public class TreeNode {
  private TreeNodeCollection? _nodes;
  private ITreeNodeHost? _host;
  private Func<TreeNode, IEnumerable<TreeNode>>? _childLoader;
  private bool _childrenLoaded;

  /// <summary>
  /// The rarely set per-node presentation, allocated on first assignment so a plain node pays one
  /// reference instead of two colours and a string.
  /// </summary>
  private sealed class Style {
    public Color ForeColor;
    public Color BackColor;
    public string ToolTipText = string.Empty;
    public int StateImageIndex = -1;
    public string? StateImageKey;
    public Drawing.Font? NodeFont;
    public ContextMenuStrip? ContextMenuStrip;

    public Style Clone() => (Style)this.MemberwiseClone();
  }

  private Style? _style;

  /// <summary>Creates a node with an empty label.</summary>
  public TreeNode() { }

  /// <summary>Creates a node with the given label.</summary>
  public TreeNode(string text) => this.Text = text;

  /// <summary>Creates a node with the given label and children, as WinForms' designer writes nested nodes.</summary>
  /// <exception cref="ArgumentException">A child already lives in a collection.</exception>
  public TreeNode(string text, TreeNode[] children) : this(text) => this.Nodes.AddRange(children);

  /// <summary>Creates a node with the given label, image index and selected image index.</summary>
  public TreeNode(string text, int imageIndex, int selectedImageIndex) : this(text) {
    this.ImageIndex = imageIndex;
    this.SelectedImageIndex = selectedImageIndex;
  }

  /// <summary>Creates a node with the given label, image index, selected image index and children.</summary>
  /// <exception cref="ArgumentException">A child already lives in a collection.</exception>
  public TreeNode(string text, int imageIndex, int selectedImageIndex, TreeNode[] children) : this(text, imageIndex, selectedImageIndex)
    => this.Nodes.AddRange(children);

  /// <summary>
  /// The node's key, as WinForms' <c>Name</c>: what <see cref="TreeNodeCollection.this[string]"/>,
  /// <see cref="TreeNodeCollection.Find"/> and the other keyed collection members look nodes up by, ignoring case.
  /// Empty (the default) is no key; <see langword="null"/> is normalized to empty. It is never painted.
  /// </summary>
  public string Name {
    get => field;
    set => field = value ?? string.Empty;
  } = string.Empty;

  /// <summary>The node's label.</summary>
  public string Text {
    get => field;
    set {
      value ??= string.Empty;
      if (field == value)
        return;

      field = value;
      _host?.Invalidate();
    }
  } = string.Empty;

  /// <summary>The label's text colour, or <see cref="Color.Empty"/> (the default) for the tree's
  /// <see cref="Control.ForeColor"/>. A selected node paints in the selection colours instead.</summary>
  public Color ForeColor {
    get => _style?.ForeColor ?? Color.Empty;
    set {
      if (this.ForeColor == value)
        return;

      (_style ??= new()).ForeColor = value;
      _host?.Invalidate();
    }
  }

  /// <summary>The fill behind the label, or <see cref="Color.Empty"/> (the default) for none. A
  /// selected node paints in the selection colours instead.</summary>
  public Color BackColor {
    get => _style?.BackColor ?? Color.Empty;
    set {
      if (this.BackColor == value)
        return;

      (_style ??= new()).BackColor = value;
      _host?.Invalidate();
    }
  }

  /// <summary>The tip shown while the pointer rests on the node, when the tree's
  /// <see cref="TreeView.ShowNodeToolTips"/> is on. Empty (the default) shows none; <see langword="null"/>
  /// is normalized to empty.</summary>
  public string ToolTipText {
    get => _style?.ToolTipText ?? string.Empty;
    set {
      value ??= string.Empty;
      if (value.Length == 0 && _style is null)
        return;

      (_style ??= new()).ToolTipText = value;
    }
  }

  /// <summary>The font of the node's label, or <see langword="null"/> (the default) for the tree's
  /// <see cref="Control.Font"/>, as WinForms' <c>NodeFont</c>. The row keeps the tree's height.</summary>
  public Drawing.Font? NodeFont {
    get => _style?.NodeFont;
    set {
      if (Nullable.Equals(this.NodeFont, value))
        return;

      (_style ??= new()).NodeFont = value;
      _host?.Invalidate();
    }
  }

  /// <summary>The menu a right-click on the node's row opens instead of the tree's <see cref="Control.ContextMenuStrip"/>,
  /// or <see langword="null"/> (the default) for the tree's.</summary>
  public virtual ContextMenuStrip? ContextMenuStrip {
    get => _style?.ContextMenuStrip;
    set {
      if (value is null && _style is null)
        return;

      (_style ??= new()).ContextMenuStrip = value;
    }
  }

  /// <summary>Arbitrary caller data associated with the node.</summary>
  public object? Tag { get; set; }

  /// <summary>The image-list index of the node's icon, or -1 for none.</summary>
  public int ImageIndex {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _host?.Invalidate();
    }
  } = -1;

  /// <summary>The key of the node's icon in the owning tree's <c>ImageList</c>, used when
  /// <see cref="ImageIndex"/> is unset (&lt; 0). The index takes precedence when both are set.</summary>
  public string? ImageKey {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _host?.Invalidate();
    }
  }

  /// <summary>The icon index used while the node is selected, or -1 to reuse <see cref="ImageIndex"/>.</summary>
  public int SelectedImageIndex {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _host?.Invalidate();
    }
  } = -1;

  /// <summary>The key of the icon shown while selected, used when <see cref="SelectedImageIndex"/> is
  /// unset (&lt; 0). The index takes precedence when both are set.</summary>
  public string? SelectedImageKey {
    get => field;
    set {
      if (field == value)
        return;

      field = value;
      _host?.Invalidate();
    }
  }

  /// <summary>The concrete icon index for this node, resolving the selected pair first when
  /// <paramref name="selected"/> and falling back to the normal image, all against <paramref name="images"/>.</summary>
  internal int ResolveIconIndex(ImageList? images, bool selected) {
    if (selected) {
      var chosen = ImageList.ResolveIndex(images, this.SelectedImageIndex, this.SelectedImageKey);
      if (chosen >= 0)
        return chosen;
    }

    return ImageList.ResolveIndex(images, this.ImageIndex, this.ImageKey);
  }

  /// <summary>
  /// The concrete icon index for this node with the tree's defaults behind its own images: while
  /// <paramref name="selected"/> the node's selected image, then the tree's; otherwise (or when neither is
  /// set) the node's image, then the tree's. Each pair prefers its index over its key.
  /// </summary>
  internal int ResolveIconIndex(ImageList? images, bool selected, in TreeImageDefaults defaults) {
    if (selected) {
      var chosen = ImageList.ResolveIndex(images, this.SelectedImageIndex, this.SelectedImageKey);
      if (chosen < 0)
        chosen = ImageList.ResolveIndex(images, defaults.SelectedImageIndex, defaults.SelectedImageKey);

      if (chosen >= 0)
        return chosen;
    }

    var index = ImageList.ResolveIndex(images, this.ImageIndex, this.ImageKey);
    return index >= 0 ? index : ImageList.ResolveIndex(images, defaults.ImageIndex, defaults.ImageKey);
  }

  /// <summary>The index of the node's state image in the tree's <see cref="TreeView.StateImageList"/>, or -1
  /// (the default) for none. With <see cref="TreeView.CheckBoxes"/> on, the state list's first two images show
  /// the check state instead.</summary>
  public int StateImageIndex {
    get => _style?.StateImageIndex ?? -1;
    set {
      if (this.StateImageIndex == value)
        return;

      (_style ??= new()).StateImageIndex = value;
      _host?.Invalidate();
    }
  }

  /// <summary>The key of the node's state image, used when <see cref="StateImageIndex"/> is unset (&lt; 0).</summary>
  public string? StateImageKey {
    get => _style?.StateImageKey;
    set {
      if (this.StateImageKey == value)
        return;

      (_style ??= new()).StateImageKey = value;
      _host?.Invalidate();
    }
  }

  /// <summary>
  /// The labels from the root down to this node, joined by the tree's <see cref="TreeView.PathSeparator"/>
  /// (a backslash for a node of another control or one that is not attached), as WinForms' <c>FullPath</c>.
  /// </summary>
  public string FullPath {
    get {
      if (this.Parent is null)
        return this.Text;

      var separator = (_host as TreeView)?.PathSeparator ?? TreeView.DefaultPathSeparator;
      var builder = new System.Text.StringBuilder();
      this.AppendPath(builder, separator);
      return builder.ToString();
    }
  }

  private void AppendPath(System.Text.StringBuilder builder, string separator) {
    if (this.Parent is { } parent) {
      parent.AppendPath(builder, separator);
      builder.Append(separator);
    }

    builder.Append(this.Text);
  }

  /// <summary>
  /// Whether the node's check box is ticked. On an attached control changing it raises the
  /// cancelable <see cref="TreeView.BeforeCheck"/> first — a veto keeps the current state — and
  /// <see cref="TreeView.AfterCheck"/> afterwards; detached nodes just flip the state.
  /// </summary>
  public bool Checked {
    get => field;
    set {
      if (field == value)
        return;

      var host = _host;
      if (host is not null) {
        var e = new TreeViewCancelEventArgs(this, false, TreeGesture.Current);
        host.OnBeforeCheck(e);
        if (e.Cancel)
          return;
      }

      field = value;
      host?.OnNodeChecked(this);
    }
  }

  /// <summary>Whether the node's children are currently shown.</summary>
  public bool IsExpanded { get; private set; }

  /// <summary>The child nodes, created on first access.</summary>
  public TreeNodeCollection Nodes => _nodes ??= new(this);

  /// <summary>The parent node, or <see langword="null"/> for a root node.</summary>
  public TreeNode? Parent { get; internal set; }

  /// <summary>The tree this node is attached to, or <see langword="null"/> while detached.</summary>
  public TreeView? TreeView => _host as TreeView;

  /// <summary>The zero-based depth of the node: 0 for roots, parent level + 1 below.</summary>
  public int Level {
    get {
      var level = 0;
      for (var node = this.Parent; node is not null; node = node.Parent)
        ++level;

      return level;
    }
  }

  /// <summary>The node's position among its siblings, as WinForms' <c>Index</c>; 0 for a node in no collection.</summary>
  public int Index => this.OwnerCollection is null ? 0 : this.SiblingIndex;

  /// <summary>The first child, or <see langword="null"/> for a node without children.</summary>
  public TreeNode? FirstNode => _nodes is { Count: > 0 } nodes ? nodes[0] : null;

  /// <summary>The last child, or <see langword="null"/> for a node without children.</summary>
  public TreeNode? LastNode => _nodes is { Count: > 0 } nodes ? nodes[^1] : null;

  /// <summary>The sibling after this node, or <see langword="null"/> for the last one or a node in no collection.</summary>
  public TreeNode? NextNode => this.HasNextSibling ? this.OwnerCollection![this.SiblingIndex + 1] : null;

  /// <summary>The sibling before this node, or <see langword="null"/> for the first one or a node in no collection.</summary>
  public TreeNode? PrevNode => this.OwnerCollection is not null && this.HasPreviousSibling ? this.OwnerCollection[this.SiblingIndex - 1] : null;

  /// <summary>
  /// The node shown after this one, as WinForms' <c>NextVisibleNode</c>: the first child of an expanded node, else
  /// the next sibling of the node or of its nearest ancestor that has one; <see langword="null"/> at the end.
  /// </summary>
  public TreeNode? NextVisibleNode {
    get {
      if (this.IsExpanded && this.FirstNode is { } child)
        return child;

      for (var node = this; node is not null; node = node.Parent)
        if (node.NextNode is { } next)
          return next;

      return null;
    }
  }

  /// <summary>
  /// The node shown before this one, as WinForms' <c>PrevVisibleNode</c>: the deepest shown descendant of the
  /// previous sibling, else the parent; <see langword="null"/> for the first node.
  /// </summary>
  public TreeNode? PrevVisibleNode {
    get {
      if (this.PrevNode is not { } previous)
        return this.Parent;

      while (previous.IsExpanded && previous.LastNode is { } last)
        previous = last;

      return previous;
    }
  }

  /// <summary>Whether the node is its control's selected node.</summary>
  public bool IsSelected => _host is { } host && ReferenceEquals(host.SelectedNode, this);

  /// <summary>Whether the node is on a row its tree shows now: attached, every ancestor expanded and scrolled into view.</summary>
  public bool IsVisible => !this.Bounds.IsEmpty;

  /// <summary>
  /// The client-space rectangle of the node's label in its <see cref="TreeView"/>, as WinForms' <c>Bounds</c>;
  /// empty when the node is not on a shown row.
  /// </summary>
  public Rectangle Bounds => (_host as TreeView)?.GetNodeTextBounds(this) ?? Rectangle.Empty;

  /// <summary>Whether its tree is renaming this node.</summary>
  public bool IsEditing => (_host as TreeView)?.EditNode == this;

  /// <summary>Starts renaming the node in its tree, as <see cref="TreeView.BeginEdit(TreeNode)"/>; a no-op for a node outside a tree.</summary>
  /// <exception cref="InvalidOperationException">The tree's <see cref="TreeView.LabelEdit"/> is off.</exception>
  public void BeginEdit() => (_host as TreeView)?.BeginEdit(this);

  /// <summary>Ends renaming the node, committing the text unless <paramref name="cancel"/>; a no-op while it is not being renamed.</summary>
  public void EndEdit(bool cancel) {
    if (this.IsEditing)
      this.TreeView!.EndEdit(cancel);
  }

  /// <summary>Removes the node, with its children, from the collection it is in; a no-op for a node in no collection.</summary>
  public void Remove() => this.OwnerCollection?.Remove(this);

  /// <summary>How many children the node has, or with <paramref name="includeSubTrees"/> how many descendants.</summary>
  public int GetNodeCount(bool includeSubTrees) {
    if (_nodes is not { } nodes)
      return 0;

    var count = nodes.Count;
    if (includeSubTrees)
      for (var i = 0; i < nodes.Count; ++i)
        count += nodes[i].GetNodeCount(true);

    return count;
  }

  /// <summary>
  /// A copy of the node and, copied in turn, of all its children, as WinForms' <c>Clone</c>: its label, key, images,
  /// colours, font, tip, menu, check state and <see cref="Tag"/> (the same object). The copy is in no collection and
  /// starts collapsed; a child loader that has not run yet is not copied.
  /// </summary>
  /// <remarks>The copy of a derived node is of that class, made by <see cref="CreateCloneInstance"/>.</remarks>
  public virtual TreeNode Clone() {
    var copy = this.CreateCloneInstance();
    copy.Text = this.Text;
    copy.Name = this.Name;
    copy.ImageIndex = this.ImageIndex;
    copy.ImageKey = this.ImageKey;
    copy.SelectedImageIndex = this.SelectedImageIndex;
    copy.SelectedImageKey = this.SelectedImageKey;
    copy.Checked = this.Checked;
    copy.Tag = this.Tag;
    copy._style = _style?.Clone();
    if (_nodes is { Count: > 0 } nodes)
      for (var i = 0; i < nodes.Count; ++i)
        copy.Nodes.Add(nodes[i].Clone());

    return copy;
  }

  /// <summary>
  /// The node <see cref="Clone"/> fills: of this node's class, in no collection, without children and collapsed. Here it
  /// has the fields of a derived class as they are, the subscribers of its own events among them. Windows Forms runs the
  /// class's parameterless constructor instead; a class that wants that returns <c>new</c> of itself. For a class
  /// without a public one Windows Forms throws; here the copy is made all the same.
  /// </summary>
  protected virtual TreeNode CreateCloneInstance() {
    var copy = (TreeNode)this.MemberwiseClone();
    copy._host = null;
    copy._nodes = null;
    copy._childLoader = null;
    copy._childrenLoaded = false;
    copy.OwnerCollection = null;
    copy.SiblingIndex = -1;
    copy.Parent = null;
    copy.IsExpanded = false;
    return copy;
  }

  /// <summary>The control this node is attached to, or <see langword="null"/> while detached.</summary>
  internal ITreeNodeHost? Host => _host;

  /// <summary>The collection this node currently lives in, or <see langword="null"/> while detached.</summary>
  internal TreeNodeCollection? OwnerCollection { get; set; }

  /// <summary>The node's index among its siblings, maintained by the owning collection.</summary>
  internal int SiblingIndex { get; set; } = -1;

  /// <summary>Whether the node has at least one child (without forcing <see cref="Nodes"/> into
  /// existence) — or an unrun lazy loader, so a not-yet-populated node still paints as expandable.</summary>
  internal bool HasChildren => _nodes is { Count: > 0 } || (_childLoader is not null && !_childrenLoaded);

  /// <summary>
  /// Registers a delegate that supplies this node's children the first time it is expanded — the lazy
  /// "populate on demand" idiom for large or <em>virtual</em> trees (a filesystem folder, an archive
  /// entry, a remote listing). The node paints as expandable straight away; on its first expansion the
  /// loader runs, the nodes it yields are appended, and it is never called again. Passing
  /// <see langword="null"/> clears it, and clearing re-arms a fresh loader set afterwards.
  /// </summary>
  public void SetChildLoader(Func<TreeNode, IEnumerable<TreeNode>>? loader) {
    _childLoader = loader;
    _childrenLoaded = false;
    _host?.OnStructureChanged(); // the expand glyph may appear or disappear
  }

  /// <summary>Runs the lazy child loader once, appending whatever it yields.</summary>
  private void EnsureChildrenLoaded() {
    if (_childLoader is null || _childrenLoaded)
      return;

    _childrenLoaded = true; // set first, so a re-entrant expand from within the loader does not recurse
    var loader = _childLoader;
    foreach (var child in loader(this))
      this.Nodes.Add(child);
  }

  /// <summary>Whether a sibling precedes this node.</summary>
  internal bool HasPreviousSibling => this.SiblingIndex > 0;

  /// <summary>Whether a sibling follows this node.</summary>
  internal bool HasNextSibling => this.OwnerCollection is not null && this.SiblingIndex < this.OwnerCollection.Count - 1;

  /// <summary>
  /// Shows the node's children. On an attached control this raises <see cref="TreeView.BeforeExpand"/>
  /// (cancelable) and <see cref="TreeView.AfterExpand"/>; detached nodes just flip the state.
  /// </summary>
  public void Expand() {
    if (this.IsExpanded)
      return;

    var host = _host;
    if (host is null) {
      this.EnsureChildrenLoaded();
      this.IsExpanded = true;
      return;
    }

    var e = new TreeViewCancelEventArgs(this, false, TreeViewAction.Expand);
    host.OnBeforeExpand(e);
    if (e.Cancel)
      return;

    this.EnsureChildrenLoaded();
    this.IsExpanded = true;
    host.OnStructureChanged();
    host.OnAfterExpand(new TreeViewEventArgs(this, TreeViewAction.Expand));
  }

  /// <summary>Shows the node and its entire subtree, expanding every descendant that has children.</summary>
  public void ExpandAll() {
    if (this.HasChildren)
      this.Expand();
    if (!this.IsExpanded || _nodes is null)
      return;

    for (var i = 0; i < _nodes.Count; ++i)
      _nodes[i].ExpandAll();
  }

  /// <summary>
  /// Raises the expand events of the nodes expanded before the tree was shown, as Windows Forms does: the last sibling
  /// first and children before their parent. A handler can still veto.
  /// </summary>
  internal void TellExpanded() {
    if (_nodes is { } nodes)
      for (var i = nodes.Count - 1; i >= 0; --i)
        if (i < nodes.Count) // a handler may take nodes out
          nodes[i].TellExpanded();

    if (!this.IsExpanded || !this.HasChildren)
      return;

    this.IsExpanded = false;
    this.Expand();
  }

  /// <summary>
  /// Hides the node's children. On an attached control this raises <see cref="TreeView.BeforeCollapse"/>
  /// (cancelable) and <see cref="TreeView.AfterCollapse"/>; detached nodes just flip the state. When
  /// the selected node vanishes under the collapsing one, the selection moves up to this node.
  /// </summary>
  public void Collapse() {
    if (!this.IsExpanded)
      return;

    var host = _host;
    if (host is null) {
      this.IsExpanded = false;
      return;
    }

    var e = new TreeViewCancelEventArgs(this, false, TreeViewAction.Collapse);
    host.OnBeforeCollapse(e);
    if (e.Cancel)
      return;

    this.IsExpanded = false;
    host.OnStructureChanged();
    if (this.IsAncestorOf(host.SelectedNode))
      host.SelectCollapsed(this);

    host.OnAfterCollapse(new TreeViewEventArgs(this, TreeViewAction.Collapse));
  }

  /// <summary>
  /// Hides the node's children like <see cref="Collapse()"/>; when
  /// <paramref name="ignoreChildren"/> is <see langword="false"/> every descendant collapses
  /// first, so re-expanding the node reveals a fully folded subtree.
  /// </summary>
  /// <param name="ignoreChildren">Whether the descendants keep their own expansion state.</param>
  public void Collapse(bool ignoreChildren) {
    if (!ignoreChildren && _nodes is not null)
      for (var i = 0; i < _nodes.Count; ++i)
        _nodes[i].Collapse(false);

    this.Collapse();
  }

  /// <summary>Expands a collapsed node and collapses an expanded one.</summary>
  public void Toggle() {
    if (this.IsExpanded)
      this.Collapse();
    else
      this.Expand();
  }

  /// <summary>Expands every ancestor and scrolls the attached control until this node is on screen.</summary>
  public void EnsureVisible() {
    for (var node = this.Parent; node is not null; node = node.Parent)
      node.Expand();

    _host?.ScrollNodeIntoView(this);
  }

  /// <summary>Whether <paramref name="other"/> is a (transitive) descendant of this node.</summary>
  private bool IsAncestorOf(TreeNode? other) {
    for (var ancestor = other?.Parent; ancestor is not null; ancestor = ancestor.Parent)
      if (ReferenceEquals(ancestor, this))
        return true;

    return false;
  }

  /// <summary>Attaches or detaches this node and its whole subtree to a hosting control.</summary>
  internal void SetHost(ITreeNodeHost? host) {
    _host = host;
    if (_nodes is null)
      return;

    for (var i = 0; i < _nodes.Count; ++i)
      _nodes[i].SetHost(host);
  }
}
