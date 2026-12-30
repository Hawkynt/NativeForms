using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.SetBounds(int, int, int, int, BoundsSpecified)"/> and the <see cref="Control.SetBoundsCore"/>
/// hook, as Windows Forms: every bounds write (<see cref="Control.Bounds"/>, <see cref="Control.Location"/>,
/// <see cref="Control.Size"/>, the four edges, a layout engine placing a child) reaches the hook, with the parts given.
/// </summary>
[TestFixture]
internal sealed class ControlSetBoundsTests {
  /// <summary>Keeps itself square and records what reached the hook.</summary>
  private sealed class Square : Panel {
    public readonly List<BoundsSpecified> Specified = [];

    protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified) {
      this.Specified.Add(specified);
      base.SetBoundsCore(x, y, width, width, specified);
    }
  }

  [Test]
  public void Given_all_four_values_When_SetBounds_Then_the_control_takes_them() {
    var button = new Button();

    button.SetBounds(1, 2, 30, 40);

    Assert.That(button.Bounds, Is.EqualTo(new Rectangle(1, 2, 30, 40)));
  }

  [Test]
  public void Given_some_parts_specified_When_SetBounds_Then_the_others_keep_their_values() {
    var button = new Button { Bounds = new(1, 2, 30, 40) };

    button.SetBounds(10, 20, 300, 400, BoundsSpecified.X | BoundsSpecified.Height);

    Assert.That(button.Bounds, Is.EqualTo(new Rectangle(10, 2, 30, 400)));
  }

  [Test]
  public void Given_an_override_When_any_bounds_member_is_set_Then_it_goes_through_SetBoundsCore() {
    var square = new Square();

    square.Bounds = new(0, 0, 50, 10);
    square.Location = new(5, 6);
    square.Size = new(70, 1);
    square.Left = 1;
    square.Top = 2;
    square.Width = 80;
    square.Height = 3;
    square.SetBounds(0, 0, 90, 90, BoundsSpecified.Size);

    Assert.Multiple(() => {
      Assert.That(square.Specified, Is.EqualTo(new[] {
        BoundsSpecified.All, BoundsSpecified.Location, BoundsSpecified.Size, BoundsSpecified.X, BoundsSpecified.Y,
        BoundsSpecified.Width, BoundsSpecified.Height, BoundsSpecified.Size,
      }));
      Assert.That(square.Bounds, Is.EqualTo(new Rectangle(1, 2, 90, 90)));
    });
  }

  [Test]
  public void Given_unchanged_bounds_When_set_again_Then_the_hook_is_not_called() {
    var square = new Square { Bounds = new(0, 0, 20, 20) };
    square.Specified.Clear();

    square.SetBounds(0, 0, 20, 20);
    square.Location = new(0, 0);

    Assert.That(square.Specified, Is.Empty);
  }

  [Test]
  public void Given_an_override_When_a_layout_docks_the_child_Then_the_hook_constrains_it() {
    var host = new Panel { Bounds = new(0, 0, 200, 100) };
    var square = new Square { Dock = DockStyle.Left, Width = 30 };
    host.Controls.Add(square);

    host.PerformLayout();

    Assert.That(square.Size, Is.EqualTo(new Size(30, 30)));
  }
}
