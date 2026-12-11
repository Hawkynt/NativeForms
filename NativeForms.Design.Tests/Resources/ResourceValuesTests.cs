using System.Buffers.Binary;
using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#229: typed resource values: images, icons, files and typed text.</summary>
[TestFixture]
internal sealed class ResourceValuesTests {
  private string _root = null!;

  [SetUp]
  public void SetUp() {
    _root = Path.Combine(Path.GetTempPath(), "nf-resval-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(_root);
  }

  [TearDown]
  public void TearDown() {
    try {
      Directory.Delete(_root, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }

  /// <summary>A PNG header (signature and IHDR) of the given size; enough for the header reader.</summary>
  internal static byte[] PngHeader(int width, int height, byte bitDepth = 8, byte colorType = 6) {
    var data = new byte[33];
    new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(data, 0);
    BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(8), 13);
    "IHDR"u8.CopyTo(data.AsSpan(12));
    BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(16), width);
    BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(20), height);
    data[24] = bitDepth;
    data[25] = colorType;
    return data;
  }

  /// <summary>An ICO with a 16×16 32-bit bitmap entry and a 256×256 PNG entry.</summary>
  internal static byte[] Icon() {
    var bitmap = new byte[40 + 16 * 16 * 4 + 16 * 4];
    BinaryPrimitives.WriteInt32LittleEndian(bitmap, 40);
    var png = PngHeader(256, 256);
    var data = new byte[6 + 2 * 16 + bitmap.Length + png.Length];
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(2), 1);
    BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4), 2);
    void Entry(int index, byte size, ushort bits, int length, int offset) {
      var e = data.AsSpan(6 + index * 16);
      e[0] = size;
      e[1] = size;
      BinaryPrimitives.WriteUInt16LittleEndian(e[4..], 1);
      BinaryPrimitives.WriteUInt16LittleEndian(e[6..], bits);
      BinaryPrimitives.WriteInt32LittleEndian(e[8..], length);
      BinaryPrimitives.WriteInt32LittleEndian(e[12..], offset);
    }

    Entry(0, 16, 32, bitmap.Length, 38);
    Entry(1, 0, 0, png.Length, 38 + bitmap.Length);
    bitmap.CopyTo(data, 38);
    png.CopyTo(data, 38 + bitmap.Length);
    return data;
  }

  [Test]
  public void Given_ImageHeaders_Then_FormatAndSizeAreRead() {
    var gif = "GIF89a"u8.ToArray().Concat(new byte[] { 40, 0, 30, 0, 0, 0, 0 }).ToArray();
    var bmp = new byte[54];
    bmp[0] = (byte)'B';
    bmp[1] = (byte)'M';
    BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(14), 40);
    BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(18), 64);
    BinaryPrimitives.WriteInt32LittleEndian(bmp.AsSpan(22), -48);
    byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x00, 0x78, 0x00, 0xA0, 0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    Assert.Multiple(() => {
      Assert.That(ResourceValues.ImageInfo(PngHeader(120, 80)), Is.EqualTo(new ResourceImageInfo("PNG", 120, 80)));
      Assert.That(ResourceValues.ImageInfo(gif), Is.EqualTo(new ResourceImageInfo("GIF", 40, 30)));
      Assert.That(ResourceValues.ImageInfo(bmp), Is.EqualTo(new ResourceImageInfo("BMP", 64, 48)), "a top-down bitmap has a negative height");
      Assert.That(ResourceValues.ImageInfo(jpeg), Is.EqualTo(new ResourceImageInfo("JPEG", 160, 120)));
      Assert.That(ResourceValues.ImageInfo(Icon()), Is.EqualTo(new ResourceImageInfo("ICO", 256, 256)));
      Assert.That(ResourceValues.ImageInfo("hello"u8), Is.Null);
    });
  }

  [Test]
  public void Given_AnIcoEntry_Then_AllItsSizesAreListed() {
    var entry = ResxEntry.Bytes("AppIcon", Icon(), ResourceValues.IconTypeName);
    var info = ResourceValues.Describe(entry, _root);

    Assert.Multiple(() => {
      Assert.That(info.Type, Is.EqualTo(ResourceValueType.Icon));
      Assert.That(info.IconImages, Is.EqualTo(new[] { new ResourceIconImage(256, 256, 32, true), new ResourceIconImage(16, 16, 32, false) }));
      Assert.That(info.Summary, Is.EqualTo("Icon, 256 × 256 ICO, 2 sizes"));
      Assert.That(info.IsLinked, Is.False);
    });
  }

  [Test]
  public void Given_APngFile_When_MadeAnEntry_Then_ItIsLinkedRelatively_OrEmbedded() {
    var folder = Directory.CreateDirectory(Path.Combine(_root, "Resources")).FullName;
    var png = Path.Combine(folder, "logo-dark.png");
    File.WriteAllBytes(png, PngHeader(32, 32));

    var linked = ResourceValues.FromFile("logo_dark", png, _root, embed: false);
    var embedded = ResourceValues.FromFile("logo_dark", png, _root, embed: true);

    Assert.Multiple(() => {
      Assert.That(ResourceValues.KeyFor(png), Is.EqualTo("logo_dark"));
      Assert.That(ResourceValues.KeyFor("2x.png"), Is.EqualTo("_2x"));
      Assert.That(linked.Kind, Is.EqualTo(ResxValueKind.FileReference));
      Assert.That(linked.Value, Is.EqualTo(@"Resources\logo-dark.png;System.Drawing.Bitmap, System.Drawing"));
      Assert.That(ResourceValues.Describe(linked, _root), Is.EqualTo(new ResourceValueInfo(ResourceValueType.Image, "System.Drawing.Bitmap", null, png, false, 33, new("PNG", 32, 32), [])).Using<ResourceValueInfo>(SameInfo));
      Assert.That(embedded.Kind, Is.EqualTo(ResxValueKind.ByteArray));
      Assert.That(embedded.TypeName, Is.EqualTo(ResourceValues.BitmapTypeName));
      Assert.That(embedded.GetBytes(), Is.EqualTo(PngHeader(32, 32)));
    });
  }

  [Test]
  public void Given_ATextFile_Then_ItIsLinkedAsAStringOrEmbeddedAsText() {
    var text = Path.Combine(_root, "notes.txt");
    File.WriteAllText(text, "Hello\nWorld", new UTF8Encoding(true));

    var linked = ResourceValues.FromFile("notes", text, _root, embed: false);
    Assert.Multiple(() => {
      Assert.That(linked.Value, Is.EqualTo("notes.txt;System.String, mscorlib;utf-8"));
      Assert.That(ResourceValues.Describe(linked, _root).Type, Is.EqualTo(ResourceValueType.TextFile));
      Assert.That(ResourceValues.FromFile("notes", text, _root, embed: true), Is.EqualTo(ResxEntry.String("notes", "Hello\nWorld")));
      Assert.That(ResourceValues.Describe(ResourceValues.FromFile("blob", this.WriteBytes("data.bin", [1, 2, 3]), _root, embed: true), _root).Type, Is.EqualTo(ResourceValueType.File));
    });
  }

  [Test]
  public void Given_AMissingLinkedFile_Then_ItIsFlagged_AndRelinkFixesIt() {
    var entry = ResxEntry.File("Logo", new(@"Resources\gone.png", ResourceValues.BitmapTypeName));
    var missing = ResourceValues.Describe(entry, _root);
    var moved = this.WriteBytes("logo.png", PngHeader(8, 8));
    var relinked = ResourceValues.Relink(entry, moved, _root);

    Assert.Multiple(() => {
      Assert.That(missing.IsMissing, Is.True);
      Assert.That(missing.Type, Is.EqualTo(ResourceValueType.Image), "the declared type still says what it is");
      Assert.That(missing.Summary, Does.Contain("file missing"));
      Assert.That(relinked.Value, Is.EqualTo("logo.png;System.Drawing.Bitmap, System.Drawing"));
      Assert.That(ResourceValues.Describe(relinked, _root).IsMissing, Is.False);
      Assert.That(() => ResourceValues.Relink(ResxEntry.String("x", "y"), moved, _root), Throws.InvalidOperationException);
    });
  }

  [TestCase(ResourceValueType.Number, "System.Int32", " 42 ", "42")]
  [TestCase(ResourceValueType.Number, "System.Double", "1.50", "1.5")]
  [TestCase(ResourceValueType.Number, "System.Byte", "300", null)]
  [TestCase(ResourceValueType.Boolean, "System.Boolean", "true", "True")]
  [TestCase(ResourceValueType.Boolean, "System.Boolean", "yes", null)]
  [TestCase(ResourceValueType.Color, "System.Drawing.Color", "#FF0000", "Red")]
  [TestCase(ResourceValueType.Color, "System.Drawing.Color", "12, 34, 56", "12, 34, 56")]
  [TestCase(ResourceValueType.Color, "System.Drawing.Color", "#80123456", "128, 18, 52, 86")]
  [TestCase(ResourceValueType.Color, "System.Drawing.Color", "CornflowerBlue", "CornflowerBlue")]
  [TestCase(ResourceValueType.Color, "System.Drawing.Color", "Blurple", null)]
  [TestCase(ResourceValueType.Text, null, " as is ", " as is ")]
  public void Given_TypedText_When_Normalized_Then_ItIsWhatTheReaderExpects(ResourceValueType type, string? typeName, string text, string? expected) {
    var result = ResourceValues.Normalize(type, typeName, text, out var error);

    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(expected));
      Assert.That(error is null, Is.EqualTo(expected is not null));
    });
  }

  [Test]
  public void Given_TypedEntries_Then_TheirTypesAreTold() {
    Assert.Multiple(() => {
      Assert.That(ResourceValues.Describe(new("N", "3", TypeName: "System.Int32, mscorlib"), _root).Type, Is.EqualTo(ResourceValueType.Number));
      Assert.That(ResourceValues.Describe(new("B", "True", TypeName: "System.Boolean, mscorlib"), _root).Type, Is.EqualTo(ResourceValueType.Boolean));
      Assert.That(ResourceValues.Describe(new("C", "Red", TypeName: ResourceValues.ColorTypeName), _root).Type, Is.EqualTo(ResourceValueType.Color));
      Assert.That(ResourceValues.Describe(new("S", "75, 23", TypeName: "System.Drawing.Size, System.Drawing"), _root).Summary, Is.EqualTo("System.Drawing.Size"));
      Assert.That(ResourceValues.Describe(new("O", "AAEAAAD", MimeType: "application/x-microsoft.net.object.binary.base64"), _root).ReadOnlyReason, Does.Contain("never deserialized"));
      Assert.That(ResourceValues.ColorToHex("Red"), Is.EqualTo("#FF0000"));
    });
  }

  [Test]
  public void Given_DroppedFiles_When_Added_Then_OneUndoStepWithUniqueKeys_AndTheResxLinksThem() {
    var neutral = Path.Combine(_root, "Images.resx");
    var document = ResxDocument.CreateEmpty();
    document.Set(ResxEntry.String("logo", "taken"));
    document.Save(neutral);
    var table = ResourceTable.Load(neutral);
    var png = this.WriteBytes("logo.png", PngHeader(16, 16));
    var ico = this.WriteBytes("app.ico", Icon());

    var keys = table.AddFiles([png, ico], embed: false);
    table.Save();
    var saved = File.ReadAllText(neutral);

    Assert.Multiple(() => {
      Assert.That(keys, Is.EqualTo(new[] { "logo_2", "app" }));
      Assert.That(table.UndoDescription, Is.EqualTo("Add 2 files"));
      Assert.That(table.Describe("app")!.IconImages, Has.Count.EqualTo(2));
      Assert.That(saved, Does.Contain("<value>logo.png;System.Drawing.Bitmap, System.Drawing</value>"));
      Assert.That(saved, Does.Contain("<value>app.ico;System.Drawing.Icon, System.Drawing</value>"));
    });

    table.Undo();
    Assert.That(table.Keys, Is.EqualTo(new[] { "logo" }));
  }

  [Test]
  public void Given_AGermanImage_When_Replaced_Then_OnlyTheGermanFileHasIt_AndExportWritesItsBytes() {
    var neutral = Path.Combine(_root, "Images.resx");
    var document = ResxDocument.CreateEmpty();
    document.Set(ResxEntry.Bytes("Flag", PngHeader(20, 10), ResourceValues.BitmapTypeName, "The flag"));
    document.Save(neutral);
    var table = ResourceTable.Load(neutral);
    table.AddCulture("de");
    var german = this.WriteBytes("flag-de.png", PngHeader(30, 15));

    table.ReplaceFromFile("Flag", "de", german, embed: true);
    var exported = Path.Combine(_root, "out.png");
    table.ExportValue("Flag", "de", exported);

    Assert.Multiple(() => {
      Assert.That(table.Describe("Flag", "de")!.Image, Is.EqualTo(new ResourceImageInfo("PNG", 30, 15)));
      Assert.That(table.Describe("Flag")!.Image, Is.EqualTo(new ResourceImageInfo("PNG", 20, 10)));
      Assert.That(table.GetState("Flag", "de"), Is.EqualTo(ResourceCellState.Translated));
      Assert.That(table.GetComment("Flag"), Is.EqualTo("The flag"));
      Assert.That(File.ReadAllBytes(exported), Is.EqualTo(PngHeader(30, 15)));
    });
  }

  private string WriteBytes(string name, byte[] bytes) {
    var path = Path.Combine(_root, name);
    File.WriteAllBytes(path, bytes);
    return path;
  }

  private static bool SameInfo(ResourceValueInfo a, ResourceValueInfo b)
    => a.Type == b.Type && a.TypeName == b.TypeName && a.FilePath == b.FilePath && a.IsMissing == b.IsMissing && a.Length == b.Length && a.Image == b.Image && a.IconImages.SequenceEqual(b.IconImages);
}
