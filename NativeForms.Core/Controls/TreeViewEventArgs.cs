namespace Hawkynt.NativeForms;

/// <summary>Carries the affected node to a <see cref="TreeView"/>/<see cref="TreeListView"/> After* event handler.</summary>
public sealed class TreeViewEventArgs(TreeNode node, TreeViewAction action) : EventArgs {
  /// <summary>Creates the arguments of an event code caused.</summary>
  public TreeViewEventArgs(TreeNode node) : this(node, TreeViewAction.Unknown) { }

  /// <summary>The node the event is about.</summary>
  public TreeNode Node { get; } = node;

  /// <summary>What caused the event: the mouse, a key, code, or for the expand events the expansion itself.</summary>
  public TreeViewAction Action { get; } = action;
}

/// <summary>
/// Carries the affected node to a cancelable <see cref="TreeView"/>/<see cref="TreeListView"/>
/// Before* event handler; setting <see cref="Cancel"/> vetoes the pending state change.
/// </summary>
public sealed class TreeViewCancelEventArgs(TreeNode node, bool cancel, TreeViewAction action) : EventArgs {
  /// <summary>Creates the arguments of an event code caused, not yet cancelled.</summary>
  public TreeViewCancelEventArgs(TreeNode node) : this(node, false, TreeViewAction.Unknown) { }

  /// <summary>The node the event is about.</summary>
  public TreeNode Node { get; } = node;

  /// <summary>What caused the event: the mouse, a key, code, or for the expand events the expansion itself.</summary>
  public TreeViewAction Action { get; } = action;

  /// <summary>Set by a handler to abort the pending change.</summary>
  public bool Cancel { get; set; } = cancel;
}

/// <summary>Carries a node label edit to a <see cref="TreeView"/> Before/After label-edit handler; a
/// <see cref="CancelEdit"/> handler vetoes the edit (before) or the commit (after). <see cref="Label"/>
/// is the proposed text, or <see langword="null"/> when the edit was cancelled.</summary>
public sealed class NodeLabelEditEventArgs(TreeNode node, string? label) : EventArgs {
  /// <summary>Creates the arguments of an edit without a proposed label.</summary>
  public NodeLabelEditEventArgs(TreeNode node) : this(node, null) { }

  /// <summary>The node being renamed.</summary>
  public TreeNode Node { get; } = node;

  /// <summary>The proposed new label, or <see langword="null"/> when the edit is cancelled.</summary>
  public string? Label { get; } = label;

  /// <summary>Set by a handler to veto the edit (before) or discard the entered text (after).</summary>
  public bool CancelEdit { get; set; }
}

/// <summary>
/// A click on a node's row, with the button and where; see <see cref="TreeView.NodeMouseClick"/> and
/// <see cref="TreeView.NodeMouseDoubleClick"/>. Right and middle clicks are reported as well.
/// </summary>
public sealed class TreeNodeMouseClickEventArgs(TreeNode node, MouseButtons button, int clicks, int x, int y) : EventArgs {
  /// <summary>The node that was clicked.</summary>
  public TreeNode Node { get; } = node;

  /// <summary>The button that was clicked.</summary>
  public MouseButtons Button { get; } = button;

  /// <summary>1 for a click, 2 for a double click.</summary>
  public int Clicks { get; } = clicks;

  /// <summary>The x-coordinate in the tree's client space.</summary>
  public int X { get; } = x;

  /// <summary>The y-coordinate in the tree's client space.</summary>
  public int Y { get; } = y;

  /// <summary>Always 0: a click carries no wheel turn (kept for the shape of WinForms' mouse arguments).</summary>
  public int Delta => 0;

  /// <summary>The point in the tree's client space.</summary>
  public System.Drawing.Point Location => new(this.X, this.Y);
}

/// <summary>The pointer rested on a node; see <see cref="TreeView.NodeMouseHover"/>.</summary>
public sealed class TreeNodeMouseHoverEventArgs(TreeNode node) : EventArgs {
  /// <summary>The node under the pointer.</summary>
  public TreeNode Node { get; } = node;
}
