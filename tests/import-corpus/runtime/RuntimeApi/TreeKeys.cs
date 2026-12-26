using System.Windows.Forms;

namespace RuntimeApi {
  // A tree built and searched at run time by its nodes' keys.
  public static class TreeKeys {
    public static TreeNode Build(TreeView tree) {
      var root = tree.Nodes.Add("root", "Solution");
      root.Name = "solution";
      var project = root.Nodes.Add("project", "Project", 1, 2);
      project.Nodes.Add("file", "Program.cs", "file");
      project.Nodes.Add("file2", "App.cs", "file", "open");
      project.Nodes.Insert(0, "Properties");
      project.Nodes.Insert(0, "refs", "References");
      project.Nodes.Insert(0, "deps", "Dependencies", 3);
      project.Nodes.Insert(0, "pkgs", "Packages", 3, 4);
      project.Nodes.Insert(0, "docs", "Docs", "folder");
      project.Nodes.Insert(0, "tests", "Tests", "folder", "open");
      return root;
    }

    public static int Search(TreeView tree, string key) {
      var hits = tree.Nodes.Find(key, true);
      var direct = tree.Nodes[key];
      if (direct != null && tree.Nodes.Contains(direct) && tree.Nodes.ContainsKey(direct.Name) && !tree.Nodes.IsReadOnly)
        tree.Nodes[tree.Nodes.IndexOfKey(key)] = new TreeNode(direct.Text);
      tree.Nodes.RemoveByKey("stale");
      var copy = new TreeNode[tree.Nodes.Count];
      tree.Nodes.CopyTo(copy, 0);
      return hits.Length + copy.Length;
    }
  }
}
