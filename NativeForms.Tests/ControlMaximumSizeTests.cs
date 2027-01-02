using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#428: <see cref="Control.MaximumSize"/>, the WinForms cap on auto-size results.</summary>
[TestFixture]
internal sealed class ControlMaximumSizeTests {
  [Test]
  public void It_defaults_to_empty_meaning_unbounded() => Assert.That(new Label().MaximumSize, Is.EqualTo(Size.Empty));

  [Test]
  public void It_round_trips() {
    var panel = new Panel { MaximumSize = new(300, 0) };

    Assert.That(panel.MaximumSize, Is.EqualTo(new Size(300, 0)));
  }

  [TestCase(-1, 0)]
  [TestCase(0, -1)]
  public void A_negative_component_is_rejected(int width, int height) {
    var label = new Label();

    Assert.Multiple(() => {
      Assert.That(() => label.MaximumSize = new(width, height), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(label.MaximumSize, Is.EqualTo(Size.Empty), "a rejected value is not stored");
    });
  }

  [Test]
  public void A_form_still_takes_it_as_its_resize_limit() {
    var form = new Form { Size = new(500, 500) };
    form.MaximumSize = new(300, 200);

    Assert.Multiple(() => {
      Assert.That(form.MaximumSize, Is.EqualTo(new Size(300, 200)));
      Assert.That(form.Size, Is.EqualTo(new Size(300, 200)));
    });
  }
}
