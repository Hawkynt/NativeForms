using System.Drawing;
using Hawkynt.NativeForms.WinForms;
#if !NETFRAMEWORK // there for every file
using Region = Hawkynt.NativeForms.WinForms.Drawing.Region;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>Control.Region</c> from the compatibility package, kept on the control in the sparse store.</summary>
[TestFixture]
internal sealed class ControlRegionCompatTests {
  [Test]
  public void Given_A_control_When_nothing_sets_a_Region_Then_it_has_none() => Assert.That(new Panel().Region, Is.Null);

  [Test]
  public void Given_A_Region_When_set_Then_the_control_reads_the_same_region_back() {
    var button = new Button();
    var shape = new Region(new Rectangle(2, 2, 40, 20));

    button.Region = shape;

    Assert.That(button.Region, Is.SameAs(shape));
  }

  [Test]
  public void Given_A_Region_When_set_to_null_Then_the_control_is_rectangular_again() {
    var panel = new Panel { Region = new Region(new Rectangle(0, 0, 10, 10)) };

    panel.Region = null;

    Assert.That(panel.Region, Is.Null);
  }

  [Test]
  public void Given_Two_controls_When_one_gets_a_Region_Then_the_other_keeps_none() {
    var shaped = new Label { Region = new Region(new Rectangle(0, 0, 10, 10)) };
    var plain = new Label();

    Assert.Multiple(() => {
      Assert.That(shaped.Region, Is.Not.Null);
      Assert.That(plain.Region, Is.Null);
    });
  }
}
