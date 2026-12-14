using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The remaining controls that paint an image follow the same rule as the ribbon and the lists: a
/// directly set icon (a progress tile's, a graph node's, a completion item's, a message box's) is
/// pixel for pixel at its own size and doubled nearest-neighbour on a 2× surface; a combo box's
/// image-list icons are the list's copy at the box's device size, made once, unless the list is
/// <see cref="ImageScaling.Smooth"/>; and a picture box that shows a picture stays smooth. The
/// native widgets GTK draws itself (a button's or a label's image, a custom cursor) get a copy at
/// the window's own pixels.
/// </summary>
public sealed partial class GtkIconCrispnessTests {
  private static T Realized<T>(T control) where T : Control {
    var form = new Form { Bounds = new(0, 0, 600, 300) };
    form.Controls.Add(control);
    Application.Run(form, CairoBackend());
    return control;
  }

  private static int[] Enlarged(int[] icon, int edge, int factor) {
    var size = edge * factor;
    var enlarged = new int[size * size];
    for (var y = 0; y < size; ++y)
      for (var x = 0; x < size; ++x)
        enlarged[(y * size) + x] = icon[((y / factor) * edge) + (x / factor)];

    return enlarged;
  }

  // --- ProgressTile ----------------------------------------------------------------------------

  [TestCase(false)]
  [TestCase(true)]
  public void At_its_own_size_a_progress_tile_icon_is_copied_pixel_for_pixel(bool compact) {
    using var image = new GtkImage(16, 16, Icon(16));
    var tile = Realized(new ProgressTile { Bounds = new(0, 0, 300, 60), Text = "Disk", Compact = compact, Image = image });

    Assert.That(Find(Paint(tile, 1), _Width, Icon(16), 16), Is.Not.Null);
  }

  [TestCase(false)]
  [TestCase(true)]
  public void On_a_2x_surface_a_progress_tile_icon_is_doubled_nearest_neighbour(bool compact) {
    using var image = new GtkImage(16, 16, Icon(16));
    var tile = Realized(new ProgressTile { Bounds = new(0, 0, 300, 60), Text = "Disk", Compact = compact, Image = image });

    Assert.That(Find(Paint(tile, 2), _Width * 2, Doubled(Icon(16), 16), 32), Is.Not.Null);
  }

  // --- GraphView -------------------------------------------------------------------------------

  private static GraphView RealizedGraph(IImage icon, double zoom = 1) {
    var view = new GraphView { Bounds = new(0, 0, _Width, _Height), ShowMinimap = false };
    view.Nodes.Add(new GraphNode("n", "Node") { Position = new PointF(20, 20), Icon = icon });
    Realized(view);
    view.ZoomAt(zoom, Point.Empty);
    return view;
  }

  [Test]
  public void At_its_own_size_a_graph_node_icon_is_copied_pixel_for_pixel() {
    using var image = new GtkImage(16, 16, Icon(16));
    var view = RealizedGraph(image);

    Assert.That(Find(Paint(view, 1), _Width, Icon(16), 16), Is.Not.Null);
  }

  [Test]
  public void On_a_2x_surface_a_graph_node_icon_is_doubled_nearest_neighbour() {
    using var image = new GtkImage(16, 16, Icon(16));
    var view = RealizedGraph(image);

    Assert.That(Find(Paint(view, 2), _Width * 2, Doubled(Icon(16), 16), 32), Is.Not.Null);
  }

  [Test]
  public void At_a_zoom_of_2_a_graph_node_icon_is_doubled_nearest_neighbour() {
    using var image = new GtkImage(16, 16, Icon(16));
    var view = RealizedGraph(image, zoom: 2);

    Assert.That(Find(Paint(view, 1), _Width, Doubled(Icon(16), 16), 32), Is.Not.Null);
  }

  // --- CodeTextBox completion list -------------------------------------------------------------

  /// <summary>Opens the completion list of an editor offering one item with <paramref name="image"/> and returns its popup.</summary>
  private static HeadlessPopupPeer OpenCompletion(IImage image) {
    var backend = CairoBackend();
    var box = new CodeTextBox { Bounds = new(0, 0, 400, 200) };
    var form = new Form();
    form.Controls.Add(box);
    Application.Run(form, backend);
    box.RichCompletionProvider = _ => [new CodeCompletionItem("Table1", CodeCompletionKind.Class) { Image = image }];
    backend.Created.OfType<HeadlessCanvasPeer>().First().RaiseKeyDown(Keys.Space, KeyModifiers.Control);
    return backend.Created.OfType<HeadlessPopupPeer>().Last();
  }

  // A 16-unit row insets its icon cell by 2 on each side: a 12-unit box.
  [Test]
  public void At_its_own_size_a_completion_item_image_is_copied_pixel_for_pixel() {
    using var image = new GtkImage(12, 12, Icon(12));
    var popup = OpenCompletion(image);

    Assert.That(Find(Paint(popup.RaisePaint, 1), _Width, Icon(12), 12), Is.Not.Null);
  }

  [Test]
  public void On_a_2x_surface_a_completion_item_image_is_doubled_nearest_neighbour() {
    using var image = new GtkImage(12, 12, Icon(12));
    var popup = OpenCompletion(image);

    Assert.That(Find(Paint(popup.RaisePaint, 2), _Width * 2, Doubled(Icon(12), 12), 24), Is.Not.Null);
  }

  // --- ComboBox --------------------------------------------------------------------------------

  /// <summary>A combo box showing entry 0 of an image list whose size is the field's icon box (its height less two units above and below).</summary>
  private static (ComboBox Combo, ImageList Images, int Edge) RealizedCombo(ImageScaling scaling = ImageScaling.Crisp) {
    var combo = new ComboBox { Bounds = new(0, 0, 200, 20), ImageIndexSelector = _ => 0 };
    combo.Items.Add("Save");
    combo.SelectedIndex = 0;
    Realized(combo);
    var edge = combo.Height - 4;
    var images = new ImageList(edge) { Scaling = scaling };
    images.Add(Icon(edge));
    combo.ImageList = images;
    return (combo, images, edge);
  }

  [Test]
  public void At_their_own_size_combo_box_image_list_icons_are_copied_pixel_for_pixel() {
    var (combo, images, edge) = RealizedCombo();
    using var _ = images;

    Assert.That(Find(Paint(combo, 1), _Width, Icon(edge), edge), Is.Not.Null);
  }

  [Test]
  public void On_a_2x_surface_combo_box_image_list_icons_are_the_xbrz_copy_made_once() {
    var (combo, images, edge) = RealizedCombo();
    using var _ = images;

    Paint(combo, 2);
    var second = Paint(combo, 2);

    Assert.Multiple(() => {
      Assert.That(Find(second, _Width * 2, Xbrz.ScaleIcon(Icon(edge), edge, edge, 2), edge * 2), Is.Not.Null, "the xBRZ copy at twice the box in device pixels");
      Assert.That(images.RescaledCount(0), Is.EqualTo(1), "made once and reused");
    });
  }

  [Test]
  public void On_a_2x_surface_a_smooth_image_list_in_a_combo_box_stays_smooth() {
    var (combo, images, edge) = RealizedCombo(ImageScaling.Smooth);
    using var _ = images;

    var pixels = Paint(combo, 2);

    Assert.Multiple(() => {
      Assert.That(Find(pixels, _Width * 2, Doubled(Icon(edge), edge), edge * 2), Is.Null, "not nearest-neighbour");
      Assert.That(Find(pixels, _Width * 2, Xbrz.ScaleIcon(Icon(edge), edge, edge, 2), edge * 2), Is.Null, "not the xBRZ copy");
      Assert.That(images.RescaledCount(0), Is.Zero);
    });
  }

  // --- PictureBox: a message box's icon versus a picture ---------------------------------------

  [Test]
  public void A_message_box_shows_its_custom_image_as_an_icon() {
    using var image = new GtkImage(16, 16, Icon(16));
    var box = new MessageBoxForm(CairoBackend(), "Text", "Caption", image, MessageBoxIcon.None, ["OK"], 0, 0);

    Assert.That(box.Controls.OfType<PictureBox>().Single().ShowsIcon, Is.True);
  }

  [Test]
  public void At_its_own_size_an_icon_in_a_picture_box_is_copied_pixel_for_pixel() {
    using var image = new GtkImage(32, 32, Icon(32));
    var box = Realized(new PictureBox { Bounds = new(0, 0, 32, 32), SizeMode = PictureBoxSizeMode.Zoom, ShowsIcon = true, Image = image });

    Assert.That(Find(Paint(box, 1), _Width, Icon(32), 32), Is.Not.Null);
  }

  [Test]
  public void On_a_2x_surface_an_icon_in_a_picture_box_is_doubled_nearest_neighbour() {
    using var image = new GtkImage(16, 16, Icon(16));
    var box = Realized(new PictureBox { Bounds = new(0, 0, 32, 32), SizeMode = PictureBoxSizeMode.Zoom, ShowsIcon = true, Image = image });

    // Zoomed into the 32-unit box: 64 device pixels, every one of them a repeated icon pixel.
    Assert.That(Find(Paint(box, 2), _Width * 2, Enlarged(Icon(16), 16, 4), 64), Is.Not.Null);
  }

  [Test]
  public void On_a_2x_surface_a_picture_stays_smooth() {
    using var image = new GtkImage(16, 16, Icon(16));
    var box = Realized(new PictureBox { Bounds = new(0, 0, 16, 16), SizeMode = PictureBoxSizeMode.Zoom, Image = image });

    Assert.That(Find(Paint(box, 2), _Width * 2, Doubled(Icon(16), 16), 32), Is.Null);
  }

  // --- Native widgets: the surface GTK is handed -----------------------------------------------

  [Test]
  public void A_native_widget_on_a_1x_window_gets_the_image_itself() {
    using var image = new GtkImage(16, 16, Icon(16));

    Assert.That(image.SurfaceAtScale(1), Is.EqualTo(image.Surface));
  }

  [Test]
  public void A_native_widget_on_a_2x_window_gets_a_doubled_copy_at_device_scale_2_made_once() {
    using var image = new GtkImage(16, 16, Icon(16));

    var surface = image.SurfaceAtScale(2);
    NativeMethods.cairo_surface_get_device_scale(surface, out var xScale, out var yScale);

    Assert.Multiple(() => {
      Assert.That(cairo_image_surface_get_width(surface), Is.EqualTo(32));
      Assert.That(cairo_image_surface_get_height(surface), Is.EqualTo(32));
      Assert.That((xScale, yScale), Is.EqualTo((2.0, 2.0)));
      Assert.That(image.SurfaceAtScale(2), Is.EqualTo(surface), "cached");
    });
  }

  /// <summary>How GTK paints an image widget's surface: set as the source at the widget's origin and painted.</summary>
  [Test]
  public void On_a_2x_window_the_native_widget_copy_is_painted_pixel_for_pixel() {
    using var image = new GtkImage(16, 16, Icon(16));
    var surface = image.SurfaceAtScale(2);

    var pixels = Paint((cr, _) => {
      NativeMethods.cairo_save(cr);
      NativeMethods.cairo_set_source_surface(cr, surface, 10, 10);
      NativeMethods.cairo_paint(cr);
      NativeMethods.cairo_restore(cr);
    }, 2);

    Assert.That(Find(pixels, _Width * 2, Doubled(Icon(16), 16), 32), Is.EqualTo(new Point(20, 20)));
  }

  [LibraryImport(Cairo)] private static partial int cairo_image_surface_get_width(nint surface);
  [LibraryImport(Cairo)] private static partial int cairo_image_surface_get_height(nint surface);
}
