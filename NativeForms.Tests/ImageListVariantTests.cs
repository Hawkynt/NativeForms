using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Per-DPI variants and template tinting of <see cref="ImageList"/>: drawing picks the variant matching
/// the size it paints at, and a template image is filled with the colour of the state it is drawn in,
/// from a bounded cache that a theme change drops.
/// </summary>
[TestFixture]
internal sealed class ImageListVariantTests {
  [TearDown]
  public void ResetTheme() => Application.Theme = null;

  private static int[] Solid(int edge, int argb) {
    var pixels = new int[edge * edge];
    Array.Fill(pixels, argb);
    return pixels;
  }

  private static ImageList ListWith16And24() {
    var list = new ImageList(16);
    var index = list.Add("doc", Solid(16, unchecked((int)0xFF0000FF)));
    list.AddVariant(index, Solid(24, unchecked((int)0xFF00FF00)), 24, 24, 1.5);
    return list;
  }

  [Test]
  public void On_a_150_percent_surface_the_24_px_variant_is_drawn_unscaled() {
    var nav = new NavigationView { Bounds = new(0, 0, 200, 300), ImageList = ListWith16And24() };
    nav.AddItem("Documents", 0);
    var backend = new HeadlessBackend { DpiScale = 1.5 };
    var form = new Form();
    form.Controls.Add(nav);
    Application.Run(form, backend);
    var canvas = backend.Created.OfType<HeadlessCanvasPeer>().Single();

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(g.DrawnImages.Single().Width, Is.EqualTo(24), "the 24-px variant was chosen");
      Assert.That(g.Operations, Has.Some.Matches<string>(o => o.StartsWith("image 24x24 ", StringComparison.Ordinal) && o.EndsWith(",24,24", StringComparison.Ordinal)), "and drawn at its own size");
    });
  }

  [Test]
  public void At_100_percent_the_original_is_drawn() {
    var nav = new NavigationView { Bounds = new(0, 0, 200, 300), ImageList = ListWith16And24() };
    nav.AddItem("Documents", 0);
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(nav);
    Application.Run(form, backend);

    var g = backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint();

    Assert.That(g.DrawnImages.Single().Width, Is.EqualTo(16));
  }

  [Test]
  public void The_closest_variant_wins_and_ties_prefer_the_larger() {
    // Smooth hands the chosen variant to the surface as it is; Crisp rescales it to the exact size.
    var list = new ImageList(16) { Scaling = ImageScaling.Smooth };
    var index = list.Add(Solid(16, -1));
    list.AddVariant(index, Solid(20, -1), 20, 20, 1.25);
    list.AddVariant(index, Solid(32, -1), 32, 32, 2);
    var backend = new HeadlessBackend();

    Assert.Multiple(() => {
      Assert.That(list.GetImage(index, backend, new Size(19, 19)).Width, Is.EqualTo(20));
      Assert.That(list.GetImage(index, backend, new Size(26, 26)).Width, Is.EqualTo(32), "26 is 6 from 20 and 32: the larger wins");
      Assert.That(list.GetImage(index, backend, new Size(40, 40)).Width, Is.EqualTo(32));
      Assert.That(list.GetImage(index, backend, new Size(16, 16)).Width, Is.EqualTo(16));
      Assert.That(list.GetScales(index), Is.EqualTo(new[] { 1, 1.25, 2 }));
    });
  }

  [Test]
  public void Under_crisp_scaling_a_size_between_variants_is_made_from_the_closest_one() {
    var list = new ImageList(16);
    var index = list.Add(Solid(16, unchecked((int)0xFF0000FF)));
    list.AddVariant(index, Solid(32, unchecked((int)0xFF00FF00)), 32, 32, 2);
    var backend = new HeadlessBackend();

    var image = (HeadlessImage)list.GetImage(index, backend, new Size(28, 28));

    Assert.Multiple(() => {
      Assert.That(image.Width, Is.EqualTo(28));
      Assert.That(image.Pixels, Is.All.EqualTo(unchecked((int)0xFF00FF00)), "reduced from the 32 px variant, not enlarged from the original");
    });
  }

  [Test]
  public void AddPng_with_a_scale_adds_variants_to_the_keyed_entry() {
    var list = new ImageList(16);

    var first = list.AddPng("save", TestImageEncoder.EncodeRgba(24, 24, Solid(24, unchecked((int)0xFF112233))), 1.5);
    var second = list.AddPng("save", TestImageEncoder.EncodeRgba(16, 16, Solid(16, unchecked((int)0xFF445566))), 1);
    var third = list.AddPng("save", TestImageEncoder.EncodeRgba(32, 32, Solid(32, unchecked((int)0xFF778899))), 2);

    Assert.Multiple(() => {
      Assert.That(list.Count, Is.EqualTo(1), "one logical image");
      Assert.That(new[] { first, second, third }, Is.All.EqualTo(0));
      Assert.That(list.GetScales(0), Is.EqualTo(new[] { 1, 1.5, 2 }));
      Assert.That(list.GetPixels(0)[0], Is.EqualTo(unchecked((int)0xFF445566)), "the real 1x original replaced the downsampled one");
    });
  }

  [Test]
  public void A_variant_of_the_wrong_size_is_resampled_to_its_scale() {
    var list = new ImageList(16);
    var index = list.Add(Solid(16, -1));

    list.AddVariant(index, Solid(48, -1), 48, 48, 1.5);

    Assert.That(list.GetImage(index, new HeadlessBackend(), new Size(24, 24)).Width, Is.EqualTo(24));
  }

  private static (TreeView Tree, HeadlessCanvasPeer Canvas) TreeWithTemplate(ITheme? theme = null) {
    Application.Theme = theme;
    var images = new ImageList(16);
    var glyph = images.Add(Solid(16, unchecked((int)0x80000000))); // a half-transparent black mask
    images.SetTemplate(glyph);
    var tree = new TreeView { Bounds = new(0, 0, 200, 200), ImageList = images };
    var node = tree.Nodes.Add("Node");
    node.ImageIndex = glyph;
    tree.Nodes.Add("Other").ImageIndex = glyph;
    tree.SelectedNode = node;
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(tree);
    Application.Run(form, backend);
    return (tree, backend.Created.OfType<HeadlessCanvasPeer>().Single());
  }

  private static int Rgb(IImage image) => ((HeadlessImage)image).Pixels![0] & 0x00FFFFFF;

  [Test]
  public void A_template_image_on_a_selected_node_is_drawn_in_the_selection_text_colour() {
    var (_, canvas) = TreeWithTemplate();

    var drawn = canvas.RaisePaint().DrawnImages;

    Assert.Multiple(() => {
      Assert.That(Rgb(drawn[0]), Is.EqualTo(DefaultTheme.Instance.SelectionText.ToArgb() & 0x00FFFFFF), "selected node");
      Assert.That(Rgb(drawn[1]), Is.EqualTo(DefaultTheme.Instance.ControlText.ToArgb() & 0x00FFFFFF), "the other node keeps the text colour");
      Assert.That((uint)((HeadlessImage)drawn[0]).Pixels![0] >> 24, Is.EqualTo(0x80), "the mask's alpha is kept");
    });
  }

  [Test]
  public void A_disabled_control_draws_template_images_in_the_disabled_colour() {
    var (tree, canvas) = TreeWithTemplate();
    tree.Enabled = false;

    var drawn = canvas.RaisePaint().DrawnImages;

    Assert.That(drawn.Select(Rgb), Is.All.EqualTo(DefaultTheme.Instance.DisabledText.ToArgb() & 0x00FFFFFF));
  }

  [Test]
  public void Tint_overrides_the_resting_colour() {
    var (tree, canvas) = TreeWithTemplate();
    tree.ImageList!.Tint = Color.FromArgb(255, 0x12, 0x34, 0x56);

    var drawn = canvas.RaisePaint().DrawnImages;

    Assert.That(Rgb(drawn[1]), Is.EqualTo(0x123456));
  }

  [Test]
  public void A_theme_switch_drops_the_tinted_cache_and_the_next_paint_uses_the_new_colours() {
    var (tree, canvas) = TreeWithTemplate();
    canvas.RaisePaint();
    var images = tree.ImageList!;
    Assert.That(images.TintCacheCount, Is.EqualTo(2), "selected + normal tints cached");

    Application.Theme = new StubTheme { ControlText = Color.FromArgb(255, 0xAB, 0xCD, 0xEF), SelectionText = Color.FromArgb(255, 1, 2, 3) };
    var drawn = canvas.RaisePaint().DrawnImages;

    Assert.Multiple(() => {
      Assert.That(Rgb(drawn[0]), Is.EqualTo(0x010203));
      Assert.That(Rgb(drawn[1]), Is.EqualTo(0xABCDEF));
      Assert.That(images.TintCacheCount, Is.EqualTo(2), "the old theme's tints were dropped, not kept beside the new ones");
    });
  }

  [Test]
  public void The_tint_cache_is_bounded() {
    var images = new ImageList(16) { TintCacheCapacity = 2 };
    var index = images.Add(Solid(16, unchecked((int)0xFF000000)));
    images.SetTemplate(index);
    var backend = new HeadlessBackend();
    var first = images.GetImage(index, backend, new Size(16, 16), DefaultTheme.Instance, ImageDrawState.Normal);

    images.GetImage(index, backend, new Size(16, 16), DefaultTheme.Instance, ImageDrawState.Selected);
    images.GetImage(index, backend, new Size(16, 16), DefaultTheme.Instance, ImageDrawState.Disabled);

    Assert.Multiple(() => {
      Assert.That(images.TintCacheCount, Is.EqualTo(2));
      Assert.That(((HeadlessImage)first).IsDisposed, Is.True, "the oldest tint was evicted and released");
    });
  }

  [Test]
  public void A_warm_tint_cache_repaints_without_allocating() {
    var (_, canvas) = TreeWithTemplate();
    var graphics = new NullGraphics();
    canvas.RaisePaint(graphics);
    canvas.RaisePaint(graphics);

    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 50; ++i)
      canvas.RaisePaint(graphics);

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }

  [Test]
  public void Tool_strip_items_without_their_own_list_draw_from_the_strip_list() {
    var images = new ImageList(16);
    images.Add("go", Solid(16, unchecked((int)0xFF00FF00)));
    var own = new ImageList(16);
    own.Add(Solid(16, unchecked((int)0xFFFF0000)));
    var byKey = new ToolStripButton { Text = "Go", ImageKey = "go" };
    var byOwn = new ToolStripButton { Text = "Stop", ImageList = own, ImageIndex = 0 };
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 30) };
    strip.Items.AddRange(byKey, byOwn);
    var detached = new ToolStripButton { ImageIndex = 0 };
    strip.ImageList = images;
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);

    var drawn = backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint().DrawnImages;

    Assert.Multiple(() => {
      Assert.That(byKey.ImageList, Is.SameAs(images), "assigned after the items, as designer code does");
      Assert.That(byOwn.ImageList, Is.SameAs(own), "an item's own list wins");
      Assert.That(detached.ImageList, Is.Null);
      Assert.That(drawn.Select(Rgb), Is.EqualTo(new[] { 0x00FF00, 0xFF0000 }));
    });

    strip.ImageList = null;
    Assert.That(byKey.ImageList, Is.Null);
  }

  [Test]
  public void Menu_and_status_strip_items_draw_from_their_strip_list_too() {
    var images = new ImageList(16);
    images.Add(Solid(16, unchecked((int)0xFF0000FF)));
    var menuItem = new ToolStripMenuItem("File") { ImageIndex = 0 };
    var statusItem = new ToolStripStatusLabel { Text = "Ready", ImageIndex = 0 };
    var menu = new MenuStrip();
    menu.Items.Add(menuItem);
    var status = new StatusStrip { Bounds = new(0, 0, 300, 22) };
    status.Items.Add(statusItem);
    menu.ImageList = images;
    status.ImageList = images;
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(status);
    Application.Run(form, backend);

    var drawn = backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint().DrawnImages;

    Assert.Multiple(() => {
      Assert.That((menu.ImageList, menuItem.ImageList, status.ImageList, statusItem.ImageList), Is.EqualTo((images, images, images, images)));
      Assert.That(drawn.Select(Rgb), Is.EqualTo(new[] { 0x0000FF }), "the status label paints the strip's icon");
    });
  }

  [Test]
  public void A_disabled_toolbar_button_tints_its_template_icon() {
    var images = new ImageList(16);
    var index = images.Add(Solid(16, unchecked((int)0xFF000000)));
    images.SetTemplate(index);
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 30) };
    strip.Items.Add(new ToolStripButton { Text = "Go", ImageList = images, ImageIndex = index, Enabled = false });
    var backend = new HeadlessBackend();
    var form = new Form();
    form.Controls.Add(strip);
    Application.Run(form, backend);

    var drawn = backend.Created.OfType<HeadlessCanvasPeer>().Single().RaisePaint().DrawnImages;

    Assert.That(Rgb(drawn.Single()), Is.EqualTo(DefaultTheme.Instance.DisabledText.ToArgb() & 0x00FFFFFF));
  }
}
