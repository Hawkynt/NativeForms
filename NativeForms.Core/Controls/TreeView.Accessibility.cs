using System.Drawing;
using System.Runtime.CompilerServices;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms;

[DesignerCategory("Data and visualization")]
public partial class TreeView {
  /// <inheritdoc/>
  protected override AccessibleObject CreateAccessibilityInstance() => new TreeAccessibleObject(this);

  /// <summary>Raises <paramref name="kind"/> for a node's element, if anyone has asked for the tree.</summary>
  private void NotifyAccessibleNode(TreeNode node, AccessibleEvent kind) {
    if (this.HasAccessibilityObject)
      this.NotifyAccessible(kind, ((TreeAccessibleObject)this.AccessibilityObject).NodeFor(node));
  }

  /// <summary>The client-space rectangle of a node's row, or empty when it is not on a shown row.</summary>
  private Rectangle GetNodeRowBounds(TreeNode node) {
    var row = -1;
    for (var i = 0; i < _rows.Count; ++i)
      if (ReferenceEquals(_rows[i], node)) {
        row = i;
        break;
      }

    var top = _rows.TopIndex;
    if (row < top || row >= top + this.VisibleRowCount + 1)
      return Rectangle.Empty;

    var height = this.ItemHeight;
    return new(0, (row - top) * height, this.Width, height);
  }

  /// <summary>
  /// The tree as nested tree items: the root nodes, and under each expanded node its children. An
  /// element is made per node when first asked for and lives as long as the node does.
  /// </summary>
  private sealed class TreeAccessibleObject(TreeView tree) : ControlAccessibleObject(tree) {
    private readonly ConditionalWeakTable<TreeNode, NodeAccessibleObject> _nodes = new();

    public TreeView Tree => tree;

    public NodeAccessibleObject NodeFor(TreeNode node) => _nodes.GetValue(node, n => new(this, n));

    public override int GetChildCount() => tree.Nodes.Count;

    public override AccessibleObject? GetChild(int index)
        => (uint)index < (uint)tree.Nodes.Count ? this.NodeFor(tree.Nodes[index]) : null;

    public override AccessibleObject? GetFocused() => tree.SelectedNode is { } node ? this.NodeFor(node) : null;

    public override AccessibleObject? GetSelected() => this.GetFocused();

    /// <summary>The node under the screen point by the tree's own hit test, without walking every node.</summary>
    public override AccessibleObject? HitTest(int x, int y) {
      if (!tree.IsHandleCreated)
        return null;

      var point = tree.PointToClient(new(x, y));
      if (point.X < 0 || point.Y < 0 || point.X >= tree.Width || point.Y >= tree.Height)
        return null;

      return tree.GetNodeAt(point.X, point.Y) is { } node ? this.NodeFor(node) : this;
    }
  }

  /// <summary>One node: named by its text, expanded or collapsed, its children shown when expanded.</summary>
  private sealed class NodeAccessibleObject(TreeAccessibleObject owner, TreeNode node) : AccessibleObject {
    public override AccessibleObject Parent => node.Parent is { } parent ? owner.NodeFor(parent) : owner;

    public override AccessibleRole Role => AccessibleRole.TreeItem;

    public override string Name => node.Text;

    public override AccessibleStates State {
      get {
        var tree = owner.Tree;
        var state = AccessibleStates.Selectable | AccessibleStates.Focusable;
        if (node.Nodes.Count > 0)
          state |= node.IsExpanded ? AccessibleStates.Expanded : AccessibleStates.Collapsed;

        if (ReferenceEquals(tree.SelectedNode, node)) {
          state |= AccessibleStates.Selected;
          if (tree.Focused)
            state |= AccessibleStates.Focused;
        }

        if (tree.CheckBoxes && node.Checked)
          state |= AccessibleStates.Checked;

        if (this.Bounds.IsEmpty)
          state |= AccessibleStates.Offscreen;

        return state;
      }
    }

    public override Rectangle Bounds => owner.Tree.AccessibleScreenBounds(owner.Tree.GetNodeRowBounds(node));

    public override string? DefaultAction => node.Nodes.Count == 0 ? null : node.IsExpanded ? "Collapse" : "Expand";

    public override int IndexInParent => node.Parent is { } parent ? IndexIn(parent.Nodes) : IndexIn(owner.Tree.Nodes);

    private int IndexIn(TreeNodeCollection siblings) {
      for (var i = 0; i < siblings.Count; ++i)
        if (ReferenceEquals(siblings[i], node))
          return i;

      return -1;
    }

    public override int GetChildCount() => node.IsExpanded ? node.Nodes.Count : 0;

    public override AccessibleObject? GetChild(int index)
        => node.IsExpanded && (uint)index < (uint)node.Nodes.Count ? owner.NodeFor(node.Nodes[index]) : null;

    public override void DoDefaultAction() {
      if (node.Nodes.Count == 0)
        return;

      if (node.IsExpanded)
        node.Collapse();
      else
        node.Expand();
    }

    public override void Focus() {
      owner.Tree.SelectedNode = node;
      owner.Tree.Focus();
    }
  }
}
