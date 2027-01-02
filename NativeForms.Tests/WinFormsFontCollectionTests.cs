using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using Hawkynt.NativeForms.Backends;
using Hawkynt.NativeForms.Tests.Fakes;
using Hawkynt.NativeForms.WinForms.Drawing;
#if !NETFRAMEWORK // there for every file
using Font = Hawkynt.NativeForms.Drawing.Font;
#endif

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// GDI+'s font collections (#768): the names, their order and the exceptions are those GDI+ 10.0.26100 gives on Windows
/// Server 2025 for the same calls and the same two files.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class WinFormsFontCollectionTests {
  private HeadlessBackend _backend = null!;

  [SetUp]
  public void SetUp() {
    BackendRegistry.Clear();
    BackendRegistry.Register(_backend = new HeadlessBackend { FontFamilies = ["Verdana", "arial black", "Arial"] });
  }

  [TearDown]
  public void TearDown() => BackendRegistry.Clear();

  private static string FontPath(string name) => Path.Combine(TestContext.CurrentContext.TestDirectory, "Fixtures", "Fonts", name);

  private static string Names(FontCollection fonts) => string.Join(",", fonts.Families.Select(f => f.Name));

  private static void InMemory(byte[] file, Action<nint, int> use) {
    var memory = Marshal.AllocHGlobal(Math.Max(1, file.Length));
    try {
      Marshal.Copy(file, 0, memory, file.Length);
      use(memory, file.Length);
    } finally {
      Marshal.FreeHGlobal(memory);
    }
  }

  /// <summary>A font of nothing but names: platform, language and text of each, all of them families.</summary>
  private static byte[] NameTable(params (int Platform, int Language, string Name)[] names) {
    var texts = names.Select(n => Encoding.BigEndianUnicode.GetBytes(n.Name)).ToArray();
    var table = new byte[6 + names.Length * 12 + texts.Sum(t => t.Length)];
    BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(2), (ushort)names.Length);
    BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(4), (ushort)(6 + names.Length * 12));
    for (int i = 0, at = 0; i < names.Length; at += texts[i++].Length) {
      ushort[] record = [(ushort)names[i].Platform, 1, (ushort)names[i].Language, 1, (ushort)texts[i].Length, (ushort)at];
      for (var j = 0; j < record.Length; ++j)
        BinaryPrimitives.WriteUInt16BigEndian(table.AsSpan(6 + i * 12 + j * 2), record[j]);
      texts[i].CopyTo(table, 6 + names.Length * 12 + at);
    }

    return table;
  }

  private static byte[] Collection(params string[] names) {
    var file = new List<byte>("ttcf"u8.ToArray());
    void Add(uint value) {
      var bytes = new byte[4];
      BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
      file.AddRange(bytes);
    }

    Add(0x00010000);
    Add((uint)names.Length);
    var tables = names.Select(n => NameTable((3, 0x409, n))).ToArray();
    var start = 12 + names.Length * 4;
    for (var i = 0; i < names.Length; ++i)
      Add((uint)(start + i * 28));
    var at = start + names.Length * 28;
    foreach (var table in tables) {
      Add(0x00010000);
      Add(1u << 16);
      Add(0);
      file.AddRange("name"u8.ToArray());
      Add(0);
      Add((uint)at);
      Add((uint)table.Length);
      at += table.Length;
    }

    foreach (var table in tables)
      file.AddRange(table);
    return [.. file];
  }

  [Test]
  public void Given_APlatformWithFonts_When_TheyAreListed_Then_TheyComeByName() {
    using var installed = new InstalledFontCollection();
    using var bitmap = Bitmaps.Create(1, 1);
    using var graphics = Graphics.FromImage(bitmap);
    Assert.Multiple(() => {
      Assert.That(Names(installed), Is.EqualTo("Arial,arial black,Verdana"));
      Assert.That(FontFamily.Families, Is.EqualTo(installed.Families));
      Assert.That(FontFamily.GetFamilies(graphics), Has.Length.EqualTo(3));
      Assert.That(() => FontFamily.GetFamilies(null!), Throws.ArgumentNullException);
      Assert.That(installed.Families, Is.Not.SameAs(installed.Families));
    });
  }

  [Test]
  public void Given_NoBackend_When_FontsAreListed_Then_ThereAreNone() {
    BackendRegistry.Clear();
    Assert.That(FontFamily.Families, Is.Empty);
  }

  [TestCase("shapes.ttf")]
  [TestCase("shapes.otf")]
  public void Given_AFontFile_When_Added_Then_ItsFamilyIsThereAndThePlatformHasIt(string file) {
    using var fonts = new PrivateFontCollection();
    Assert.That(fonts.Families, Is.Empty);
    fonts.AddFontFile(FontPath(file));
    fonts.AddFontFile(FontPath(file));
    Assert.Multiple(() => {
      Assert.That(Names(fonts), Is.EqualTo("NativeForms Shapes"));
      Assert.That(_backend.AddedFonts, Has.Count.EqualTo(1), "a platform keeps each copy it is given");
      Assert.That(_backend.AddedFonts[0].Path, Is.EqualTo(FontPath(file)));
      Assert.That(_backend.AddedFonts[0].File, Is.EqualTo(File.ReadAllBytes(FontPath(file))));
      Assert.That(new Font(fonts.Families[0], 12f).Family, Is.EqualTo("NativeForms Shapes"));
    });
  }

  [Test]
  public void Given_AFontInMemory_When_Added_Then_ItIsThereWithoutAPath() {
    using var fonts = new PrivateFontCollection();
    InMemory(File.ReadAllBytes(FontPath("shapes.ttf")), fonts.AddMemoryFont);
    Assert.Multiple(() => {
      Assert.That(Names(fonts), Is.EqualTo("NativeForms Shapes"));
      Assert.That(_backend.AddedFonts, Has.Count.EqualTo(1));
      Assert.That(_backend.AddedFonts[0].Path, Is.Null);
    });
  }

  [Test]
  public void Given_ACollectionOfFaces_When_Added_Then_EveryFamilyIsThereByName() {
    using var fonts = new PrivateFontCollection();
    InMemory(Collection("MS PGothic", "MS Gothic", "MS UI Gothic"), fonts.AddMemoryFont);
    Assert.That(Names(fonts), Is.EqualTo("MS Gothic,MS PGothic,MS UI Gothic"));
  }

  [Test]
  public void Given_NoFont_When_Added_Then_ItAnswersAsGdiPlusDoes() {
    using var fonts = new PrivateFontCollection();
    var text = Path.Combine(TestContext.CurrentContext.WorkDirectory, "no-font.ttf");
    File.WriteAllText(text, "no font at all");
    try {
      Assert.Multiple(() => {
        Assert.That(() => fonts.AddFontFile(text), Throws.Nothing);
        Assert.That(() => InMemory("no font at all"u8.ToArray(), fonts.AddMemoryFont), Throws.Nothing);
        Assert.That(fonts.Families, Is.Empty);
        Assert.That(_backend.AddedFonts, Is.Empty);
        Assert.That(() => fonts.AddFontFile(text + "x"), Throws.InstanceOf<FileNotFoundException>());
        Assert.That(() => fonts.AddFontFile(""), Throws.InstanceOf<FileNotFoundException>());
        Assert.That(() => fonts.AddFontFile(null!), Throws.ArgumentNullException);
        Assert.That(() => fonts.AddMemoryFont(0, 10), Throws.ArgumentException);
        Assert.That(() => fonts.AddMemoryFont(1, 0), Throws.ArgumentException);
      });
    } finally {
      File.Delete(text);
    }
  }

  [Test]
  public void Given_AFontCutShort_When_Added_Then_NothingBreaks() {
    using var fonts = new PrivateFontCollection();
    foreach (var file in new[] { File.ReadAllBytes(FontPath("shapes.ttf")), Collection("One", "Two") })
      for (var length = 1; length < file.Length; length += 7)
        InMemory(file[..length], fonts.AddMemoryFont);
    Assert.That(fonts.Families, Has.Length.LessThanOrEqualTo(3));
  }

  [Test]
  public void Given_ACollection_When_AFamilyIsMadeOfIt_Then_OnlyItsOwnAreFound() {
    using var fonts = new PrivateFontCollection();
    fonts.AddFontFile(FontPath("shapes.ttf"));
    Assert.Multiple(() => {
      Assert.That(new FontFamily("NATIVEFORMS SHAPES", fonts).Name, Is.EqualTo("NativeForms Shapes"));
      Assert.That(() => new FontFamily("Tahoma", fonts), Throws.ArgumentException.With.Message.StartsWith("Font 'Tahoma' cannot be found."));
      Assert.That(() => new FontFamily(null!, fonts), Throws.ArgumentNullException);
      Assert.That(() => new FontFamily("", fonts), Throws.ArgumentException);
      Assert.That(new FontFamily("Tahoma", null).Name, Is.EqualTo("Tahoma"));
    });
  }

  [Test]
  public void Given_ADisposedCollection_When_Used_Then_ItRefuses() {
    var fonts = new PrivateFontCollection();
    fonts.Dispose();
    Assert.Multiple(() => {
      Assert.That(() => fonts.Families, Throws.ArgumentException);
      Assert.That(() => fonts.AddFontFile(FontPath("shapes.ttf")), Throws.ArgumentException);
      Assert.That(fonts.Dispose, Throws.Nothing);
    });
  }

  [TestCase(0, "Gulim")]
  [TestCase(1033, "Gulim")]
  [TestCase(1042, "굴림")]
  [TestCase(1041, "Gulim")]
  [TestCase(-1, "Gulim")]
  public void Given_AFontWithNamesInTwoLanguages_When_AskedInOne_Then_ItIsThatOrEnglish(int language, string expected) {
    var table = NameTable((1, 0, "Mac"), (3, 1042, "굴림"), (3, 1033, "Gulim"));
    _backend.FontTables = (_, tag) => tag == "name" ? table : null;
    Assert.Multiple(() => {
      Assert.That(new FontFamily("Gulim").GetName(language), Is.EqualTo(expected));
      Assert.That(new FontFamily("Arial").GetName(language), Is.EqualTo("Arial"), "drawn with another font");
    });
  }
}
