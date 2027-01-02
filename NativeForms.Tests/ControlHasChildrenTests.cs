using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="Control.HasChildren"/> answers without creating the child collection.</summary>
[TestFixture]
internal sealed class ControlHasChildrenTests {
  [Test]
  public void Given_AControl_Then_HasChildrenFollowsItsChildrenWithoutAllocating() {
    var panel = new Panel();
    var button = new Button();
    var empty = true;
    var allocated = AllocationMeter.Measure(() => empty = button.HasChildren, 1, warmups: 0);
    panel.Controls.Add(button);

    Assert.Multiple(() => {
      Assert.That(empty, Is.False);
      Assert.That(allocated, Is.Zero);
      Assert.That(panel.HasChildren, Is.True);
      panel.Controls.Remove(button);
      Assert.That(panel.HasChildren, Is.False);
    });
  }
}
