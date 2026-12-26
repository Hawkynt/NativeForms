using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // A tree that reacts to where it is clicked, refilled in one batch and kept scrolled to the first node.
  public static class TreeHits {
    public static void Watch(TreeView tree) {
      tree.MouseDown += (s, e) => {
        var hit = tree.HitTest(e.X, e.Y);
        if (hit.Node != null && hit.Location == TreeViewHitTestLocations.Label)
          tree.SelectedNode = hit.Node;
        else if (tree.HitTest(new Point(e.X, e.Y)).Location == TreeViewHitTestLocations.PlusMinus)
          hit.Node.Toggle();
      };
    }

    public static int Refill(TreeView tree, string[] names) {
      tree.BeginUpdate();
      tree.Nodes.Clear();
      foreach (var name in names)
        tree.Nodes.Add(name);
      tree.EndUpdate();
      if (tree.Nodes.Count > 0)
        tree.TopNode = tree.Nodes[0];
      return tree.GetNodeCount(true) + tree.VisibleCount;
    }
  }
}
