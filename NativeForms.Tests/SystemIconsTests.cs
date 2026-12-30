using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="SystemIcons"/>, as <c>System.Drawing.SystemIcons</c> offers them: the platform's own pictures, the older
/// names (Asterisk, Exclamation, Hand) for the same icons, one shared image per icon and backend, and a glyph where the
/// platform has none. On Win32 (Windows), Cocoa (macOS) and GTK (a display) the real icons are loaded and checked for pixels.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class SystemIconsTests {
  [Test]
  public void Given_a_backend_with_icons_When_each_is_asked_for_Then_the_platform_icon_at_the_system_size_is_returned() {
    var backend = new HeadlessBackend();
    var images = new Dictionary<SystemIcon, IImage>();
    backend.SystemIconFactory = (icon, size) => images[icon] = backend.CreateImage(size, size, new int[size * size]);

    foreach (var icon in Enum.GetValues<SystemIcon>())
      Assert.That(SystemIcons.Get(icon, backend), Is.SameAs(images[icon]), icon.ToString());

    Assert.That(backend.SystemIconRequests.Select(static r => r.Size).Distinct(), Is.EqualTo(new[] { SystemIcons.Size }));
  }

  [Test]
  public void Given_the_older_names_Then_they_are_the_same_icons_and_each_is_loaded_once() {
    var backend = new HeadlessBackend();
    backend.SystemIconFactory = (_, size) => backend.CreateImage(size, size, new int[size * size]);
    var same = new List<bool>();
    backend.RunAction = () => {
      same.Add(ReferenceEquals(SystemIcons.Asterisk, SystemIcons.Information));
      same.Add(ReferenceEquals(SystemIcons.Exclamation, SystemIcons.Warning));
      same.Add(ReferenceEquals(SystemIcons.Hand, SystemIcons.Error));
      same.Add(ReferenceEquals(SystemIcons.Application, SystemIcons.Application));
      Application.ExitThread();
    };

    Application.Run(backend);

    Assert.Multiple(() => {
      Assert.That(same, Is.EqualTo(new[] { true, true, true, true }));
      Assert.That(backend.SystemIconRequests.GroupBy(static r => r.Icon).All(static g => g.Count() == 1), Is.True);
    });
  }

  [Test]
  public void Given_a_backend_without_icons_When_one_is_asked_for_Then_a_glyph_at_the_system_size_stands_in() {
    var backend = new HeadlessBackend();

    var image = SystemIcons.Get(SystemIcon.Question, backend);

    Assert.That((image.Width, image.Height), Is.EqualTo((SystemIcons.Size, SystemIcons.Size)));
  }

  [TestCase(unchecked((int)0xFF000000), unchecked((int)0xFFFFFFFF), 0)]
  [TestCase(unchecked((int)0xFFFF0000), unchecked((int)0xFFFF0000), unchecked((int)0xFFFF0000))]
  [TestCase(unchecked((int)0xFF800000), unchecked((int)0xFFFF7F7F), unchecked((int)0x80FF0000))]
  public void Given_a_pixel_drawn_over_black_and_over_white_Then_the_matte_gives_its_straight_colour_and_coverage(int onBlack, int onWhite, int expected)
    => Assert.That(SystemIcons.Matte(onBlack, onWhite).ToString("X8"), Is.EqualTo(expected.ToString("X8")));

  [TestCase(SystemIcon.Error)]
  [TestCase(SystemIcon.Warning)]
  [TestCase(SystemIcon.Information)]
  [TestCase(SystemIcon.Question)]
  [TestCase(SystemIcon.Application)]
  public void Given_the_real_backend_When_an_icon_is_loaded_Then_it_has_visible_pixels(SystemIcon icon) {
    IPlatformBackend backend;
    if (OperatingSystem.IsWindows())
      backend = new Win32Backend();
    else if (OperatingSystem.IsMacOS())
      backend = new CocoaBackend();
    else if (OperatingSystem.IsLinux() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      backend = new GtkBackend();
    else {
      Assert.Ignore("Needs Win32, Cocoa or a GTK display.");
      return;
    }

    var image = backend.GetSystemIcon(icon, SystemIcons.Size);

    Assert.That(image, Is.Not.Null, "the platform has the icon");
    var pixels = new int[image!.Width * image.Height];
    Assert.Multiple(() => {
      Assert.That((image.Width, image.Height), Is.EqualTo((SystemIcons.Size, SystemIcons.Size)));
      Assert.That(image.TryCopyPixels(pixels), Is.True);
      Assert.That(pixels.Count(static p => (p >>> 24) > 0x80), Is.GreaterThan(SystemIcons.Size * SystemIcons.Size / 8), "mostly opaque somewhere");
      Assert.That(pixels.Count(static p => (p >>> 24) == 0), Is.GreaterThan(0), "a transparent edge");
    });
  }
}
