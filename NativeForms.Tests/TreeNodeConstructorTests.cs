namespace Hawkynt.NativeForms.Tests;

/// <summary>The WinForms <see cref="TreeNode"/> constructors with images and children (#765), as the WinForms designer writes them.</summary>
[TestFixture]
internal sealed class TreeNodeConstructorTests {
  [Test]
  public void Given_a_label_and_two_image_indices_Then_the_node_shows_them() {
    var node = new TreeNode("Folder", 1, 2);
    Assert.That((node.Text, node.ImageIndex, node.SelectedImageIndex, node.Nodes.Count), Is.EqualTo(("Folder", 1, 2, 0)));
  }

  [Test]
  public void Given_children_Then_they_become_the_nodes_children_in_order() {
    var first = new TreeNode("First");
    var second = new TreeNode("Second");
    var node = new TreeNode("Root", [first, second]);
    Assert.Multiple(() => {
      Assert.That(node.Nodes, Is.EqualTo(new[] { first, second }));
      Assert.That((first.Parent, second.Parent), Is.EqualTo((node, node)));
      Assert.That((node.ImageIndex, node.SelectedImageIndex), Is.EqualTo((-1, -1)));
    });
  }

  [Test]
  public void Given_images_and_children_Then_the_node_has_both_and_attaches_to_a_tree_with_its_subtree() {
    var leaf = new TreeNode("Leaf");
    var node = new TreeNode("Root", 3, 4, [leaf]);
    var tree = new TreeView();
    tree.Nodes.Add(node);
    Assert.Multiple(() => {
      Assert.That((node.ImageIndex, node.SelectedImageIndex), Is.EqualTo((3, 4)));
      Assert.That(leaf.TreeView, Is.SameAs(tree));
      Assert.That(leaf.FullPath, Is.EqualTo(@"Root\Leaf"));
    });
  }

  [Test]
  public void Given_a_child_that_already_has_a_parent_Then_the_constructor_refuses_it() {
    var leaf = new TreeNode("Leaf");
    _ = new TreeNode("One", [leaf]);
    Assert.That(() => new TreeNode("Two", [leaf]), Throws.ArgumentException);
  }
}
