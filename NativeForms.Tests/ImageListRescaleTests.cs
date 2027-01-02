using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ImageList.Scaling"/>: under the default <see cref="ImageScaling.Crisp"/> an entry drawn at
/// a size none of its variants has is drawn from a copy the list makes at exactly that size — xBRZ up,
/// area-averaged down — once; <see cref="ImageScaling.Smooth"/> leaves the stretching to the surface.
/// Variants and the drawing surface's device scale decide what "that size" is.
/// </summary>
[TestFixture]
internal sealed class ImageListRescaleTests {

  private static int[] Checker(int edge) {
    var pixels = new int[edge * edge];
    for (var y = 0; y < edge; ++y)
      for (var x = 0; x < edge; ++x)
        pixels[(y * edge) + x] = unchecked((int)(((x + y) & 1) == 0 ? 0xFF000000u : 0xFFFFFFFFu));

    return pixels;
  }

  private static int[] Diagonal(int edge) {
    var pixels = new int[edge * edge];
    for (var y = 0; y < edge; ++y)
      for (var x = 0; x < edge; ++x)
        pixels[(y * edge) + x] = unchecked((int)(x >= y ? 0xFF2060C0u : 0x00000000u));

    return pixels;
  }

  [Test]
  public void Crisp_draws_a_2x_box_from_the_xbrz_copy() {
    using var list = new ImageList(16);
    var index = list.Add(Diagonal(16));
    var backend = new HeadlessBackend();

    var image = (HeadlessImage)list.GetImage(index, backend, new Size(32, 32));

    Assert.Multiple(() => {
      Assert.That((image.Width, image.Height), Is.EqualTo((32, 32)));
      Assert.That(image.Pixels, Is.EqualTo(Xbrz.ScaleIcon(Diagonal(16), 16, 16, 2)));
    });
  }

  [Test]
  public void Crisp_reaches_a_fractional_size_by_xbrz_up_then_an_area_average_down() {
    using var list = new ImageList(16);
    var index = list.Add(Diagonal(16));

    var image = (HeadlessImage)list.GetImage(index, new HeadlessBackend(), new Size(20, 20));

    Assert.Multiple(() => {
      Assert.That((image.Width, image.Height), Is.EqualTo((20, 20)));
      Assert.That(image.Pixels, Is.EqualTo(ImageList.AreaDownscale(Xbrz.ScaleIcon(Diagonal(16), 16, 16, 2), 32, 32, 20, 20)));
    });
  }

  [Test]
  public void Enlarging_beyond_six_times_runs_xbrz_again() {
    var scaled = ImageList.Rescale(Checker(4), 4, 4, 100, 100);

    Assert.That(scaled, Has.Length.EqualTo(100 * 100));
  }

  [Test]
  public void The_area_average_is_exact_and_keeps_transparent_neighbours_from_darkening() {
    // 2 × 1: opaque red and fully transparent black, averaged into one pixel.
    int[] pixels = [unchecked((int)0xFFFF0000), 0];

    var averaged = ImageList.AreaDownscale(pixels, 2, 1, 1, 1);

    Assert.That((uint)averaged[0], Is.EqualTo(0x80FF0000u), "half as opaque, still pure red");
  }

  [Test]
  public void The_copy_is_made_once_and_dropped_when_the_pixels_change() {
    using var list = new ImageList(16);
    var index = list.Add("doc", Diagonal(16));
    var backend = new HeadlessBackend();

    var first = list.GetImage(index, backend, new Size(32, 32));
    Assert.That(list.GetImage(index, backend, new Size(32, 32)), Is.SameAs(first));

    list.AddVariant(index, Checker(24), 24, 24, 1.5);

    Assert.Multiple(() => {
      Assert.That(list.RescaledCount(index), Is.Zero);
      Assert.That(((HeadlessImage)first).IsDisposed, Is.True);
    });
  }

  [Test]
  public void A_matching_variant_is_used_as_it_is() {
    using var list = new ImageList(16);
    var index = list.Add("doc", Diagonal(16));
    list.AddVariant(index, Checker(32), 32, 32, 2);

    var image = (HeadlessImage)list.GetImage(index, new HeadlessBackend(), new Size(32, 32));

    Assert.Multiple(() => {
      Assert.That(image.Pixels, Is.EqualTo(Checker(32)));
      Assert.That(list.RescaledCount(index), Is.Zero);
    });
  }

  [Test]
  public void At_most_a_few_copies_per_entry_are_kept() {
    using var list = new ImageList(16);
    var index = list.Add(Diagonal(16));
    var backend = new HeadlessBackend();

    for (var edge = 17; edge < 17 + ImageList.RescaledPerEntry + 3; ++edge)
      list.GetImage(index, backend, new Size(edge, edge));

    Assert.That(list.RescaledCount(index), Is.EqualTo(ImageList.RescaledPerEntry));
  }

  [Test]
  public void Smooth_hands_the_original_to_the_surface() {
    using var list = new ImageList(16) { Scaling = ImageScaling.Smooth };
    var index = list.Add(Diagonal(16));
    var backend = new HeadlessBackend();
    var g = new RecordingGraphics();

    list.Draw(g, backend, new DefaultTheme(), index, new Rectangle(0, 0, 32, 32));

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith("image 16x16 @0,0,32,32"));
      Assert.That(g.DrawnScalings, Is.EqualTo(new[] { ImageScaling.Smooth }));
    });
  }

  [Test]
  public void Draw_sizes_the_copy_by_the_surface_device_scale() {
    using var list = new ImageList(16);
    var index = list.Add(Diagonal(16));
    var g = new RecordingGraphics { DeviceScale = 2 };

    list.Draw(g, new HeadlessBackend(), new DefaultTheme(), index, new Rectangle(4, 4, 16, 16));

    Assert.Multiple(() => {
      Assert.That(g.Operations, Has.Some.StartsWith("image 32x32 @4,4,16,16"), "32 device pixels in a 16-unit box");
      Assert.That(g.DrawnScalings, Is.EqualTo(new[] { ImageScaling.Crisp }));
    });
  }

  [Test]
  public void A_direct_image_smaller_than_its_box_is_enlarged_by_whole_factors_and_centred() {
    Assert.Multiple(() => {
      Assert.That(IconPlacement.Place(16, 16, new Rectangle(0, 0, 20, 20), 1, ImageScaling.Crisp), Is.EqualTo(new Rectangle(2, 2, 16, 16)), "125 %: no whole factor fits");
      Assert.That(IconPlacement.Place(16, 16, new Rectangle(0, 0, 32, 32), 1, ImageScaling.Crisp), Is.EqualTo(new Rectangle(0, 0, 32, 32)), "200 %");
      Assert.That(IconPlacement.Place(16, 16, new Rectangle(10, 10, 16, 16), 2, ImageScaling.Crisp), Is.EqualTo(new Rectangle(10, 10, 16, 16)), "a 2x surface");
      Assert.That(IconPlacement.Place(16, 16, new Rectangle(0, 0, 20, 20), 1, ImageScaling.Smooth), Is.EqualTo(new Rectangle(0, 0, 20, 20)), "smooth fills the box");
      Assert.That(IconPlacement.Place(32, 32, new Rectangle(0, 0, 16, 16), 1, ImageScaling.Crisp), Is.EqualTo(new Rectangle(0, 0, 16, 16)), "larger images are reduced into the box");
    });
  }
}
