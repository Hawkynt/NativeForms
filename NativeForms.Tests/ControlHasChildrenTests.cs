namespace Hawkynt.NativeForms.Tests;

/// <summary><see cref="Control.HasChildren"/> answers without creating the child collection.</summary>
[TestFixture]
internal sealed class ControlHasChildrenTests {
  [Test]
  public void Given_AControl_Then_HasChildrenFollowsItsChildrenWithoutAllocating() {
    var panel = new Panel();
    var button = new Button();
    var before = GC.GetAllocatedBytesForCurrentThread();
    var empty = button.HasChildren;
    var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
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
