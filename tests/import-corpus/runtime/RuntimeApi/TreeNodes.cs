using System.Windows.Forms;

namespace RuntimeApi {
  // Tree nodes built at run time with their images and children, the way the WinForms designer writes them.
  public static class TreeNodes {
    public static void Fill(TreeView tree) {
      var leaf = new TreeNode("Leaf", 2, 3);
      var folder = new TreeNode("Folder", new TreeNode[] { leaf });
      var root = new TreeNode("Root", 0, 1, new TreeNode[] { folder });
      tree.Nodes.Add(root);
    }
  }
}
