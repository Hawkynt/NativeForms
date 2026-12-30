using System.Drawing;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms;

/// <summary>Who paints a <see cref="TreeView"/>'s nodes; see <see cref="TreeView.DrawMode"/>.</summary>
public enum TreeViewDrawMode {
  /// <summary>The tree paints every node.</summary>
  Normal,

  /// <summary>The tree paints lines, glyphs, check boxes and icons; <see cref="TreeView.DrawNode"/> paints each label.</summary>
  OwnerDrawText,

  /// <summary><see cref="TreeView.DrawNode"/> paints each node's whole row.</summary>
  OwnerDrawAll,
}

/// <summary>The state a node is painted in, as flags; see <see cref="DrawTreeNodeEventArgs.State"/>.</summary>
[Flags]
public enum TreeNodeStates {
  /// <summary>No state.</summary>
  None = 0,

  /// <summary>The node is the tree's selected node.</summary>
  Selected = 1,

  /// <summary>The tree is disabled.</summary>
  Grayed = 2,

  /// <summary>The node's check box is ticked.</summary>
  Checked = 8,

  /// <summary>The node is selected and the tree has focus.</summary>
  Focused = 16,

  /// <summary>Not set by the toolkit; kept for the WinForms values.</summary>
  Default = 32,

  /// <summary>The node is under the pointer while <see cref="TreeView.HotTracking"/> is on.</summary>
  Hot = 64,

  /// <summary>Not set by the toolkit; kept for the WinForms values.</summary>
  Marked = 128,

  /// <summary>Not set by the toolkit; kept for the WinForms values.</summary>
  Indeterminate = 256,

  /// <summary>Not set by the toolkit; kept for the WinForms values.</summary>
  ShowKeyboardCues = 512,
}

/// <summary>
/// Asks a <see cref="TreeView.DrawNode"/> handler to paint one node: its label with
/// <see cref="TreeViewDrawMode.OwnerDrawText"/>, its whole row with <see cref="TreeViewDrawMode.OwnerDrawAll"/>.
/// Setting <see cref="DrawDefault"/> leaves the node to the tree. The tree reuses one instance for every node of
/// a paint, so keep no reference to it.
/// </summary>
public sealed class DrawTreeNodeEventArgs : EventArgs {
  /// <summary>Creates arguments for painting <paramref name="node"/> into <paramref name="bounds"/>.</summary>
  public DrawTreeNodeEventArgs(IGraphics graphics, TreeNode node, Rectangle bounds, TreeNodeStates state) {
    this.Graphics = graphics;
    this.Node = node;
    this.Bounds = bounds;
    this.State = state;
  }

  /// <summary>The surface to paint on.</summary>
  public IGraphics Graphics { get; private set; }

  /// <summary>The node to paint.</summary>
  public TreeNode Node { get; private set; }

  /// <summary>The label's cell with <see cref="TreeViewDrawMode.OwnerDrawText"/>, the full row with
  /// <see cref="TreeViewDrawMode.OwnerDrawAll"/>, in the tree's client space.</summary>
  public Rectangle Bounds { get; private set; }

  /// <summary>Whether the node is selected, focused, hot, checked or the tree is disabled.</summary>
  public TreeNodeStates State { get; private set; }

  /// <summary>Set by the handler to have the tree paint the node as it would without owner draw.</summary>
  public bool DrawDefault { get; set; }

  internal void Reset(IGraphics graphics, TreeNode node, Rectangle bounds, TreeNodeStates state) {
    this.Graphics = graphics;
    this.Node = node;
    this.Bounds = bounds;
    this.State = state;
    this.DrawDefault = false;
  }
}
