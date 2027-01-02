using System.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#226: the lossless <c>.resx</c> model.</summary>
[TestFixture]
internal sealed class ResxDocumentTests {
  private static string CorpusFolder => Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources", "Corpus");

  private static IEnumerable<TestCaseData> Corpus() {
    foreach (var path in Directory.EnumerateFiles(Path.Combine(TestContext.CurrentContext.TestDirectory, "Resources", "Corpus"), "*.resx").Order(StringComparer.Ordinal))
      yield return new TestCaseData(Path.GetFileName(path)).SetArgDisplayNames(Path.GetFileNameWithoutExtension(path));
  }

  private static byte[] CorpusBytes(string name) => File.ReadAllBytes(Path.Combine(CorpusFolder, name));

  private static byte[] ToCrLf(byte[] bytes) {
    var text = Encoding.UTF8.GetString(bytes).ReplaceLineEndings("\n").Replace("\n", "\r\n");
    return Encoding.UTF8.GetBytes(text);
  }

  private const string Small = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root>\n  <resheader name=\"resmimetype\">\n    <value>text/microsoft-resx</value>\n  </resheader>\n  <assembly alias=\"System.Drawing\" name=\"System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a\" />\n  <data name=\"Greeting\" xml:space=\"preserve\">\n    <value>Hello</value>\n    <comment>Shown on start</comment>\n  </data>\n  <data name=\"Save\" xml:space=\"preserve\">\n    <value>Save</value>\n  </data>\n  <data name=\"button1.Size\" type=\"System.Drawing.Size, System.Drawing\">\n    <value>75, 23</value>\n  </data>\n</root>";

  [Test]
  public void Given_TheCorpus_Then_ItHasAtLeastTwentyRealWorldFiles()
    => Assert.That(Corpus().Count(), Is.GreaterThanOrEqualTo(20));

  [TestCaseSource(nameof(Corpus))]
  public void Given_RealWorldFile_When_ReadAndWrittenWithoutEdits_Then_TheBytesAreIdentical(string name) {
    var bytes = CorpusBytes(name);
    var document = ResxDocument.Parse(bytes);

    Assert.Multiple(() => {
      Assert.That(document.ToBytes(), Is.EqualTo(bytes));
      Assert.That(new UTF8Encoding(false).GetBytes(document.ToText()), Is.EqualTo(bytes), "the text, re-encoded");
      Assert.That(ResxDocument.Parse(document.ToText()).ToBytes(), Is.EqualTo(bytes), "read from text");
    });
  }

  [TestCaseSource(nameof(Corpus))]
  public void Given_RealWorldFileWithCrLf_When_ReadAndWrittenWithoutEdits_Then_TheBytesAreIdentical(string name) {
    var bytes = ToCrLf(CorpusBytes(name));

    Assert.That(ResxDocument.Parse(bytes).ToText(), Is.EqualTo(Encoding.UTF8.GetString(bytes)));
  }

  [TestCaseSource(nameof(Corpus))]
  public void Given_RealWorldFile_When_AStringValueChanges_Then_OnlyThatRowDiffers(string name) {
    var bytes = CorpusBytes(name);
    var document = ResxDocument.Parse(bytes);
    var before = document.ToText();
    var target = document.Entries.FirstOrDefault(e => e.Kind == ResxValueKind.String && !e.Name.StartsWith('>'));
    if (target is null)
      Assert.Ignore("The file has no string row.");

    document.SetValue(target.Name, "Changed & <escaped>");
    var after = document.ToText();

    var row = RowText(before, target.Name);
    var start = before.IndexOf(row, StringComparison.Ordinal);
    var end = start + row.Length;
    var prefix = CommonPrefix(before, after);
    var suffix = CommonSuffix(before, after);
    Assert.Multiple(() => {
      Assert.That(prefix, Is.GreaterThanOrEqualTo(start), "nothing before the row changed");
      Assert.That(before.Length - suffix, Is.LessThanOrEqualTo(end), "nothing after the row changed");
      Assert.That(ResxDocument.Parse(after).Find(target.Name)!.Value, Is.EqualTo("Changed & <escaped>"));
      Assert.That(ResxDocument.Parse(after).Entries.Count, Is.EqualTo(document.Entries.Count));
    });
  }

  [Test]
  public void Given_BinarySerializedEntry_Then_ItIsKeptAndReportedAsNotEditable() {
    var bytes = CorpusBytes("TrimTestBinaryDeserialization.Form1.resx");
    var document = ResxDocument.Parse(bytes);
    var serialized = document.Entries.First(e => e.Kind == ResxValueKind.Serialized);
    var row = RowText(Encoding.UTF8.GetString(bytes), serialized.Name);

    Assert.Multiple(() => {
      Assert.That(serialized.IsEditable, Is.False);
      Assert.That(serialized.ReadOnlyReason, Does.Contain("never deserialized"));
      Assert.That(() => document.SetValue(serialized.Name, "x"), Throws.InvalidOperationException);
    });

    document.SetValue("Added", "x");
    Assert.That(document.ToText(), Does.Contain(row), "the serialized row is written back unchanged");
  }

  [Test]
  public void Given_WinFormsFile_Then_EveryValueKindIsRecognized() {
    var kinds = ResxDocument.Parse(CorpusBytes("WinformsControlsTest.ListViewTest.resx")).Entries
      .Concat(ResxDocument.Parse(CorpusBytes("Design.TreeNodeCollectionEditor.resx")).Entries)
      .Select(e => e.Kind).ToHashSet();
    var reference = ResxDocument.Parse(CorpusBytes("Properties.Resources.resx")).Find("TestResult")!;
    var link = reference.FileReference!;

    Assert.Multiple(() => {
      Assert.That(kinds, Is.SupersetOf(new[] { ResxValueKind.String, ResxValueKind.ByteArray, ResxValueKind.Serialized, ResxValueKind.Typed, ResxValueKind.Primitive }));
      Assert.That(reference.Kind, Is.EqualTo(ResxValueKind.FileReference));
      Assert.That(link.Path, Is.EqualTo(@"..\Resources\TestResult.png"));
      Assert.That(link.TypeName, Does.StartWith("System.Drawing.Bitmap, System.Drawing"));
      Assert.That(link.Encoding, Is.Null);
    });
  }

  [Test]
  public void Given_TypedAndPrimitiveRows_Then_TheirKindsAndTypesAreRead() {
    var document = ResxDocument.Parse(CorpusBytes("Resources.BorderSidesEditor.resx"));
    var size = document.Entries.First(e => e.TypeFullName == "System.Drawing.Size");
    var number = document.Entries.First(e => e.TypeFullName == "System.Int32");

    Assert.Multiple(() => {
      Assert.That(size.Kind, Is.EqualTo(ResxValueKind.Typed));
      Assert.That(size.TypeAssembly, Is.EqualTo("System.Drawing"));
      Assert.That(size.IsEditable, Is.True);
      Assert.That(number.Kind, Is.EqualTo(ResxValueKind.Primitive));
      Assert.That(document.ResolveTypeName(size.TypeName!), Does.StartWith("System.Drawing.Size, System.Drawing, Version=4.0.0.0"));
      Assert.That(document.Aliases.Keys, Does.Contain("System.Drawing"));
    });
  }

  [Test]
  public void Given_BitmapRow_Then_ItsBytesAreTheImageFile() {
    var document = ResxDocument.Parse(CorpusBytes("Design.TreeNodeCollectionEditor.resx"));
    var bitmap = document.Find("btnDelete.Image")!;
    var bytes = bitmap.GetBytes()!;

    Assert.Multiple(() => {
      Assert.That(bitmap.Kind, Is.EqualTo(ResxValueKind.ByteArray));
      Assert.That(bitmap.TypeFullName, Is.EqualTo("System.Drawing.Bitmap"));
      Assert.That(bytes[..2].SequenceEqual("BM"u8.ToArray()) || bytes[..4].SequenceEqual(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }), Is.True, "a BMP or PNG file");
    });
  }

  [Test]
  public void Given_MetadataAndHeaders_Then_TheyAreReadApartFromTheData() {
    var document = ResxDocument.Parse(CorpusBytes("WinformsControlsTest.Buttons.resx"));

    Assert.Multiple(() => {
      Assert.That(document.Entries, Is.Empty);
      Assert.That(document.Metadata.Single().Name, Is.EqualTo("toolTip1.TrayLocation"));
      Assert.That(document.Metadata.Single().IsMetadata, Is.True);
      Assert.That(document.Headers["resmimetype"], Is.EqualTo("text/microsoft-resx"));
      Assert.That(document.Headers["version"], Is.EqualTo("2.0"));
    });
  }

  [Test]
  public void Given_NewString_When_Added_Then_ItFollowsTheLastRowInTheFilesLayout() {
    var document = ResxDocument.Parse(Small);
    document.Set(ResxEntry.String("Open", "Open…", "Menu"));

    Assert.That(document.ToText(), Is.EqualTo(Small.Replace("  </data>\n</root>",
      "  </data>\n  <data name=\"Open\" xml:space=\"preserve\">\n    <value>Open…</value>\n    <comment>Menu</comment>\n  </data>\n</root>")));
    Assert.That(ResxDocument.Parse(document.ToText()).Find("Open"), Is.EqualTo(ResxEntry.String("Open", "Open…", "Menu")));
  }

  [Test]
  public void Given_CrLfFile_When_RowAdded_Then_TheNewRowUsesCrLf() {
    var text = Small.Replace("\n", "\r\n");
    var document = ResxDocument.Parse(text);
    document.SetValue("Open", "Open");

    Assert.That(document.ToText().Replace("\r\n", ""), Does.Not.Contain("\n"));
  }

  [Test]
  public void Given_Row_When_Removed_Then_ItsLinesAreGoneAndNothingElseChanged() {
    var document = ResxDocument.Parse(Small);
    Assert.That(document.Remove("Save"), Is.True);

    var diff = LineDiff.Of(Small, document.ToText());
    Assert.Multiple(() => {
      Assert.That(diff.Removed, Is.EqualTo(new[] { "  <data name=\"Save\" xml:space=\"preserve\">", "    <value>Save</value>", "  </data>" }));
      Assert.That(diff.Added, Is.Empty);
      Assert.That(document.Remove("Save"), Is.False);
    });
  }

  [Test]
  public void Given_Row_When_Renamed_Then_ItStaysInPlaceAndAClashIsRefused() {
    var document = ResxDocument.Parse(Small);
    document.Rename("Greeting", "WelcomeText");

    Assert.Multiple(() => {
      Assert.That(document.Entries.Select(e => e.Name), Is.EqualTo(new[] { "WelcomeText", "Save", "button1.Size" }));
      Assert.That(document.Find("WelcomeText")!.Comment, Is.EqualTo("Shown on start"));
      Assert.That(() => document.Rename("Save", "WelcomeText"), Throws.InvalidOperationException);
      Assert.That(() => document.Rename("Nope", "X"), Throws.TypeOf<KeyNotFoundException>());
    });
  }

  [Test]
  public void Given_ValueWithLineBreaksAndMarkup_When_Written_Then_ItReadsBackExactly() {
    foreach (var newLine in new[] { "\n", "\r\n" }) {
      var value = $"Line 1{newLine}  <b>&amp;</b>\tend ";
      var document = ResxDocument.Parse(Small.ReplaceLineEndings(newLine));
      document.SetValue("Greeting", value);
      document.SetComment("Greeting", "\"quoted\" & <tagged>");

      var reread = ResxDocument.Parse(document.ToText()).Find("Greeting")!;
      Assert.That(reread.Value, Is.EqualTo(value));
      Assert.That(reread.Comment, Is.EqualTo("\"quoted\" & <tagged>"));
    }
  }

  [Test]
  public void Given_BytesEntry_When_Added_Then_TheyAreWrappedAndReadBack() {
    var data = Enumerable.Range(0, 300).Select(i => (byte)i).ToArray();
    var document = ResxDocument.Parse(Small);
    document.Set(ResxEntry.Bytes("Logo", data, "System.Drawing.Bitmap, System.Drawing"));

    var reread = ResxDocument.Parse(document.ToText()).Find("Logo")!;
    Assert.Multiple(() => {
      Assert.That(reread.Kind, Is.EqualTo(ResxValueKind.ByteArray));
      Assert.That(reread.GetBytes(), Is.EqualTo(data));
      Assert.That(reread.MimeType, Is.EqualTo(ResxEntry.ByteArrayMimeType));
      Assert.That(document.ToText().Split('\n').Where(l => l.Trim().Length > 0 && l.Trim().All(c => char.IsAsciiLetterOrDigit(c) || c is '+' or '/' or '=')).Max(l => l.Trim().Length), Is.EqualTo(80), "base64 is wrapped");
    });
  }

  [Test]
  public void Given_FileLink_When_Written_Then_ItRoundTrips() {
    var link = new ResxFileRef(@"Resources\a;b.txt", "System.String, mscorlib", "utf-8");
    var document = ResxDocument.Parse(Small);
    document.Set(ResxEntry.File("Readme", link));

    Assert.Multiple(() => {
      Assert.That(link.ToString(), Is.EqualTo("\"Resources\\a;b.txt\";System.String, mscorlib;utf-8"));
      Assert.That(ResxDocument.Parse(document.ToText()).Find("Readme")!.FileReference, Is.EqualTo(link));
      Assert.That(ResxFileRef.Parse("img.png;System.Drawing.Bitmap, System.Drawing"), Is.EqualTo(new ResxFileRef("img.png", "System.Drawing.Bitmap, System.Drawing")));
    });
  }

  [Test]
  public void Given_LegacyRowWithDirectText_Then_ItsValueIsRead() {
    var document = ResxDocument.Parse("<root><data name=\"Color1\" type=\"System.Drawing.Color, System.Drawing\">Blue</data></root>");

    Assert.That(document.Find("Color1")!.Value, Is.EqualTo("Blue"));
  }

  [Test]
  public void Given_DuplicateKeys_Then_TheyAreReportedAndKept() {
    const string text = "<root>\n  <data name=\"A\"><value>1</value></data>\n  <data name=\"A\"><value>2</value></data>\n</root>";
    var document = ResxDocument.Parse(text);
    document.SetValue("A", "3");

    Assert.Multiple(() => {
      Assert.That(document.DuplicateKeys, Is.EqualTo(new[] { "A" }));
      Assert.That(document.Entries.Single().Value, Is.EqualTo("3"));
      Assert.That(document.ToText(), Does.Contain("<data name=\"A\"><value>2</value></data>"));
    });
  }

  [Test]
  public void Given_NotAResourceFile_Then_ReadingFails() {
    Assert.Multiple(() => {
      Assert.That(() => ResxDocument.Parse("<other/>"), Throws.TypeOf<FormatException>());
      Assert.That(() => ResxDocument.Parse("<root><data name=\"a\">"), Throws.TypeOf<FormatException>());
      Assert.That(() => ResxDocument.Parse(""), Throws.TypeOf<FormatException>());
    });
  }

  [Test]
  public void Given_EmptyTemplate_When_RowsAdded_Then_TheFileIsAValidResourceFile() {
    var document = ResxDocument.CreateEmpty();
    document.SetValue("Greeting", "Hallo");
    var bytes = document.ToBytes();
    var reread = ResxDocument.Parse(bytes);

    Assert.Multiple(() => {
      Assert.That(bytes.Take(3), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));
      Assert.That(reread.Headers["resmimetype"], Is.EqualTo("text/microsoft-resx"));
      Assert.That(reread.Headers["writer"], Does.StartWith("System.Resources.ResXResourceWriter"));
      Assert.That(reread.Find("Greeting")!.Value, Is.EqualTo("Hallo"));
      Assert.That(document.NewLine, Is.EqualTo("\r\n"));
      Assert.That(Encoding.UTF8.GetString(bytes), Does.Contain("  </resheader>\r\n  <data name=\"Greeting\" xml:space=\"preserve\">\r\n    <value>Hallo</value>\r\n  </data>\r\n</root>"));
    });
  }

  [Test]
  public void Given_Utf16File_Then_ItRoundTripsInItsEncoding() {
    var bytes = new UnicodeEncoding(false, true).GetPreamble().Concat(Encoding.Unicode.GetBytes(Small)).ToArray();
    var document = ResxDocument.Parse(bytes);
    Assert.That(document.ToBytes(), Is.EqualTo(bytes));

    document.SetValue("Save", "Speichern");
    Assert.That(Encoding.Unicode.GetString(document.ToBytes()), Does.Contain("<value>Speichern</value>").And.StartWith("\uFEFF"));
  }

  [Test]
  public void Given_Metadata_When_Set_Then_ItIsAMetadataRow() {
    var document = ResxDocument.Parse(Small);
    document.SetMetadata(new ResxEntry("$this.Localizable", "True", TypeName: "System.Boolean, mscorlib", PreserveSpace: false));

    Assert.Multiple(() => {
      Assert.That(document.ToText(), Does.Contain("<metadata name=\"$this.Localizable\" type=\"System.Boolean, mscorlib\">"));
      Assert.That(ResxDocument.Parse(document.ToText()).FindMetadata("$this.Localizable")!.Value, Is.EqualTo("True"));
      Assert.That(document.Find("$this.Localizable"), Is.Null);
    });
  }

  private static string RowText(string text, string name) {
    // Past the headers, so a row in the template's comment is not taken for the real one.
    var start = text.IndexOf($"<data name=\"{name}\"", text.LastIndexOf("</resheader>", StringComparison.Ordinal), StringComparison.Ordinal);
    var end = text.IndexOf("</data>", start, StringComparison.Ordinal) + "</data>".Length;
    return text[start..end];
  }

  private static int CommonPrefix(string a, string b) {
    var i = 0;
    while (i < a.Length && i < b.Length && a[i] == b[i])
      ++i;

    return i;
  }

  private static int CommonSuffix(string a, string b) {
    var i = 0;
    while (i < a.Length && i < b.Length && a[^(i + 1)] == b[^(i + 1)])
      ++i;

    return i;
  }
}
