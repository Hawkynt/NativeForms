using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// A <see cref="Ribbon"/> at a DPI scale other than 100 % (#124): the group caption band holds a whole
/// measured line of text, also after the scale changes under a realized ribbon, and the item image
/// boxes are the 32/16 px design sizes scaled through <see cref="Control.LogicalToDevice(int)"/>.
/// </summary>
[TestFixture]
internal sealed class RibbonDpiTests {
  private const int _Width = 800;
  private const int _Height = 160;

  private static HeadlessCanvasPeer Realize(Ribbon ribbon, double scale, out HeadlessBackend backend) {
    backend = new HeadlessBackend { DpiScale = scale, ScalesText = true };
    var form = new Form { Bounds = new(0, 0, 1000, 400) };
    form.Controls.Add(ribbon);
    Application.Run(form, backend);
    return backend.Created.OfType<HeadlessCanvasPeer>().First();
  }

  /// <summary>A Home tab with a "Layout" group (descender-carrying caption) of one large and one small
  /// item, each with an image of the given edge lengths.</summary>
  private static Ribbon LayoutRibbon(int largeEdge, int smallEdge, out ImageList large, out ImageList small) {
    large = new ImageList(largeEdge);
    small = new ImageList(smallEdge);
    var ribbon = new Ribbon { Bounds = new(0, 0, _Width, _Height) };
    var home = new RibbonTab("Home");
    var group = new RibbonGroup("Layout");
    group.Items.AddRange(
        new RibbonButton("Paste") { ImageList = large, ImageIndex = large.Add(new int[largeEdge * largeEdge]) },
        new RibbonButton("Copy", RibbonItemSize.Small) { ImageList = small, ImageIndex = small.Add(new int[smallEdge * smallEdge]) });
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);
    return ribbon;
  }

  /// <summary>The caption band height: from the caption text's top (its band's top) to the group's
  /// bottom border.</summary>
  private static int CaptionBand(RecordingGraphics g, string caption) {
    var op = g.Operations.Single(o => o.StartsWith($"text \"{caption}\""));
    var y = int.Parse(op[(op.LastIndexOf(',') + 1)..]);
    return _Height - 1 - y;
  }

  private static Rectangle ImageBox(RecordingGraphics g, int edge) {
    var op = g.Operations.First(o => o.StartsWith($"image {edge}x{edge} @"));
    var parts = op[(op.IndexOf('@') + 1)..].Split(',').Select(int.Parse).ToArray();
    return new(parts[0], parts[1], parts[2], parts[3]);
  }

  [TestCase(1.0)]
  [TestCase(1.25)]
  [TestCase(1.5)]
  [TestCase(2.0)]
  public void The_caption_band_holds_a_whole_measured_line(double scale) {
    var ribbon = LayoutRibbon(32, 16, out var large, out var small);
    using var largeImages = large;
    using var smallImages = small;
    var canvas = Realize(ribbon, scale, out var backend);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(CaptionBand(g, "Layout"), Is.GreaterThanOrEqualTo(backend.MeasureText("Ag", ribbon.Theme.DefaultFont).Height));
      Assert.That(g.StayedInBounds, Is.True, string.Join("\n", g.OutOfBoundsOperations));
    });
  }

  [Test]
  public void At_100_percent_the_caption_band_is_unchanged() {
    var ribbon = LayoutRibbon(32, 16, out var large, out var small);
    using var largeImages = large;
    using var smallImages = small;
    var canvas = Realize(ribbon, 1.0, out _);

    Assert.That(CaptionBand(canvas.RaisePaint(), "Layout"), Is.EqualTo(16));
  }

  [Test]
  public void A_scale_change_under_a_realized_ribbon_remeasures_the_caption_band() {
    var ribbon = LayoutRibbon(32, 16, out var large, out var small);
    using var largeImages = large;
    using var smallImages = small;
    var canvas = Realize(ribbon, 1.0, out var backend);
    canvas.RaisePaint();

    backend.DpiScale = 1.5;
    backend.FireThemeChanged(); // what WM_DPICHANGED raises; the theme font (in points) is unchanged
    var g = canvas.RaisePaint();

    Assert.That(CaptionBand(g, "Layout"), Is.GreaterThanOrEqualTo(24), "a 16 px line at 150 % is 24 px tall");
  }

  [Test]
  public void At_150_percent_a_large_item_image_box_is_48_px_and_a_48_px_image_is_drawn_1_to_1() {
    var ribbon = LayoutRibbon(48, 24, out var large, out var small);
    using var largeImages = large;
    using var smallImages = small;
    var canvas = Realize(ribbon, 1.5, out _);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(ImageBox(g, 48).Size, Is.EqualTo(new Size(48, 48)));
      Assert.That(ImageBox(g, 24).Size, Is.EqualTo(new Size(24, 24)));
      Assert.That(g.StayedInBounds, Is.True, string.Join("\n", g.OutOfBoundsOperations));
    });
  }

  [Test]
  public void At_150_percent_a_32_px_image_is_drawn_from_a_48_px_copy_filling_the_48_px_box() {
    var ribbon = LayoutRibbon(32, 16, out var large, out var small);
    using var largeImages = large;
    using var smallImages = small;
    var canvas = Realize(ribbon, 1.5, out _);

    var g = canvas.RaisePaint();

    // The lists rescale to the box themselves, so the surface is never asked to stretch an icon.
    Assert.Multiple(() => {
      Assert.That(ImageBox(g, 48).Size, Is.EqualTo(new Size(48, 48)));
      Assert.That(ImageBox(g, 24).Size, Is.EqualTo(new Size(24, 24)));
      Assert.That(g.Operations.Any(o => o.StartsWith("image 32x32") || o.StartsWith("image 16x16")), Is.False, string.Join("\n", g.Operations));
    });
  }

  [Test]
  public void At_100_percent_the_image_boxes_stay_32_and_16_px() {
    var ribbon = LayoutRibbon(32, 16, out var large, out var small);
    using var largeImages = large;
    using var smallImages = small;
    var canvas = Realize(ribbon, 1.0, out _);

    var g = canvas.RaisePaint();

    Assert.Multiple(() => {
      Assert.That(ImageBox(g, 32).Size, Is.EqualTo(new Size(32, 32)));
      Assert.That(ImageBox(g, 16).Size, Is.EqualTo(new Size(16, 16)));
    });
  }

  [Test]
  public void At_150_percent_the_large_column_is_wide_enough_for_its_icon() {
    var ribbon = new Ribbon { Bounds = new(0, 0, _Width, _Height) };
    using var images = new ImageList(48);
    var group = new RibbonGroup("G");
    group.Items.Add(new RibbonButton("A") { ImageList = images, ImageIndex = images.Add(new int[48 * 48]) });
    var home = new RibbonTab("Home");
    home.Groups.Add(group);
    ribbon.Tabs.Add(home);
    var canvas = Realize(ribbon, 1.5, out _);

    var g = canvas.RaisePaint();
    var box = ImageBox(g, 48);

    Assert.Multiple(() => {
      Assert.That(box.Width, Is.EqualTo(48));
      Assert.That(box.X, Is.GreaterThanOrEqualTo(group.Bounds.X + 4), "the icon starts inside the group's content padding");
      Assert.That(box.Right, Is.LessThanOrEqualTo(group.Bounds.Right - 4), "and ends inside it");
    });
  }

  [Test]
  public void At_150_percent_a_quick_access_button_is_33_px_with_a_24_px_icon() {
    var ribbon = new Ribbon { Bounds = new(0, 0, _Width, _Height) };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    using var images = new ImageList(16);
    var save = new RibbonButton("Save") { ImageList = images, ImageIndex = images.Add(new int[256]) };
    var saves = 0;
    save.Click += (_, _) => ++saves;
    ribbon.QuickAccessItems.Add(save);
    var canvas = Realize(ribbon, 1.5, out _);

    var g = canvas.RaisePaint();
    var box = ImageBox(g, 24);

    Assert.That(box.Size, Is.EqualTo(new Size(24, 24)), "the 16 px icon is drawn from a 24 px copy");

    canvas.RaiseMouseDown(_Width - 34, ribbon.TabStripHeight / 2);
    Assert.That(saves, Is.Zero, "just left of the 33 px button");

    canvas.RaiseMouseDown(_Width - 33, ribbon.TabStripHeight / 2);
    Assert.That(saves, Is.EqualTo(1), "the leftmost pixel of the 33 px button");
  }
  [TestCase(1.0, 52)]
  [TestCase(1.5, 66)]
  public void The_application_button_measures_its_caption_at_the_scale_and_the_tabs_follow_it(double scale, int expectedWidth) {
    var ribbon = new Ribbon { Bounds = new(0, 0, _Width, _Height), ApplicationButton = new RibbonApplicationButton("File") };
    ribbon.Tabs.Add(new RibbonTab("Home"));
    ribbon.Tabs.Add(new RibbonTab("View"));
    var canvas = Realize(ribbon, scale, out _);
    var clicks = 0;
    ribbon.ApplicationButton.Click += (_, _) => ++clicks;

    var g = canvas.RaisePaint();
    var accent = ribbon.Theme.Accent;
    var fill = $"fill #{accent.A:X2}{accent.R:X2}{accent.G:X2}{accent.B:X2} 0,0,{expectedWidth},{ribbon.TabStripHeight}";
    var home = g.Operations.Single(o => o.StartsWith("text \"Home\""));
    canvas.RaiseMouseDown(expectedWidth - 1, 5);
    canvas.RaiseMouseDown(expectedWidth + 1, 5);

    Assert.Multiple(() => {
      Assert.That(g.Operations, Does.Contain(fill), "the caption measured at the scale plus the tab padding");
      Assert.That(home, Does.Contain($"@{expectedWidth + 12},"), "the first tab starts where the button ends");
      Assert.That(clicks, Is.EqualTo(1), "the last pixel is the button's, the next one the first tab's");
      Assert.That(ribbon.SelectedIndex, Is.Zero);
    });
  }
}
