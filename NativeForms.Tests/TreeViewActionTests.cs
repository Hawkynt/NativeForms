using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The <see cref="TreeViewAction"/> a tree's events carry (#765), as WinForms' <c>TreeViewEventArgs.Action</c>:
/// what the user did with the mouse is <c>ByMouse</c>, with the keys <c>ByKeyboard</c>, what code did
/// <c>Unknown</c>, and the expand and collapse events say <c>Expand</c> and <c>Collapse</c> however they came.
/// </summary>
[TestFixture]
internal sealed class TreeViewActionTests {
  /// <summary>root0 (child00), root1 — collapsed, two rows.</summary>
  private static TreeView Show(out HeadlessCanvasPeer canvas, bool checkBoxes = false) {
    var tree = new TreeView { Bounds = new(0, 0, 300, 220), CheckBoxes = checkBoxes };
    tree.Nodes.Add("root0").Nodes.Add("child00");
    tree.Nodes.Add("root1");
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(tree);
    Application.Run(form, backend);
    canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();
    return tree;
  }

  private static List<string> Record(TreeView tree) {
    var log = new List<string>();
    tree.BeforeSelect += (_, e) => log.Add($"BeforeSelect {e.Node.Text} {e.Action}");
    tree.AfterSelect += (_, e) => log.Add($"AfterSelect {e.Node.Text} {e.Action}");
    tree.BeforeExpand += (_, e) => log.Add($"BeforeExpand {e.Action}");
    tree.AfterExpand += (_, e) => log.Add($"AfterExpand {e.Action}");
    tree.BeforeCollapse += (_, e) => log.Add($"BeforeCollapse {e.Action}");
    tree.AfterCollapse += (_, e) => log.Add($"AfterCollapse {e.Action}");
    tree.BeforeCheck += (_, e) => log.Add($"BeforeCheck {e.Action}");
    tree.AfterCheck += (_, e) => log.Add($"AfterCheck {e.Action}");
    return log;
  }

  [Test]
  public void Given_code_that_selects_and_checks_Then_the_events_say_unknown() {
    var tree = Show(out _);
    var log = Record(tree);

    tree.SelectedNode = tree.Nodes[1];
    tree.Nodes[1].Checked = true;

    Assert.That(log, Is.EqualTo(new[] {
      "BeforeSelect root1 Unknown", "AfterSelect root1 Unknown", "BeforeCheck Unknown", "AfterCheck Unknown",
    }));
  }

  [Test]
  public void Given_a_click_on_a_row_Then_the_selection_events_say_by_mouse_and_code_afterwards_unknown() {
    var tree = Show(out var canvas);
    var log = Record(tree);

    canvas.RaiseMouseDown(60, tree.ItemHeight + 2);
    canvas.RaiseMouseUp(60, tree.ItemHeight + 2);
    tree.SelectedNode = tree.Nodes[0];

    Assert.That(log, Is.EqualTo(new[] {
      "BeforeSelect root1 ByMouse", "AfterSelect root1 ByMouse", "BeforeSelect root0 Unknown", "AfterSelect root0 Unknown",
    }));
  }

  [Test]
  public void Given_the_arrow_keys_Then_the_selection_events_say_by_keyboard() {
    var tree = Show(out var canvas);
    tree.SelectedNode = tree.Nodes[0];
    var log = Record(tree);

    canvas.RaiseKeyDown(Keys.Down);

    Assert.That(log, Is.EqualTo(new[] { "BeforeSelect root1 ByKeyboard", "AfterSelect root1 ByKeyboard" }));
  }

  [Test]
  public void Given_space_on_a_check_box_tree_Then_the_check_events_say_by_keyboard() {
    var tree = Show(out var canvas, checkBoxes: true);
    tree.SelectedNode = tree.Nodes[1];
    var log = Record(tree);

    canvas.RaiseKeyDown(Keys.Space);

    Assert.That(log, Is.EqualTo(new[] { "BeforeCheck ByKeyboard", "AfterCheck ByKeyboard" }));
  }

  [Test]
  public void Given_expanding_and_collapsing_by_key_or_code_Then_those_events_say_expand_and_collapse() {
    var tree = Show(out var canvas);
    tree.SelectedNode = tree.Nodes[0];
    var log = Record(tree);

    canvas.RaiseKeyDown(Keys.Add);
    tree.Nodes[0].Collapse();

    Assert.That(log, Is.EqualTo(new[] { "BeforeExpand Expand", "AfterExpand Expand", "BeforeCollapse Collapse", "AfterCollapse Collapse" }));
  }

  [Test]
  public void Given_the_winforms_constructors_Then_the_arguments_carry_what_they_were_given() {
    var node = new TreeNode("n");
    var args = new TreeViewEventArgs(node, TreeViewAction.ByMouse);
    var cancel = new TreeViewCancelEventArgs(node, true, TreeViewAction.Expand);
    var edit = new NodeLabelEditEventArgs(node);
    Assert.Multiple(() => {
      Assert.That((args.Node, args.Action), Is.EqualTo((node, TreeViewAction.ByMouse)));
      Assert.That(new TreeViewEventArgs(node).Action, Is.EqualTo(TreeViewAction.Unknown));
      Assert.That((cancel.Node, cancel.Cancel, cancel.Action), Is.EqualTo((node, true, TreeViewAction.Expand)));
      Assert.That((edit.Node, edit.Label, edit.CancelEdit), Is.EqualTo((node, (string?)null, false)));
      Assert.That((int)TreeViewAction.Unknown, Is.EqualTo(0));
      Assert.That((int)TreeViewAction.ByKeyboard, Is.EqualTo(1));
      Assert.That((int)TreeViewAction.ByMouse, Is.EqualTo(2));
      Assert.That((int)TreeViewAction.Collapse, Is.EqualTo(3));
      Assert.That((int)TreeViewAction.Expand, Is.EqualTo(4));
    });
  }
}
