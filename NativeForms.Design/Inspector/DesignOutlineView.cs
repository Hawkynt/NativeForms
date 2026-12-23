namespace Hawkynt.NativeForms.Design;

/// <summary>
/// The thin host of a <see cref="DesignOutline"/>: a toolkit <see cref="TreeView"/> of the component
/// tree, with the tray components after the form. Selecting a node selects the component on the surface
/// and the other way round; dragging a node onto a container (or beside one of its children) moves the
/// control there through <see cref="DesignOutline.Reparent"/>, so the tree never changes on its own.
/// </summary>
public sealed class DesignOutlineView : TreeView {
  private bool _syncing;

  /// <summary>Shows an outline.</summary>
  public DesignOutlineView(DesignOutline outline) {
    ArgumentNullException.ThrowIfNull(outline);
    this.Outline = outline;
    this.AllowReorder = true;
    this.HideSelection = false; // the selection mirrors the surface's, which usually has the focus

    this.AfterSelect += (_, e) => {
      if (!_syncing && e.Node?.Tag is string name)
        outline.Surface.Selection.Set(name);
    };
    this.NodeDragOver += (_, e) => e.Cancel = this.DropParent(e) is not { } parent || !outline.CanReparent((string)e.DraggedNode.Tag!, parent);
    this.NodeDrop += (_, e) => {
      e.Cancel = true;
      if (this.DropParent(e) is { } parent)
        outline.Reparent((string)e.DraggedNode.Tag!, parent);
    };

    outline.Surface.SceneChanged += (_, _) => this.ShowTree();
    outline.Surface.Selection.Changed += (_, _) => this.ShowSelection();
    this.ShowTree();
  }

  /// <summary>The outline shown.</summary>
  public DesignOutline Outline { get; }

  /// <summary>The node of a component, or <see langword="null"/>.</summary>
  public TreeNode? FindNode(string name) {
    ArgumentNullException.ThrowIfNull(name);
    return Find(this.Nodes, name);
  }

  /// <summary>The container a drop lands in: the target itself for a drop onto it, else the target's parent.</summary>
  public string? DropParent(TreeNodeDragEventArgs e) {
    ArgumentNullException.ThrowIfNull(e);
    if (e.TargetNode?.Tag is not string target)
      return null;

    if (e.Location == TreeViewDropLocation.Onto)
      return target;

    return e.TargetNode.Parent?.Tag as string;
  }

  private void ShowTree() {
    _syncing = true;
    try {
      this.Nodes.Clear();
      var root = Build(this.Outline.Root);
      this.Nodes.Add(root);
      foreach (var component in this.Outline.Tray)
        this.Nodes.Add(Build(component));

      root.ExpandAll();
    } finally {
      _syncing = false;
    }

    this.ShowSelection();
  }

  private void ShowSelection() {
    if (this.Outline.Surface.Selection.Primary is not { } primary)
      return;

    _syncing = true;
    try {
      this.SelectedNode = this.FindNode(primary);
    } finally {
      _syncing = false;
    }
  }

  private static TreeNode Build(DesignOutlineNode node) {
    var tree = new TreeNode(node.Text) { Tag = node.Name };
    foreach (var child in node.Children)
      tree.Nodes.Add(Build(child));

    return tree;
  }

  private static TreeNode? Find(TreeNodeCollection nodes, string name) {
    foreach (var node in nodes) {
      if (node.Tag as string == name)
        return node;
      if (Find(node.Nodes, name) is { } found)
        return found;
    }

    return null;
  }
}
