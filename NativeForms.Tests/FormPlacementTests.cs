using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#770: <c>CenterToScreen</c>, <c>CenterToParent</c> and the desktop coordinates of a form.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class FormPlacementTests {
  private static readonly ScreenInfo _Left = new(new(-1280, 0, 1280, 1024), new(-1280, 0, 1280, 984), false, "LEFT");
  private static readonly ScreenInfo _Main = new(new(0, 0, 1920, 1080), new(0, 40, 1920, 1040), true, "MAIN");

  [SetUp]
  public void Register() {
    BackendRegistry.Clear();
    BackendRegistry.Register(new HeadlessBackend { Screens = [_Left, _Main] });
  }

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private sealed class Placed : Form {
    public void ToScreen() => this.CenterToScreen();
    public void ToParent() => this.CenterToParent();
  }

  [Test]
  public void CenterToScreen_centers_the_form_in_the_working_area_of_its_screen() {
    var form = new Placed { Bounds = new(-900, 100, 400, 300) };

    form.ToScreen();

    Assert.That(form.Location, Is.EqualTo(new Point(-1280 + (1280 - 400) / 2, (984 - 300) / 2)));
  }

  [Test]
  public void CenterToParent_centers_the_form_over_its_owner() {
    var owner = new Form { Bounds = new(100, 100, 800, 600) };
    var form = new Placed { Bounds = new(0, 0, 200, 100), Owner = owner };

    form.ToParent();

    Assert.That(form.Location, Is.EqualTo(new Point(100 + 300, 100 + 250)));
  }

  [Test]
  public void CenterToParent_without_an_owner_centers_on_the_screen() {
    var form = new Placed { Bounds = new(10, 50, 200, 100) };

    form.ToParent();

    Assert.That(form.Location, Is.EqualTo(new Point((1920 - 200) / 2, 40 + (1040 - 100) / 2)));
  }

  [Test]
  public void The_desktop_coordinates_are_relative_to_the_working_area() {
    var form = new Form { Bounds = new(100, 140, 400, 300) };

    var location = form.DesktopLocation;
    var bounds = form.DesktopBounds;
    form.SetDesktopLocation(10, 20);
    var moved = form.Bounds;
    form.SetDesktopBounds(0, 0, 640, 480);

    Assert.Multiple(() => {
      Assert.That(location, Is.EqualTo(new Point(100, 100)));
      Assert.That(bounds, Is.EqualTo(new Rectangle(100, 100, 400, 300)));
      Assert.That(moved, Is.EqualTo(new Rectangle(10, 60, 400, 300)));
      Assert.That(form.Bounds, Is.EqualTo(new Rectangle(0, 40, 640, 480)));
    });
  }

  [Test]
  public void Assigning_the_desktop_coordinates_places_the_form_in_the_working_area() {
    var form = new Form { Bounds = new(0, 40, 100, 100) };

    form.DesktopLocation = new(5, 5);
    var location = form.Location;
    form.DesktopBounds = new(1, 2, 300, 200);

    Assert.Multiple(() => {
      Assert.That(location, Is.EqualTo(new Point(5, 45)));
      Assert.That(form.Bounds, Is.EqualTo(new Rectangle(1, 42, 300, 200)));
    });
  }
}
