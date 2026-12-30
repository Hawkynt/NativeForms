using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The off-screen bitmap surface contract (#66), on the headless backend's recording surface: argument
/// checks every backend shares, the default member's refusal, the readback layout, disposal, and the
/// surface drawn as an image. The pixels themselves are pinned on real surfaces by
/// <see cref="NativeBitmapSurfaceTests"/>.
/// </summary>
[TestFixture]
public sealed partial class BitmapSurfaceTests {
  private static readonly Color _Paper = Color.FromArgb(255, 0x10, 0x20, 0x30);

  private static HeadlessBitmapSurface Create(int width = 4, int height = 3)
      => (HeadlessBitmapSurface)new HeadlessBackend().CreateBitmapSurface(width, height, _Paper);

  // ---- the default interface member -------------------------------------------------------------

  [Test]
  public void A_backend_without_surfaces_refuses_by_name() {
    IPlatformBackend backend = new SurfacelessBackend();

    var refusal = Assert.Throws<NotSupportedException>(() => backend.CreateBitmapSurface(4, 4, Color.White));
    Assert.That(refusal!.Message, Does.Contain("Surfaceless"));
  }

  // ---- creation ---------------------------------------------------------------------------------

  [Test]
  public void A_surface_is_an_image_of_the_size_asked_for() {
    using var surface = Create(7, 5);

    Assert.Multiple(() => {
      Assert.That(surface, Is.InstanceOf<IImage>());
      Assert.That(surface.Width, Is.EqualTo(7));
      Assert.That(surface.Height, Is.EqualTo(5));
      Assert.That(((IImage)surface).DisabledImage, Is.Null, "its pixels change, so there is no greyed copy to keep");
    });
  }

  [Test]
  public void A_one_pixel_surface_is_valid() {
    using var surface = Create(1, 1);
    Span<int> pixel = stackalloc int[1];
    surface.CopyPixels(pixel);

    Assert.That(pixel[0], Is.EqualTo(_Paper.ToArgb()));
  }

  [TestCase(0, 1)]
  [TestCase(1, 0)]
  [TestCase(-1, 4)]
  [TestCase(4, -1)]
  [TestCase(int.MinValue, int.MinValue)]
  public void A_side_that_is_not_positive_is_refused(int width, int height)
      => Assert.Throws<ArgumentOutOfRangeException>(() => new HeadlessBackend().CreateBitmapSurface(width, height, Color.White));

  [TestCase(65536, 65536)]
  [TestCase(int.MaxValue, 2)]
  public void A_surface_too_large_to_address_is_refused(int width, int height)
      => Assert.Throws<ArgumentOutOfRangeException>(() => new HeadlessBackend().CreateBitmapSurface(width, height, Color.White));

  [TestCase(0)]
  [TestCase(1)]
  [TestCase(128)]
  [TestCase(254)]
  public void A_background_that_is_not_opaque_is_refused(int alpha) {
    var refusal = Assert.Throws<ArgumentException>(
        () => new HeadlessBackend().CreateBitmapSurface(4, 4, Color.FromArgb(alpha, Color.Red)));
    Assert.That(refusal!.ParamName, Is.EqualTo("background"));
  }

  [Test]
  public void The_empty_colour_is_not_a_background()
      => Assert.Throws<ArgumentException>(() => new HeadlessBackend().CreateBitmapSurface(4, 4, Color.Empty));

  // ---- drawing ----------------------------------------------------------------------------------

  [Test]
  public void The_graphics_is_one_instance_for_the_surface_life() {
    using var surface = Create();

    Assert.That(surface.Graphics, Is.SameAs(surface.Graphics));
  }

  [Test]
  public void Drawing_lands_on_the_surface_and_is_clipped_to_it() {
    using var surface = Create(10, 10);
    surface.Graphics.FillRectangle(Color.Red, new Rectangle(1, 1, 3, 3));
    surface.Graphics.FillRectangle(Color.Blue, new Rectangle(8, 8, 5, 5));

    Assert.Multiple(() => {
      Assert.That(surface.Recording.Operations, Is.EqualTo(new[] { "fill #FFFF0000 1,1,3,3", "fill #FF0000FF 8,8,5,5" }));
      Assert.That(surface.Recording.OutOfBoundsOperations, Has.Count.EqualTo(1), "the second fill overhangs the bitmap");
    });
  }

  [Test]
  public void A_surface_draws_through_the_ordinary_image_path() {
    using var surface = Create(6, 4);
    var screen = new RecordingGraphics();
    screen.DrawImage(surface, new Rectangle(10, 20, 12, 8));

    Assert.Multiple(() => {
      Assert.That(screen.DrawnImages, Is.EqualTo(new IImage[] { surface }));
      Assert.That(screen.Operations, Is.EqualTo(new[] { "image 6x4 @10,20,12,8" }));
    });
  }

  // ---- readback ---------------------------------------------------------------------------------

  [Test]
  public void Readback_is_the_background_with_full_alpha_in_every_pixel() {
    using var surface = Create(4, 3);
    var pixels = new int[12];
    surface.CopyPixels(pixels);

    Assert.That(pixels, Is.All.EqualTo(_Paper.ToArgb()));
  }

  [Test]
  public void Readback_into_a_longer_buffer_leaves_the_tail_alone() {
    using var surface = Create(2, 2);
    var pixels = new int[6];
    pixels.AsSpan().Fill(7);
    surface.CopyPixels(pixels);

    Assert.That(pixels[4..], Is.All.EqualTo(7));
  }

  [Test]
  public void Readback_into_a_short_buffer_is_refused_and_writes_nothing() {
    using var surface = Create(4, 3);
    var pixels = new int[11];

    var refusal = Assert.Throws<ArgumentException>(() => surface.CopyPixels(pixels));
    Assert.Multiple(() => {
      Assert.That(refusal!.ParamName, Is.EqualTo("argb"));
      Assert.That(pixels, Is.All.Zero);
    });
  }

  [Test]
  public void Readback_into_an_empty_buffer_is_refused() {
    using var surface = Create();

    Assert.Throws<ArgumentException>(() => surface.CopyPixels(Span<int>.Empty));
  }

  // ---- disposal ---------------------------------------------------------------------------------

  [Test]
  public void A_disposed_surface_refuses_drawing_and_readback() {
    var surface = Create();
    surface.Dispose();

    Assert.Multiple(() => {
      Assert.That(surface.IsDisposed);
      Assert.Throws<ObjectDisposedException>(() => _ = surface.Graphics);
      Assert.Throws<ObjectDisposedException>(() => surface.CopyPixels(new int[12]));
    });
  }

  [Test]
  public void Disposing_twice_is_harmless() {
    var surface = Create();
    surface.Dispose();

    Assert.DoesNotThrow(surface.Dispose);
  }

  /// <summary>A backend that predates the member: everything else is beside the point.</summary>
  private sealed partial class SurfacelessBackend : IPlatformBackend {
    public string Name => "Surfaceless";
    public bool IsSupported => true;
    public ITheme Theme => DefaultTheme.Instance;
    public event EventHandler? ThemeChanged { add { } remove { } }
    public double GetDpiScale() => 1.0;
    public IWindowPeer CreateWindow() => throw new NotSupportedException();
    public IButtonPeer CreateButton() => throw new NotSupportedException();
    public ILabelPeer CreateLabel() => throw new NotSupportedException();
    public ITextBoxPeer CreateTextBox() => throw new NotSupportedException();
    public IRichTextBoxPeer CreateRichTextBox() => throw new NotSupportedException();
    public ICanvasPeer CreateCanvas() => throw new NotSupportedException();
    public IPopupPeer CreatePopup(IWindowPeer? owner) => throw new NotSupportedException();
    public IImage CreateImage(int width, int height, ReadOnlySpan<int> argb) => throw new NotSupportedException();
    public Size GetScreenSize() => throw new NotSupportedException();
    public Size MeasureText(string text, Font font) => throw new NotSupportedException();
    public ITimerPeer CreateTimer() => throw new NotSupportedException();
    public DialogResult ShowMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, IWindowPeer? owner = null) => throw new NotSupportedException();
    public string[]? ShowFileDialog(in FileDialogOptions options) => throw new NotSupportedException();
    public Color? ShowColorDialog(Color color) => throw new NotSupportedException();
    public Font? ShowFontDialog(Font font) => throw new NotSupportedException();
    public INotifyIconPeer CreateNotifyIcon() => throw new NotSupportedException();
    public void SetClipboardText(string text) => throw new NotSupportedException();
    public string? GetClipboardText() => throw new NotSupportedException();
    public void Post(Action action) => throw new NotSupportedException();
    public void Run(IWindowPeer? mainWindow) { }
    public void Quit() { }
  }
}
