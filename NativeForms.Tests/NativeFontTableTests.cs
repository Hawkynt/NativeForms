using System.Buffers.Binary;
using System.Drawing;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Backends.Gtk;
using Hawkynt.NativeForms.Backends.MacOS;
using Hawkynt.NativeForms.Backends.Windows;
using Hawkynt.NativeForms.WinForms.Drawing;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// The tables of a font's file (#768) as the platform hands them out: GDI on Windows, HarfBuzz under Pango on Linux with a
/// display, Core Text on macOS. The header carries the magic number of the OpenType specification, and text comes out as
/// a path. The families it lists, and the fonts it is lent.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class NativeFontTableTests {
  private static IPlatformBackend Backend() {
    if (OperatingSystem.IsWindows())
      return new Win32Backend();
    if (OperatingSystem.IsMacOS())
      return new CocoaBackend();
    if (OperatingSystem.IsLinux() && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
      return new GtkBackend();

    Assert.Ignore("No native fonts on this machine.");
    return null!;
  }

  private static string Family => OperatingSystem.IsWindows() ? "Arial" : OperatingSystem.IsMacOS() ? "Helvetica" : "Sans";

  [Test]
  public void Given_a_font_of_the_platform_When_its_tables_are_asked_for_Then_they_are_those_of_its_file() {
    var backend = Backend();
    var font = new Font(Family, 12);

    var head = backend.GetFontTable(font, "head");

    Assert.Multiple(() => {
      Assert.That(head, Has.Length.GreaterThanOrEqualTo(54));
      Assert.That(BinaryPrimitives.ReadUInt32BigEndian(head.AsSpan(12)), Is.EqualTo(0x5F0F3CF5u));
      Assert.That(backend.GetFontTable(font, "maxp"), Is.Not.Null);
      Assert.That(backend.GetFontTable(font, "zzzz"), Is.Null);
      Assert.That(backend.GetFontTable(font, "no"), Is.Null);
    });
  }

  [Test]
  public void Given_a_font_of_the_platform_When_text_is_put_in_a_path_Then_it_is_as_tall_as_its_capitals() {
    var backend = Backend();
    BackendRegistry.Clear();
    BackendRegistry.Register(backend);
    try {
      using var path = new GraphicsPath();
      using var family = new FontFamily(Family);

      path.AddString("H", family, 0, 100, new PointF(0, 0), StringFormat.GenericTypographic);
      var bounds = path.GetBounds();

      Assert.Multiple(() => {
        Assert.That(bounds.Height, Is.InRange(60, 80));
        Assert.That(bounds.Width, Is.InRange(50, 80));
        Assert.That(family.GetCellAscent(0) + family.GetCellDescent(0), Is.InRange(family.GetEmHeight(0), family.GetEmHeight(0) * 2));
      });
    } finally {
      BackendRegistry.Clear();
    }
  }

  [Test]
  public void Given_the_platform_When_its_families_are_listed_Then_they_are_its_outline_fonts() {
    var families = Backend().GetFontFamilies();
    TestContext.Out.WriteLine(string.Join(",", families));

    Assert.Multiple(() => {
      Assert.That(families, Is.Not.Empty.And.Unique.And.None.StartsWith("@").And.None.StartsWith("."));
      Assert.That(families, Is.EqualTo(families.Order(StringComparer.OrdinalIgnoreCase)));
      if (OperatingSystem.IsWindows())
        Assert.That(families, Is.SupersetOf(new[] { "Arial", "Arial Black", "Courier New", "Segoe UI Semibold", "Times New Roman" }).And.None.EqualTo("System"));
      if (OperatingSystem.IsMacOS())
        Assert.That(families, Is.SupersetOf(new[] { "Arial", "Courier New", "Helvetica" }));
    });
  }

  [TestCase("shapes.ttf", true)]
  [TestCase("shapes.otf", false)]
  public void Given_a_font_of_our_own_When_it_is_added_Then_the_platform_draws_with_it_and_lists_it_not(string name, bool fromPath) {
    var backend = Backend();
    var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "Fonts", name);
    var file = File.ReadAllBytes(path);

    Assert.Multiple(() => {
      Assert.That(backend.AddFont(file, fromPath ? path : null), Is.True);
      Assert.That(backend.GetFontFamilies(), Has.None.EqualTo("NativeForms Shapes"));
      // Its em of 1024 units and its own names, not those of a font that stands in.
      Assert.That(backend.GetFontTable(new Font("NativeForms Shapes", 12), "head").AsSpan(18, 2).ToArray(), Is.EqualTo(new byte[] { 1024 >> 8, 0 }));
      Assert.That(backend.GetFontTable(new Font("NativeForms Shapes", 12), "name"), Is.EqualTo(Names(file)).Or.EqualTo(Names(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(path)!, "shapes.ttf")))));
    });
  }

  private static byte[] Names(byte[] file) {
    for (var record = 12; ; record += 16)
      if (file.AsSpan(record, 4).SequenceEqual("name"u8))
        return file.AsSpan(BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(record + 8)), BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(record + 12))).ToArray();
  }
}
