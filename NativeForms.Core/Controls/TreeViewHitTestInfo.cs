namespace Hawkynt.NativeForms;

/// <summary>
/// The part of a <see cref="TreeView"/> a point is on, as WinForms' <c>TreeViewHitTestLocations</c>; the values are
/// Win32's <c>TVHT_*</c> flags.
/// </summary>
public enum TreeViewHitTestLocations {
  /// <summary>In the client area, but on no row.</summary>
  None = 0x1,

  /// <summary>On the node's icon.</summary>
  Image = 0x2,

  /// <summary>On the node's label.</summary>
  Label = 0x4,

  /// <summary>On the indentation left of the node.</summary>
  Indent = 0x8,

  /// <summary>On the node's expand/collapse button.</summary>
  PlusMinus = 0x10,

  /// <summary>On the row, right of the label.</summary>
  RightOfLabel = 0x20,

  /// <summary>On the node's state image, or its check box.</summary>
  StateImage = 0x40,

  /// <summary>Above the client area.</summary>
  AboveClientArea = 0x100,

  /// <summary>Below the client area.</summary>
  BelowClientArea = 0x200,

  /// <summary>Right of the client area.</summary>
  RightOfClientArea = 0x400,

  /// <summary>Left of the client area.</summary>
  LeftOfClientArea = 0x800,
}

/// <summary>What <see cref="TreeView.HitTest(int, int)"/> found at a point: the node of the row, if any, and the part.</summary>
public sealed class TreeViewHitTestInfo(TreeNode? hitNode, TreeViewHitTestLocations hitLocation) {
  /// <summary>The node of the row the point is on, or <see langword="null"/>.</summary>
  public TreeNode? Node { get; } = hitNode;

  /// <summary>The part of the tree the point is on.</summary>
  public TreeViewHitTestLocations Location { get; } = hitLocation;
}
