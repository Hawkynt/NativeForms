using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>ParentForm</c>, <c>Contains</c> and <c>ContainsFocus</c>, the parent-chain queries Windows Forms code makes.</summary>
[TestFixture]
internal sealed class ControlParentChainTests {
  [Test]
  public void ParentForm_is_the_form_around_the_parent_and_null_for_a_top_level_form() {
    var form = new Form();
    var user = new UserControl();
    var inner = new Panel();
    form.Controls.Add(user);
    user.Controls.Add(inner);

    Assert.Multiple(() => {
      Assert.That(user.ParentForm, Is.SameAs(form));
      Assert.That(inner.ParentForm, Is.SameAs(form));
      Assert.That(form.ParentForm, Is.Null);
      Assert.That(new UserControl().ParentForm, Is.Null);
    });
  }

  [Test]
  public void ParentForm_of_an_MDI_child_is_its_container() {
    var container = new Form { IsMdiContainer = true };
    var child = new Form { MdiParent = container };

    Assert.That(child.ParentForm, Is.SameAs(container));
  }

  [Test]
  public void Contains_is_true_for_children_at_any_depth_only() {
    var form = new Form();
    var panel = new Panel();
    var button = new Button();
    form.Controls.Add(panel);
    panel.Controls.Add(button);

    Assert.Multiple(() => {
      Assert.That(form.Contains(button), Is.True);
      Assert.That(panel.Contains(button), Is.True);
      Assert.That(button.Contains(panel), Is.False);
      Assert.That(panel.Contains(panel), Is.False, "a control does not contain itself");
      Assert.That(panel.Contains(null), Is.False);
    });
  }

  [Test]
  public void ContainsFocus_follows_the_focused_control_up_its_parent_chain() {
    var form = new Form();
    var left = new Panel();
    var right = new Panel();
    var first = new CheckBox { TabIndex = 0 };
    var second = new CheckBox { TabIndex = 1 };
    form.Controls.Add(left);
    form.Controls.Add(right);
    left.Controls.Add(first);
    right.Controls.Add(second);
    Application.Run(form, new HeadlessBackend());

    first.Focus();
    var whileFirst = (form.ContainsFocus, left.ContainsFocus, right.ContainsFocus, first.ContainsFocus);
    second.Focus();
    var whileSecond = (left.ContainsFocus, right.ContainsFocus, second.ContainsFocus);

    Assert.Multiple(() => {
      Assert.That(whileFirst, Is.EqualTo((true, true, false, true)));
      Assert.That(whileSecond, Is.EqualTo((false, true, true)));
    });
  }
}
