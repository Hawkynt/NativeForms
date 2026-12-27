using System.Drawing;
using System.Numerics;
using Hawkynt.NativeForms.Tests.Fakes;
using G = Hawkynt.NativeForms.WinForms.Drawing;

namespace Hawkynt.NativeForms.Tests;

/// <summary>#768: GDI+'s coordinate spaces on the compatibility package's <c>Graphics</c>: world, page and device.</summary>
[TestFixture]
internal sealed class WinFormsCoordinateSpaceTests {
  private static G.Graphics Translated() {
    var g = new G.Graphics(new RecordingGraphics());
    g.TranslateTransform(10, 20);
    g.ScaleTransform(2, 2);
    return g;
  }

  [Test]
  public void Given_WorldPoints_When_TransformedToTheDevice_Then_TheWorldTransformIsApplied() {
    var g = Translated();
    PointF[] points = [new(1, 1), new(0, 0)];

    g.TransformPoints(G.CoordinateSpace.Device, G.CoordinateSpace.World, points);

    Assert.That(points, Is.EqualTo(new PointF[] { new(12, 22), new(10, 20) }));
  }

  [Test]
  public void Given_DevicePoints_When_TransformedToTheWorld_Then_TheTransformIsUndone() {
    var g = Translated();
    Point[] points = [new(12, 22)];

    g.TransformPoints(G.CoordinateSpace.World, G.CoordinateSpace.Device, points);

    Assert.That(points, Is.EqualTo(new Point[] { new(1, 1) }));
  }

  [Test]
  public void Given_PagePoints_Then_TheyAreDevicePoints() {
    var g = Translated();
    PointF[] points = [new(3, 4)];

    g.TransformPoints(G.CoordinateSpace.Device, G.CoordinateSpace.Page, points);
    var page = points[0];
    g.TransformPoints(G.CoordinateSpace.Page, G.CoordinateSpace.World, points);

    Assert.Multiple(() => {
      Assert.That(page, Is.EqualTo(new PointF(3, 4)), "drawing is in pixels: a page point is a device point");
      Assert.That(points[0], Is.EqualTo(new PointF(16, 28)));
      Assert.That(g.PageScale, Is.EqualTo(1f));
    });
  }

  [Test]
  public void Given_TheTransformElements_Then_TheyReadAndWriteTheWorldTransform() {
    var g = Translated();

    var elements = g.TransformElements;
    g.TransformElements = Matrix3x2.CreateTranslation(5, 6);

    Assert.Multiple(() => {
      Assert.That(elements, Is.EqualTo(new Matrix3x2(2, 0, 0, 2, 10, 20)));
      Assert.That(g.Transform.OffsetX, Is.EqualTo(5f));
      Assert.That(g.Transform.OffsetY, Is.EqualTo(6f));
    });
  }
}
