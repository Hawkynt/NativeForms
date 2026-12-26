using System.Windows.Forms;

namespace RuntimeApi {
  // Telling a click from a key from code in a tree's events, as a browser pane does before it navigates.
  public static class TreeActions {
    public static void Watch(TreeView tree, Label status) {
      tree.AfterSelect += (s, e) => {
        if (e.Action == TreeViewAction.ByMouse || e.Action == TreeViewAction.ByKeyboard)
          status.Text = "picked " + e.Node.Text;
      };
      tree.BeforeExpand += (s, e) => e.Cancel = e.Action != TreeViewAction.Expand;
    }

    public static TreeViewEventArgs Replay(TreeNode node) {
      var pending = new TreeViewCancelEventArgs(node, false, TreeViewAction.Unknown);
      var edit = new NodeLabelEditEventArgs(node);
      return pending.Cancel || edit.CancelEdit ? null : new TreeViewEventArgs(node, TreeViewAction.Unknown);
    }
  }
}
