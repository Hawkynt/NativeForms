using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="Control.PointToClient"/> and the rectangle mappings are the inverse of
/// <see cref="Control.PointToScreen"/>; drag-and-drop hands out screen coordinates, so the inverse
/// is what tells a drop target where inside itself something landed.
/// </summary>
[TestFixture]
internal sealed class CoordinateMappingTests {
  private static (Form Form, Panel Panel, Button Button) Realize() {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    var panel = new Panel { Bounds = new(20, 30, 200, 150) };
    var button = new Button { Bounds = new(7, 9, 80, 24) };
    panel.Controls.Add(button);
    form.Controls.Add(panel);
    form.RealizeWindow(backend);
    ((HeadlessPeer)form.Peer!).ScreenOrigin = new(1000, 500);
    return (form, panel, button);
  }

  [TestCase(0, 0)]
  [TestCase(5, 6)]
  [TestCase(-15, -40)]
  [TestCase(5000, 3000)]
  public void PointToClient_inverts_PointToScreen(int x, int y) {
    var (_, _, button) = Realize();
    var p = new Point(x, y);

    Assert.That(button.PointToClient(button.PointToScreen(p)), Is.EqualTo(p));
  }

  [Test]
  public void A_screen_point_maps_into_the_nested_controls_client_space() {
    var (_, panel, button) = Realize();
    var screen = button.PointToScreen(new Point(3, 4));

    Assert.Multiple(() => {
      Assert.That(button.PointToClient(screen), Is.EqualTo(new Point(3, 4)));
      Assert.That(panel.PointToClient(screen), Is.EqualTo(new Point(7 + 3, 9 + 4)));
    });
  }

  [Test]
  public void Rectangles_translate_their_location_and_keep_their_size() {
    var (_, _, button) = Realize();
    var client = new Rectangle(2, 3, 40, 10);

    var screen = button.RectangleToScreen(client);

    Assert.Multiple(() => {
      Assert.That(screen.Location, Is.EqualTo(button.PointToScreen(client.Location)));
      Assert.That(screen.Size, Is.EqualTo(client.Size));
      Assert.That(button.RectangleToClient(screen), Is.EqualTo(client));
    });
  }

  [Test]
  public void An_unrealized_control_cannot_map_either_way() {
    var button = new Button();

    Assert.Multiple(() => {
      Assert.Throws<InvalidOperationException>(() => button.PointToClient(Point.Empty));
      Assert.Throws<InvalidOperationException>(() => button.RectangleToClient(Rectangle.Empty));
      Assert.Throws<InvalidOperationException>(() => button.RectangleToScreen(Rectangle.Empty));
    });
  }
}
