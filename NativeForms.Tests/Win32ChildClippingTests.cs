using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #137: a toolkit-painted surface must not paint over the native windows it hosts. Its buffered paint is
/// blitted onto the window, and the children are not invalidated with it, so a blit across them wipes
/// them until something else repaints them — the flicker. The surface excludes its hosted children from
/// the paint DC instead, but not its helper windows (accessibility shadow, a group box's stock frame),
/// which need it to paint underneath them.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed unsafe class Win32ChildClippingTests {
  private Win32PopupPeer _surface = null!;
  private Win32Backend _backend = null!;

  [SetUp]
  public void Show() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts real Win32 child windows.");

    _backend = new Win32Backend();
    _surface = new Win32PopupPeer(0) { LightDismiss = false };
    _surface.ShowAt(new Point(100, 100), new Size(200, 100));
  }

  [TearDown]
  public void Close() => _surface?.Dispose();

  /// <summary>Applies the surface's child exclusion to a 200×100 memory DC, fills it, and returns the pixels.</summary>
  private uint[] FillAroundChildren() {
    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = 40, biWidth = 200, biHeight = -100, biPlanes = 1, biBitCount = 32, biCompression = NativeMethods.BI_RGB,
      },
    };
    var dc = NativeMethods.CreateCompatibleDC(0);
    var bitmap = NativeMethods.CreateDIBSection(dc, in info, NativeMethods.DIB_RGB_COLORS, out var bits, 0, 0);
    var old = NativeMethods.SelectObject(dc, bitmap);
    try {
      _surface.ExcludeHostedChildren(dc);
      new Win32Graphics(dc).FillRectangle(Color.Red, new Rectangle(0, 0, 200, 100));
      NativeMethods.GdiFlush();
      return new ReadOnlySpan<uint>((void*)bits, 200 * 100).ToArray();
    } finally {
      NativeMethods.SelectObject(dc, old);
      NativeMethods.DeleteObject(bitmap);
      NativeMethods.DeleteDC(dc);
    }
  }

  private static bool IsRed(uint[] pixels, int x, int y) => (pixels[(y * 200) + x] & 0xFFFFFF) == 0xFF0000;

  [Test]
  public void Given_a_visible_hosted_child_then_the_surface_leaves_its_rectangle_alone() {
    var label = (Win32ChildPeer)_backend.CreateLabel();
    _surface.AddChild(label);
    label.SetBounds(new Rectangle(10, 10, 40, 20));

    var pixels = this.FillAroundChildren();

    Assert.Multiple(() => {
      Assert.That(IsRed(pixels, 10, 10), Is.False, "the child's top-left corner");
      Assert.That(IsRed(pixels, 49, 29), Is.False, "the child's bottom-right corner");
      Assert.That(IsRed(pixels, 9, 10), Is.True, "just left of it");
      Assert.That(IsRed(pixels, 50, 29), Is.True, "just right of it");
      Assert.That(IsRed(pixels, 10, 30), Is.True, "just below it");
    });
  }

  [Test]
  public void Given_a_hidden_hosted_child_then_the_surface_paints_where_it_would_be() {
    var label = (Win32ChildPeer)_backend.CreateLabel();
    _surface.AddChild(label);
    label.SetBounds(new Rectangle(10, 10, 40, 20));
    label.SetVisible(false);

    var pixels = this.FillAroundChildren();

    Assert.That(IsRed(pixels, 20, 20), Is.True);
  }

  [Test]
  public void Given_a_helper_window_that_is_no_hosted_peer_then_the_surface_still_paints_under_it() {
    // Stands in for the accessibility shadow and the group box frame: full-size, painting nothing.
    var helper = NativeMethods.CreateWindowExW(
        0, "STATIC", string.Empty, NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE,
        0, 0, 200, 100, _surface.Handle, 0, NativeMethods.GetModuleHandleW(null), 0);
    try {
      var pixels = this.FillAroundChildren();

      Assert.That(IsRed(pixels, 100, 50), Is.True);
    } finally {
      NativeMethods.DestroyWindow(helper);
    }
  }

  [Test]
  public void Given_no_children_then_everything_is_painted() {
    var pixels = this.FillAroundChildren();

    Assert.That(pixels.All(p => (p & 0xFFFFFF) == 0xFF0000), Is.True);
  }

  [Test]
  public void A_form_window_clips_its_children_from_creation_and_after_a_frame_change() {
    using var window = new WindowPeer();
    var created = (uint)NativeMethods.GetWindowLongPtrW(window.Handle, NativeMethods.GWL_STYLE);

    window.SetBorderStyle(FormBorderStyle.None);
    var reframed = (uint)NativeMethods.GetWindowLongPtrW(window.Handle, NativeMethods.GWL_STYLE);

    Assert.Multiple(() => {
      Assert.That(created & NativeMethods.WS_CLIPCHILDREN, Is.Not.Zero, "erasing the form must not wipe its children");
      Assert.That(reframed & NativeMethods.WS_CLIPCHILDREN, Is.Not.Zero);
    });
  }
}
