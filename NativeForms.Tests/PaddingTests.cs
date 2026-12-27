using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: the <c>Padding</c> members Windows Forms code computes spacing with.</summary>
[TestFixture]
internal sealed class PaddingTests {
  [Test]
  public void Empty_has_no_spacing() {
    Assert.Multiple(() => {
      Assert.That(Padding.Empty, Is.EqualTo(new Padding(0)));
      Assert.That(Padding.Empty.All, Is.Zero);
    });
  }

  [Test]
  public void Size_is_the_horizontal_by_the_vertical_spacing() {
    Assert.That(new Padding(1, 2, 3, 4).Size, Is.EqualTo(new Size(4, 6)));
  }

  [Test]
  public void Paddings_add_and_subtract_side_by_side() {
    Padding a = new(1, 2, 3, 4), b = new(10, 20, 30, 40);

    Assert.Multiple(() => {
      Assert.That(a + b, Is.EqualTo(new Padding(11, 22, 33, 44)));
      Assert.That(b - a, Is.EqualTo(new Padding(9, 18, 27, 36)));
      Assert.That(Padding.Add(a, b), Is.EqualTo(a + b));
      Assert.That(Padding.Subtract(b, a), Is.EqualTo(b - a));
    });
  }

  [Test]
  public void Initializing_All_sets_every_side() {
    var padding = new Padding { All = 5 };
    var adjusted = new Padding(1, 2, 3, 4) with { All = 7 };

    Assert.Multiple(() => {
      Assert.That(padding, Is.EqualTo(new Padding(5)));
      Assert.That(adjusted, Is.EqualTo(new Padding(7)));
    });
  }
}
