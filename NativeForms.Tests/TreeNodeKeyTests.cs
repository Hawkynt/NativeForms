namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="TreeNode.Name"/> and the keyed members of <see cref="TreeNodeCollection"/> (#765), as WinForms has them:
/// keys compare without case, an empty or unknown key finds nothing, and <c>Find</c> searches the collection before
/// it descends.
/// </summary>
[TestFixture]
internal sealed class TreeNodeKeyTests {
  private static TreeView Tree() {
    var tree = new TreeView();
    var root = tree.Nodes.Add("root", "Root");
    root.Nodes.Add("leaf", "First leaf");
    root.Nodes.Add("other", "Other");
    root.Nodes[1].Nodes.Add("LEAF", "Deep leaf");
    tree.Nodes.Add("leaf", "Top leaf");
    return tree;
  }

  [Test]
  public void Given_a_new_node_Then_its_name_is_empty_and_null_reads_back_empty() {
    var node = new TreeNode("Text");
    Assert.That(node.Name, Is.Empty);
    node.Name = "key";
    Assert.That(node.Name, Is.EqualTo("key"));
    node.Name = null!;
    Assert.That(node.Name, Is.Empty);
  }

  [Test]
  public void Given_keyed_nodes_When_looked_up_by_key_Then_the_first_match_ignoring_case_is_found() {
    var tree = Tree();
    Assert.Multiple(() => {
      Assert.That(tree.Nodes["ROOT"]?.Text, Is.EqualTo("Root"));
      Assert.That(tree.Nodes["missing"], Is.Null);
      Assert.That(tree.Nodes[""], Is.Null);
      Assert.That(tree.Nodes[(string)null!], Is.Null);
      Assert.That(tree.Nodes.IndexOfKey("Leaf"), Is.EqualTo(1));
      Assert.That(tree.Nodes.IndexOfKey("missing"), Is.EqualTo(-1));
      Assert.That(tree.Nodes.ContainsKey("root"), Is.True);
      Assert.That(tree.Nodes.ContainsKey("other"), Is.False, "a child's key is not the collection's");
    });
  }

  [Test]
  public void Given_keyed_nodes_When_removed_by_key_Then_the_first_match_goes_and_an_unknown_key_is_ignored() {
    var tree = Tree();
    tree.Nodes.RemoveByKey("missing");
    tree.Nodes.RemoveByKey("LEAF");
    Assert.That(tree.Nodes.Select(static n => n.Text), Is.EqualTo(new[] { "Root" }));
  }

  [Test]
  public void Given_keyed_nodes_When_found_Then_this_level_comes_before_the_descendants() {
    var tree = Tree();
    Assert.Multiple(() => {
      Assert.That(tree.Nodes.Find("leaf", false).Select(static n => n.Text), Is.EqualTo(new[] { "Top leaf" }));
      Assert.That(tree.Nodes.Find("leaf", true).Select(static n => n.Text), Is.EqualTo(new[] { "Top leaf", "First leaf", "Deep leaf" }));
      Assert.That(tree.Nodes.Find("missing", true), Is.Empty);
      Assert.That(() => tree.Nodes.Find("", true), Throws.ArgumentNullException);
    });
  }

  [Test]
  public void Given_the_keyed_add_and_insert_overloads_Then_the_node_gets_key_text_and_images() {
    var nodes = new TreeView().Nodes;
    var a = nodes.Add("a", "A", 1);
    var b = nodes.Add("b", "B", 2, 3);
    var c = nodes.Add("c", "C", "open");
    var d = nodes.Add("d", "D", "closed", "opened");
    var e = nodes.Insert(0, "E");
    var f = nodes.Insert(0, "f", "F");
    var g = nodes.Insert(0, "g", "G", 4);
    var h = nodes.Insert(0, "h", "H", 5, 6);
    var i = nodes.Insert(0, "i", "I", "x");
    var j = nodes.Insert(0, "j", "J", "y", "z");
    var k = nodes.Add("k", "K");
    Assert.Multiple(() => {
      Assert.That((a.Name, a.Text, a.ImageIndex, a.SelectedImageIndex), Is.EqualTo(("a", "A", 1, -1)));
      Assert.That((b.Name, b.ImageIndex, b.SelectedImageIndex), Is.EqualTo(("b", 2, 3)));
      Assert.That((c.Name, c.ImageKey, c.SelectedImageKey), Is.EqualTo(("c", "open", (string?)null)));
      Assert.That((d.ImageKey, d.SelectedImageKey), Is.EqualTo(("closed", "opened")));
      Assert.That((e.Name, e.Text), Is.EqualTo(("", "E")));
      Assert.That((f.Name, f.Text), Is.EqualTo(("f", "F")));
      Assert.That((g.ImageIndex, h.ImageIndex, h.SelectedImageIndex), Is.EqualTo((4, 5, 6)));
      Assert.That((i.ImageKey, j.ImageKey, j.SelectedImageKey), Is.EqualTo(("x", "y", "z")));
      Assert.That((k.Name, k.Text), Is.EqualTo(("k", "K")));
      Assert.That(nodes.Select(static n => n.Text), Is.EqualTo(new[] { "J", "I", "H", "G", "F", "E", "A", "B", "C", "D", "K" }));
    });
  }

  [Test]
  public void Given_a_collection_Then_it_has_the_WinForms_list_members() {
    var nodes = new TreeView().Nodes;
    var a = nodes.Add("A");
    var b = nodes.Add("B");
    var stranger = new TreeNode("S");
    Assert.Multiple(() => {
      Assert.That(nodes.Contains(a), Is.True);
      Assert.That(nodes.Contains(stranger), Is.False);
      Assert.That(nodes.IsReadOnly, Is.False);
    });

    var copy = new TreeNode[3];
    nodes.CopyTo(copy, 1);
    Assert.That(copy, Is.EqualTo(new[] { null, a, b }));

    nodes[0] = stranger;
    Assert.Multiple(() => {
      Assert.That(nodes.Select(static n => n.Text), Is.EqualTo(new[] { "S", "B" }));
      Assert.That(stranger.Parent, Is.Null);
      Assert.That(nodes.IndexOf(stranger), Is.EqualTo(0));
      Assert.That(a.TreeView, Is.Null, "the replaced node is detached");
      Assert.That(() => nodes[1] = stranger, Throws.ArgumentException, "a node lives in one collection");
    });
  }

  [Test]
  public void Given_a_node_whose_name_changes_Then_the_lookup_follows() {
    var tree = new TreeView();
    var node = tree.Nodes.Add("Text");
    Assert.That(tree.Nodes["key"], Is.Null);
    node.Name = "key";
    Assert.That(tree.Nodes["key"], Is.SameAs(node));
  }
}
