using System.Drawing;
using System.Runtime.InteropServices;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// Icons a ribbon or a tool strip paints come out sharp on GTK: pixel for pixel at their own size,
/// and on a 2× surface — what GTK hands a widget under a scale factor of 2 — drawn from a copy at the
/// surface's own pixel size, not stretched by Cairo's interpolating filter. The controls are realized
/// on the headless backend with real Cairo images and painted onto an in-memory Cairo surface, so no
/// display is needed.
/// </summary>
[TestFixture]
public sealed partial class GtkIconCrispnessTests {
  private const string Cairo = "libcairo.so.2";
  private const int _ArgB32 = 0;
  private const int _Width = 400;
  private const int _Height = 160;
  private const uint _Background = 0xFF102030;

  [LibraryImport(Cairo)] private static partial void cairo_destroy(nint cr);
  [LibraryImport(Cairo)] private static partial void cairo_surface_flush(nint surface);
  [LibraryImport(Cairo)] private static partial void cairo_surface_set_device_scale(nint surface, double xScale, double yScale);

  [SetUp]
  public void RequireCairo() {
    if (!OperatingSystem.IsLinux() || !NativeLibrary.TryLoad(Cairo, out _) || !NativeLibrary.TryLoad("libpangocairo-1.0.so.0", out _))
      Assert.Ignore("Paints through Cairo and Pango.");
  }

  /// <summary>An opaque icon with a disc and a diagonal, so any interpolation or a wrong scaler shows.</summary>
  private static int[] Icon(int edge) {
    var pixels = new int[edge * edge];
    var c = (edge - 1) / 2.0;
    for (var y = 0; y < edge; ++y)
      for (var x = 0; x < edge; ++x) {
        var d = Math.Sqrt(((x - c) * (x - c)) + ((y - c) * (y - c)));
        var pixel = x == y ? 0xFFE03020u : d < (edge / 2.0) - 1 ? 0xFF2060C0u : 0xFFF0F0F0u;
        pixels[(y * edge) + x] = unchecked((int)pixel);
      }

    return pixels;
  }

  /// <summary>Paints <paramref name="control"/> onto an ARGB32 surface of <paramref name="scale"/> device pixels per unit; returns its pixels, row-major.</summary>
  private static uint[] Paint(OwnerDrawnControl control, int scale) => Paint(control.DrawTo, scale);

  /// <summary>Runs <paramref name="draw"/> on an ARGB32 surface of <paramref name="scale"/> device pixels per unit; returns its pixels, row-major.</summary>
  private static uint[] Paint(Action<IGraphics> draw, int scale) => Paint((_, graphics) => draw(graphics), scale);

  /// <summary>Runs <paramref name="draw"/> with the Cairo context and its graphics on an ARGB32 surface of <paramref name="scale"/> device pixels per unit; returns its pixels, row-major.</summary>
  private static uint[] Paint(Action<nint, IGraphics> draw, int scale) {
    var (width, height) = (_Width * scale, _Height * scale);
    var stride = NativeMethods.cairo_format_stride_for_width(_ArgB32, width);
    var buffer = Marshal.AllocHGlobal(stride * height);
    var surface = NativeMethods.cairo_image_surface_create_for_data(buffer, _ArgB32, width, height, stride);
    cairo_surface_set_device_scale(surface, scale, scale);
    var cr = NativeMethods.cairo_create(surface);
    try {
      using var graphics = new GtkGraphics(cr);
      Assert.That(((IGraphics)graphics).DeviceScale, Is.EqualTo(scale), "the surface's device scale is what the paint sees");
      graphics.FillRectangle(Color.FromArgb(unchecked((int)_Background)), new Rectangle(0, 0, _Width, _Height));
      draw(cr, graphics);
      cairo_surface_flush(surface);

      var pixels = new uint[width * height];
      for (var y = 0; y < height; ++y)
        for (var x = 0; x < width; ++x)
          pixels[(y * width) + x] = (uint)Marshal.ReadInt32(buffer, (y * stride) + (x * 4));

      return pixels;
    } finally {
      cairo_destroy(cr);
      NativeMethods.cairo_surface_destroy(surface);
      Marshal.FreeHGlobal(buffer);
    }
  }

  /// <summary>Where <paramref name="expected"/> (<paramref name="edge"/> square, opaque) sits in the painted pixels, or null.</summary>
  private static Point? Find(uint[] pixels, int width, int[] expected, int edge) {
    var height = pixels.Length / width;
    for (var y = 0; y + edge <= height; ++y)
      for (var x = 0; x + edge <= width; ++x) {
        var match = true;
        for (var row = 0; row < edge && match; ++row)
          for (var column = 0; column < edge; ++column)
            if (pixels[((y + row) * width) + x + column] != (uint)expected[(row * edge) + column]) {
              match = false;
              break;
            }

        if (match)
          return new Point(x, y);
      }

    return null;
  }

  private static (Ribbon Ribbon, ImageList Large, ImageList Small) RealizedRibbon() {
    var large = new ImageList(32);
    var small = new ImageList(16);
    var ribbon = new Ribbon { Bounds = new(0, 0, _Width, _Height) };
    var tab = new RibbonTab("Home");
    var group = new RibbonGroup("File");
    group.Items.AddRange(
        new RibbonButton("Save") { ImageList = large, ImageIndex = large.Add(Icon(32)) },
        new RibbonButton("Copy", RibbonItemSize.Small) { ImageList = small, ImageIndex = small.Add(Icon(16)) });
    tab.Groups.Add(group);
    ribbon.Tabs.Add(tab);

    var backend = new HeadlessBackend { ImageFactory = static (width, height, argb) => new GtkImage(width, height, argb) };
    var form = new Form { Bounds = new(0, 0, 600, 300) };
    form.Controls.Add(ribbon);
    Application.Run(form, backend);
    return (ribbon, large, small);
  }

  [Test]
  public void At_their_own_size_ribbon_icons_are_copied_pixel_for_pixel() {
    var (ribbon, large, small) = RealizedRibbon();
    using var largeImages = large;
    using var smallImages = small;

    var pixels = Paint(ribbon, 1);

    Assert.Multiple(() => {
      Assert.That(Find(pixels, _Width, Icon(32), 32), Is.Not.Null, "the large icon");
      Assert.That(Find(pixels, _Width, Icon(16), 16), Is.Not.Null, "the small icon");
    });
  }

  [Test]
  public void On_a_2x_surface_ribbon_icons_are_the_xbrz_copy_at_device_size() {
    var (ribbon, large, small) = RealizedRibbon();
    using var largeImages = large;
    using var smallImages = small;

    var pixels = Paint(ribbon, 2);

    Assert.Multiple(() => {
      Assert.That(Find(pixels, _Width * 2, Xbrz.ScaleIcon(Icon(32), 32, 32, 2), 64), Is.Not.Null, "the large icon, 64 device pixels");
      Assert.That(Find(pixels, _Width * 2, Xbrz.ScaleIcon(Icon(16), 16, 16, 2), 32), Is.Not.Null, "the small icon, 32 device pixels");
    });
  }

  [Test]
  public void On_a_2x_surface_a_direct_tool_strip_image_is_doubled_nearest_neighbour() {
    using var image = new GtkImage(16, 16, Icon(16));
    var strip = new ToolStrip { Bounds = new(0, 0, _Width, 40) };
    strip.Items.Add(new ToolStripButton("Open") { Image = image });
    var form = new Form { Bounds = new(0, 0, 600, 300) };
    form.Controls.Add(strip);
    Application.Run(form, new HeadlessBackend());

    var pixels = Paint(strip, 2);

    var doubled = new int[32 * 32];
    var icon = Icon(16);
    for (var y = 0; y < 32; ++y)
      for (var x = 0; x < 32; ++x)
        doubled[(y * 32) + x] = icon[((y / 2) * 16) + (x / 2)];

    Assert.That(Find(pixels, _Width * 2, doubled, 32), Is.Not.Null);
  }
}
