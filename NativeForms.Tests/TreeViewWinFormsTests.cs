using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The WinForms-shaped <see cref="TreeView"/> options (#452): tree-wide and state images, <c>FullPath</c>,
/// <see cref="TreeView.FullRowSelect"/>, <see cref="TreeView.HideSelection"/>, <see cref="TreeView.HotTracking"/>,
/// <see cref="TreeView.Indent"/>, <see cref="TreeView.LineColor"/>, <see cref="TreeView.Scrollable"/>,
/// <see cref="TreeView.BorderStyle"/>, owner draw and the node mouse events. Rows are 22 px high.
/// </summary>
[TestFixture]
internal sealed class TreeViewWinFormsTests {
  private const int _Icon = 18; // the row height minus 4: icons are drawn unscaled at this size

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  private static HeadlessCanvasPeer Realize(TreeView tree, out HeadlessBackend backend, bool focused = true) {
    backend = new HeadlessBackend();
    var form = new Form();
    var other = new TextBox { Bounds = new(400, 0, 80, 20) };
    form.Controls.Add(tree);
    form.Controls.Add(other);
    Application.Run(form, backend);
    if (focused)
      tree.Focus();
    else
      other.Focus();

    return backend.Created.OfType<HeadlessCanvasPeer>().Single(c => c.Bounds.Size == tree.Size);
  }

  private static HeadlessCanvasPeer Realize(TreeView tree, bool focused = true) => Realize(tree, out _, focused);

  /// <summary>An image list whose image <c>i</c> is filled with the marker <c>i + 1</c>.</summary>
  private static ImageList Images(int count, params string[] keys) {
    var images = new ImageList(_Icon);
    for (var i = 0; i < count; ++i) {
      var pixels = new int[_Icon * _Icon];
      Array.Fill(pixels, i + 1);
      if (i < keys.Length && keys[i].Length > 0)
        images.Add(keys[i], pixels);
      else
        images.Add(pixels);
    }

    return images;
  }

  /// <summary>The image indices drawn, in order, recovered from the markers.</summary>
  private static int[] DrawnIndices(RecordingGraphics g)
      => [.. g.DrawnImages.Select(i => ((HeadlessImage)i).Pixels![0] - 1)];

  /// <summary>a(a1, a2), b — a expanded.</summary>
  private static TreeView MakeTree() {
    var tree = new TreeView { Bounds = new(0, 0, 300, 220) };
    var a = tree.Nodes.Add("a");
    a.Nodes.Add("a1");
    a.Nodes.Add("a2");
    tree.Nodes.Add("b");
    a.Expand();
    return tree;
  }

  [Test]
  public void The_defaults_follow_WinForms_where_the_toolkit_has_no_reason_to_differ() {
    var tree = new TreeView();

    Assert.Multiple(() => {
      Assert.That(tree.ImageIndex, Is.EqualTo(-1));
      Assert.That(tree.ImageKey, Is.Null);
      Assert.That(tree.SelectedImageIndex, Is.EqualTo(-1));
      Assert.That(tree.SelectedImageKey, Is.Null);
      Assert.That(tree.StateImageList, Is.Null);
      Assert.That(tree.PathSeparator, Is.EqualTo("\\"));
      Assert.That(tree.Indent, Is.EqualTo(tree.ItemHeight), "the indent follows the row height until set");
      Assert.That(tree.LineColor, Is.EqualTo(Color.Empty));
      Assert.That(tree.FullRowSelect, Is.True, "full-row highlight, as the toolkit always drew it");
      Assert.That(tree.HideSelection, Is.True);
      Assert.That(tree.HotTracking, Is.False);
      Assert.That(tree.Scrollable, Is.True);
      Assert.That(tree.BorderStyle, Is.EqualTo(BorderStyle.Fixed3D));
      Assert.That(tree.DrawMode, Is.EqualTo(TreeViewDrawMode.Normal));
    });
  }

  // --- FullPath --------------------------------------------------------------------------------------

  [Test]
  public void FullPath_joins_the_labels_with_the_trees_PathSeparator() {
    var tree = MakeTree();
    var a1 = tree.Nodes[0].Nodes[0];

    Assert.That(a1.FullPath, Is.EqualTo("a\\a1"));
    tree.PathSeparator = " / ";
    Assert.Multiple(() => {
      Assert.That(a1.FullPath, Is.EqualTo("a / a1"));
      Assert.That(tree.Nodes[1].FullPath, Is.EqualTo("b"));
    });
  }

  [Test]
  public void FullPath_of_a_detached_node_uses_a_backslash() {
    var root = new TreeNode("root");
    var child = root.Nodes.Add("child");

    Assert.That(child.FullPath, Is.EqualTo("root\\child"));
  }

  // --- Images ----------------------------------------------------------------------------------------

  [Test]
  public void Given_SelectedImageIndex_2_when_a_node_is_selected_then_image_2_is_drawn_for_it() {
    using var images = Images(3);
    var tree = new TreeView { Bounds = new(0, 0, 300, 220), ImageList = images, ImageIndex = 0, SelectedImageIndex = 2 };
    tree.Nodes.Add("one");
    tree.Nodes.Add("two");
    var canvas = Realize(tree);

    Assert.That(DrawnIndices(canvas.RaisePaint()), Is.EqualTo(new[] { 0, 0 }), "the tree's default image for both nodes");

    tree.SelectedNode = tree.Nodes[1];
    Assert.That(DrawnIndices(canvas.RaisePaint()), Is.EqualTo(new[] { 0, 2 }));
  }

  [Test]
  public void A_nodes_own_images_override_the_trees_defaults() {
    using var images = Images(4, "", "", "", "star");
    var tree = new TreeView { Bounds = new(0, 0, 300, 220), ImageList = images, ImageIndex = 0, SelectedImageIndex = 2 };
    tree.Nodes.Add("own").ImageIndex = 1;
    var keyed = tree.Nodes.Add("keyed");
    keyed.SelectedImageKey = "star";
    var canvas = Realize(tree);
    tree.SelectedNode = keyed;

    Assert.That(DrawnIndices(canvas.RaisePaint()), Is.EqualTo(new[] { 1, 3 }));
  }

  [Test]
  public void The_trees_image_keys_are_used_when_no_index_is_set() {
    using var images = Images(2, "doc", "open");
    var tree = new TreeView { Bounds = new(0, 0, 300, 220), ImageList = images, ImageKey = "doc", SelectedImageKey = "open" };
    tree.Nodes.Add("x");
    tree.Nodes.Add("y");
    var canvas = Realize(tree);
    tree.SelectedNode = tree.Nodes[0];

    Assert.That(DrawnIndices(canvas.RaisePaint()), Is.EqualTo(new[] { 1, 0 }));
  }

  [Test]
  public void A_state_image_is_drawn_left_of_the_icon_and_pushes_the_label_right() {
    using var icons = Images(1);
    using var states = Images(2);
    var tree = new TreeView { Bounds = new(0, 0, 300, 220), ImageList = icons, ImageIndex = 0, StateImageList = states };
    tree.Nodes.Add("flagged").StateImageIndex = 1;
    tree.Nodes.Add("plain");
    var canvas = Realize(tree);

    var g = canvas.RaisePaint();
    var indent = tree.Indent;
    var cell = _Icon + 4; // an image cell: the icon and its gap

    Assert.Multiple(() => {
      Assert.That(g.DrawnImages, Has.Count.EqualTo(3), "a state image and an icon, then the plain node's icon");
      Assert.That(((HeadlessImage)g.DrawnImages[0]).Pixels![0], Is.EqualTo(2), "state image 1 first");
      Assert.That(g.Operations, Has.Some.StartsWith($"image {_Icon}x{_Icon} @{indent + 2},2,"), "the state image at the content's left");
      Assert.That(g.Operations, Has.Some.StartsWith($"image {_Icon}x{_Icon} @{indent + cell + 2},2,"), "the icon after it");
      Assert.That(g.TextRects.Single(t => t.Text == "flagged").Bounds.X, Is.EqualTo(indent + (2 * cell) + 2));
      Assert.That(g.TextRects.Single(t => t.Text == "plain").Bounds.X, Is.EqualTo(indent + cell + 2), "no state cell without a state image");
    });
  }

  [Test]
  public void With_CheckBoxes_the_first_two_state_images_replace_the_check_box_and_a_click_on_them_toggles() {
    using var states = Images(2);
    var tree = new TreeView { Bounds = new(0, 0, 300, 220), CheckBoxes = true, StateImageList = states };
    var node = tree.Nodes.Add("task");
    var canvas = Realize(tree);

    Assert.That(DrawnIndices(canvas.RaisePaint()), Is.EqualTo(new[] { 0 }), "unchecked: image 0");

    var x = tree.Indent + 5;
    canvas.RaiseMouseDown(x, 5);
    canvas.RaiseMouseUp(x, 5);

    Assert.Multiple(() => {
      Assert.That(node.Checked, Is.True);
      Assert.That(DrawnIndices(canvas.RaisePaint()), Is.EqualTo(new[] { 1 }), "checked: image 1");
    });
  }

  // --- Selection look --------------------------------------------------------------------------------

  [Test]
  public void Given_FullRowSelect_when_the_area_right_of_a_node_is_clicked_then_that_node_is_selected() {
    var tree = MakeTree();
    tree.FullRowSelect = true;
    var canvas = Realize(tree);

    canvas.RaiseMouseDown(280, 22 + 5); // far right of "a1"'s label
    canvas.RaiseMouseUp(280, 22 + 5);

    Assert.That(tree.SelectedNode, Is.SameAs(tree.Nodes[0].Nodes[0]));
    Assert.That(canvas.RaisePaint().Operations, Has.Some.EqualTo($"fill {Hex(tree.Theme.SelectionBackground)} 0,22,300,22"), "the whole row is highlighted");
  }

  [Test]
  public void Without_FullRowSelect_only_the_label_is_highlighted() {
    var tree = MakeTree();
    tree.FullRowSelect = false;
    var canvas = Realize(tree);
    tree.SelectedNode = tree.Nodes[1];

    var g = canvas.RaisePaint();
    var x = tree.Indent;
    var width = ("b".Length * 7) + 4;

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.None.EqualTo($"fill {Hex(tree.Theme.SelectionBackground)} 0,66,300,22"));
      Assert.That(g.Operations, Has.Some.EqualTo($"fill {Hex(tree.Theme.SelectionBackground)} {x},66,{width},22"));
    });
  }

  [Test]
  public void HideSelection_hides_the_highlight_while_the_tree_has_no_focus() {
    var tree = MakeTree();
    var canvas = Realize(tree, focused: false);
    tree.SelectedNode = tree.Nodes[1];
    var selection = Hex(tree.Theme.SelectionBackground);

    Assert.That(canvas.RaisePaint().Operations, Has.None.StartsWith($"fill {selection}"), "hidden by default");

    tree.HideSelection = false;
    Assert.That(canvas.RaisePaint().Operations, Has.Some.StartsWith($"fill {selection}"), "shown when asked to");
  }

  [Test]
  public void HideSelection_repaints_when_the_focus_comes_and_goes() {
    var tree = MakeTree();
    var canvas = Realize(tree, focused: false);
    tree.SelectedNode = tree.Nodes[1];
    var before = canvas.InvalidateCount;

    canvas.RaiseGotFocus();

    Assert.That(canvas.InvalidateCount, Is.GreaterThan(before));
  }

  [Test]
  public void HotTracking_draws_the_label_under_the_pointer_as_an_underlined_link() {
    var tree = MakeTree();
    tree.HotTracking = true;
    var canvas = Realize(tree);
    var accent = Hex(tree.Theme.Accent);

    canvas.RaiseMouseMove(60, 66 + 5); // over "b"
    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith($"text \"b\" {accent}"));
      Assert.That(g.Operations, Has.Some.Matches($"^line {accent} \\d+,\\d+-\\d+,\\d+$"), "underlined");
    });

    canvas.RaiseMouseLeave();
    Assert.That(canvas.RaisePaint().Operations, Has.None.StartsWith($"text \"b\" {accent}"), "nothing is hot once the pointer left");
  }

  [Test]
  public void Without_HotTracking_moving_the_pointer_repaints_nothing() {
    var tree = MakeTree();
    var canvas = Realize(tree);
    var before = canvas.InvalidateCount;

    canvas.RaiseMouseMove(60, 49);

    Assert.That(canvas.InvalidateCount, Is.EqualTo(before));
  }

  // --- Geometry, lines, frame and scrolling ----------------------------------------------------------

  [Test]
  public void Indent_sets_the_step_per_level_and_the_glyph_cell() {
    var tree = MakeTree();
    tree.Indent = 30;
    var canvas = Realize(tree);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.TextRects.Single(t => t.Text == "a").Bounds.X, Is.EqualTo(30 + 2), "a root's label after one cell");
      Assert.That(g.TextRects.Single(t => t.Text == "a1").Bounds.X, Is.EqualTo(60 + 2), "a child's label one indent further");
      Assert.That(g.Operations, Has.Some.EqualTo("rect " + Hex(tree.Theme.Border) + " 10,6,9,9"), "the glyph centred in the 30-px cell");
    });

    canvas.RaiseMouseDown(15, 5); // on the glyph
    Assert.That(tree.Nodes[0].IsExpanded, Is.False, "the glyph's cell moved with the indent");
  }

  [Test]
  public void Indent_rejects_a_negative_value()
    => Assert.That(() => new TreeView().Indent = -1, Throws.InstanceOf<ArgumentOutOfRangeException>());

  [Test]
  public void LineColor_colours_the_connectors() {
    var tree = MakeTree();
    tree.LineColor = Color.Red;
    var canvas = Realize(tree);

    var lines = canvas.RaisePaint().Operations.Where(o => o.StartsWith("line ") && o.EndsWith(" Dot")).ToList();

    Assert.That(lines, Is.Not.Empty.And.All.StartsWith("line #FFFF0000"));
  }

  [Test]
  public void BorderStyle_None_drops_the_frame() {
    var tree = MakeTree();
    var canvas = Realize(tree);
    var frame = $"rect {Hex(tree.Theme.Border)} 0,0,299,219";
    Assert.That(canvas.RaisePaint().Operations, Has.Some.EqualTo(frame));

    tree.BorderStyle = BorderStyle.None;
    Assert.That(canvas.RaisePaint().Operations, Has.None.EqualTo(frame));
  }

  [Test]
  public void Without_Scrollable_the_wheel_and_the_selection_leave_the_first_rows_in_view() {
    var tree = new TreeView { Bounds = new(0, 0, 200, 110), Scrollable = false }; // 5 rows
    for (var i = 0; i < 40; ++i)
      tree.Nodes.Add("Node" + i);

    var canvas = Realize(tree);
    canvas.RaiseMouseWheel(-120);
    tree.SelectedNode = tree.Nodes[30];

    Assert.That(tree.TopIndex, Is.Zero);
  }

  // --- Owner draw ------------------------------------------------------------------------------------

  [Test]
  public void OwnerDrawText_hands_each_label_to_DrawNode_and_paints_the_rest_itself() {
    var tree = MakeTree();
    tree.DrawMode = TreeViewDrawMode.OwnerDrawText;
    var drawn = new List<(string Text, Rectangle Bounds, TreeNodeStates State)>();
    tree.DrawNode += (_, e) => {
      drawn.Add((e.Node.Text, e.Bounds, e.State));
      e.DrawDefault = e.Node.Text == "b";
    };
    var canvas = Realize(tree);
    tree.SelectedNode = tree.Nodes[0];

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(drawn.Select(d => d.Text), Is.EqualTo(new[] { "a", "a1", "a2", "b" }));
      Assert.That(drawn[0].Bounds, Is.EqualTo(new Rectangle(22, 0, 7 + 4, 22)), "the label's cell");
      Assert.That(drawn[0].State, Is.EqualTo(TreeNodeStates.Selected | TreeNodeStates.Focused));
      Assert.That(g.DrewText("a1"), Is.False, "the handler drew that label");
      Assert.That(g.DrewText("b"), Is.True, "DrawDefault leaves the label to the tree");
      Assert.That(g.Operations, Has.Some.StartsWith("rect " + Hex(tree.Theme.Border) + " 6,6,9,9"), "the glyph is the tree's");
    });
  }

  [Test]
  public void OwnerDrawAll_hands_each_whole_row_to_DrawNode() {
    var tree = MakeTree();
    tree.CheckBoxes = true;
    tree.DrawMode = TreeViewDrawMode.OwnerDrawAll;
    tree.Nodes[1].Checked = true;
    var bounds = new List<Rectangle>();
    TreeNodeStates bState = default;
    tree.DrawNode += (_, e) => {
      bounds.Add(e.Bounds);
      if (e.Node.Text == "b")
        bState = e.State;
    };
    var canvas = Realize(tree);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(bounds, Is.EqualTo(new[] { new Rectangle(0, 0, 300, 22), new Rectangle(0, 22, 300, 22), new Rectangle(0, 44, 300, 22), new Rectangle(0, 66, 300, 22) }));
      Assert.That(bState, Is.EqualTo(TreeNodeStates.Checked));
      Assert.That(g.Operations.Count(o => o.StartsWith("text ")), Is.Zero, "the tree painted no node");
    });
  }

  [Test]
  public void An_owner_draw_mode_without_a_handler_paints_as_normal() {
    var tree = MakeTree();
    tree.DrawMode = TreeViewDrawMode.OwnerDrawAll;
    var canvas = Realize(tree);

    Assert.That(canvas.RaisePaint().DrewText("a1"), Is.True);
  }

  // --- Node mouse events and ItemDrag ----------------------------------------------------------------

  [Test]
  public void Given_NodeMouseClick_then_it_carries_the_node_and_the_button_also_for_right_clicks() {
    var tree = MakeTree();
    var clicks = new List<(string Node, MouseButtons Button, int Clicks, Point Location)>();
    tree.NodeMouseClick += (_, e) => clicks.Add((e.Node.Text, e.Button, e.Clicks, e.Location));
    var canvas = Realize(tree);

    canvas.RaiseMouseDown(40, 27);
    canvas.RaiseMouseUp(40, 27);
    canvas.RaiseMouseDown(40, 71, MouseButtons.Right);
    canvas.RaiseMouseUp(40, 71, MouseButtons.Right);

    Assert.Multiple(() => {
      Assert.That(clicks, Is.EqualTo(new[] { ("a1", MouseButtons.Left, 1, new Point(40, 27)), ("b", MouseButtons.Right, 1, new Point(40, 71)) }));
      Assert.That(tree.SelectedNode, Is.SameAs(tree.Nodes[0].Nodes[0]), "a right click does not select");
    });
  }

  [Test]
  public void A_click_on_the_expand_glyph_is_a_node_click_too() {
    var tree = MakeTree();
    TreeNode? clicked = null;
    tree.NodeMouseClick += (_, e) => clicked = e.Node;
    var canvas = Realize(tree);

    canvas.RaiseMouseDown(11, 5);
    canvas.RaiseMouseUp(11, 5);

    Assert.Multiple(() => {
      Assert.That(clicked, Is.SameAs(tree.Nodes[0]));
      Assert.That(tree.Nodes[0].IsExpanded, Is.False, "and the glyph still toggled");
    });
  }

  [Test]
  public void A_release_over_another_node_or_below_the_rows_is_no_click() {
    var tree = MakeTree();
    var count = 0;
    tree.NodeMouseClick += (_, _) => ++count;
    var canvas = Realize(tree);

    canvas.RaiseMouseDown(40, 5);
    canvas.RaiseMouseUp(40, 27);
    canvas.RaiseMouseDown(40, 200);
    canvas.RaiseMouseUp(40, 200);

    Assert.That(count, Is.Zero);
  }

  [Test]
  public void NodeMouseDoubleClick_fires_on_the_second_press_and_the_node_still_toggles() {
    var tree = MakeTree();
    var doubles = new List<(TreeNode Node, int Clicks)>();
    var singles = 0;
    tree.NodeMouseDoubleClick += (_, e) => doubles.Add((e.Node, e.Clicks));
    tree.NodeMouseClick += (_, _) => ++singles;
    var canvas = Realize(tree);

    for (var i = 0; i < 2; ++i) {
      canvas.RaiseMouseDown(40, 5);
      canvas.RaiseMouseUp(40, 5);
    }

    Assert.Multiple(() => {
      Assert.That(doubles, Is.EqualTo(new[] { (tree.Nodes[0], 2) }));
      Assert.That(singles, Is.EqualTo(1), "the first click only");
      Assert.That(tree.Nodes[0].IsExpanded, Is.False, "the double click collapsed the node");
    });
  }

  [Test]
  public void NodeMouseHover_fires_once_the_pointer_rested_on_a_node() {
    var tree = MakeTree();
    var hovered = new List<string>();
    tree.NodeMouseHover += (_, e) => hovered.Add(e.Node.Text);
    var canvas = Realize(tree, out var backend);

    canvas.RaiseMouseMove(40, 27);
    var timer = backend.Timers.Last();
    Assert.That(timer.IsRunning, Is.True, "armed on entering the node");
    timer.FireTick();
    canvas.RaiseMouseMove(45, 28); // the same node: not armed again
    Assert.That(timer.IsRunning, Is.False);

    Assert.That(hovered, Is.EqualTo(new[] { "a1" }));
  }

  [Test]
  public void ItemDrag_carries_the_node_and_the_button_without_AllowReorder() {
    var tree = MakeTree();
    var drags = new List<(MouseButtons Button, object? Item)>();
    tree.ItemDrag += (_, e) => drags.Add((e.Button, e.Item));
    var canvas = Realize(tree);

    canvas.RaiseMouseDown(40, 71);
    canvas.RaiseMouseMove(40, 80);
    canvas.RaiseMouseMove(40, 90); // one ItemDrag per press
    canvas.RaiseMouseUp(40, 90);
    canvas.RaiseMouseDown(40, 27, MouseButtons.Right);
    canvas.RaiseMouseMove(60, 27);
    canvas.RaiseMouseUp(60, 27, MouseButtons.Right);

    Assert.Multiple(() => {
      Assert.That(drags, Is.EqualTo(new (MouseButtons, object?)[] { (MouseButtons.Left, tree.Nodes[1]), (MouseButtons.Right, tree.Nodes[0].Nodes[0]) }));
      Assert.That(tree.DropPreview.Dragging, Is.False, "no reorder without AllowReorder");
    });
  }

  [Test]
  public void A_right_drag_never_reorders() {
    var tree = MakeTree();
    tree.AllowReorder = true;
    var canvas = Realize(tree);

    canvas.RaiseMouseDown(40, 49, MouseButtons.Right);
    canvas.RaiseMouseMove(40, 10);

    Assert.That(tree.DropPreview.Dragging, Is.False);
  }
}
