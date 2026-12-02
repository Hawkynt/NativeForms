using System.Drawing;
using Hawkynt.NativeForms;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A control created without a size starts at its <see cref="Control.DefaultSize"/>, as in Windows
/// Forms: a docked <see cref="Label"/> or scroll bar that started at 0×0 kept its zero thickness and
/// was invisible.
/// </summary>
[TestFixture]
internal sealed class DefaultSizeTests {
  private sealed class Sized : OwnerDrawnControl {
    protected override Size DefaultSize => new(42, 7);
  }

  [Test]
  public void Label_starts_at_100_by_23()
      => Assert.That(new Label().Size, Is.EqualTo(new Size(100, 23)));

  [Test]
  public void VScrollBar_starts_at_scroll_bar_width_by_80()
      => Assert.That(new VScrollBar().Size, Is.EqualTo(new Size(17, 80)));

  [Test]
  public void HScrollBar_starts_at_80_by_scroll_bar_height()
      => Assert.That(new HScrollBar().Size, Is.EqualTo(new Size(80, 17)));

  [Test]
  public void A_control_without_a_default_stays_empty()
      => Assert.That(new Panel().Size, Is.EqualTo(Size.Empty));

  [Test]
  public void A_derived_control_can_override_the_default()
      => Assert.That(new Sized().Size, Is.EqualTo(new Size(42, 7)));

  [Test]
  public void An_explicit_size_replaces_the_default() {
    Assert.Multiple(() => {
      Assert.That(new Label { Width = 10 }.Size, Is.EqualTo(new Size(10, 23)));
      Assert.That(new Label { Bounds = new(1, 2, 3, 4) }.Bounds, Is.EqualTo(new Rectangle(1, 2, 3, 4)));
      Assert.That(new Label { Size = Size.Empty }.Size, Is.EqualTo(Size.Empty));
    });
  }

  [Test]
  public void A_docked_label_keeps_its_default_height_and_takes_the_width() {
    var panel = new Panel { Bounds = new(0, 0, 600, 400) };
    var label = new Label { Text = "docked", Dock = DockStyle.Top };

    panel.Controls.Add(label);

    Assert.That(label.Bounds, Is.EqualTo(new Rectangle(0, 0, 600, 23)));
  }

  [Test]
  public void Docked_scroll_bars_keep_their_thickness() {
    var panel = new Panel { Bounds = new(0, 0, 300, 200) };
    var vertical = new VScrollBar { Dock = DockStyle.Right };
    var horizontal = new HScrollBar { Dock = DockStyle.Bottom };

    panel.Controls.Add(vertical);
    panel.Controls.Add(horizontal);

    Assert.Multiple(() => {
      Assert.That(vertical.Width, Is.EqualTo(17));
      Assert.That(vertical.Height, Is.GreaterThan(0));
      Assert.That(horizontal.Height, Is.EqualTo(17));
      Assert.That(horizontal.Width, Is.GreaterThan(0));
    });
  }
}
