using System.Drawing;

namespace Hawkynt.NativeForms;

// Where things are: the WinForms TreeView members that answer for a point, the scroll position and the node count.
public partial class TreeView {
  /// <summary>
  /// The node and the part of its row at client point (<paramref name="x"/>, <paramref name="y"/>), as WinForms'
  /// <c>HitTest</c>: the expand button, the indentation, the check box or state image, the icon, the label or the
  /// space right of it; off the rows, where the point is instead.
  /// </summary>
  public TreeViewHitTestInfo HitTest(int x, int y) {
    var location = y < 0 ? TreeViewHitTestLocations.AboveClientArea
        : y >= this.Height ? TreeViewHitTestLocations.BelowClientArea
        : x < 0 ? TreeViewHitTestLocations.LeftOfClientArea
        : x >= this.Width ? TreeViewHitTestLocations.RightOfClientArea
        : TreeViewHitTestLocations.None;
    if (location != TreeViewHitTestLocations.None || this.GetNodeAt(x, y) is not { } node)
      return new(null, location);

    var layout = this.LayoutRow(node, ReferenceEquals(node, _selectedNode), this.ItemHeight);
    if (x < layout.ContentLeft)
      location = x >= layout.GlyphLeft && layout.GlyphLeft >= 0 && this.ShowPlusMinus && node.HasChildren
          ? TreeViewHitTestLocations.PlusMinus
          : TreeViewHitTestLocations.Indent;
    else if (x < layout.TextLeft)
      location = layout.IconLeft >= 0 && x >= layout.IconLeft ? TreeViewHitTestLocations.Image : TreeViewHitTestLocations.StateImage;
    else {
      var width = (this.Backend?.MeasureText(node.Text, node.NodeFont ?? this.Font).Width ?? 0) + (2 * _TextPad);
      location = x < layout.TextLeft + width ? TreeViewHitTestLocations.Label : TreeViewHitTestLocations.RightOfLabel;
    }

    return new(node, location);
  }

  /// <summary>The node and the part of its row at client point <paramref name="pt"/>; see <see cref="HitTest(int, int)"/>.</summary>
  public TreeViewHitTestInfo HitTest(Point pt) => this.HitTest(pt.X, pt.Y);

  /// <summary>
  /// The node on the first shown row, or <see langword="null"/> for an empty tree, as WinForms' <c>TopNode</c>.
  /// Setting a node of this tree expands its ancestors and scrolls it to the top, as far as the rows reach.
  /// </summary>
  public TreeNode? TopNode {
    get => _rows.Count > 0 ? _rows[_rows.TopIndex] : null;
    set {
      if (value is null || !ReferenceEquals(value.Host, this))
        return;

      for (var node = value.Parent; node is not null; node = node.Parent)
        node.Expand();

      var index = _rows.IndexOf(value);
      if (index < 0)
        return;

      _rows.ScrollTo(index);
      this.Invalidate();
    }
  }

  /// <summary>How many whole rows the tree shows at once, as WinForms' <c>VisibleCount</c>.</summary>
  public int VisibleCount => this.VisibleRowCount;

  /// <summary>How many root nodes the tree has, or with <paramref name="includeSubTrees"/> how many nodes in all.</summary>
  public int GetNodeCount(bool includeSubTrees) {
    var nodes = this.Nodes;
    var count = nodes.Count;
    if (includeSubTrees)
      for (var i = 0; i < nodes.Count; ++i)
        count += CountBelow(nodes[i]);

    return count;

    static int CountBelow(TreeNode node) {
      if (!node.HasChildren)
        return 0;

      var children = node.Nodes;
      var count = children.Count;
      for (var i = 0; i < children.Count; ++i)
        count += CountBelow(children[i]);

      return count;
    }
  }

  /// <summary>
  /// Opens a batch of <see cref="Nodes"/> changes. The tree re-flattens its rows and repaints once at the next frame
  /// however many nodes changed in between, so there is nothing to hold back; the pair is there so a batch reads the
  /// same as in WinForms.
  /// </summary>
  public void BeginUpdate() { }

  /// <summary>Closes a batch opened by <see cref="BeginUpdate"/>.</summary>
  public void EndUpdate() { }
}
