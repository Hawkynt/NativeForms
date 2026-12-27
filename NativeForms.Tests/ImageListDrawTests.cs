using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ImageList.Draw(Hawkynt.NativeForms.Drawing.IGraphics, int, int, int, int, int)"/> and its overloads (#765):
/// WinForms code paints an entry of the list itself, at its size or stretched to a rectangle.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ImageListDrawTests {
  [SetUp]
  public void Register() => BackendRegistry.Register(new HeadlessBackend());

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static ImageList TwoImages() {
    var list = new ImageList(4);
    var pixels = new int[16];
    Array.Fill(pixels, unchecked((int)0xFF00FF00));
    list.Add(pixels);
    list.Add(pixels);
    return list;
  }

  [Test]
  public void An_image_is_drawn_at_a_point_in_the_list_size() {
    using var list = TwoImages();
    var g = new RecordingGraphics();

    list.Draw(g, new Point(3, 5), 1);
    list.Draw(g, 7, 9, 0);

    Assert.Multiple(() => {
      Assert.That(g.DrawnImages, Has.Count.EqualTo(2));
      Assert.That(g.Operations, Has.Some.Contains("@3,5,4,4"));
      Assert.That(g.Operations, Has.Some.Contains("@7,9,4,4"));
    });
  }

  [Test]
  public void An_image_is_drawn_into_a_rectangle_of_its_own_size() {
    using var list = TwoImages();
    var g = new RecordingGraphics();

    list.Draw(g, 2, 2, 8, 8, 0);

    Assert.That(g.Operations, Has.Some.Contains("@2,2,8,8"));
  }

  [Test]
  public void An_index_beyond_the_images_throws() {
    using var list = TwoImages();
    var g = new RecordingGraphics();

    Assert.Multiple(() => {
      Assert.That(() => list.Draw(g, 0, 0, 2), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => list.Draw(g, Point.Empty, -1), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(g.DrawnImages, Is.Empty);
    });
  }
}
