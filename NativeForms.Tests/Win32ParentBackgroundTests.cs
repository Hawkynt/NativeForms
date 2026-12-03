using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #129: a native child that shows its parent through itself (a check box, a label) sits on the
/// toolkit-painted surface's own pixels — the surface answers the child's <c>WM_CTLCOLOR*</c> by painting
/// itself behind the child (through <c>WM_PRINTCLIENT</c>) and handing back a hollow brush.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed unsafe class Win32ParentBackgroundTests {
  private const int _Split = 60;
  private static readonly Color _Left = Color.FromArgb(0xFF, 0xC0, 0x20, 0x20);
  private static readonly Color _Right = Color.FromArgb(0xFF, 0x20, 0x20, 0xC0);

  private Win32PopupPeer _surface = null!;
  private Win32Backend _backend = null!;

  [SetUp]
  public void Show() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts real Win32 child windows.");

    _backend = new Win32Backend();
    _surface = new Win32PopupPeer(0);
    _surface.Paint += (_, e) => {
      // Not one flat colour: the child must get the pixels from where it actually sits.
      e.Graphics.FillRectangle(_Left, new Rectangle(0, 0, _Split, 100));
      e.Graphics.FillRectangle(_Right, new Rectangle(_Split, 0, 200 - _Split, 100));
    };
    _surface.ShowAt(new Point(100, 100), new Size(200, 100));
  }

  [TearDown]
  public void Close() => _surface?.Dispose();

  private Win32ChildPeer Host(Win32ChildPeer child, Rectangle bounds) {
    _surface.AddChild(child);
    child.SetBounds(bounds);
    return child;
  }

  /// <summary>Sends the child's colour request to the surface over a 40×20 memory DC and returns the brush and the DC's pixels.</summary>
  private (nint Brush, Color[] Pixels) AskForColor(Win32ChildPeer child, uint message) {
    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = 40, biWidth = 40, biHeight = -20, biPlanes = 1, biBitCount = 32, biCompression = NativeMethods.BI_RGB,
      },
    };
    var dc = NativeMethods.CreateCompatibleDC(0);
    var bitmap = NativeMethods.CreateDIBSection(dc, in info, NativeMethods.DIB_RGB_COLORS, out var bits, 0, 0);
    var old = NativeMethods.SelectObject(dc, bitmap);
    try {
      var brush = NativeMethods.SendMessageW(_surface.Handle, message, dc, child.Handle);
      NativeMethods.GdiFlush();
      var raw = new ReadOnlySpan<uint>((void*)bits, 40 * 20);
      var pixels = new Color[raw.Length];
      for (var i = 0; i < raw.Length; ++i)
        pixels[i] = Color.FromArgb(0xFF, (int)((raw[i] >> 16) & 0xFF), (int)((raw[i] >> 8) & 0xFF), (int)(raw[i] & 0xFF));

      return (brush, pixels);
    } finally {
      NativeMethods.SelectObject(dc, old);
      NativeMethods.DeleteObject(bitmap);
      NativeMethods.DeleteDC(dc);
    }
  }

  [Test]
  public void Given_a_check_box_across_two_colours_when_it_asks_for_its_background_then_it_gets_the_surface_pixels_behind_it() {
    var box = this.Host((Win32ChildPeer)_backend.CreateCheckBox()!, new Rectangle(_Split - 10, 30, 40, 20));

    var (brush, pixels) = this.AskForColor(box, NativeMethods.WM_CTLCOLORSTATIC);

    Assert.Multiple(() => {
      Assert.That(brush, Is.EqualTo(NativeMethods.GetStockObject(NativeMethods.NULL_BRUSH)), "a hollow brush");
      Assert.That(pixels[(10 * 40) + 5], Is.EqualTo(_Left), "left of the split, from the surface's left fill");
      Assert.That(pixels[(10 * 40) + 15], Is.EqualTo(_Right), "right of the split, from the surface's right fill");
    });
  }

  [Test]
  public void Given_a_label_the_surface_paints_behind_it_too() {
    var label = this.Host((Win32ChildPeer)_backend.CreateLabel(), new Rectangle(0, 0, 40, 20));

    var (_, pixels) = this.AskForColor(label, NativeMethods.WM_CTLCOLORSTATIC);

    Assert.That(pixels, Has.All.EqualTo(_Left));
  }

  [Test]
  public void Given_a_child_with_its_own_back_colour_then_its_brush_wins() {
    var box = this.Host((Win32ChildPeer)_backend.CreateCheckBox()!, new Rectangle(0, 0, 40, 20));
    box.SetColors(Color.Empty, Color.Lime);

    var (brush, _) = this.AskForColor(box, NativeMethods.WM_CTLCOLORSTATIC);

    Assert.That(brush, Is.Not.EqualTo(NativeMethods.GetStockObject(NativeMethods.NULL_BRUSH)).And.Not.EqualTo((nint)0));
  }

  [Test]
  public void Given_a_dc_clipped_to_the_parent_then_only_the_childs_own_rectangle_is_painted() {
    // Classic statics and buttons paint with their parent's DC (CS_PARENTDC): origin at the child,
    // clip at the parent. Painting the surface into it must not cover the siblings around the child.
    var box = this.Host((Win32ChildPeer)_backend.CreateCheckBox()!, new Rectangle(70, 30, 40, 20));
    var info = new NativeMethods.BITMAPINFO {
      bmiHeader = new NativeMethods.BITMAPINFOHEADER {
        biSize = 40, biWidth = 200, biHeight = -100, biPlanes = 1, biBitCount = 32, biCompression = NativeMethods.BI_RGB,
      },
    };
    var dc = NativeMethods.CreateCompatibleDC(0);
    var bitmap = NativeMethods.CreateDIBSection(dc, in info, NativeMethods.DIB_RGB_COLORS, out var bits, 0, 0);
    var old = NativeMethods.SelectObject(dc, bitmap);
    try {
      new Win32Graphics(dc).FillRectangle(Color.Lime, new Rectangle(0, 0, 200, 100));
      NativeMethods.OffsetViewportOrgEx(dc, 70, 30, 0);
      NativeMethods.SendMessageW(_surface.Handle, NativeMethods.WM_CTLCOLORSTATIC, dc, box.Handle);
      NativeMethods.GdiFlush();
      var raw = new ReadOnlySpan<uint>((void*)bits, 200 * 100).ToArray();
      Color At(int x, int y) => Color.FromArgb(0xFF, (int)((raw[(y * 200) + x] >> 16) & 0xFF), (int)((raw[(y * 200) + x] >> 8) & 0xFF), (int)(raw[(y * 200) + x] & 0xFF));

      Assert.Multiple(() => {
        Assert.That(At(80, 40), Is.EqualTo(_Right), "inside the child: the surface behind it");
        Assert.That(At(20, 40), Is.EqualTo(Color.FromArgb(0xFF, 0, 0xFF, 0)), "a sibling's spot to the left is left alone");
        Assert.That(At(80, 70), Is.EqualTo(Color.FromArgb(0xFF, 0, 0xFF, 0)), "and one below");
      });
    } finally {
      NativeMethods.SelectObject(dc, old);
      NativeMethods.DeleteObject(bitmap);
      NativeMethods.DeleteDC(dc);
    }
  }

  [Test]
  public void Given_an_editor_then_it_keeps_its_own_field_and_is_not_made_hollow() {
    var editor = this.Host((Win32ChildPeer)_backend.CreateTextBox(), new Rectangle(0, 0, 40, 20));

    var (brush, _) = this.AskForColor(editor, NativeMethods.WM_CTLCOLOREDIT);

    Assert.That(brush, Is.Not.EqualTo(NativeMethods.GetStockObject(NativeMethods.NULL_BRUSH)));
  }
}
