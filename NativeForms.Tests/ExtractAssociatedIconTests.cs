using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// <see cref="IImage.ExtractAssociatedIcon"/>, as <c>System.Drawing.Icon.ExtractAssociatedIcon</c> behaves: the full path
/// of an existing file goes to the backend; null, an empty path and a missing file throw. On Win32 (Windows), Cocoa (macOS) and GTK (a
/// display) the real file-type icon is loaded and checked for pixels.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class ExtractAssociatedIconTests {
  private string _folder = null!;
  private string _file = null!;

  [SetUp]
  public void CreateFile() {
    _folder = Directory.CreateTempSubdirectory("nf-icon-").FullName;
    _file = Path.Combine(_folder, "notes.txt");
    File.WriteAllText(_file, "hello");
  }

  [TearDown]
  public void RemoveFile() => Directory.Delete(_folder, recursive: true);

  [Test]
  public void Given_a_relative_path_of_an_existing_file_When_its_icon_is_extracted_Then_the_backend_gets_the_full_path_at_the_system_size() {
    var backend = new HeadlessBackend();
    IImage? icon = null;
    string? expected = null;
    var current = Environment.CurrentDirectory;
    backend.RunAction = () => {
      Environment.CurrentDirectory = _folder;
      try {
        // The working directory as the system reports it back: macOS resolves /var to /private/var.
        expected = Path.Combine(Environment.CurrentDirectory, "notes.txt");
        icon = IImage.ExtractAssociatedIcon("notes.txt");
      } finally {
        Environment.CurrentDirectory = current;
      }
      Application.ExitThread();
    };

    Application.Run(backend);

    Assert.Multiple(() => {
      Assert.That(icon, Is.Not.Null);
      Assert.That(backend.FileIconRequests, Is.EqualTo(new[] { (expected!, SystemIcons.Size) }));
    });
  }

  [Test]
  public void Given_no_path_an_empty_path_or_a_missing_file_Then_it_throws_as_Windows_Forms_does() {
    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => IImage.ExtractAssociatedIcon(null!));
      Assert.Throws<ArgumentException>(() => IImage.ExtractAssociatedIcon(""));
      var missing = Assert.Throws<FileNotFoundException>(() => IImage.ExtractAssociatedIcon(Path.Combine(_folder, "missing.txt")));
      Assert.That(missing!.FileName, Is.EqualTo(Path.Combine(_folder, "missing.txt")));
    });
  }

  [Test]
  public void Given_the_real_backend_When_a_text_file_icon_is_extracted_Then_it_has_visible_pixels() {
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

    var image = backend.GetFileIcon(_file, SystemIcons.Size);

    Assert.That(image, Is.Not.Null);
    var pixels = new int[image!.Width * image.Height];
    Assert.Multiple(() => {
      Assert.That((image.Width, image.Height), Is.EqualTo((SystemIcons.Size, SystemIcons.Size)));
      Assert.That(image.TryCopyPixels(pixels), Is.True);
      Assert.That(pixels.Count(static p => (p >>> 24) > 0x80), Is.GreaterThan(SystemIcons.Size * SystemIcons.Size / 8));
    });
  }
}
