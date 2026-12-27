namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.GetNextControl(Control?, bool)"/> walks a container's subtree in tab order, as Windows
/// Forms does: siblings by <see cref="Control.TabIndex"/>, each child followed by its own children, hidden and
/// disabled controls included, no wrap. <see cref="Control.ResetText"/> empties the text.
/// </summary>
[TestFixture]
internal sealed class ControlGetNextControlTests {
  private static (Panel Root, Button A, Panel B, Button B1, Button B2, Button C) Tree() {
    var a = new Button { Name = "a", TabIndex = 0 };
    var b1 = new Button { Name = "b1", TabIndex = 1 };
    var b2 = new Button { Name = "b2", TabIndex = 0 };
    var b = new Panel { Name = "b", TabIndex = 1 };
    b.Controls.AddRange(b1, b2);
    var c = new Button { Name = "c", TabIndex = 1, Visible = false, Enabled = false };
    var root = new Panel();
    root.Controls.AddRange(c, b, a);
    return (root, a, b, b1, b2, c);
  }

  [Test]
  public void Given_a_subtree_When_walking_forward_from_the_start_Then_it_visits_every_control_in_tab_order() {
    var (root, a, b, b1, b2, c) = Tree();
    var visited = new List<Control>();
    for (var control = root.GetNextControl(null, true); control is not null; control = root.GetNextControl(control, true))
      visited.Add(control);

    // TabIndex ties (c and b) keep the Controls order; the hidden, disabled c still counts.
    Assert.That(visited, Is.EqualTo(new Control[] { a, c, b, b2, b1 }));
  }

  [Test]
  public void Given_a_subtree_When_walking_backward_from_the_start_Then_it_visits_the_reverse_order() {
    var (root, a, b, b1, b2, c) = Tree();
    var visited = new List<Control>();
    for (var control = root.GetNextControl(null, false); control is not null; control = root.GetNextControl(control, false))
      visited.Add(control);

    Assert.That(visited, Is.EqualTo(new Control[] { b1, b2, b, c, a }));
  }

  [Test]
  public void Given_the_last_control_When_walking_forward_Then_there_is_no_next_one() {
    var (root, _, _, b1, _, _) = Tree();

    Assert.That(root.GetNextControl(b1, true), Is.Null);
  }

  [Test]
  public void Given_a_control_outside_the_subtree_When_walking_Then_it_starts_at_the_container() {
    var (root, a, _, b1, _, _) = Tree();
    var stranger = new Button();

    Assert.Multiple(() => {
      Assert.That(root.GetNextControl(stranger, true), Is.SameAs(a));
      Assert.That(root.GetNextControl(stranger, false), Is.SameAs(b1));
    });
  }

  [Test]
  public void Given_a_nested_container_When_walking_its_subtree_Then_the_walk_stays_inside_it() {
    var (_, _, b, b1, b2, _) = Tree();

    Assert.Multiple(() => {
      Assert.That(b.GetNextControl(null, true), Is.SameAs(b2));
      Assert.That(b.GetNextControl(b2, true), Is.SameAs(b1));
      Assert.That(b.GetNextControl(b1, true), Is.Null);
      Assert.That(b.GetNextControl(b2, false), Is.Null);
    });
  }

  [Test]
  public void Given_a_control_without_children_When_walking_Then_there_is_nothing_to_visit() {
    var button = new Button();

    Assert.Multiple(() => {
      Assert.That(button.GetNextControl(null, true), Is.Null);
      Assert.That(button.GetNextControl(null, false), Is.Null);
    });
  }

  [Test]
  public void Given_a_text_When_resetting_it_Then_it_is_empty_and_TextChanged_fires() {
    var label = new Label { Text = "caption" };
    var changed = 0;
    label.TextChanged += (_, _) => ++changed;

    label.ResetText();

    Assert.Multiple(() => {
      Assert.That(label.Text, Is.Empty);
      Assert.That(changed, Is.EqualTo(1));
    });
  }
}
