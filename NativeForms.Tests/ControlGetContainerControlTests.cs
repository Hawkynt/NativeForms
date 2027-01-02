using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <see cref="Control.GetContainerControl"/> and <see cref="IContainerControl"/> on the containers that track an active control.</summary>
[TestFixture]
internal sealed class ControlGetContainerControlTests {
  [Test]
  public void Given_ControlsInsideContainers_When_AskedForTheirContainer_Then_TheNearestOneAnswers() {
    var form = new Form();
    var panel = new Panel();
    var user = new UserControl();
    var inner = new TextBox();
    var split = new SplitContainer();
    var left = new Button();
    form.Controls.Add(panel);
    panel.Controls.Add(user);
    user.Controls.Add(inner);
    form.Controls.Add(split);
    split.Panel1.Controls.Add(left);

    Assert.Multiple(() => {
      Assert.That(inner.GetContainerControl(), Is.SameAs(user));
      Assert.That(user.GetContainerControl(), Is.SameAs(form), "a container answers with the one around it");
      Assert.That(panel.GetContainerControl(), Is.SameAs(form));
      Assert.That(left.GetContainerControl(), Is.SameAs(split));
      Assert.That(form.GetContainerControl(), Is.Null);
      Assert.That(new Button().GetContainerControl(), Is.Null);
    });
  }

  [Test]
  public void Given_AShownForm_When_ActivateControlIsCalledThroughTheInterface_Then_TheControlIsActiveAndFocused() {
    var first = new TextBox { TabIndex = 0 };
    var second = new TextBox { TabIndex = 1 };
    var form = new Form();
    form.Controls.Add(first);
    form.Controls.Add(second);
    Application.Run(form, new HeadlessBackend());

    var activated = ((IContainerControl)form).ActivateControl(second);

    Assert.Multiple(() => {
      Assert.That(activated, Is.True);
      Assert.That(second.GetContainerControl()!.ActiveControl, Is.SameAs(second));
      Assert.That(second.Focused, Is.True);
    });
  }

  [Test]
  public void Given_AUserControl_When_ActivateControlIsCalledBeforeItIsShown_Then_ItRemembersTheControl() {
    var user = new UserControl();
    var box = new TextBox();
    user.Controls.Add(box);

    Assert.Multiple(() => {
      Assert.That(((IContainerControl)user).ActivateControl(box), Is.True);
      Assert.That(user.ActiveControl, Is.SameAs(box));
    });
  }
}
