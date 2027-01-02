using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="ImageList"/> must accept pixel data with no backend present, materialize native
/// images lazily against a backend, cache per index, and survive a backend swap (tests only).
/// </summary>
[TestFixture]
internal sealed class ImageListTests {
  private static int[] Pixels(int count) => new int[count];

  [Test]
  public void Add_before_any_backend_exists_stores_and_counts() {
    using var list = new ImageList(new Size(2, 2));
    Assert.That(list.Add(Pixels(4)), Is.Zero);
    Assert.That(list.Add(Pixels(4)), Is.EqualTo(1));
    Assert.That(list.Count, Is.EqualTo(2));
  }

  [Test]
  public void Add_rejects_wrong_pixel_count() {
    using var list = new ImageList(16);
    Assert.Throws<ArgumentException>(() => list.Add(Pixels(4)));
  }

  [Test]
  public void Square_convenience_constructor_sets_both_dimensions() {
    using var list = new ImageList(16);
    Assert.That(list.ImageSize, Is.EqualTo(new Size(16, 16)));
  }

  [Test]
  public void Parameterless_constructor_makes_the_Windows_Forms_default_of_16_by_16() {
    using var list = new ImageList();
    Assert.That((list.ImageSize, ImageList.DefaultImageSize), Is.EqualTo((new Size(16, 16), new Size(16, 16))));
  }

  [Test]
  public void Container_constructor_makes_16_by_16_and_hands_the_list_to_the_container() {
    var container = new ComponentModel.Container();
    var list = new ImageList(container);
    list.Add(Pixels(256));
    var image = list.GetImage(0, new HeadlessBackend());
    var disposed = 0;
    list.Disposed += (_, _) => ++disposed;

    Assert.Multiple(() => {
      Assert.That(list.ImageSize, Is.EqualTo(new Size(16, 16)));
      Assert.That(list.Container, Is.SameAs(container));
      Assert.That(container.Components, Is.EqualTo(new ComponentModel.Component[] { list }));
    });

    container.Dispose();
    Assert.Multiple(() => {
      Assert.That(disposed, Is.EqualTo(1), "the form's components dispose the list with themselves");
      Assert.That(((HeadlessImage)image).IsDisposed, Is.True, "and with it the realized bitmaps");
      Assert.That(list.Count, Is.EqualTo(1), "the pixels stay");
    });
    Assert.Throws<ArgumentNullException>(() => _ = new ImageList((ComponentModel.IContainer)null!));
  }

  [Test]
  public void ImageSize_set_before_adding_sizes_every_later_image() {
    using var list = new ImageList { ImageSize = new Size(32, 24) };
    Assert.That(list.Add(Pixels(32 * 24)), Is.Zero);
    Assert.Throws<ArgumentException>(() => list.Add(Pixels(256)), "the old size no longer fits");
  }

  [Test]
  public void ImageSize_changed_after_adding_resamples_the_entries_and_drops_what_was_realized() {
    var backend = new HeadlessBackend();
    using var list = new ImageList(new Size(2, 1));
    list.Add("pair", [1, 2]);
    var before = list.GetImage(0, backend);
    var repaints = 0;
    list.FrameChanged += (_, _) => ++repaints;

    list.ImageSize = new Size(4, 2);
    var after = list.GetImage(0, backend);

    Assert.Multiple(() => {
      Assert.That(list.GetPixels(0), Is.EqualTo(new[] { 1, 1, 2, 2, 1, 1, 2, 2 }), "nearest neighbour, like an added image of another size");
      Assert.That(((HeadlessImage)before).IsDisposed, Is.True);
      Assert.That((after.Width, after.Height), Is.EqualTo((4, 2)));
      Assert.That(list.IndexOfKey("pair"), Is.Zero, "keys stay");
      Assert.That(repaints, Is.EqualTo(1), "controls drawing from the list repaint");
    });

    list.ImageSize = new Size(4, 2);
    Assert.That(repaints, Is.EqualTo(1), "the same size changes nothing");
  }

  [Test]
  public void ImageSize_rejects_empty_sizes() {
    using var list = new ImageList();
    Assert.Throws<ArgumentOutOfRangeException>(() => list.ImageSize = new Size(0, 16));
    Assert.Throws<ArgumentOutOfRangeException>(() => list.ImageSize = new Size(16, -1));
    Assert.That(list.ImageSize, Is.EqualTo(new Size(16, 16)));
  }

  [Test]
  public void Constructor_rejects_empty_sizes() {
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new ImageList(0));
    Assert.Throws<ArgumentOutOfRangeException>(() => _ = new ImageList(new Size(16, -1)));
  }

  [Test]
  public void GetImage_materializes_lazily_and_caches_per_index() {
    var backend = new HeadlessBackend();
    using var list = new ImageList(new Size(2, 1));
    var index = list.Add(Pixels(2));

    var first = list.GetImage(index, backend);
    Assert.That(first.Width, Is.EqualTo(2));
    Assert.That(first.Height, Is.EqualTo(1));
    Assert.That(list.GetImage(index, backend), Is.SameAs(first), "second lookup must hit the cache");
  }

  [Test]
  public void GetImage_after_backend_swap_rebuilds_the_cache() {
    using var list = new ImageList(new Size(1, 1));
    var index = list.Add(Pixels(1));

    var first = list.GetImage(index, new HeadlessBackend());
    var second = list.GetImage(index, new HeadlessBackend());
    Assert.That(second, Is.Not.SameAs(first), "a different backend must not reuse foreign native images");
  }

  [Test]
  public void Clear_resets_count_and_pixel_storage_stays_usable_after_dispose() {
    var list = new ImageList(new Size(1, 1));
    list.Add(Pixels(1));
    list.Clear();
    Assert.That(list.Count, Is.Zero);

    var index = list.Add(Pixels(1));
    list.Dispose(); // drops realized images only
    Assert.That(list.GetImage(index, new HeadlessBackend()).Width, Is.EqualTo(1));
  }

  [Test]
  public void Keyed_add_resolves_through_IndexOfKey_case_insensitively() {
    using var list = new ImageList(1);
    list.Add(Pixels(1));               // 0, no key
    var keyed = list.Add("Save", Pixels(1)); // 1

    Assert.Multiple(() => {
      Assert.That(keyed, Is.EqualTo(1));
      Assert.That(list.IndexOfKey("Save"), Is.EqualTo(1));
      Assert.That(list.IndexOfKey("save"), Is.EqualTo(1), "keys match case-insensitively");
      Assert.That(list.ContainsKey("SAVE"), Is.True);
      Assert.That(list.IndexOfKey("missing"), Is.EqualTo(-1));
      Assert.That(list.IndexOfKey(""), Is.EqualTo(-1));
      Assert.That(list.IndexOfKey(null), Is.EqualTo(-1));
    });
  }

  [Test]
  public void ResolveIndex_prefers_an_explicit_index_over_the_key() {
    using var list = new ImageList(1);
    list.Add("a", Pixels(1)); // 0
    list.Add("b", Pixels(1)); // 1

    Assert.Multiple(() => {
      Assert.That(ImageList.ResolveIndex(list, 0, "b"), Is.EqualTo(0), "a non-negative index wins");
      Assert.That(ImageList.ResolveIndex(list, -1, "b"), Is.EqualTo(1), "the key resolves when the index is unset");
      Assert.That(ImageList.ResolveIndex(list, -1, "missing"), Is.EqualTo(-1));
      Assert.That(ImageList.ResolveIndex(null, -1, "b"), Is.EqualTo(-1), "no list resolves to nothing");
    });
  }

  [Test]
  public void Clear_drops_keys_too() {
    using var list = new ImageList(1);
    list.Add("x", Pixels(1));
    list.Clear();

    Assert.That(list.IndexOfKey("x"), Is.EqualTo(-1));
  }
  [Test]
  public void SetKeyName_names_an_entry_and_rejects_an_index_out_of_range() {
    using var list = new ImageList(1);
    list.Add(Pixels(1));
    list.Add("old", Pixels(1));
    list.SetKeyName(0, "Open");
    list.SetKeyName(1, "Save");
    Assert.Multiple(() => {
      Assert.That(list.IndexOfKey("open"), Is.Zero);
      Assert.That(list.IndexOfKey("Save"), Is.EqualTo(1));
      Assert.That(list.IndexOfKey("old"), Is.EqualTo(-1), "the new name replaces the old one");
      Assert.Throws<ArgumentOutOfRangeException>(() => list.SetKeyName(2, "x"));
      Assert.Throws<ArgumentOutOfRangeException>(() => list.SetKeyName(-1, "x"));
    });
  }

  [Test]
  public void AddRange_copies_the_images_keys_and_templates_of_another_list_and_resamples_them() {
    using var source = new ImageList(new Size(2, 1));
    source.Add("a", [1, 2]);
    source.Add([3, 4]);
    source.SetTemplate(1);
    using var same = new ImageList(new Size(2, 1));
    same.Add([9, 9]);
    same.AddRange(source);
    using var wide = new ImageList(new Size(4, 1));
    wide.AddRange(source);
    Assert.Multiple(() => {
      Assert.That(same.Count, Is.EqualTo(3));
      Assert.That(same.GetPixels(1), Is.EqualTo(new[] { 1, 2 }));
      Assert.That(same.GetPixels(1), Is.Not.SameAs(source.GetPixels(0)), "the copy does not share pixel buffers");
      Assert.That(same.IndexOfKey("a"), Is.EqualTo(1));
      Assert.That(same.IsTemplate(2), Is.True);
      Assert.That(wide.GetPixels(0), Is.EqualTo(new[] { 1, 1, 2, 2 }));
      Assert.Throws<ArgumentNullException>(() => same.AddRange(null!));
    });
    source.AddRange(source);
    Assert.That(source.Count, Is.EqualTo(4), "adding a list to itself copies the entries it had");
  }
}
