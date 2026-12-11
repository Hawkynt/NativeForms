namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#228: the resource editor's model, every culture of a base name as one table.</summary>
[TestFixture]
internal sealed class ResourceTableTests {
  private string _root = null!;

  [SetUp]
  public void SetUp() {
    _root = Path.Combine(Path.GetTempPath(), "nf-table-" + Guid.NewGuid().ToString("N")[..12]);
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

  private string Write(string file, params (string Key, string Value)[] rows) {
    var document = ResxDocument.CreateEmpty();
    foreach (var (key, value) in rows)
      document.Set(ResxEntry.String(key, value));

    var path = Path.Combine(_root, file);
    document.Save(path);
    return path;
  }

  private ResourceTable Sample() {
    var neutral = this.Write("Strings.resx", ("Save", "Save"), ("Open", "Open"), ("Menu.File", "File"), ("Menu.Edit", "Edit"), ("Empty", ""));
    this.Write("Strings.de.resx", ("Save", "Speichern"), ("Open", "Open"), ("Menu.File", "Datei"));
    this.Write("Strings.fr.resx", ("Save", "Enregistrer"), ("Orphan", "x"));
    return ResourceTable.Load(neutral);
  }

  [Test]
  public void Given_ASet_When_Loaded_Then_RowsAndStatesAreComputed() {
    var table = this.Sample();

    Assert.Multiple(() => {
      Assert.That(table.Cultures, Is.EqualTo(new[] { "de", "fr" }));
      Assert.That(table.Keys, Is.EqualTo(new[] { "Save", "Open", "Menu.File", "Menu.Edit", "Empty", "Orphan" }));
      Assert.That(table.GetState("Save", "de"), Is.EqualTo(ResourceCellState.Translated));
      Assert.That(table.GetState("Open", "de"), Is.EqualTo(ResourceCellState.Untranslated));
      Assert.That(table.GetState("Menu.Edit", "de"), Is.EqualTo(ResourceCellState.Missing));
      Assert.That(table.GetState("Orphan", "fr"), Is.EqualTo(ResourceCellState.NotApplicable));
      Assert.That(table.GetValue("Menu.File", "de"), Is.EqualTo("Datei"));
      Assert.That(table.GetValue("Menu.File"), Is.EqualTo("File"));
      Assert.That(table.IsDirty, Is.False);
    });
  }

  [Test]
  public void Given_ASet_When_OpenedFromACultureFile_Then_TheWholeSetLoads() {
    this.Sample();
    Assert.That(ResourceTable.Load(Path.Combine(_root, "Strings.de.resx")).Cultures, Is.EqualTo(new[] { "de", "fr" }));
  }

  [Test]
  public void Given_Statistics_When_Computed_Then_OnlyTranslatedStringKeysCount() {
    var table = this.Sample();

    // Five neutral keys: de translates Save and Menu.File, fr only Save.
    Assert.Multiple(() => {
      Assert.That(table.TranslatedRatio("de"), Is.EqualTo(2 / 5d));
      Assert.That(table.TranslatedRatio("fr"), Is.EqualTo(1 / 5d));
    });
  }

  [TestCase("Menu.File.Open", "Menu.File")]
  [TestCase("Menu.File", "Menu")]
  [TestCase("Save", "")]
  [TestCase(".Hidden", "")]
  public void Given_AKey_When_Grouped_Then_TheGroupIsThePrefixBeforeTheLastDot(string key, string group)
    => Assert.That(ResourceTable.GroupOf(key), Is.EqualTo(group));

  [Test]
  public void Given_Filters_When_Applied_Then_OnlyMatchingRowsRemain() {
    var table = this.Sample();

    Assert.Multiple(() => {
      Assert.That(table.Filter(new(ResourceMissingFilter.SelectedCulture, "de")), Is.EqualTo(new[] { "Open", "Menu.Edit", "Empty" }));
      Assert.That(table.Filter(new(ResourceMissingFilter.SelectedCulture, "de", IncludeUntranslated: false)), Is.EqualTo(new[] { "Menu.Edit", "Empty" }));
      Assert.That(table.Filter(new(ResourceMissingFilter.AnyCulture)), Is.EqualTo(new[] { "Open", "Menu.File", "Menu.Edit", "Empty" }));
      Assert.That(table.Filter(new(Search: "datei")), Is.EqualTo(new[] { "Menu.File" }));
      Assert.That(table.Filter(new(Search: "^Menu\\.", UseRegex: true)), Is.EqualTo(new[] { "Menu.File", "Menu.Edit" }));
      Assert.That(table.Filter(new(Search: "^Menu\\.")), Is.Empty, "without regex the text is literal");
      Assert.That(table.Filter(new(Kind: ResxValueKind.ByteArray)), Is.Empty);
      Assert.That(table.Filter(new(ChangedOnly: true)), Is.Empty);
      Assert.That(() => table.Filter(new(Search: "(", UseRegex: true)), Throws.ArgumentException);
    });
  }

  [Test]
  public void Given_ASearch_When_Run_Then_EachRowReportsWhereItMatched() {
    var table = this.Sample();
    table.SetComment("Open", "Opens a document");

    var matches = table.Search("open");

    Assert.That(matches, Is.EqualTo(new ResourceMatch[] { new("Open", "", true, true) }));
    Assert.That(table.Search("speich").Single(), Is.EqualTo(new ResourceMatch("Save", "de", false, false)));
  }

  [Test]
  public void Given_Edits_When_Undone_Then_TheTableReturnsByteForByte() {
    var table = this.Sample();
    var before = File.ReadAllBytes(Path.Combine(_root, "Strings.de.resx"));

    table.SetValue("Menu.Edit", "de", "Bearbeiten");
    table.SetValue("Save", "de", "Sichern");
    table.SetValue("Open", "de", null);
    table.RenameKey("Menu.File", "Menu.FileMenu");

    Assert.Multiple(() => {
      Assert.That(table.GetValue("Menu.Edit", "de"), Is.EqualTo("Bearbeiten"));
      Assert.That(table.GetState("Open", "de"), Is.EqualTo(ResourceCellState.Missing));
      Assert.That(table.GetValue("Menu.FileMenu", "de"), Is.EqualTo("Datei"));
      Assert.That(table.UndoDescription, Is.EqualTo("Rename Menu.File to Menu.FileMenu"));
      Assert.That(table.IsDirty, Is.True);
    });

    while (table.CanUndo)
      table.Undo();

    Assert.Multiple(() => {
      Assert.That(table.Document("de")!.ToBytes(), Is.EqualTo(before));
      Assert.That(table.IsDirty, Is.False);
      Assert.That(table.CanRedo, Is.True);
    });

    table.Redo();
    Assert.That(table.GetValue("Menu.Edit", "de"), Is.EqualTo("Bearbeiten"));
  }

  [Test]
  public void Given_AnEditThatChangesNothing_When_Applied_Then_NoUndoStepIsRecorded() {
    var table = this.Sample();
    table.SetValue("Save", "de", "Speichern");

    Assert.That(table.CanUndo, Is.False);
  }

  [Test]
  public void Given_AFailingBatch_When_Run_Then_TheTableIsUnchanged() {
    var table = this.Sample();

    Assert.That(() => table.Batch("Import", t => {
      t.SetValue("Save", "de", "X");
      t.AddKey("Save");
    }), Throws.InvalidOperationException);

    Assert.Multiple(() => {
      Assert.That(table.GetValue("Save", "de"), Is.EqualTo("Speichern"));
      Assert.That(table.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_ABatch_When_Run_Then_ItIsOneUndoStep() {
    var table = this.Sample();
    table.Batch("Import", t => {
      t.SetValue("Save", "de", "X");
      t.SetValue("Save", "fr", "Y");
    });

    table.Undo();
    Assert.Multiple(() => {
      Assert.That(table.GetValue("Save", "de"), Is.EqualTo("Speichern"));
      Assert.That(table.GetValue("Save", "fr"), Is.EqualTo("Enregistrer"));
    });
  }

  [Test]
  public void Given_KeyOperations_When_Applied_Then_EveryCultureFollows() {
    var table = this.Sample();
    table.AddKey("Close", "Close", "The close button");
    table.DuplicateKey("Save", "SaveAs");
    table.RemoveKey("Open");

    Assert.Multiple(() => {
      Assert.That(table.GetComment("Close"), Is.EqualTo("The close button"));
      Assert.That(table.GetValue("SaveAs", "de"), Is.EqualTo("Speichern"));
      Assert.That(table.GetValue("SaveAs", "fr"), Is.EqualTo("Enregistrer"));
      Assert.That(table.Keys, Does.Not.Contain("Open"));
      Assert.That(table.GetEntry("Open", "de"), Is.Null);
      Assert.That(() => table.AddKey("Save"), Throws.InvalidOperationException);
      Assert.That(() => table.RenameKey("Save", "SaveAs"), Throws.InvalidOperationException);
      Assert.That(() => table.DuplicateKey("Nope", "X"), Throws.InvalidOperationException);
      Assert.That(() => table.SetValue("Save", "it", "Salva"), Throws.TypeOf<KeyNotFoundException>());
      Assert.That(() => table.SetValue("Save", null, null), Throws.InvalidOperationException);
    });
  }

  [Test]
  public void Given_ChangedRows_When_Tracked_Then_OnlyEditedCellsAreChanged() {
    var table = this.Sample();
    table.SetValue("Save", "de", "Sichern");

    Assert.Multiple(() => {
      Assert.That(table.IsChanged("Save", "de"), Is.True);
      Assert.That(table.IsChanged("Save", "fr"), Is.False);
      Assert.That(table.IsChanged("Save"), Is.False);
      Assert.That(table.Filter(new(ChangedOnly: true)), Is.EqualTo(new[] { "Save" }));
    });

    table.Save();
    Assert.That(table.IsChanged("Save", "de"), Is.False);
  }

  [Test]
  public void Given_ANewCulture_When_Saved_Then_ItsFileHasOnlyTheEditedEntries() {
    var table = this.Sample();
    var neutralBefore = File.ReadAllBytes(Path.Combine(_root, "Strings.resx"));
    var frBefore = File.ReadAllBytes(Path.Combine(_root, "Strings.fr.resx"));

    table.AddCulture("it");
    Assert.That(table.Save(), Is.Empty, "an empty culture writes no file");

    table.SetValue("Save", "it", "Salva");
    var written = table.Save();

    var it = ResxDocument.Load(Path.Combine(_root, "Strings.it.resx"));
    Assert.Multiple(() => {
      Assert.That(written, Is.EqualTo(new[] { Path.Combine(_root, "Strings.it.resx") }));
      Assert.That(it.Entries.Select(e => (e.Name, e.Value)), Is.EqualTo(new[] { ("Save", "Salva") }));
      Assert.That(File.ReadAllBytes(Path.Combine(_root, "Strings.resx")), Is.EqualTo(neutralBefore));
      Assert.That(File.ReadAllBytes(Path.Combine(_root, "Strings.fr.resx")), Is.EqualTo(frBefore));
      Assert.That(table.IsDirty, Is.False);
      Assert.That(ResourceTable.Load(Path.Combine(_root, "Strings.resx")).Cultures, Does.Contain("it"));
    });
  }

  [Test]
  public void Given_ARemovedCulture_When_Saved_Then_ItsFileIsDeleted_AndUndoBringsItBack() {
    var table = this.Sample();
    table.RemoveCulture("fr");

    Assert.That(table.IsDirty, Is.True);
    table.Undo();
    Assert.That(table.Cultures, Does.Contain("fr"));
    Assert.That(table.IsDirty, Is.False);

    table.RemoveCulture("fr");
    table.Save();
    Assert.Multiple(() => {
      Assert.That(File.Exists(Path.Combine(_root, "Strings.fr.resx")), Is.False);
      Assert.That(() => table.AddCulture("not a culture"), Throws.ArgumentException);
      Assert.That(() => table.AddCulture("de"), Throws.InvalidOperationException);
    });
  }

  [Test]
  public void Given_AnImageRow_When_ACultureGetsItsOwnImage_Then_TheTypeIsKept() {
    var neutral = this.Write("Images.resx");
    var table = ResourceTable.Load(neutral);
    table.SetEntry(null, "Logo", ResxEntry.Bytes("Logo", [1, 2, 3], "System.Drawing.Bitmap, System.Drawing"));
    table.AddCulture("de");
    table.SetEntry("de", "Logo", ResxEntry.Bytes("Logo", [4, 5], "System.Drawing.Bitmap, System.Drawing"));

    Assert.Multiple(() => {
      Assert.That(table.KindOf("Logo"), Is.EqualTo(ResxValueKind.ByteArray));
      Assert.That(table.GetEntry("Logo", "de")!.GetBytes(), Is.EqualTo(new byte[] { 4, 5 }));
      Assert.That(table.GetState("Logo", "de"), Is.EqualTo(ResourceCellState.Translated));
      Assert.That(table.Filter(new(Kind: ResxValueKind.ByteArray)), Is.EqualTo(new[] { "Logo" }));
    });
  }
}
