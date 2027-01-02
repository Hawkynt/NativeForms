using System.Drawing;
using Hawkynt.NativeForms;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="FormStartPosition.WindowsDefaultLocation"/> and <see cref="FormStartPosition.WindowsDefaultBounds"/>:
/// the desktop places the window — successive windows cascade down from the working area's top-left corner,
/// and the default size is three quarters of the working area.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class FormDefaultStartPositionTests {
  private static readonly Rectangle WorkingArea = new(0, 40, 1000, 760);

  [SetUp]
  public void ResetCascade() => Form.ResetDefaultLocations();

  private static HeadlessBackend Backend() => new() {
    ScreenSize = new(1000, 800),
    Screens = [new ScreenInfo(new(0, 0, 1000, 800), WorkingArea, true, "DISPLAY1")],
  };

  private static Form Show(FormStartPosition position, HeadlessBackend backend, Size size) {
    var form = new Form { Size = size, Location = new(500, 500), StartPosition = position };
    Application.Run(form, backend);
    return form;
  }

  [Test]
  public void The_first_default_location_is_the_working_area_corner_with_the_size_kept() {
    var form = Show(FormStartPosition.WindowsDefaultLocation, Backend(), new(300, 200));

    Assert.That(form.Bounds, Is.EqualTo(new Rectangle(WorkingArea.Location, new(300, 200))));
  }

  [Test]
  public void Successive_default_locations_cascade() {
    var backend = Backend();
    var first = Show(FormStartPosition.WindowsDefaultLocation, backend, new(300, 200));
    var second = Show(FormStartPosition.WindowsDefaultLocation, backend, new(300, 200));
    var step = second.Location.X - first.Location.X;

    Assert.Multiple(() => {
      Assert.That(step, Is.GreaterThan(0));
      Assert.That(second.Location, Is.EqualTo(new Point(first.Location.X + step, first.Location.Y + step)));
    });
  }

  [Test]
  public void A_cascade_that_would_leave_the_working_area_starts_over_at_the_corner() {
    var backend = Backend();
    Form last = Show(FormStartPosition.WindowsDefaultLocation, backend, new(300, 600));
    for (var i = 0; i < 20 && last.Location != WorkingArea.Location; ++i)
      last = Show(FormStartPosition.WindowsDefaultLocation, backend, new(300, 600));

    var placed = Show(FormStartPosition.WindowsDefaultLocation, backend, new(300, 600));

    Assert.That(Rectangle.Intersect(placed.Bounds, WorkingArea), Is.EqualTo(placed.Bounds));
  }

  [Test]
  public void Default_bounds_size_the_form_to_three_quarters_of_the_working_area() {
    var form = Show(FormStartPosition.WindowsDefaultBounds, Backend(), new(300, 200));

    Assert.That(form.Bounds, Is.EqualTo(new Rectangle(WorkingArea.Location, new(750, 570))));
  }

  [Test]
  public void A_manual_form_takes_no_cascade_slot() {
    var backend = Backend();
    Show(FormStartPosition.Manual, backend, new(300, 200));

    var form = Show(FormStartPosition.WindowsDefaultLocation, backend, new(300, 200));

    Assert.That(form.Location, Is.EqualTo(WorkingArea.Location));
  }
}
