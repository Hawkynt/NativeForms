using System.Collections;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Sorted trees as WinForms keeps them (#765): <see cref="TreeView.Sort"/>, <see cref="TreeView.Sorted"/> and
/// <see cref="TreeView.TreeViewNodeSorter"/> order every level, and a node added to a sorted tree goes to its place.
/// </summary>
[TestFixture]
internal sealed class TreeViewSortTests {
  private sealed class ByLength : IComparer {
    public int Compare(object? x, object? y) => ((TreeNode)x!).Text.Length.CompareTo(((TreeNode)y!).Text.Length);
  }

  private static string[] Texts(TreeNodeCollection nodes) => [.. nodes.Select(static n => n.Text)];

  private static TreeView Tree() {
    var tree = new TreeView();
    tree.Nodes.Add("pear");
    var fruit = tree.Nodes.Add("apple");
    fruit.Nodes.Add("zeta");
    fruit.Nodes.Add("beta");
    tree.Nodes.Add("fig");
    return tree;
  }

  [Test]
  public void Given_an_unsorted_tree_Then_nodes_stay_in_the_order_they_were_added() {
    var tree = Tree();
    Assert.Multiple(() => {
      Assert.That(tree.Sorted, Is.False);
      Assert.That(tree.TreeViewNodeSorter, Is.Null);
      Assert.That(Texts(tree.Nodes), Is.EqualTo(new[] { "pear", "apple", "fig" }));
    });
  }

  [Test]
  public void Given_Sort_Then_every_level_is_in_label_order_and_the_tree_stays_sorted() {
    var tree = Tree();
    tree.Sort();
    Assert.Multiple(() => {
      Assert.That(tree.Sorted, Is.True);
      Assert.That(Texts(tree.Nodes), Is.EqualTo(new[] { "apple", "fig", "pear" }));
      Assert.That(Texts(tree.Nodes[0].Nodes), Is.EqualTo(new[] { "beta", "zeta" }));
      Assert.That(tree.Nodes[2].Index, Is.EqualTo(2), "the indices follow the new order");
    });

    tree.Nodes.Add("cherry");
    tree.Nodes.Insert(0, "kiwi");
    var child = new TreeNode("melon", [new TreeNode("y"), new TreeNode("x")]);
    tree.Nodes.Add(child);
    Assert.Multiple(() => {
      Assert.That(Texts(tree.Nodes), Is.EqualTo(new[] { "apple", "cherry", "fig", "kiwi", "melon", "pear" }), "an insert goes to its sorted place too");
      Assert.That(Texts(child.Nodes), Is.EqualTo(new[] { "x", "y" }), "an added node's children are sorted with it");
    });
  }

  [Test]
  public void Given_a_sorted_tree_When_a_label_changes_Then_the_node_stays_until_the_next_sort() {
    var tree = Tree();
    tree.Sorted = true;
    tree.Nodes[0].Text = "zucchini";
    Assert.That(Texts(tree.Nodes), Is.EqualTo(new[] { "zucchini", "fig", "pear" }));
    tree.Sort();
    Assert.That(Texts(tree.Nodes), Is.EqualTo(new[] { "fig", "pear", "zucchini" }));
  }

  [Test]
  public void Given_a_node_sorter_Then_it_orders_the_tree_and_clearing_it_turns_sorting_off() {
    var tree = Tree();
    var sorter = new ByLength();
    tree.TreeViewNodeSorter = sorter;
    Assert.Multiple(() => {
      Assert.That(tree.Sorted, Is.True, "a sorter sorts, as in WinForms");
      Assert.That(tree.TreeViewNodeSorter, Is.SameAs(sorter));
      Assert.That(Texts(tree.Nodes), Is.EqualTo(new[] { "fig", "pear", "apple" }));
    });

    tree.Nodes.Add("plum");
    Assert.That(Texts(tree.Nodes), Is.EqualTo(new[] { "fig", "pear", "plum", "apple" }), "after the nodes it ties with");

    tree.TreeViewNodeSorter = null;
    tree.Nodes.Add("date");
    Assert.Multiple(() => {
      Assert.That(tree.Sorted, Is.False);
      Assert.That(Texts(tree.Nodes), Is.EqualTo(new[] { "fig", "pear", "plum", "apple", "date" }), "the order stays, new nodes go last");
    });
  }

  [Test]
  public void Given_nodes_that_compare_equal_Then_a_sort_leaves_them_in_reverse_as_WinForms_does() {
    var tree = new TreeView();
    var first = tree.Nodes.Add("same");
    var second = tree.Nodes.Add("same");
    tree.Nodes.Add("a");
    tree.Sort();
    Assert.Multiple(() => {
      Assert.That(tree.Nodes[0].Text, Is.EqualTo("a"));
      Assert.That(tree.Nodes[1], Is.SameAs(second));
      Assert.That(tree.Nodes[2], Is.SameAs(first));
    });
  }

  [Test]
  public void Given_Sorted_turned_off_Then_new_nodes_are_appended_again() {
    var tree = Tree();
    tree.Sorted = true;
    tree.Sorted = false;
    tree.Nodes.Add("banana");
    Assert.That(Texts(tree.Nodes), Is.EqualTo(new[] { "apple", "fig", "pear", "banana" }));
  }
}
