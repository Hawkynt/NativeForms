using System.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The Control and container members WinForms code uses that converted code used to lose (#770), on the
/// headless model: geometry, painting hooks, input capture and the parent chain.
/// </summary>
[TestFixture]
internal sealed class ControlMembersTests {
  // --- ClientSize --------------------------------------------------------------------------------

  [Test]
  public void ClientSize_of_a_control_is_its_client_rectangle_size() {
    var panel = new Panel { Bounds = new(30, 40, 200, 100), Padding = new(5) };
    var box = new TextBox { Size = new(80, 24) };

    Assert.Multiple(() => {
      Assert.That(panel.ClientSize, Is.EqualTo(new Size(200, 100)));
      Assert.That(box.ClientSize, Is.EqualTo(box.ClientRectangle.Size));
    });
  }

  [Test]
  public void Setting_ClientSize_of_a_control_resizes_it_and_keeps_its_location() {
    var panel = new Panel { Bounds = new(30, 40, 200, 100) };
    var resized = 0;
    panel.ClientSizeChanged += (_, _) => ++resized;

    panel.ClientSize = new(120, 60);

    Assert.Multiple(() => {
      Assert.That(panel.Bounds, Is.EqualTo(new Rectangle(30, 40, 120, 60)));
      Assert.That(panel.ClientSize, Is.EqualTo(new Size(120, 60)));
      Assert.That(resized, Is.EqualTo(1));
    });
  }

  [Test]
  public void ClientSize_through_a_Control_reference_reaches_a_forms_own() {
    Control form = new Form { ClientSize = new(320, 240) };
    Control user = new UserControl();

    user.ClientSize = new(150, 90);

    Assert.Multiple(() => {
      Assert.That(form.ClientSize, Is.EqualTo(new Size(320, 240)));
      Assert.That(((UserControl)user).Size, Is.EqualTo(new Size(150, 90)));
    });
  }
}
