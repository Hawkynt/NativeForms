using System.Text;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#114: a save keeps the byte-order mark and the line endings, and never leaves a half-written file.</summary>
[TestFixture]
internal sealed class TextFileTests {
  private static IEnumerable<TestCaseData> Encodings() {
    yield return new TestCaseData(new UTF8Encoding(false), TextFileEncoding.Utf8).SetName("UTF-8");
    yield return new TestCaseData(new UTF8Encoding(true), TextFileEncoding.Utf8Bom).SetName("UTF-8 with BOM");
    yield return new TestCaseData(new UnicodeEncoding(false, true), TextFileEncoding.Utf16LittleEndian).SetName("UTF-16 LE");
    yield return new TestCaseData(new UnicodeEncoding(true, true), TextFileEncoding.Utf16BigEndian).SetName("UTF-16 BE");
  }

  [TestCaseSource(nameof(Encodings))]
  public void Given_AFileInAnEncoding_When_ReadAndWrittenBack_Then_TheBytesAreIdentical(Encoding encoding, TextFileEncoding expected) {
    using var scratch = new ScratchFolder();
    var path = scratch.File("A.cs");
    const string Text = "class A\r\n{\n    // ä€😀\r\n}\r\n";
    DesignerSamples.Write(path, Text, encoding);
    var original = File.ReadAllBytes(path);

    var (text, detected) = TextFile.Read(path);
    TextFile.Write(path, text, detected);

    Assert.Multiple(() => {
      Assert.That(detected, Is.EqualTo(expected));
      Assert.That(text, Is.EqualTo(Text), "the BOM is not part of the text; mixed line endings stay");
      Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
    });
  }

  [Test]
  public void Given_AnEmptyFile_When_Read_Then_ItIsEmptyUtf8() {
    using var scratch = new ScratchFolder();
    File.WriteAllBytes(scratch.File("A.cs"), []);
    Assert.That(TextFile.Read(scratch.File("A.cs")), Is.EqualTo((string.Empty, TextFileEncoding.Utf8)));
  }

  [Test]
  public void Given_OnlyAByteOrderMark_When_Read_Then_ItIsEmptyWithThatEncoding() {
    using var scratch = new ScratchFolder();
    File.WriteAllBytes(scratch.File("A.cs"), [0xEF, 0xBB, 0xBF]);
    Assert.That(TextFile.Read(scratch.File("A.cs")), Is.EqualTo((string.Empty, TextFileEncoding.Utf8Bom)));
  }

  [Test]
  public void Given_BytesThatAreNotUtf8_When_Read_Then_TheyAreRefusedNotMangled() {
    using var scratch = new ScratchFolder();
    File.WriteAllBytes(scratch.File("A.cs"), [(byte)'a', 0xE4, (byte)'b']); // 'ä' in Latin-1
    Assert.That(() => TextFile.Read(scratch.File("A.cs")), Throws.TypeOf<DesignerException>().With.Message.Contains("UTF-8"));
  }

  [Test]
  public void Given_AMissingFile_When_Read_Then_ItIsRefusedWithItsPath() {
    using var scratch = new ScratchFolder();
    Assert.That(() => TextFile.Read(scratch.File("Missing.cs")), Throws.TypeOf<DesignerException>().With.Message.Contains("Missing.cs"));
  }

  [Test]
  public void Given_AnExistingFile_When_Written_Then_ItIsReplacedAndNoTemporaryFileRemains() {
    using var scratch = new ScratchFolder();
    var path = scratch.File("A.cs");
    File.WriteAllText(path, "old, and longer than the new text");
    TextFile.Write(path, "new", TextFileEncoding.Utf8);
    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(path), Is.EqualTo("new"));
      Assert.That(Directory.GetFiles(scratch.Path), Has.Length.EqualTo(1));
    });
  }

  [Test]
  public void Given_ANewFile_When_Written_Then_ItIsCreated() {
    using var scratch = new ScratchFolder();
    TextFile.Write(scratch.File("A.cs"), "new", TextFileEncoding.Utf8Bom);
    Assert.That(File.ReadAllBytes(scratch.File("A.cs")), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF, (byte)'n', (byte)'e', (byte)'w' }));
  }

  [Test]
  public void Given_AFolderThatIsGone_When_Written_Then_ItIsRefusedAndNothingIsLeftBehind() {
    using var scratch = new ScratchFolder();
    var path = scratch.File(Path.Combine("gone", "A.cs"));
    Assert.That(() => TextFile.Write(path, "new", TextFileEncoding.Utf8), Throws.TypeOf<DesignerException>().With.Message.Contains("cannot be written"));
    Assert.That(Directory.GetFileSystemEntries(scratch.Path), Is.Empty);
  }
}
