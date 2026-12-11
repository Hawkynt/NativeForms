using System.Text;
using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#233: CSV and XLIFF export and import with a diff preview.</summary>
[TestFixture]
internal sealed class ResourceExchangeTests {
  private string _root = null!;

  [SetUp]
  public void SetUp() {
    _root = Path.Combine(Path.GetTempPath(), "nf-xchg-" + Guid.NewGuid().ToString("N")[..12]);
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

  private ResourceTable Sample() {
    var neutral = ResxDocument.CreateEmpty();
    neutral.Set(ResxEntry.String("Save", "Save", "The save button"));
    neutral.Set(ResxEntry.String("Open", "Open"));
    neutral.Set(ResxEntry.String("Quote", "Say \"hi\", then\nleave"));
    neutral.Set(ResxEntry.Bytes("Logo", [1, 2, 3], "System.Drawing.Bitmap, System.Drawing"));
    neutral.Save(Path.Combine(_root, "Strings.resx"));
    var de = ResxDocument.CreateEmpty();
    de.Set(ResxEntry.String("Save", "Speichern"));
    de.Set(ResxEntry.String("Open", "Open"));
    de.Save(Path.Combine(_root, "Strings.de.resx"));
    return ResourceTable.Load(Path.Combine(_root, "Strings.resx"));
  }

  [Test]
  public void Given_ATable_When_ExportedAsCsv_Then_ItIsRfc4180WithABom() {
    var table = this.Sample();
    var bytes = ResourceExchange.ExportCsvBytes(table);
    var text = Encoding.UTF8.GetString(bytes.AsSpan(3));

    Assert.Multiple(() => {
      Assert.That(bytes.AsSpan(0, 3).ToArray(), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));
      Assert.That(text, Does.StartWith("Key,Comment,Neutral,de\r\n"));
      Assert.That(text, Does.Contain("Save,The save button,Save,Speichern\r\n"));
      Assert.That(text, Does.Contain("Quote,,\"Say \"\"hi\"\", then\nleave\",\r\n"));
      Assert.That(text, Does.Not.Contain("Logo"), "images stay in the files");
    });
  }

  [TestCase("a,b\r\nc,d", 2)]
  [TestCase("a,b\nc,d\n", 2)]
  [TestCase("\"x\ny\",\"z\"\"\"\r\n", 1)]
  [TestCase("", 0)]
  public void Given_CsvText_When_Parsed_Then_RecordsFollowRfc4180(string text, int records)
    => Assert.That(ResourceExchange.ParseCsv(text), Has.Count.EqualTo(records));

  [Test]
  public void Given_QuotedFields_When_Parsed_Then_QuotesAndBreaksAreKept() {
    var records = ResourceExchange.ParseCsv("\uFEFF\"x\ny\",\"z\"\"\",,\" pad \"\r\n");

    Assert.That(records.Single(), Is.EqualTo(new[] { "x\ny", "z\"", "", " pad " }));
    Assert.That(() => ResourceExchange.ParseCsv("\"open"), Throws.TypeOf<FormatException>());
    Assert.That(() => ResourceExchange.ParseCsv("\"a\"b"), Throws.TypeOf<FormatException>());
  }

  [TestCase(ResourceExchangeFormat.Csv)]
  [TestCase(ResourceExchangeFormat.Xliff12)]
  [TestCase(ResourceExchangeFormat.Xliff20)]
  public void Given_AnExport_When_ImportedUnchanged_Then_NothingChanges(ResourceExchangeFormat format) {
    var table = this.Sample();
    var before = table.Document("de")!.ToBytes();
    var text = format switch {
      ResourceExchangeFormat.Csv => ResourceExchange.ExportCsv(table),
      ResourceExchangeFormat.Xliff12 => ResourceExchange.ExportXliff12(table, "de"),
      _ => ResourceExchange.ExportXliff20(table, "de"),
    };
    var import = format == ResourceExchangeFormat.Csv ? ResourceExchange.ReadCsv(text) : ResourceExchange.ReadXliff(text);

    var plan = ResourceExchange.Plan(table, import);
    ResourceExchange.Apply(table, plan, addUnknownKeys: true);

    Assert.Multiple(() => {
      Assert.That(import.Format, Is.EqualTo(format));
      Assert.That(plan.Changes, Is.Empty);
      Assert.That(plan.IsEmpty, Is.True);
      Assert.That(table.CanUndo, Is.False);
      Assert.That(table.Document("de")!.ToBytes(), Is.EqualTo(before));
    });
  }

  [Test]
  public void Given_AnXliff20FileWithATranslatedUnit_When_Imported_Then_TheValueUpdatesAndThePreviewListedIt() {
    var table = this.Sample();
    var xliff = XDocument.Parse(ResourceExchange.ExportXliff20(table, "de"));
    XNamespace ns = "urn:oasis:names:tc:xliff:document:2.0";
    var unit = xliff.Descendants(ns + "unit").Single(u => (string?)u.Attribute("name") == "Quote");
    var segment = unit.Element(ns + "segment")!;
    segment.SetAttributeValue("state", "translated");
    segment.Add(new XElement(ns + "target", "Sag \"hallo\", dann\ngeh"));

    var plan = ResourceExchange.Plan(table, ResourceExchange.ReadXliff(xliff.ToString()));
    var applied = ResourceExchange.Apply(table, plan);

    Assert.Multiple(() => {
      Assert.That(plan.Changes, Is.EqualTo(new[] { new ResourceImportChange("Quote", "de", ResourceImportChangeKind.Added, null, "Sag \"hallo\", dann\ngeh") }));
      Assert.That(applied, Is.EqualTo(1));
      Assert.That(table.GetValue("Quote", "de"), Is.EqualTo("Sag \"hallo\", dann\ngeh"));
      Assert.That(table.UndoDescription, Is.EqualTo("Import"));
    });
  }

  [Test]
  public void Given_AnXliff12File_When_Exported_Then_StatesAndNotesFollowTheTable() {
    var table = this.Sample();
    var xliff = XDocument.Parse(ResourceExchange.ExportXliff12(table, "de"));
    XNamespace ns = "urn:oasis:names:tc:xliff:document:1.2";
    var units = xliff.Descendants(ns + "trans-unit").ToDictionary(u => (string)u.Attribute("resname")!);

    Assert.Multiple(() => {
      Assert.That(xliff.Root!.Attribute("version")!.Value, Is.EqualTo("1.2"));
      Assert.That(xliff.Descendants(ns + "file").Single().Attribute("target-language")!.Value, Is.EqualTo("de"));
      Assert.That(units.Keys, Is.EqualTo(new[] { "Save", "Open", "Quote" }));
      Assert.That(units["Save"].Element(ns + "target")!.Attribute("state")!.Value, Is.EqualTo("translated"));
      Assert.That(units["Open"].Element(ns + "target")!.Attribute("state")!.Value, Is.EqualTo("needs-translation"));
      Assert.That(units["Quote"].Element(ns + "target")!.Value, Is.Empty);
      Assert.That(units["Save"].Element(ns + "note")!.Value, Is.EqualTo("The save button"));
    });
  }

  [Test]
  public void Given_AnUnknownKey_When_Imported_Then_ItIsReportedAndAddedOnlyWhenChosen() {
    var table = this.Sample();
    const string csv = "Key,Neutral,de\r\nSave,Save,Sichern\r\nClose,Close,Schließen\r\n";

    var plan = ResourceExchange.Plan(table, ResourceExchange.ReadCsv(csv));
    Assert.Multiple(() => {
      Assert.That(plan.UnknownKeys, Is.EqualTo(new[] { "Close" }));
      Assert.That(plan.Changes.Where(c => c.Kind == ResourceImportChangeKind.Changed).Select(c => (c.Key, c.Culture, c.OldValue, c.NewValue)), Is.EqualTo(new[] { ("Save", "de", (string?)"Speichern", "Sichern") }));
    });

    ResourceExchange.Apply(table, plan);
    Assert.That(table.Keys, Does.Not.Contain("Close"));

    table.Undo();
    ResourceExchange.Apply(table, plan, addUnknownKeys: true);
    Assert.Multiple(() => {
      Assert.That(table.GetValue("Close"), Is.EqualTo("Close"));
      Assert.That(table.GetValue("Close", "de"), Is.EqualTo("Schließen"));
      Assert.That(table.GetValue("Save", "de"), Is.EqualTo("Sichern"));
    });

    table.Undo();
    Assert.That(table.Keys, Does.Not.Contain("Close"), "the whole import is one undo step");
  }

  [Test]
  public void Given_ACsvWithANewLanguage_When_Imported_Then_TheColumnIsAdded_AndEmptyCellsClearNothing() {
    var table = this.Sample();
    const string csv = "Key,Comment,Neutral,de,fr,Notes\r\nSave,ignored,,,Enregistrer,x\r\n,,,\r\n";

    var import = ResourceExchange.ReadCsv(csv);
    var plan = ResourceExchange.Plan(table, import);
    ResourceExchange.Apply(table, plan);

    Assert.Multiple(() => {
      Assert.That(import.Warnings, Has.Some.Contains("'Notes'").And.Some.Contains("no key"));
      Assert.That(plan.NewCultures, Is.EqualTo(new[] { "fr" }));
      Assert.That(table.Cultures, Is.EqualTo(new[] { "de", "fr" }));
      Assert.That(table.GetValue("Save", "fr"), Is.EqualTo("Enregistrer"));
      Assert.That(table.GetValue("Save", "de"), Is.EqualTo("Speichern"));
      Assert.That(table.GetComment("Save"), Is.EqualTo("The save button"), "comments are not imported");
    });
  }

  [Test]
  public void Given_AnXliff12WithInlineMarkup_When_Read_Then_TheTargetTextIsTaken() {
    const string xliff = """
      <?xml version="1.0" encoding="utf-8"?>
      <xliff version="1.2" xmlns="urn:oasis:names:tc:xliff:document:1.2">
        <file original="Strings.resx" source-language="en" target-language="fr-CA" datatype="resx">
          <body>
            <trans-unit id="Open"><source>Open</source><target>Ouvrir <g id="1">maintenant</g></target></trans-unit>
            <trans-unit id="Empty"><source>x</source><target/></trans-unit>
          </body>
        </file>
      </xliff>
      """;

    var import = ResourceExchange.Read("de.xlf", xliff);

    Assert.That(import.Values, Is.EqualTo(new[] { new ResourceImportValue("Open", "fr-CA", "Ouvrir maintenant") }));
  }

  [TestCase("<html/>")]
  [TestCase("<xliff xmlns=\"urn:oasis:names:tc:xliff:document:2.0\" version=\"2.0\" srcLang=\"en\"><file id=\"f\"/></xliff>")]
  [TestCase("not xml <")]
  public void Given_NotXliff_When_Read_Then_ItIsRefused(string text)
    => Assert.That(() => ResourceExchange.ReadXliff(text), Throws.TypeOf<FormatException>());

  [Test]
  public void Given_ACsvWithoutAKeyColumn_When_Read_Then_ItIsRefused()
    => Assert.That(() => ResourceExchange.ReadCsv("Name,de\r\nx,y"), Throws.TypeOf<FormatException>());
}
