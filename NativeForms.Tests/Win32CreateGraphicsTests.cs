using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Windows;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <c>CreateGraphics</c> on Win32 (#470, #578): the window's own device context, drawn on at once outside a paint and
/// released by <c>Dispose</c>, as Windows Forms takes it.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class Win32CreateGraphicsTests {
  private Win32PopupPeer _surface = null!;
  private Win32Backend _backend = null!;

  [SetUp]
  public void Show() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Draws on a real Win32 window.");

    _backend = new Win32Backend();
    _surface = new Win32PopupPeer(0) { LightDismiss = false };
    _surface.ShowAt(new Point(100, 100), new Size(200, 100));
  }

  [TearDown]
  public void Close() => _surface?.Dispose();

  [Test]
  public void Given_a_realized_canvas_then_its_window_graphics_draws_on_the_window_dc_at_once_and_dispose_releases_it() {
    var canvas = _backend.CreateCanvas();
    _surface.AddChild(canvas);
    canvas.SetBounds(new Rectangle(0, 0, 120, 60));
    canvas.SetVisible(true);

    var graphics = (Win32Graphics?)((IPlatformBackend)_backend).CreateWindowGraphics(canvas);

    Assert.That(graphics, Is.Not.Null);
    graphics!.FillRectangle(Color.FromArgb(255, 200, 10, 20), new Rectangle(0, 0, 10, 10));
    var pixel = NativeMethods.GetPixel(graphics.Hdc, 5, 5);
    var font = new Font("Segoe UI", 9);
    var measured = graphics.MeasureText("Measure me", font);

    Assert.Multiple(() => {
      Assert.That(pixel & 0xFFFFFF, Is.EqualTo(0x140AC8u), "red 200, green 10, blue 20 as COLORREF");
      Assert.That(measured.Width, Is.GreaterThan(0));
      Assert.That(measured.Height, Is.GreaterThan(0));
    });

    graphics.Dispose();

    Assert.That(graphics.Hdc, Is.EqualTo((nint)0), "the window's device context is released");
  }
}
