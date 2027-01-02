using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms members a node answers about its place in the tree (#765): its <c>Index</c>, its first and last
/// child, its siblings, the nodes before and after it in the shown order, how many nodes it holds, and whether it
/// is selected, on screen or being renamed. A node also removes itself and starts or ends its own label edit.
/// </summary>
[TestFixture]
internal sealed class TreeNodeNavigationTests {
  /// <summary>root0 (expanded: child00 (collapsed: grand000), child01), root1.</summary>
  private static TreeView MakeTree() {
    var tree = new TreeView { Bounds = new(0, 0, 300, 220) };
    var root0 = tree.Nodes.Add("root0");
    root0.Nodes.Add("child00").Nodes.Add("grand000");
    root0.Nodes.Add("child01");
    tree.Nodes.Add("root1");
    root0.Expand();
    return tree;
  }

  private static TreeView Realize(TreeView tree) {
    var form = new Form();
    form.Controls.Add(tree);
    Application.Run(form, new HeadlessBackend());
    return tree;
  }

  [Test]
  public void Given_siblings_Then_each_knows_its_index_and_a_node_outside_any_collection_reads_0() {
    var tree = MakeTree();
    var root0 = tree.Nodes[0];
    Assert.Multiple(() => {
      Assert.That(root0.Index, Is.EqualTo(0));
      Assert.That(tree.Nodes[1].Index, Is.EqualTo(1));
      Assert.That(root0.Nodes[1].Index, Is.EqualTo(1));
      Assert.That(new TreeNode("loose").Index, Is.EqualTo(0));
    });

    tree.Nodes.Insert(0, "first");
    Assert.That(root0.Index, Is.EqualTo(1), "an insertion before shifts the index");
  }

  [Test]
  public void Given_a_node_Then_its_first_and_last_child_and_its_siblings_are_found_or_null() {
    var tree = MakeTree();
    var root0 = tree.Nodes[0];
    var root1 = tree.Nodes[1];
    var child00 = root0.Nodes[0];
    var child01 = root0.Nodes[1];
    Assert.Multiple(() => {
      Assert.That(root0.FirstNode, Is.SameAs(child00));
      Assert.That(root0.LastNode, Is.SameAs(child01));
      Assert.That(root1.FirstNode, Is.Null);
      Assert.That(root1.LastNode, Is.Null);
      Assert.That(root0.NextNode, Is.SameAs(root1));
      Assert.That(root1.PrevNode, Is.SameAs(root0));
      Assert.That(root0.PrevNode, Is.Null);
      Assert.That(root1.NextNode, Is.Null);
      Assert.That(child00.NextNode, Is.SameAs(child01));
      Assert.That(child01.NextNode, Is.Null, "siblings end at the parent's last child");
      Assert.That(new TreeNode("loose").NextNode, Is.Null);
    });
  }

  [Test]
  public void Given_collapsed_and_expanded_nodes_Then_the_next_and_previous_shown_nodes_skip_hidden_children() {
    var tree = MakeTree();
    var root0 = tree.Nodes[0];
    var root1 = tree.Nodes[1];
    var child00 = root0.Nodes[0];
    var child01 = root0.Nodes[1];
    Assert.Multiple(() => {
      Assert.That(root0.NextVisibleNode, Is.SameAs(child00), "an expanded node's first child comes next");
      Assert.That(child00.NextVisibleNode, Is.SameAs(child01), "a collapsed node's children are skipped");
      Assert.That(child01.NextVisibleNode, Is.SameAs(root1), "the last child is followed by its parent's sibling");
      Assert.That(root1.NextVisibleNode, Is.Null);
      Assert.That(root1.PrevVisibleNode, Is.SameAs(child01), "the previous shown node is the deepest shown one");
      Assert.That(child00.PrevVisibleNode, Is.SameAs(root0), "the first child is preceded by its parent");
      Assert.That(root0.PrevVisibleNode, Is.Null);
    });

    child00.Expand();
    Assert.That(child01.PrevVisibleNode, Is.SameAs(child00.Nodes[0]));
  }

  [Test]
  public void Given_a_node_When_it_removes_itself_Then_it_leaves_its_collection_and_tree() {
    var tree = MakeTree();
    var child00 = tree.Nodes[0].Nodes[0];

    child00.Remove();

    Assert.Multiple(() => {
      Assert.That(tree.Nodes[0].Nodes.Count, Is.EqualTo(1));
      Assert.That(child00.Parent, Is.Null);
      Assert.That(child00.TreeView, Is.Null);
      Assert.That(tree.Nodes[0].FirstNode?.Text, Is.EqualTo("child01"));
    });

    Assert.DoesNotThrow(child00.Remove, "a detached node has nothing to leave");
    tree.Nodes[1].Remove();
    Assert.That(tree.Nodes.Count, Is.EqualTo(1), "a root leaves the tree's own nodes");
  }

  [Test]
  public void Given_a_subtree_Then_its_node_count_holds_the_children_or_every_descendant() {
    var tree = MakeTree();
    var root0 = tree.Nodes[0];
    Assert.Multiple(() => {
      Assert.That(root0.GetNodeCount(false), Is.EqualTo(2));
      Assert.That(root0.GetNodeCount(true), Is.EqualTo(3), "collapsed descendants count too");
      Assert.That(tree.Nodes[1].GetNodeCount(true), Is.EqualTo(0));
    });
  }

  [Test]
  public void Given_a_selection_Then_only_the_selected_node_is_selected() {
    var tree = MakeTree();
    tree.SelectedNode = tree.Nodes[1];
    Assert.Multiple(() => {
      Assert.That(tree.Nodes[1].IsSelected, Is.True);
      Assert.That(tree.Nodes[0].IsSelected, Is.False);
      Assert.That(new TreeNode().IsSelected, Is.False);
    });
  }

  [Test]
  public void Given_a_shown_tree_Then_a_node_on_a_shown_row_is_visible_and_has_its_label_bounds() {
    var tree = Realize(MakeTree());
    var child01 = tree.Nodes[0].Nodes[1];
    var grand000 = tree.Nodes[0].Nodes[0].Nodes[0];
    var bounds = child01.Bounds;
    Assert.Multiple(() => {
      Assert.That(child01.IsVisible, Is.True);
      Assert.That(grand000.IsVisible, Is.False, "under a collapsed parent");
      Assert.That(new TreeNode("loose").IsVisible, Is.False);
      Assert.That(bounds.Y, Is.EqualTo(2 * tree.ItemHeight), "the third shown row");
      Assert.That(bounds.Height, Is.EqualTo(tree.ItemHeight));
      Assert.That(bounds.Width, Is.GreaterThan(0));
      Assert.That(bounds.X, Is.GreaterThan(tree.Nodes[0].Bounds.X), "a child is indented");
      Assert.That(grand000.Bounds.IsEmpty, Is.True);
      Assert.That(new TreeNode("loose").Bounds.IsEmpty, Is.True);
    });
  }

  [Test]
  public void Given_label_editing_When_a_node_begins_and_ends_its_edit_Then_the_tree_edits_it() {
    var tree = MakeTree();
    tree.LabelEdit = true;
    Realize(tree);
    var root1 = tree.Nodes[1];

    root1.BeginEdit();
    Assert.Multiple(() => {
      Assert.That(root1.IsEditing, Is.True);
      Assert.That(tree.Nodes[0].IsEditing, Is.False);
    });

    root1.EndEdit(true);
    Assert.Multiple(() => {
      Assert.That(root1.IsEditing, Is.False);
      Assert.That(tree.IsEditing, Is.False);
      Assert.That(root1.Text, Is.EqualTo("root1"));
    });

    Assert.DoesNotThrow(() => new TreeNode("loose").BeginEdit(), "a detached node has no tree to edit it in");
  }
}
