namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <see cref="Control.Visible"/> runs the overridable <c>SetVisibleCore</c>, and
/// <see cref="Control.AccessibleDefaultActionDescription"/> is what the accessibility object's default action reads.</summary>
[TestFixture]
internal sealed class ControlSetVisibleCoreTests {
  private sealed class Gated : OwnerDrawnControl {
    public readonly List<bool> Asked = [];
    public bool Allow = true;

    protected override void SetVisibleCore(bool value) {
      this.Asked.Add(value);
      base.SetVisibleCore(this.Allow ? value : this.Visible);
    }
  }

  [Test]
  public void Given_AnOverride_When_VisibleShowAndHideRun_Then_EachGoesThroughSetVisibleCore() {
    var control = new Gated();

    control.Visible = false;
    control.Show();
    control.Hide();

    Assert.Multiple(() => {
      Assert.That(control.Asked, Is.EqualTo(new[] { false, true, false }));
      Assert.That(control.Visible, Is.False);
    });
  }

  [Test]
  public void Given_AnOverrideThatVetoes_When_TheControlIsHidden_Then_ItStaysVisibleAndRaisesNothing() {
    var control = new Gated { Allow = false };
    var raised = 0;
    control.VisibleChanged += (_, _) => ++raised;

    control.Visible = false;

    Assert.Multiple(() => {
      Assert.That(control.Visible, Is.True);
      Assert.That(raised, Is.Zero);
    });
  }

  [Test]
  public void Given_ADefaultActionDescription_When_TheAccessibilityObjectIsAsked_Then_ItIsTheDefaultAction() {
    var button = new Button();
    Assert.That(button.AccessibilityObject.DefaultAction, Is.Null);

    button.AccessibleDefaultActionDescription = "Send";
    Assert.That((button.AccessibleDefaultActionDescription, button.AccessibilityObject.DefaultAction), Is.EqualTo(("Send", "Send")));

    button.AccessibleDefaultActionDescription = null;
    Assert.That(button.AccessibilityObject.DefaultAction, Is.Null);
  }
}
