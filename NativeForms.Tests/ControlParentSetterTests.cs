using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: assigning <c>Control.Parent</c> moves the control, and a control has one parent, as in Windows Forms.</summary>
[TestFixture]
internal sealed class ControlParentSetterTests {
  [Test]
  public void Assigning_Parent_adds_the_control_to_the_parents_controls_with_its_events() {
    var panel = new Panel();
    var button = new Button();
    var parentChanged = 0;
    var added = 0;
    button.ParentChanged += (_, _) => ++parentChanged;
    panel.ControlAdded += (_, _) => ++added;

    button.Parent = panel;

    Assert.Multiple(() => {
      Assert.That(button.Parent, Is.SameAs(panel));
      Assert.That(panel.Controls, Is.EqualTo(new Control[] { button }));
      Assert.That((parentChanged, added), Is.EqualTo((1, 1)));
    });
  }

  [Test]
  public void Assigning_another_Parent_moves_the_control() {
    var left = new Panel();
    var right = new Panel();
    var button = new Button { Parent = left };

    button.Parent = right;

    Assert.Multiple(() => {
      Assert.That(left.Controls, Is.Empty);
      Assert.That(right.Controls, Is.EqualTo(new Control[] { button }));
    });
  }

  [Test]
  public void Assigning_null_removes_the_control() {
    var panel = new Panel();
    var button = new Button { Parent = panel };
    var removed = 0;
    panel.ControlRemoved += (_, _) => ++removed;

    button.Parent = null;

    Assert.Multiple(() => {
      Assert.That(button.Parent, Is.Null);
      Assert.That(panel.Controls, Is.Empty);
      Assert.That(removed, Is.EqualTo(1));
    });
  }

  [Test]
  public void Adding_a_control_that_has_a_parent_moves_it_and_adding_a_child_again_moves_it_last() {
    var left = new Panel();
    var right = new Panel();
    var button = new Button();
    var label = new Label();
    left.Controls.Add(button);

    right.Controls.Add(button);
    right.Controls.Add(label);
    right.Controls.Add(button);

    Assert.Multiple(() => {
      Assert.That(left.Controls, Is.Empty);
      Assert.That(right.Controls, Is.EqualTo(new Control[] { label, button }));
      Assert.That(button.Parent, Is.SameAs(right));
    });
  }

  [Test]
  public void Assigning_the_same_Parent_again_changes_nothing() {
    var panel = new Panel();
    Button button = new(), other = new();
    panel.Controls.AddRange(button, other);

    button.Parent = panel;

    Assert.That(panel.Controls, Is.EqualTo(new Control[] { button, other }));
  }

  [Test]
  public void Assigning_the_Parent_of_a_shown_form_realizes_the_control() {
    var form = new Form();
    Application.Run(form, new HeadlessBackend());
    var button = new Button();

    button.Parent = form;

    Assert.That(button.IsHandleCreated, Is.True);
  }
}
