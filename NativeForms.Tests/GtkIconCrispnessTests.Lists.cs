using System.Drawing;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The list-shaped controls paint their icons through the same path as the ribbon: a
/// <see cref="ListView"/>'s image-list icons come from the list's copy at the box's device size
/// (pixel for pixel at 1×, the xBRZ copy at 2×, made once), and the directly set icons of a
/// <see cref="ListBox"/> and a <see cref="DataGridView"/> are doubled nearest-neighbour on a 2× surface —
/// unless a grid column says it shows pictures, which then fill their box smoothly.
/// </summary>
public sealed partial class GtkIconCrispnessTests {
  private static ListView RealizedListView(ListViewView view, ImageList images, HeadlessBackend backend) {
    var list = new ListView { Bounds = new(0, 0, _Width, _Height), View = view };
    if (view == ListViewView.LargeIcon)
      list.LargeImageList = images;
    else
      list.SmallImageList = images;

    list.Items.Add(new ListViewItem("Save") { ImageIndex = 0 });
    var form = new Form { Bounds = new(0, 0, 600, 300) };
    form.Controls.Add(list);
    Application.Run(form, backend);
    return list;
  }

  private static HeadlessBackend CairoBackend() => new() { ImageFactory = static (width, height, argb) => new GtkImage(width, height, argb) };

  private static int[] Doubled(int[] icon, int edge) {
    var doubled = new int[edge * 2 * edge * 2];
    for (var y = 0; y < edge * 2; ++y)
      for (var x = 0; x < edge * 2; ++x)
        doubled[(y * edge * 2) + x] = icon[((y / 2) * edge) + (x / 2)];

    return doubled;
  }

  [TestCase(ListViewView.SmallIcon, 16)]
  [TestCase(ListViewView.LargeIcon, 32)]
  public void At_their_own_size_list_view_icons_are_copied_pixel_for_pixel(ListViewView view, int edge) {
    using var images = new ImageList(edge);
    images.Add(Icon(edge));
    var list = RealizedListView(view, images, CairoBackend());

    var pixels = Paint(list, 1);

    Assert.That(Find(pixels, _Width, Icon(edge), edge), Is.Not.Null);
  }

  [TestCase(ListViewView.SmallIcon, 16)]
  [TestCase(ListViewView.LargeIcon, 32)]
  public void On_a_2x_surface_list_view_icons_are_the_xbrz_copy_at_device_size(ListViewView view, int edge) {
    using var images = new ImageList(edge);
    images.Add(Icon(edge));
    var list = RealizedListView(view, images, CairoBackend());

    var pixels = Paint(list, 2);

    Assert.That(Find(pixels, _Width * 2, Xbrz.ScaleIcon(Icon(edge), edge, edge, 2), edge * 2), Is.Not.Null);
  }

  [Test]
  public void A_list_view_scales_an_icon_once_and_paints_the_cached_copy_after() {
    using var images = new ImageList(16);
    images.Add(Icon(16));
    var created = 0;
    var backend = new HeadlessBackend {
      ImageFactory = (width, height, argb) => {
        ++created;
        return new GtkImage(width, height, argb);
      },
    };
    var list = RealizedListView(ListViewView.SmallIcon, images, backend);

    Paint(list, 2);
    var afterFirst = created;
    var second = Paint(list, 2);

    Assert.Multiple(() => {
      Assert.That(images.RescaledCount(0), Is.EqualTo(1), "one copy, at 32 device pixels");
      Assert.That(created, Is.EqualTo(afterFirst), "the second paint makes no new image");
      Assert.That(Find(second, _Width * 2, Xbrz.ScaleIcon(Icon(16), 16, 16, 2), 32), Is.Not.Null, "and still draws the copy");
    });
  }

  [Test]
  public void On_a_2x_surface_a_direct_list_view_item_image_is_doubled_nearest_neighbour() {
    using var image = new GtkImage(16, 16, Icon(16));
    var list = new ListView { Bounds = new(0, 0, _Width, _Height), View = ListViewView.SmallIcon };
    list.Items.Add(new ListViewItem("Open") { Image = image });
    var form = new Form { Bounds = new(0, 0, 600, 300) };
    form.Controls.Add(list);
    Application.Run(form, new HeadlessBackend());

    var pixels = Paint(list, 2);

    Assert.That(Find(pixels, _Width * 2, Doubled(Icon(16), 16), 32), Is.Not.Null);
  }

  private static ListBox RealizedListBox(IImage image) {
    // 20-unit rows leave a 16-unit icon box (two units above and below).
    var list = new ListBox { Bounds = new(0, 0, _Width, _Height), ItemHeight = 20, ImageSelector = _ => image };
    list.Items.Add("Open");
    var form = new Form { Bounds = new(0, 0, 600, 300) };
    form.Controls.Add(list);
    Application.Run(form, new HeadlessBackend());
    return list;
  }

  [Test]
  public void At_its_own_size_a_list_box_icon_is_copied_pixel_for_pixel() {
    using var image = new GtkImage(16, 16, Icon(16));
    var list = RealizedListBox(image);

    var pixels = Paint(list, 1);

    Assert.That(Find(pixels, _Width, Icon(16), 16), Is.Not.Null);
  }

  [Test]
  public void On_a_2x_surface_a_list_box_icon_is_doubled_nearest_neighbour() {
    using var image = new GtkImage(16, 16, Icon(16));
    var list = RealizedListBox(image);

    var pixels = Paint(list, 2);

    Assert.That(Find(pixels, _Width * 2, Doubled(Icon(16), 16), 32), Is.Not.Null);
  }

  private static DataGridView RealizedGrid(IImage image, ImageScaling scaling) {
    var grid = new DataGridView { Bounds = new(0, 0, _Width, _Height) };
    grid.Columns.Add(new DataGridViewColumn("Name", static o => o) { ImageSelector = _ => image, ImageSize = new(16, 16), ImageScaling = scaling, Width = 120 });
    grid.Items.Add("Alice");
    var form = new Form { Bounds = new(0, 0, 600, 300) };
    form.Controls.Add(grid);
    Application.Run(form, new HeadlessBackend());
    return grid;
  }

  [Test]
  public void At_its_own_size_a_grid_cell_icon_is_copied_pixel_for_pixel() {
    using var image = new GtkImage(16, 16, Icon(16));
    var grid = RealizedGrid(image, ImageScaling.Crisp);

    var pixels = Paint(grid, 1);

    Assert.That(Find(pixels, _Width, Icon(16), 16), Is.Not.Null);
  }

  [Test]
  public void On_a_2x_surface_a_grid_cell_icon_is_doubled_nearest_neighbour() {
    using var image = new GtkImage(16, 16, Icon(16));
    var grid = RealizedGrid(image, ImageScaling.Crisp);

    var pixels = Paint(grid, 2);

    Assert.That(Find(pixels, _Width * 2, Doubled(Icon(16), 16), 32), Is.Not.Null);
  }

  [Test]
  public void On_a_2x_surface_a_picture_column_is_resampled_smoothly() {
    using var image = new GtkImage(16, 16, Icon(16));
    var grid = RealizedGrid(image, ImageScaling.Smooth);

    var pixels = Paint(grid, 2);

    // Cairo's smooth filter blends neighbours, so the hard-edged nearest copy is nowhere.
    Assert.That(Find(pixels, _Width * 2, Doubled(Icon(16), 16), 32), Is.Null);
  }
}
