using System.Drawing;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #440: <see cref="Control.BackgroundImage"/> and <see cref="Control.BackgroundImageLayout"/> paint the
/// image over the background colour behind the content, laid out as Windows Forms lays it out; a form
/// hands it to its window, a promotable control moves to the canvas while it has one, and a strip item
/// paints its own in its slot.
/// </summary>
[TestFixture]
internal sealed class BackgroundImageTests {
  private static (HeadlessBackend Backend, Form Form) Realize(params Control[] controls) {
    var backend = new HeadlessBackend();
    var form = new Form { Bounds = new(0, 0, 400, 300) };
    foreach (var control in controls)
      form.Controls.Add(control);

    Application.Run(form, backend);
    return (backend, form);
  }

  private static HeadlessCanvasPeer CanvasOf(HeadlessBackend backend, Control control)
      => backend.Created.OfType<HeadlessCanvasPeer>().Single(c => c.Bounds.Size == control.Size && c.Bounds.Location == control.Location);

  private static List<string> Images(RecordingGraphics g) => [.. g.Operations.Where(static o => o.StartsWith("image ", StringComparison.Ordinal))];

  [Test]
  public void Given_a_32x32_image_with_Tile_on_a_100x50_panel_Then_4x2_image_draws_are_clipped_to_the_panel() {
    var panel = new Panel { Bounds = new(10, 10, 100, 50), BackgroundImage = new HeadlessImage(32, 32), BackgroundImageLayout = ImageLayout.Tile };
    var (backend, _) = Realize(panel);

    var g = CanvasOf(backend, panel).RaisePaint();

    var expected = new List<string>();
    foreach (var y in new[] { 0, 32 })
      foreach (var x in new[] { 0, 32, 64, 96 })
        expected.Add($"image 32x32 @{x},{y},32,32");

    Assert.Multiple(() => {
      Assert.That(Images(g), Is.EqualTo(expected));
      Assert.That(g.ClippedOperations.Count(static o => o.StartsWith("image ", StringComparison.Ordinal)), Is.EqualTo(8), "every tile reaches the panel");
      Assert.That(g.OutOfBoundsOperations.Where(static o => o.StartsWith("image ", StringComparison.Ordinal)).Select(static o => o[..o.IndexOf(" |", StringComparison.Ordinal)]),
          Is.EquivalentTo(new[] { "image 32x32 @96,0,32,32", "image 32x32 @0,32,32,32", "image 32x32 @32,32,32,32", "image 32x32 @64,32,32,32", "image 32x32 @96,32,32,32" }),
          "only the edge tiles overhang, and the panel's clip cuts them");
    });
  }

  [Test]
  public void Given_Zoom_Then_the_image_keeps_its_aspect_ratio_and_is_centred() {
    var wide = new Panel { Bounds = new(0, 0, 100, 80), BackgroundImage = new HeadlessImage(40, 20), BackgroundImageLayout = ImageLayout.Zoom };
    var tall = new Panel { Bounds = new(0, 100, 100, 80), BackgroundImage = new HeadlessImage(20, 40), BackgroundImageLayout = ImageLayout.Zoom };
    var (backend, _) = Realize(wide, tall);

    Assert.Multiple(() => {
      Assert.That(Images(CanvasOf(backend, wide).RaisePaint()), Is.EqualTo(new[] { "image 40x20 @0,15,100,50" }), "the width fills, the height is centred");
      Assert.That(Images(CanvasOf(backend, tall).RaisePaint()), Is.EqualTo(new[] { "image 20x40 @30,0,40,80" }), "the height fills, the width is centred");
    });
  }

  [TestCase(ImageLayout.None, "image 40x30 @0,0,40,30")]
  [TestCase(ImageLayout.Center, "image 40x30 @30,25,40,30")]
  [TestCase(ImageLayout.Stretch, "image 40x30 @0,0,100,80")]
  public void Each_layout_places_the_image_as_WinForms_does(ImageLayout layout, string expected) {
    var panel = new Panel { Bounds = new(0, 0, 100, 80), BackgroundImage = new HeadlessImage(40, 30), BackgroundImageLayout = layout };
    var (backend, _) = Realize(panel);

    Assert.That(Images(CanvasOf(backend, panel).RaisePaint()), Is.EqualTo(new[] { expected }));
  }

  [Test]
  public void A_centred_image_larger_than_the_control_starts_at_its_corner() {
    var panel = new Panel { Bounds = new(0, 0, 100, 80), BackgroundImage = new HeadlessImage(140, 60), BackgroundImageLayout = ImageLayout.Center };
    var (backend, _) = Realize(panel);

    Assert.That(Images(CanvasOf(backend, panel).RaisePaint()), Is.EqualTo(new[] { "image 140x60 @0,10,140,60" }), "the wider axis starts at 0, the other is centred");
  }

  [Test]
  public void None_sits_in_the_top_right_corner_when_laid_out_right_to_left() {
    var panel = new Panel { Bounds = new(0, 0, 100, 80), RightToLeft = RightToLeft.Yes, BackgroundImage = new HeadlessImage(40, 30), BackgroundImageLayout = ImageLayout.None };
    var (backend, _) = Realize(panel);

    Assert.That(Images(CanvasOf(backend, panel).RaisePaint()), Is.EqualTo(new[] { "image 40x30 @60,0,40,30" }));
  }

  [Test]
  public void The_image_paints_over_the_background_colour() {
    var panel = new Panel { Bounds = new(0, 0, 100, 80), BackColor = Color.Red, BackgroundImage = new HeadlessImage(100, 80), BackgroundImageLayout = ImageLayout.None };
    var (backend, _) = Realize(panel);

    var ops = CanvasOf(backend, panel).RaisePaint().Operations;

    Assert.That(ops.IndexOf("fill #FFFF0000 0,0,100,80"), Is.GreaterThanOrEqualTo(0).And.LessThan(ops.IndexOf("image 100x80 @0,0,100,80")));
  }

  [Test]
  public void A_partial_repaint_draws_only_the_tiles_it_meets_and_keeps_the_pattern_anchored() {
    var panel = new Panel { Bounds = new(0, 0, 100, 100), BackgroundImage = new HeadlessImage(20, 20) };
    var (backend, _) = Realize(panel);

    var g = CanvasOf(backend, panel).RaisePaint(new Rectangle(45, 45, 10, 10));

    Assert.That(Images(g), Is.EqualTo(new[] { "image 20x20 @40,40,20,20" }));
  }

  [Test]
  public void The_layout_defaults_to_Tile_and_a_ListView_to_None() {
    Assert.Multiple(() => {
      Assert.That(new Panel().BackgroundImageLayout, Is.EqualTo(ImageLayout.Tile));
      Assert.That(new Form().BackgroundImageLayout, Is.EqualTo(ImageLayout.Tile));
      Assert.That(new ListView().BackgroundImageLayout, Is.EqualTo(ImageLayout.None), "WinForms' untiled list view picture");
      Assert.That(new Panel().BackgroundImage, Is.Null);
    });
  }

  [Test]
  public void The_changed_events_fire_once_per_actual_change() {
    var panel = new Panel();
    var image = new HeadlessImage(4, 4);
    var imageChanges = 0;
    var layoutChanges = 0;
    panel.BackgroundImageChanged += (_, _) => ++imageChanges;
    panel.BackgroundImageLayoutChanged += (_, _) => ++layoutChanges;

    panel.BackgroundImage = image;
    panel.BackgroundImage = image;
    panel.BackgroundImageLayout = ImageLayout.Tile;
    panel.BackgroundImageLayout = ImageLayout.Zoom;
    panel.BackgroundImageLayout = ImageLayout.Zoom;
    panel.BackgroundImage = null;

    Assert.That((imageChanges, layoutChanges), Is.EqualTo((2, 1)));
  }

  [Test]
  public void An_undefined_layout_is_rejected() {
    Assert.Multiple(() => {
      Assert.That(() => new Panel().BackgroundImageLayout = (ImageLayout)7, Throws.TypeOf<ArgumentOutOfRangeException>());
      Assert.That(() => new ToolStripButton("x").BackgroundImageLayout = (ImageLayout)(-1), Throws.TypeOf<ArgumentOutOfRangeException>());
    });
  }

  [Test]
  public void Setting_the_image_or_its_layout_repaints_an_owner_drawn_control() {
    var panel = new Panel { Bounds = new(0, 0, 50, 50) };
    var (backend, _) = Realize(panel);
    var canvas = CanvasOf(backend, panel);

    var before = canvas.InvalidateCount;
    panel.BackgroundImage = new HeadlessImage(4, 4);
    var afterImage = canvas.InvalidateCount;
    panel.BackgroundImageLayout = ImageLayout.Stretch;

    Assert.That((afterImage > before, canvas.InvalidateCount > afterImage), Is.EqualTo((true, true)));
  }

  [Test]
  public void A_form_hands_its_image_to_the_window_on_realization_and_on_every_change() {
    var form = new Form { BackgroundImage = new HeadlessImage(32, 16), BackgroundImageLayout = ImageLayout.Stretch };
    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    var window = backend.Created.OfType<HeadlessWindowPeer>().Single();

    Assert.That(window.Calls, Does.Contain("backgroundImage=32x16,Stretch"), "flushed on realization");

    form.BackgroundImageLayout = ImageLayout.Center;
    Assert.That(window.Calls[^1], Is.EqualTo("backgroundImage=32x16,Center"));

    form.BackgroundImage = null;
    Assert.That((window.Calls[^1], window.BackgroundImage), Is.EqualTo(("backgroundImage=none", (IImage?)null)));
  }

  [Test]
  public void A_form_without_an_image_never_bothers_its_window() {
    var form = new Form();
    var backend = new HeadlessBackend();
    Application.Run(form, backend);

    Assert.That(backend.Created.OfType<HeadlessWindowPeer>().Single().Calls, Has.None.StartsWith("backgroundImage"));
  }

  [Test]
  public void Group_boxes_tab_pages_and_user_controls_paint_it_too() {
    var group = new GroupBox { Bounds = new(0, 0, 100, 60), UseNativeWidget = false, BackgroundImage = new HeadlessImage(100, 60), BackgroundImageLayout = ImageLayout.None };
    var user = new UserControl { Bounds = new(0, 100, 80, 40), BackgroundImage = new HeadlessImage(80, 40), BackgroundImageLayout = ImageLayout.None };
    var tabs = new TabControl { Bounds = new(200, 0, 150, 120) };
    var page = new TabPage { Text = "One", BackgroundImage = new HeadlessImage(10, 10), BackgroundImageLayout = ImageLayout.None };
    tabs.TabPages.Add(page);
    var (backend, _) = Realize(group, user, tabs);

    Assert.Multiple(() => {
      Assert.That(Images(CanvasOf(backend, group).RaisePaint()), Does.Contain("image 100x60 @0,0,100,60"));
      Assert.That(Images(CanvasOf(backend, user).RaisePaint()), Does.Contain("image 80x40 @0,0,80,40"));
      Assert.That(Images(CanvasOf(backend, page).RaisePaint()), Does.Contain("image 10x10 @0,0,10,10"));
    });
  }

  [Test]
  public void The_painted_controls_show_it_behind_their_content() {
    var label = new Label { Bounds = new(0, 0, 60, 20), Text = "Hi", UseNativeWidget = false, BackgroundImage = new HeadlessImage(6, 6), BackgroundImageLayout = ImageLayout.None };
    var check = new CheckBox { Bounds = new(0, 30, 60, 20), Text = "On", UseNativeWidget = false, BackgroundImage = new HeadlessImage(7, 7), BackgroundImageLayout = ImageLayout.None };
    var radio = new RadioButton { Bounds = new(0, 60, 60, 20), Text = "A", UseNativeWidget = false, BackgroundImage = new HeadlessImage(8, 8), BackgroundImageLayout = ImageLayout.None };
    var picture = new PictureBox { Bounds = new(0, 90, 60, 40), Image = new HeadlessImage(20, 20), BackgroundImage = new HeadlessImage(9, 9), BackgroundImageLayout = ImageLayout.None };
    var list = new ListView { Bounds = new(100, 0, 120, 80), BackgroundImage = new HeadlessImage(11, 11) };
    var (backend, _) = Realize(label, check, radio, picture, list);

    Assert.Multiple(() => {
      Assert.That(Images(CanvasOf(backend, label).RaisePaint()), Does.Contain("image 6x6 @0,0,6,6"));
      Assert.That(Images(CanvasOf(backend, check).RaisePaint()), Does.Contain("image 7x7 @0,0,7,7"));
      Assert.That(Images(CanvasOf(backend, radio).RaisePaint()), Does.Contain("image 8x8 @0,0,8,8"));
      Assert.That(Images(CanvasOf(backend, picture).RaisePaint())[0], Is.EqualTo("image 9x9 @0,0,9,9"), "under the picture");
      Assert.That(Images(CanvasOf(backend, list).RaisePaint()), Does.Contain("image 11x11 @0,0,11,11"), "untiled by default");
    });
  }

  [Test]
  public void A_painted_button_shows_it_on_its_face() {
    var button = new Button { Bounds = new(0, 0, 80, 30), Text = "Go", BackgroundImage = new HeadlessImage(10, 10), BackgroundImageLayout = ImageLayout.None };
    var (backend, _) = Realize(button);

    Assert.That(Images(CanvasOf(backend, button).RaisePaint()), Does.Contain("image 10x10 @1,1,10,10"), "inside the one-pixel frame");
  }

  [Test]
  public void A_toggle_look_check_box_and_radio_button_show_it_on_their_button_face() {
    var check = new CheckBox { Bounds = new(0, 0, 80, 30), Text = "On", Appearance = Appearance.Button, BackgroundImage = new HeadlessImage(10, 10), BackgroundImageLayout = ImageLayout.None };
    var radio = new RadioButton { Bounds = new(0, 40, 80, 30), Text = "A", Appearance = Appearance.Button, BackgroundImage = new HeadlessImage(12, 12), BackgroundImageLayout = ImageLayout.None };
    var (backend, _) = Realize(check, radio);

    Assert.Multiple(() => {
      Assert.That(Images(CanvasOf(backend, check).RaisePaint()), Does.Contain("image 10x10 @1,1,10,10"), "inside the one-pixel frame");
      Assert.That(Images(CanvasOf(backend, radio).RaisePaint()), Does.Contain("image 12x12 @1,1,12,12"), "inside the one-pixel frame");
    });
  }

  [Test]
  public void A_background_image_moves_a_platform_widget_to_the_canvas_and_back() {
    var button = new Button { Bounds = new(0, 0, 80, 30), Text = "Go", UseNativeWidget = true };
    var label = new Label { Bounds = new(0, 40, 80, 20), Text = "Hi", UseNativeWidget = true };
    var check = new CheckBox { Bounds = new(0, 70, 80, 20), Text = "On", UseNativeWidget = true };
    var radio = new RadioButton { Bounds = new(0, 100, 80, 20), Text = "A", UseNativeWidget = true };
    var group = new GroupBox { Bounds = new(100, 0, 100, 80), Text = "G", UseNativeWidget = true };
    Control[] controls = [button, label, check, radio, group];
    Realize(controls);
    var native = controls.Where(static c => c.IsNativeWidget).ToArray();

    foreach (var control in native)
      control.BackgroundImage = new HeadlessImage(4, 4);
    var painted = native.Where(static c => !c.IsNativeWidget).ToArray();

    foreach (var control in native)
      control.BackgroundImage = null;

    Assert.Multiple(() => {
      Assert.That(native, Has.Length.GreaterThanOrEqualTo(2), "the button and label at least start as platform widgets");
      Assert.That(painted, Has.Length.EqualTo(native.Length), "an image moves each to the canvas");
      Assert.That(native.All(static c => c.IsNativeWidget), Is.True, "and clearing it moves each back");
    });
  }

  [Test]
  public void A_tool_strip_item_paints_its_image_in_its_slot_under_the_highlight() {
    var item = new ToolStripButton("Save") { BackgroundImage = new HeadlessImage(5, 5), BackgroundImageLayout = ImageLayout.None };
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    strip.Items.Add(item);
    var (backend, _) = Realize(strip);

    var ops = CanvasOf(backend, strip).RaisePaint().Operations;

    Assert.That(ops, Does.Contain("image 5x5 @0,0,5,5"));
  }

  [Test]
  public void A_tool_strip_item_defaults_to_Tile_and_repaints_its_strip_on_change() {
    var item = new ToolStripButton("Save");
    var strip = new ToolStrip { Bounds = new(0, 0, 300, 25) };
    strip.Items.Add(item);
    var (backend, _) = Realize(strip);
    var canvas = CanvasOf(backend, strip);
    var before = canvas.InvalidateCount;

    item.BackgroundImage = new HeadlessImage(4, 4);

    Assert.Multiple(() => {
      Assert.That(item.BackgroundImageLayout, Is.EqualTo(ImageLayout.Tile));
      Assert.That(canvas.InvalidateCount, Is.GreaterThan(before));
    });
  }

  [Test]
  public void An_animated_image_paints_its_current_frame_on_a_panel_a_strip_item_and_a_form() {
    static AnimatedImage Animated() => new(new DecodedImage(6, 6, [new ImageFrame(new int[36], 0)]));
    var panel = new Panel { Bounds = new(0, 0, 50, 50), BackgroundImage = Animated(), BackgroundImageLayout = ImageLayout.None };
    var item = new ToolStripButton("Save") { BackgroundImage = Animated(), BackgroundImageLayout = ImageLayout.None };
    var strip = new ToolStrip { Bounds = new(0, 100, 300, 25) };
    strip.Items.Add(item);
    var (backend, form) = Realize(panel, strip);
    form.BackgroundImage = Animated();

    Assert.Multiple(() => {
      Assert.That(CanvasOf(backend, panel).RaisePaint().DrawnImages, Has.Some.InstanceOf<HeadlessImage>().And.None.InstanceOf<AnimatedImage>());
      Assert.That(CanvasOf(backend, strip).RaisePaint().DrawnImages, Has.Some.InstanceOf<HeadlessImage>().And.None.InstanceOf<AnimatedImage>());
      Assert.That(backend.Created.OfType<HeadlessWindowPeer>().Single().BackgroundImage, Is.InstanceOf<HeadlessImage>(), "the window gets a frame it can blit");
    });
  }

  [Test]
  public void The_renderer_tiles_without_allocating() {
    var g = new NullGraphics();
    var image = new HeadlessImage(3, 3);
    var bounds = new Rectangle(0, 0, 640, 480);
    BackgroundImageRenderer.Paint(g, image, ImageLayout.Tile, bounds, bounds);

    var before = GC.GetAllocatedBytesForCurrentThread();
    for (var i = 0; i < 10; ++i)
      BackgroundImageRenderer.Paint(g, image, ImageLayout.Tile, bounds, bounds);

    Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
  }
}
