using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #438: <see cref="Control.MinimumSize"/> and the bounds constraints every size write goes through —
/// capped by <see cref="Control.MaximumSize"/>, then raised to <see cref="Control.MinimumSize"/>, the
/// Windows Forms <c>ApplyBoundsConstraints</c> order.
/// </summary>
[TestFixture]
internal sealed class ControlMinimumSizeTests {
  [Test]
  public void It_defaults_to_empty() => Assert.That(new Panel().MinimumSize, Is.EqualTo(Size.Empty));

  [TestCase(-1, 0)]
  [TestCase(0, -1)]
  public void A_negative_component_is_rejected(int width, int height) {
    var panel = new Panel();

    Assert.Multiple(() => {
      Assert.That(() => panel.MinimumSize = new(width, height), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(panel.MinimumSize, Is.EqualTo(Size.Empty));
    });
  }

  [Test]
  public void Assigning_it_grows_a_smaller_control_on_the_spot() {
    var panel = new Panel { Size = new(50, 20) };
    panel.MinimumSize = new(100, 30);

    Assert.That(panel.Size, Is.EqualTo(new Size(100, 30)));
  }

  [Test]
  public void A_zero_component_sets_no_floor_on_that_axis() {
    var panel = new Panel { Size = new(50, 20), MinimumSize = new(100, 0) };
    panel.Height = 5;

    Assert.That(panel.Size, Is.EqualTo(new Size(100, 5)));
  }

  [Test]
  public void A_smaller_assignment_is_raised_to_it() {
    var panel = new Panel { MinimumSize = new(100, 30) };
    panel.Size = new(50, 20);

    Assert.That(panel.Size, Is.EqualTo(new Size(100, 30)));
  }

  [Test]
  public void When_the_layout_gives_50_by_20_then_the_control_is_100_by_30() {
    var form = new Form { Bounds = new(0, 0, 50, 20) };
    var panel = new Panel { Dock = DockStyle.Fill, MinimumSize = new(100, 30) };
    form.Controls.Add(panel);
    Application.Run(form, new HeadlessBackend());

    Assert.That(panel.Size, Is.EqualTo(new Size(100, 30)));
  }

  [Test]
  public void An_anchored_child_stretched_below_it_stops_there() {
    var form = new Form { Bounds = new(0, 0, 300, 200) };
    var panel = new Panel { Bounds = new(10, 10, 200, 50), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, MinimumSize = new(150, 0) };
    form.Controls.Add(panel);
    Application.Run(form, new HeadlessBackend());

    form.Width = 200; // the stretch asks for 100

    Assert.That(panel.Width, Is.EqualTo(150));
  }

  [TestCase(false)]
  [TestCase(true)]
  public void Given_a_user_control_whose_designer_sets_a_size_limit_before_its_size_then_its_anchored_children_stay_put(bool maximum) {
    // #651, the corpus' ClearableTextBox: the limit is set while the user control is still at its 150 x 150
    // default, before Size = 191 x 53. Re-applying the limit is not a size given, so the default must not
    // become the anchor baseline and the later size must not stretch the right-anchored children by 41 px.
    var user = new UserControl();
    var text = new Panel { Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Bounds = new(3, 23, 148, 23) };
    var clear = new Panel { Anchor = AnchorStyles.Top | AnchorStyles.Right, Bounds = new(157, 23, 31, 23) };
    user.SuspendLayout();
    user.Controls.Add(clear);
    user.Controls.Add(text);
    if (maximum)
      user.MaximumSize = new(400, 200);
    else
      user.MinimumSize = new(84, 53);
    user.Size = new(191, 53);
    user.ResumeLayout(false);
    user.PerformLayout();
    var form = new Form { ClientSize = new(416, 276) };
    form.Controls.Add(user);

    Application.Run(form, new HeadlessBackend());

    Assert.Multiple(() => {
      Assert.That(text.Bounds, Is.EqualTo(new Rectangle(3, 23, 148, 23)));
      Assert.That(clear.Bounds, Is.EqualTo(new Rectangle(157, 23, 31, 23)));
    });
  }

  [Test]
  public void MaximumSize_caps_every_bounds_write_too() {
    var panel = new Panel { MaximumSize = new(80, 0) };
    panel.Size = new(200, 200);

    Assert.That(panel.Size, Is.EqualTo(new Size(80, 200)));
  }

  [Test]
  public void Assigning_MaximumSize_shrinks_a_larger_control_on_the_spot() {
    var panel = new Panel { Size = new(200, 200) };
    panel.MaximumSize = new(80, 90);

    Assert.That(panel.Size, Is.EqualTo(new Size(80, 90)));
  }

  [Test]
  public void Where_the_limits_cross_the_minimum_wins() {
    var panel = new Panel { MaximumSize = new(50, 50), MinimumSize = new(100, 10) };
    panel.Size = new(200, 20);

    Assert.That(panel.Size, Is.EqualTo(new Size(100, 20)));
  }

  [Test]
  public void A_form_takes_it_as_its_resize_limit() {
    var form = new Form { Size = new(100, 100) };
    form.MinimumSize = new(240, 120);

    Assert.Multiple(() => {
      Assert.That(form.MinimumSize, Is.EqualTo(new Size(240, 120)));
      Assert.That(form.Size, Is.EqualTo(new Size(240, 120)));
    });
  }

  [Test]
  public void A_form_raises_MinimumSizeChanged_and_MaximumSizeChanged_after_clamping() {
    var form = new Form { Size = new(100, 100) };
    var seen = new List<string>();
    form.MinimumSizeChanged += (_, _) => seen.Add($"min {form.Size.Width}x{form.Size.Height}");
    form.MaximumSizeChanged += (_, _) => seen.Add($"max {form.Size.Width}x{form.Size.Height}");

    form.MinimumSize = new(200, 150);
    form.MinimumSize = new(200, 150);
    form.MaximumSize = new(300, 160);

    Assert.That(seen, Is.EqualTo(new[] { "min 200x150", "max 200x150" }));
  }

  [Test]
  public void Scaling_scales_the_floor_and_keeps_the_scaled_size() {
    var panel = new Panel { Size = new(100, 40), MinimumSize = new(100, 40) };
    panel.Scale(new SizeF(0.5f, 0.5f));

    Assert.Multiple(() => {
      Assert.That(panel.MinimumSize, Is.EqualTo(new Size(50, 20)));
      Assert.That(panel.Size, Is.EqualTo(new Size(50, 20)), "the old floor must not clip the scaled size");
    });
  }
}
