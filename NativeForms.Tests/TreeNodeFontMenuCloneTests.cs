using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A node's own font and shortcut menu, and its deep copy (#765), as WinForms' <c>TreeNode.NodeFont</c>,
/// <c>TreeNode.ContextMenuStrip</c> and <c>TreeNode.Clone</c>: the font paints the node's label, the menu opens on
/// a right-click on the node's row instead of the tree's, and a clone copies every setting and every child.
/// </summary>
[TestFixture]
internal sealed class TreeNodeFontMenuCloneTests {
  /// <summary>Two root rows: "alpha" at y 0, "beta" one item height below.</summary>
  private static TreeView Show(out HeadlessCanvasPeer canvas, out HeadlessBackend backend, ContextMenuStrip? treeMenu = null) {
    var tree = new TreeView { Bounds = new(0, 0, 200, 200), ContextMenuStrip = treeMenu };
    tree.Nodes.Add("alpha");
    tree.Nodes.Add("beta");
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(tree);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return tree;
  }

  [Test]
  public void Given_a_node_font_Then_its_label_paints_in_it_and_its_siblings_in_the_trees_font() {
    var tree = Show(out var canvas, out _);
    var bold = new Font("Tahoma", 12, FontStyle.Bold);
    Assert.That(tree.Nodes[0].NodeFont, Is.Null, "a new node uses the tree's font");

    tree.Nodes[0].NodeFont = bold;
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.TextDraws.Single(t => t.Text == "alpha").Font, Is.EqualTo(bold));
      Assert.That(g.TextDraws.Single(t => t.Text == "beta").Font, Is.EqualTo(tree.Font));
    });

    tree.Nodes[0].NodeFont = null;
    g = canvas.RaisePaint();
    Assert.That(g.TextDraws.Single(t => t.Text == "alpha").Font, Is.EqualTo(tree.Font), "null goes back to the tree's font");
  }

  [Test]
  public void Given_a_node_menu_When_its_row_is_right_clicked_Then_the_nodes_menu_opens_and_elsewhere_the_trees() {
    var treeMenu = new ContextMenuStrip();
    treeMenu.Items.Add(new ToolStripMenuItem("Tree"));
    var nodeMenu = new ContextMenuStrip();
    nodeMenu.Items.Add(new ToolStripMenuItem("Node"));
    var tree = Show(out var canvas, out _, treeMenu);
    tree.Nodes[1].ContextMenuStrip = nodeMenu;
    var h = tree.ItemHeight;

    canvas.RaiseMouseDown(30, h + (h / 2), MouseButtons.Right);
    Assert.Multiple(() => {
      Assert.That(nodeMenu.IsOpen, Is.True, "the node's own menu");
      Assert.That(treeMenu.IsOpen, Is.False);
    });

    nodeMenu.Close();
    canvas.RaiseMouseDown(30, h / 2, MouseButtons.Right);
    Assert.Multiple(() => {
      Assert.That(treeMenu.IsOpen, Is.True, "a node without one opens the tree's");
      Assert.That(nodeMenu.IsOpen, Is.False);
    });
  }

  [Test]
  public void Given_a_node_When_cloned_Then_the_copy_has_its_settings_and_a_copy_of_every_child_but_no_place() {
    var menu = new ContextMenuStrip();
    var font = new Font("Tahoma", 9);
    var tag = new object();
    var tree = new TreeView();
    var original = tree.Nodes.Add("key", "Text", 1, 2);
    original.ImageKey = "image";
    original.SelectedImageKey = "selected";
    original.StateImageIndex = 3;
    original.StateImageKey = "state";
    original.ToolTipText = "Tip";
    original.ForeColor = Color.Red;
    original.BackColor = Color.Blue;
    original.NodeFont = font;
    original.ContextMenuStrip = menu;
    original.Checked = true;
    original.Tag = tag;
    original.Nodes.Add("child", "Child").Nodes.Add("Grandchild");
    original.Expand();

    var copy = original.Clone();

    Assert.Multiple(() => {
      Assert.That(copy, Is.Not.SameAs(original));
      Assert.That(copy.Text, Is.EqualTo("Text"));
      Assert.That(copy.Name, Is.EqualTo("key"));
      Assert.That(copy.ImageIndex, Is.EqualTo(1));
      Assert.That(copy.SelectedImageIndex, Is.EqualTo(2));
      Assert.That(copy.ImageKey, Is.EqualTo("image"));
      Assert.That(copy.SelectedImageKey, Is.EqualTo("selected"));
      Assert.That(copy.StateImageIndex, Is.EqualTo(3));
      Assert.That(copy.StateImageKey, Is.EqualTo("state"));
      Assert.That(copy.ToolTipText, Is.EqualTo("Tip"));
      Assert.That(copy.ForeColor, Is.EqualTo(Color.Red));
      Assert.That(copy.BackColor, Is.EqualTo(Color.Blue));
      Assert.That(copy.NodeFont, Is.EqualTo(font));
      Assert.That(copy.ContextMenuStrip, Is.SameAs(menu));
      Assert.That(copy.Checked, Is.True);
      Assert.That(copy.Tag, Is.SameAs(tag), "the tag is shared, not copied");
      Assert.That(copy.IsExpanded, Is.False, "a copy starts collapsed, as in WinForms");
      Assert.That(copy.Parent, Is.Null);
      Assert.That(copy.TreeView, Is.Null);
      Assert.That(copy.Nodes.Count, Is.EqualTo(1));
      Assert.That(copy.Nodes[0], Is.Not.SameAs(original.Nodes[0]));
      Assert.That(copy.Nodes[0].Name, Is.EqualTo("child"));
      Assert.That(copy.Nodes[0].Nodes[0].Text, Is.EqualTo("Grandchild"));
      Assert.That(original.Nodes.Count, Is.EqualTo(1), "the original keeps its children");
    });

    tree.Nodes.Add(copy);
    Assert.That(tree.Nodes.Count, Is.EqualTo(2), "the copy goes into a tree like any new node");
  }
}
