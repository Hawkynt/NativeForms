using System.Collections;
using System.Windows.Forms;

namespace RuntimeApi {
  // A folder tree kept in order: folders by name, or by a custom order the user picks.
  public static class TreeSorting {
    private sealed class NewestFirst : IComparer {
      public int Compare(object x, object y) => ((int)((TreeNode)y).Tag).CompareTo((int)((TreeNode)x).Tag);
    }

    public static void Fill(TreeView tree, string[] folders, bool newestFirst) {
      if (newestFirst)
        tree.TreeViewNodeSorter = new NewestFirst();
      else if (!tree.Sorted)
        tree.Sorted = true;
      for (var i = 0; i < folders.Length; ++i)
        tree.Nodes.Add(new TreeNode(folders[i]) { Tag = i });
      tree.Sort();
    }
  }
}
