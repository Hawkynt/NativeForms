using System.Windows.Forms;

namespace RuntimeApi {
  // Walking a tree from node to node, as an outline view or a keyboard handler does.
  public static class TreeNavigation {
    public static string Describe(TreeNode node) {
      var first = node.FirstNode;
      var last = node.LastNode;
      var next = node.NextNode ?? node.NextVisibleNode;
      var previous = node.PrevNode ?? node.PrevVisibleNode;
      var where = node.Bounds;
      var shown = node.IsVisible && !where.IsEmpty;
      return node.Index + ":" + (first == null ? "" : first.Text) + "-" + (last == null ? "" : last.Text)
          + " " + (next == null ? "" : next.Text) + "/" + (previous == null ? "" : previous.Text)
          + " " + node.GetNodeCount(true) + (node.IsSelected ? " selected" : "") + (shown ? " shown" : "");
    }

    public static void Rename(TreeNode node) {
      if (node.IsEditing)
        node.EndEdit(false);
      else
        node.BeginEdit();
    }

    public static void Prune(TreeNode node) {
      if (node.GetNodeCount(false) == 0)
        node.Remove();
    }
  }
}
