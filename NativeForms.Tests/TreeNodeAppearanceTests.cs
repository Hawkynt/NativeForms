using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Per-node presentation on <see cref="TreeView"/>: <see cref="TreeNode.ForeColor"/> and
/// <see cref="TreeNode.BackColor"/> tint a node's label, and <see cref="TreeNode.ToolTipText"/> pops up
/// over a hovered node while <see cref="TreeView.ShowNodeToolTips"/> is on.
/// </summary>
[TestFixture]
internal sealed class TreeNodeAppearanceTests {
  private static readonly Color _Tint = Color.FromArgb(255, 200, 10, 20);
  private static readonly Color _Wash = Color.FromArgb(255, 250, 240, 10);

  private static string Hex(Color c) => $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

  /// <summary>Two root rows: "alpha" at y 0, "beta" one item height below.</summary>
  private static TreeView Show(out HeadlessCanvasPeer canvas, out HeadlessBackend backend) {
    var tree = new TreeView { Bounds = new(0, 0, 200, 200) };
    tree.Nodes.Add("alpha");
    tree.Nodes.Add("beta");
    backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(tree);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return tree;
  }

  private static string TextOp(RecordingGraphics g, string text)
      => g.Operations.Single(o => o.StartsWith($"text \"{text}\""));

  private static HeadlessPopupPeer PopupOf(HeadlessBackend backend) => backend.Created.OfType<HeadlessPopupPeer>().Single();

  // --- colours -----------------------------------------------------------------------------------

  [Test]
  public void A_new_node_inherits_the_trees_colours() {
    var node = new TreeNode("x");

    Assert.Multiple(() => {
      Assert.That(node.ForeColor, Is.EqualTo(Color.Empty));
      Assert.That(node.BackColor, Is.EqualTo(Color.Empty));
      Assert.That(node.ToolTipText, Is.Empty);
    });
  }

  [Test]
  public void Given_a_ForeColor_then_the_node_label_paints_in_it_and_its_siblings_do_not() {
    var tree = Show(out var canvas, out _);
    tree.Nodes[0].ForeColor = _Tint;

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(TextOp(g, "alpha"), Does.Contain(Hex(_Tint)));
      Assert.That(TextOp(g, "beta"), Does.Not.Contain(Hex(_Tint)));
    });
  }

  [Test]
  public void Given_a_BackColor_then_the_label_area_is_filled_behind_the_text() {
    var tree = Show(out var canvas, out _);
    tree.Nodes[1].BackColor = _Wash;

    var g = canvas.RaisePaint();
    var fill = g.Operations.Single(o => o.StartsWith($"fill {Hex(_Wash)}"));
    var parts = fill.Split(' ')[2].Split(',').Select(int.Parse).ToArray();
    var area = new Rectangle(parts[0], parts[1], parts[2], parts[3]);
    var text = g.TextRects.Single(t => t.Text == "beta").Bounds;
    var textWidth = "beta".Length * 7; // the recording measurement

    Assert.Multiple(() => {
      Assert.That(area.Top, Is.EqualTo(tree.ItemHeight), "on the second row");
      Assert.That(area.Height, Is.EqualTo(tree.ItemHeight));
      Assert.That(area.Left, Is.LessThanOrEqualTo(text.Left), "covers the label start");
      Assert.That(area.Right, Is.InRange(text.Left + textWidth, text.Left + textWidth + 8), "and ends just past the label, not at the tree edge");
      Assert.That(g.Operations.IndexOf(fill), Is.LessThan(g.Operations.IndexOf(TextOp(g, "beta"))), "behind the text");
    });
  }

  [Test]
  public void A_selected_node_keeps_the_selection_colours() {
    var tree = Show(out var canvas, out _);
    tree.Nodes[0].ForeColor = _Tint;
    tree.Nodes[0].BackColor = _Wash;
    tree.SelectedNode = tree.Nodes[0];

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(TextOp(g, "alpha"), Does.Not.Contain(Hex(_Tint)));
      Assert.That(g.Operations.Any(o => o.StartsWith($"fill {Hex(_Wash)}")), Is.False);
    });
  }

  [Test]
  public void Setting_a_colour_repaints_and_resetting_it_restores_the_tree_colour() {
    var tree = Show(out var canvas, out _);
    var before = TextOp(canvas.RaisePaint(), "alpha");
    var invalidations = canvas.InvalidateCount;

    tree.Nodes[0].ForeColor = _Tint;
    var repainted = canvas.InvalidateCount > invalidations;
    tree.Nodes[0].ForeColor = Color.Empty;

    Assert.Multiple(() => {
      Assert.That(repainted, Is.True);
      Assert.That(TextOp(canvas.RaisePaint(), "alpha"), Is.EqualTo(before));
    });
  }

  [Test]
  public void Assigning_the_current_colour_again_does_not_repaint() {
    var tree = Show(out var canvas, out _);
    tree.Nodes[0].ForeColor = _Tint;
    var invalidations = canvas.InvalidateCount;

    tree.Nodes[0].ForeColor = _Tint;

    Assert.That(canvas.InvalidateCount, Is.EqualTo(invalidations));
  }

  // --- tooltips ----------------------------------------------------------------------------------

  [Test]
  public void ShowNodeToolTips_is_off_by_default()
      => Assert.That(new TreeView().ShowNodeToolTips, Is.False);

  [Test]
  public void Given_ShowNodeToolTips_when_the_pointer_rests_on_a_node_then_its_tip_shows_and_auto_pops() {
    var tree = Show(out var canvas, out var backend);
    tree.ShowNodeToolTips = true;
    tree.Nodes[0].ToolTipText = "the first";

    canvas.RaiseMouseMove(10, 5);
    var timer = backend.Timers.Single();
    Assert.That(timer.StartedIntervals, Is.EqualTo(new[] { 500 }));

    timer.FireTick();
    var popup = PopupOf(backend);
    Assert.Multiple(() => {
      Assert.That(popup.IsShown, Is.True);
      Assert.That(popup.RaisePaint().DrewText("the first"), Is.True);
    });

    timer.FireTick();
    Assert.That(popup.IsShown, Is.False);
  }

  [Test]
  public void Moving_to_another_node_shows_that_nodes_tip() {
    var tree = Show(out var canvas, out var backend);
    tree.ShowNodeToolTips = true;
    tree.Nodes[0].ToolTipText = "the first";
    tree.Nodes[1].ToolTipText = "the second";

    canvas.RaiseMouseMove(10, 5);
    backend.Timers.Single().FireTick();
    var popup = PopupOf(backend);

    canvas.RaiseMouseMove(10, tree.ItemHeight + 5);
    Assert.That(popup.IsShown, Is.False, "the old tip goes with the hover");

    backend.Timers.Single().FireTick();
    Assert.That(popup.RaisePaint().DrewText("the second"), Is.True);
  }

  [Test]
  public void Leaving_or_pressing_hides_the_tip() {
    var tree = Show(out var canvas, out var backend);
    tree.ShowNodeToolTips = true;
    tree.Nodes[0].ToolTipText = "the first";

    canvas.RaiseMouseMove(10, 5);
    backend.Timers.Single().FireTick();
    var popup = PopupOf(backend);
    canvas.RaiseMouseLeave();
    var hiddenOnLeave = !popup.IsShown;

    canvas.RaiseMouseMove(10, 5);
    backend.Timers.Single().FireTick();
    canvas.RaiseMouseDown(10, 5);

    Assert.Multiple(() => {
      Assert.That(hiddenOnLeave, Is.True);
      Assert.That(popup.IsShown, Is.False);
    });
  }

  [Test]
  public void Without_ShowNodeToolTips_a_node_tip_never_arms() {
    var tree = Show(out var canvas, out var backend);
    tree.Nodes[0].ToolTipText = "the first";

    canvas.RaiseMouseMove(10, 5);

    Assert.That(backend.Timers, Is.Empty);
  }

  [TestCase("", TestName = "an empty tip text")]
  [TestCase(null, TestName = "a null tip text, normalized to empty")]
  public void A_node_without_tip_text_never_arms(string? text) {
    var tree = Show(out var canvas, out var backend);
    tree.ShowNodeToolTips = true;
    tree.Nodes[0].ToolTipText = text!;

    canvas.RaiseMouseMove(10, 5);

    Assert.Multiple(() => {
      Assert.That(tree.Nodes[0].ToolTipText, Is.Empty);
      Assert.That(backend.Timers, Is.Empty);
    });
  }

  [Test]
  public void The_empty_area_below_the_last_row_has_no_tip() {
    var tree = Show(out var canvas, out var backend);
    tree.ShowNodeToolTips = true;
    tree.Nodes[1].ToolTipText = "the second";

    canvas.RaiseMouseMove(10, 150);

    Assert.That(backend.Timers, Is.Empty);
  }
}
