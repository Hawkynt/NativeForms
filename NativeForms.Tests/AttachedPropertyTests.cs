using Hawkynt.NativeForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#512: values attached to a control from outside, kept in its lazy appearance slot.</summary>
[TestFixture]
internal sealed class AttachedPropertyTests {
  private static readonly AttachedProperty<int> _number = new(7);
  private static readonly AttachedProperty<string?> _word = new();

  [Test]
  public void Given_AControlWithoutAValue_Then_TheDefaultIsReturned() {
    var button = new Button();

    Assert.Multiple(() => {
      Assert.That(_number.Get(button), Is.EqualTo(7));
      Assert.That(_number.IsSet(button), Is.False);
      Assert.That(_word.Get(button), Is.Null);
      Assert.That(_number.Clear(button), Is.False);
    });
  }

  [Test]
  public void Given_ValuesOnSeveralProperties_Then_EachKeepsItsOwnAndClearingOneLeavesTheOthers() {
    var button = new Button();
    var other = new Button();
    var third = new AttachedProperty<bool>();
    _number.Set(button, 1);
    _word.Set(button, "one");
    third.Set(button, true);
    _number.Set(button, 2);

    Assert.Multiple(() => {
      Assert.That(_number.Get(button), Is.EqualTo(2), "set again, not added twice");
      Assert.That(_word.Get(button), Is.EqualTo("one"));
      Assert.That(third.Get(button), Is.True);
      Assert.That(_number.Get(other), Is.EqualTo(7), "values belong to one control");
      Assert.That(_word.Clear(button), Is.True);
      Assert.That(_word.IsSet(button), Is.False);
      Assert.That(_number.Get(button), Is.EqualTo(2));
      Assert.That(third.Get(button), Is.True);
    });
  }

  [Test]
  public void Given_AnAttachedValue_Then_TheControlsAppearanceStaysAmbient() {
    var parent = new Panel { ForeColor = System.Drawing.Color.Red };
    var child = new Button();
    parent.Controls.Add(child);
    _number.Set(child, 3);

    Assert.That(child.ForeColor, Is.EqualTo(System.Drawing.Color.Red));
  }
}
