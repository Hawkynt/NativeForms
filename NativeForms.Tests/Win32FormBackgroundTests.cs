using System.Drawing;
using Hawkynt.NativeForms.Backends.Windows;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #603 on a real desktop: a form that sets no <see cref="Control.BackColor"/> erases its client area in
/// the dialog face (<c>COLOR_BTNFACE</c>, <c>SystemColors.Control</c>), the colour its stock labels and
/// buttons assume, not in the field colour <c>COLOR_WINDOW</c>; a set colour and a background image
/// (#540) still win. The erase is asked for over a memory DC, so nothing on the desktop can cover it. Off
/// Windows the fixture reports itself as ignored.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed unsafe class Win32FormBackgroundTests {
  private const int _Width = 64;
  private const int _Height = 48;

  [SetUp]
  public void RequireWindows() {
    if (!OperatingSystem.IsWindows())
      Assert.Ignore("Hosts a real Win32 window.");
  }

  /// <summary>Runs <paramref name="form"/>, sends it <c>WM_ERASEBKGND</c> over a 64×48 DIB and returns its pixels (0x00RRGGBB).</summary>
  private static uint[] Erased(Form form, Win32Backend backend) {
    uint[] pixels = [];
    string? failure = null;
    var timer = new Timer { Interval = 100 };
    timer.Tick += (_, _) => {
      timer.Stop();
      var info = new NativeMethods.BITMAPINFO {
        bmiHeader = new NativeMethods.BITMAPINFOHEADER {
          biSize = 40, biWidth = _Width, biHeight = -_Height, biPlanes = 1, biBitCount = 32, biCompression = NativeMethods.BI_RGB,
        },
      };
      var dc = NativeMethods.CreateCompatibleDC(0);
      var bitmap = NativeMethods.CreateDIBSection(dc, in info, NativeMethods.DIB_RGB_COLORS, out var bits, 0, 0);
      var old = NativeMethods.SelectObject(dc, bitmap);
      try {
        new Span<uint>((void*)bits, _Width * _Height).Fill(0xFF00FF); // magenta: nothing erased
        NativeMethods.SendMessageW(((WindowPeer)form.Peer!).Handle, NativeMethods.WM_ERASEBKGND, dc, 0);
        NativeMethods.GdiFlush();
        pixels = new ReadOnlySpan<uint>((void*)bits, _Width * _Height).ToArray();
        for (var i = 0; i < pixels.Length; ++i)
          pixels[i] &= 0xFFFFFF;
      } catch (Exception ex) {
        failure = ex.ToString();
      } finally {
        NativeMethods.SelectObject(dc, old);
        NativeMethods.DeleteObject(bitmap);
        NativeMethods.DeleteDC(dc);
        form.Close();
      }
    };
    timer.Start();
    Application.Run(form, backend);

    Assert.That(failure, Is.Null);
    return pixels;
  }

  /// <summary>A system colour as a DIB pixel (0x00RRGGBB; <c>GetSysColor</c> answers 0x00BBGGRR).</summary>
  private static uint SysPixel(int index) {
    var c = NativeMethods.GetSysColor(index);
    return ((c & 0xFF) << 16) | (c & 0xFF00) | ((c >> 16) & 0xFF);
  }

  [Test]
  public void Given_no_back_color_when_the_form_erases_then_it_is_the_dialog_face() {
    var form = new Form { Text = "face", Size = new Size(240, 160) };

    var pixel = Erased(form, new Win32Backend())[10 * _Width + 10];

    Assert.That(pixel, Is.EqualTo(SysPixel(NativeMethods.COLOR_BTNFACE)).And.Not.EqualTo(0xFF00FFu));
  }

  [Test]
  public void Given_a_back_color_when_the_form_erases_then_it_is_that_colour() {
    var form = new Form { Text = "set", Size = new Size(240, 160), BackColor = Color.FromArgb(0x12, 0x34, 0x56) };

    var pixel = Erased(form, new Win32Backend())[10 * _Width + 10];

    Assert.That(pixel, Is.EqualTo(0x123456u));
  }

  [Test]
  public void Given_a_background_image_when_the_form_erases_then_the_uncovered_area_is_the_dialog_face() {
    var backend = new Win32Backend();
    var argb = new int[64];
    Array.Fill(argb, unchecked((int)0xFFCC3366));
    var form = new Form {
      Text = "image", Size = new Size(240, 160),
      BackgroundImage = backend.CreateImage(8, 8, argb), BackgroundImageLayout = ImageLayout.None,
    };

    var pixels = Erased(form, backend);
    var covered = pixels[2 * _Width + 2];
    var uncovered = pixels[30 * _Width + 40];

    Assert.Multiple(() => {
      Assert.That(covered, Is.EqualTo(0xCC3366u), "the image");
      Assert.That(uncovered, Is.EqualTo(SysPixel(NativeMethods.COLOR_BTNFACE)), "around the image");
    });
  }
}
