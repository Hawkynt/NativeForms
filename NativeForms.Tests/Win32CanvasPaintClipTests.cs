using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #118: a partial repaint on Win32 clips the off-screen buffer to the invalidated rectangle, so GDI
/// calls outside it are not rasterized — the paint costs what the update region covers, not the surface.
/// </summary>
[TestFixture]
public sealed class Win32CanvasPaintClipTests {
  private Win32PopupPeer _canvas = null!;
  private readonly List<Rectangle> _clips = [];

  [SetUp]
  public void Show() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Paints through a real Win32 window.");

    _canvas = new Win32PopupPeer(0);
    _canvas.Paint += (_, e) => {
      var hdc = ((Win32Graphics)e.Graphics).Hdc;
      NativeMethods.GetClipBox(hdc, out var box);
      _clips.Add(Rectangle.FromLTRB(box.left, box.top, box.right, box.bottom));
      e.Graphics.FillRectangle(Color.Red, new Rectangle(0, 0, 200, 100)); // full-surface chrome
    };
    _canvas.ShowAt(new Point(100, 100), new Size(200, 100));
    NativeMethods.UpdateWindow(_canvas.Handle);
    _clips.Clear();
  }

  [TearDown]
  public void Close() => _canvas?.Dispose();

  private void PaintNow() => NativeMethods.UpdateWindow(_canvas.Handle);

  [Test]
  public void Given_a_small_invalidation_when_painted_then_the_handler_is_clipped_to_it() {
    _canvas.Invalidate(new Rectangle(10, 20, 10, 10));
    this.PaintNow();

    Assert.That(_clips, Is.EqualTo(new[] { new Rectangle(10, 20, 10, 10) }));
  }

  [Test]
  public void Given_a_partial_paint_ran_when_everything_is_invalidated_then_the_clip_covers_the_surface_again() {
    _canvas.Invalidate(new Rectangle(10, 20, 10, 10));
    this.PaintNow();

    _canvas.InvalidateAll();
    this.PaintNow();

    Assert.That(_clips[^1], Is.EqualTo(new Rectangle(0, 0, 200, 100)));
  }

  [Test]
  public void Given_a_partial_paint_when_the_handler_pushes_a_clip_then_it_nests_inside_the_update_region() {
    _canvas.Paint += (_, e) => {
      e.Graphics.PushClip(new Rectangle(0, 0, 15, 100));
      NativeMethods.GetClipBox(((Win32Graphics)e.Graphics).Hdc, out var box);
      _clips.Add(Rectangle.FromLTRB(box.left, box.top, box.right, box.bottom));
      e.Graphics.PopClip();
    };

    _canvas.Invalidate(new Rectangle(10, 20, 10, 10));
    this.PaintNow();

    Assert.That(_clips[^1], Is.EqualTo(new Rectangle(10, 20, 5, 10)));
  }
}
