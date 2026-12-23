using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

// Owner draw: DrawMode hands each node's label or row to DrawNode, through one reused argument object.
public partial class TreeView {
  /// <summary>
  /// Who paints the nodes: the tree (<see cref="TreeViewDrawMode.Normal"/>, the default), the
  /// <see cref="DrawNode"/> handler for each label (<see cref="TreeViewDrawMode.OwnerDrawText"/>), or the handler
  /// for each whole row (<see cref="TreeViewDrawMode.OwnerDrawAll"/>). Without a handler the tree paints as normal.
  /// </summary>
  public TreeViewDrawMode DrawMode {
    get => _options?.DrawMode ?? TreeViewDrawMode.Normal;
    set {
      if (this.DrawMode == value)
        return;

      this.Opt.DrawMode = value;
      this.Invalidate();
    }
  }

  /// <summary>
  /// Raised for every painted node while <see cref="DrawMode"/> is an owner-draw mode. Paint on
  /// <see cref="DrawTreeNodeEventArgs.Graphics"/> inside <see cref="DrawTreeNodeEventArgs.Bounds"/>, or set
  /// <see cref="DrawTreeNodeEventArgs.DrawDefault"/> to have the tree paint the node itself.
  /// </summary>
  public event EventHandler<DrawTreeNodeEventArgs>? DrawNode {
    add => this.Opt.DrawNode += value;
    remove {
      if (_options is { } options)
        options.DrawNode -= value;
    }
  }

  /// <summary>Raises <see cref="DrawNode"/>.</summary>
  protected virtual void OnDrawNode(DrawTreeNodeEventArgs e) => _options?.DrawNode?.Invoke(this, e);

  /// <summary>The owner-draw mode in effect for this paint: <see cref="TreeViewDrawMode.Normal"/> without a handler.</summary>
  private TreeViewDrawMode EffectiveDrawMode
      => _options is { DrawMode: not TreeViewDrawMode.Normal, DrawNode: not null } options ? options.DrawMode : TreeViewDrawMode.Normal;

  /// <summary>Hands one node to <see cref="DrawNode"/>; <see langword="true"/> when the handler painted it
  /// (did not ask for <see cref="DrawTreeNodeEventArgs.DrawDefault"/>).</summary>
  private bool OwnerDrawNode(IGraphics g, TreeNode node, Rectangle bounds, bool selected) {
    var options = this.Opt;
    var state = TreeNodeStates.None;
    if (selected) {
      state |= TreeNodeStates.Selected;
      if (this.Focused)
        state |= TreeNodeStates.Focused;
    }

    if (node.Checked)
      state |= TreeNodeStates.Checked;
    if (options.HotTracking && ReferenceEquals(node, options.HotNode))
      state |= TreeNodeStates.Hot;
    if (!this.Enabled)
      state |= TreeNodeStates.Grayed;

    var args = options.DrawNodeArgs;
    if (args is null)
      options.DrawNodeArgs = args = new(g, node, bounds, state);
    else
      args.Reset(g, node, bounds, state);

    this.OnDrawNode(args);
    return !args.DrawDefault;
  }
}
