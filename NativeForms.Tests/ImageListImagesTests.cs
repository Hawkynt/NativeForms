using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ImageList.Images"/> (#765), Windows Forms' <c>ImageList.ImageCollection</c>: images go in from their
/// pixels, resampled to the list's size, come back as new images of the running backend, and are replaced, keyed and
/// removed by index or key.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ImageListImagesTests {
  [SetUp]
  public void Register() => BackendRegistry.Register(new HeadlessBackend());

  [TearDown]
  public void Reset() => BackendRegistry.Clear();

  private static HeadlessImage Solid(int width, int height, int argb) {
    var pixels = new int[width * height];
    Array.Fill(pixels, argb);
    return new(width, height, pixels);
  }

  private static int[] PixelsOf(IImage image) {
    var pixels = new int[image.Width * image.Height];
    Assert.That(image.TryCopyPixels(pixels), Is.True);
    return pixels;
  }

  [Test]
  public void Given_images_added_through_the_collection_Then_they_are_entries_of_the_list_resampled_to_its_size() {
    using var list = new ImageList(2);
    list.Images.Add(Solid(2, 2, 1));
    list.Images.Add("big", Solid(4, 4, 2));
    list.Images.AddRange(Solid(2, 2, 3), Solid(1, 1, 4));
    Assert.Multiple(() => {
      Assert.That((list.Images.Count, list.Count, list.Images.Empty), Is.EqualTo((4, 4, false)));
      Assert.That(list.Images.IndexOfKey("BIG"), Is.EqualTo(1));
      Assert.That(list.Images.Keys, Is.EqualTo(new[] { "", "big", "", "" }));
      Assert.That(list.GetPixels(1), Is.EqualTo(new[] { 2, 2, 2, 2 }));
      Assert.That(list.GetPixels(3), Is.EqualTo(new[] { 4, 4, 4, 4 }));
      Assert.That(list.Images.IsReadOnly, Is.False);
    });
  }

  [Test]
  public void Given_an_entry_When_read_back_Then_each_read_is_a_new_image_of_its_pixels() {
    using var list = new ImageList(2);
    list.Images.Add("one", Solid(2, 2, unchecked((int)0xFF112233)));
    var first = list.Images[0];
    var second = list.Images["ONE"]!;
    Assert.Multiple(() => {
      Assert.That(first, Is.Not.SameAs(second), "the caller owns what it reads and may dispose it");
      Assert.That(PixelsOf(first), Is.EqualTo(Enumerable.Repeat(unchecked((int)0xFF112233), 4)));
      Assert.That((first.Width, first.Height), Is.EqualTo((2, 2)));
      Assert.That(list.Images["missing"], Is.Null);
      Assert.That(list.Images.Select(PixelsOf).Count(), Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_a_transparent_colour_with_the_image_Then_only_that_image_loses_those_pixels() {
    using var list = new ImageList(2);
    var red = Color.Red.ToArgb();
    var image = new HeadlessImage(2, 2, [red, 1, red, 2]);
    var index = list.Images.Add(image, Color.Red);
    list.Images.Add(image);
    Assert.Multiple(() => {
      Assert.That(index, Is.Zero);
      Assert.That(list.GetPixels(0), Is.EqualTo(new[] { 0, 1, 0, 2 }));
      Assert.That(list.GetPixels(1), Is.EqualTo(new[] { red, 1, red, 2 }));
      Assert.That(image.Pixels, Is.EqualTo(new[] { red, 1, red, 2 }), "the source is left alone");
    });
  }

  [Test]
  public void Given_a_strip_Then_each_tile_becomes_an_entry_and_a_bad_strip_is_refused() {
    using var list = new ImageList(2);
    list.Images.Add(Solid(2, 2, 9));
    var first = list.Images.AddStrip(new HeadlessImage(4, 2, [1, 1, 2, 2, 1, 1, 2, 2]));
    Assert.Multiple(() => {
      Assert.That((first, list.Count), Is.EqualTo((1, 3)));
      Assert.That(list.GetPixels(1), Is.EqualTo(new[] { 1, 1, 1, 1 }));
      Assert.That(list.GetPixels(2), Is.EqualTo(new[] { 2, 2, 2, 2 }));
      Assert.That(() => list.Images.AddStrip(Solid(3, 2, 0)), Throws.ArgumentException, "not a multiple of the width");
      Assert.That(() => list.Images.AddStrip(Solid(4, 3, 0)), Throws.ArgumentException, "not the height");
    });
  }

  [Test]
  public void Given_entries_When_replaced_and_removed_Then_keys_follow_the_entries() {
    using var list = new ImageList(2);
    list.Images.Add("a", Solid(2, 2, 1));
    list.Images.Add("b", Solid(2, 2, 2));
    list.Images.Add("c", Solid(2, 2, 3));
    list.Images[1] = Solid(2, 2, 7);
    Assert.That((list.GetPixels(1)[0], list.Images.IndexOfKey("b")), Is.EqualTo((7, 1)), "a replaced entry keeps its key");

    list.Images.RemoveAt(0);
    list.Images.RemoveByKey("missing");
    Assert.That(list.Images.Keys, Is.EqualTo(new[] { "b", "c" }));
    list.Images.RemoveByKey("C");
    list.Images.SetKeyName(0, "renamed");
    Assert.Multiple(() => {
      Assert.That(list.Images.Keys, Is.EqualTo(new[] { "renamed" }));
      Assert.That(list.Images.ContainsKey("b"), Is.False);
      Assert.That(() => list.Images.RemoveAt(1), Throws.InstanceOf<ArgumentOutOfRangeException>());
      Assert.That(() => list.Images[3], Throws.InstanceOf<ArgumentOutOfRangeException>());
    });

    list.Images.Clear();
    Assert.That(list.Images.Empty, Is.True);
  }

  [Test]
  public void Given_an_image_without_pixels_Then_adding_it_is_refused() {
    using var list = new ImageList(2);
    Assert.That(() => list.Images.Add(new HeadlessImage(2, 2)), Throws.ArgumentException);
  }

  [Test]
  public void Given_the_members_WinForms_does_not_support_Then_they_throw_as_there() {
    using var list = new ImageList(2);
    var image = Solid(2, 2, 1);
    list.Images.Add(image);
    Assert.Multiple(() => {
      Assert.That(() => list.Images.Contains(image), Throws.InstanceOf<NotSupportedException>());
      Assert.That(() => list.Images.IndexOf(image), Throws.InstanceOf<NotSupportedException>());
      Assert.That(() => list.Images.Remove(image), Throws.InstanceOf<NotSupportedException>());
    });
  }

  [Test]
  public void Given_a_realized_tree_When_an_entry_is_removed_Then_the_tree_repaints_with_the_moved_entries() {
    using var list = new ImageList(2);
    list.Images.Add(Solid(2, 2, 1));
    var changes = 0;
    list.FrameChanged += (_, _) => ++changes;
    list.Images.RemoveAt(0);
    list.Images.Add(Solid(2, 2, 2));
    list.Images[0] = Solid(2, 2, 3);
    Assert.That(changes, Is.EqualTo(2), "removing and replacing tell the controls drawing from the list");
  }

  [Test]
  public void Given_no_backend_When_an_entry_is_read_Then_the_read_says_so() {
    BackendRegistry.Clear();
    using var list = new ImageList(2);
    list.Add(new int[4]);
    Assert.That(() => list.Images[0], Throws.InvalidOperationException);
  }
}
