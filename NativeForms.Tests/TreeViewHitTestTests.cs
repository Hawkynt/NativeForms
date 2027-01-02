using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms <see cref="TreeView"/> members that answer where things are (#765): <c>HitTest</c> with the part of
/// the row a point is on, <c>TopNode</c> (read and scrolled to), <c>VisibleCount</c>, <c>GetNodeCount</c> and the
/// <c>BeginUpdate</c>/<c>EndUpdate</c> bracket.
/// </summary>
[TestFixture]
internal sealed class TreeViewHitTestTests {
  /// <summary>root0 (expanded: child00, child01), root1 (collapsed: child10), then root2..root19.</summary>
  private static TreeView Show(Action<TreeView>? configure = null) {
    var tree = new TreeView { Bounds = new(0, 0, 300, 220) };
    configure?.Invoke(tree);
    var root0 = tree.Nodes.Add("root0");
    root0.Nodes.Add("child00");
    root0.Nodes.Add("child01");
    tree.Nodes.Add("root1").Nodes.Add("child10");
    for (var i = 2; i < 20; ++i)
      tree.Nodes.Add("root" + i);
    root0.Expand();
    var form = new Form();
    form.Controls.Add(tree);
    Application.Run(form, new HeadlessBackend());
    return tree;
  }

  private static int Mid(TreeView tree, int row) => (row * tree.ItemHeight) + (tree.ItemHeight / 2);

  /// <summary>The parts a row is made of left to right, each named once, as the hit test reports them.</summary>
  private static string Parts(TreeView tree, int row, TreeNode expected) {
    var parts = new List<TreeViewHitTestLocations>();
    for (var x = 0; x < tree.Width; ++x) {
      var hit = tree.HitTest(x, Mid(tree, row));
      Assert.That(hit.Node, Is.SameAs(expected), $"x {x}");
      if (parts.Count == 0 || parts[^1] != hit.Location)
        parts.Add(hit.Location);
    }

    return string.Join(" ", parts);
  }

  [Test]
  public void Given_a_parent_and_a_leaf_Then_the_hit_test_names_the_parts_of_their_rows() {
    var tree = Show();
    Assert.Multiple(() => {
      Assert.That(Parts(tree, 0, tree.Nodes[0]), Is.EqualTo("PlusMinus Label RightOfLabel"), "a root with children");
      Assert.That(Parts(tree, 1, tree.Nodes[0].Nodes[0]), Is.EqualTo("Indent Label RightOfLabel"), "an indented leaf has no button");
      Assert.That(Parts(tree, 4, tree.Nodes[2]), Is.EqualTo("Indent Label RightOfLabel"), "a root leaf");
    });
  }

  [Test]
  public void Given_check_boxes_and_icons_Then_the_check_box_is_the_state_image_and_the_icon_the_image() {
    using var images = new ImageList { ImageSize = new(16, 16) };
    images.Images.Add(new HeadlessImage(16, 16, new int[16 * 16]));
    var tree = Show(t => { t.CheckBoxes = true; t.ImageList = images; });
    tree.Nodes[0].ImageIndex = 0;
    Assert.That(Parts(tree, 0, tree.Nodes[0]), Is.EqualTo("PlusMinus StateImage Image Label RightOfLabel"));
  }

  [Test]
  public void Given_points_off_the_rows_Then_the_hit_test_says_where_without_a_node() {
    var tree = Show(t => t.Height = 60);
    var below = Show();
    below.Nodes.Clear();
    below.Nodes.Add("only");
    Assert.Multiple(() => {
      Assert.That(tree.HitTest(10, -1).Location, Is.EqualTo(TreeViewHitTestLocations.AboveClientArea));
      Assert.That(tree.HitTest(10, 60).Location, Is.EqualTo(TreeViewHitTestLocations.BelowClientArea));
      Assert.That(tree.HitTest(-1, 5).Location, Is.EqualTo(TreeViewHitTestLocations.LeftOfClientArea));
      Assert.That(tree.HitTest(300, 5).Location, Is.EqualTo(TreeViewHitTestLocations.RightOfClientArea));
      Assert.That(tree.HitTest(10, -1).Node, Is.Null);
      Assert.That(below.HitTest(10, Mid(below, 3)).Location, Is.EqualTo(TreeViewHitTestLocations.None), "below the last row");
      Assert.That(below.HitTest(10, Mid(below, 3)).Node, Is.Null);
    });
  }

  [Test]
  public void Given_a_scrolled_tree_Then_the_top_node_is_the_first_shown_row_and_setting_it_scrolls_there() {
    var tree = Show();
    Assert.That(tree.TopNode, Is.SameAs(tree.Nodes[0]));

    tree.TopNode = tree.Nodes[5];
    Assert.Multiple(() => {
      Assert.That(tree.TopNode, Is.SameAs(tree.Nodes[5]));
      Assert.That(tree.HitTest(10, Mid(tree, 0)).Node, Is.SameAs(tree.Nodes[5]));
    });

    tree.TopNode = tree.Nodes[1].Nodes[0];
    Assert.Multiple(() => {
      Assert.That(tree.Nodes[1].IsExpanded, Is.True, "a hidden node's parents expand");
      Assert.That(tree.TopNode, Is.SameAs(tree.Nodes[1].Nodes[0]));
    });

    Assert.That(new TreeView().TopNode, Is.Null);
  }

  [Test]
  public void Given_a_tree_Then_its_visible_count_is_the_rows_that_fit_and_its_node_count_the_nodes() {
    var tree = Show();
    Assert.Multiple(() => {
      Assert.That(tree.VisibleCount, Is.EqualTo(220 / tree.ItemHeight));
      Assert.That(tree.GetNodeCount(false), Is.EqualTo(20));
      Assert.That(tree.GetNodeCount(true), Is.EqualTo(23));
    });
  }

  [Test]
  public void Given_an_update_bracket_When_nodes_change_inside_it_Then_the_tree_shows_them_afterwards() {
    var tree = Show();
    tree.BeginUpdate();
    tree.Nodes.Add("late");
    tree.EndUpdate();
    Assert.That(tree.Nodes[^1].Text, Is.EqualTo("late"));
  }

  [Test]
  public void Given_the_winforms_constructor_Then_the_hit_info_carries_node_and_location() {
    var node = new TreeNode("n");
    var info = new TreeViewHitTestInfo(node, TreeViewHitTestLocations.Label);
    Assert.Multiple(() => {
      Assert.That((info.Node, info.Location), Is.EqualTo((node, TreeViewHitTestLocations.Label)));
      Assert.That((int)TreeViewHitTestLocations.None, Is.EqualTo(0x1));
      Assert.That((int)TreeViewHitTestLocations.PlusMinus, Is.EqualTo(0x10));
      Assert.That((int)TreeViewHitTestLocations.LeftOfClientArea, Is.EqualTo(0x800));
    });
  }
}
