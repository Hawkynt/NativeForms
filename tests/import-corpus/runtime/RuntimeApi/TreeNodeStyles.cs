using System.Drawing;
using System.Windows.Forms;

namespace RuntimeApi {
  // Nodes that stand out with their own font and menu, copied into a second tree.
  public static class TreeNodeStyles {
    public static TreeNode Highlight(TreeNode node, ContextMenuStrip menu) {
      node.NodeFont = new Font("Segoe UI", 9F, FontStyle.Bold);
      node.ContextMenuStrip = menu;
      var copy = (TreeNode)node.Clone();
      copy.NodeFont = null;
      return copy;
    }
  }
}
