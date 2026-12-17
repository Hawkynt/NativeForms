using System.Drawing;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#228: the resource editor, every language of a .resx side by side.</summary>
[TestFixture]
internal sealed class ResourceEditorWindowTests {
  private sealed class ScriptedPrompts : IResourceEditorPrompts {
    public SaveChoice SaveAnswer { get; set; } = SaveChoice.Cancel;
    public Queue<string?> Names { get; } = new();
    public string? ValueAnswer { get; set; }
    public (string Key, string Culture, string? Neutral, string Value)? ValueQuestion { get; private set; }
    public List<string> Errors { get; } = [];
    public int SaveQuestions { get; private set; }

    public SaveChoice AskSaveChanges(string documentName) {
      ++this.SaveQuestions;
      return this.SaveAnswer;
    }

    public string? AskKeyName(string title, string initial) => this.Names.Count > 0 ? this.Names.Dequeue() : null;

    public string? EditValue(string key, string culture, string? neutral, string value) {
      this.ValueQuestion = (key, culture, neutral, value);
      return this.ValueAnswer;
    }

    public string? ImportFile { get; set; }
    public string? ExportFile { get; set; }
    public ImportDecision ImportAnswer { get; set; } = ImportDecision.Apply;
    public ResourceImportPlan? Preview { get; private set; }

    public string? AskImportFile() => this.ImportFile;

    public string? AskExportFile(ResourceExchangeFormat format, string suggested) => this.ExportFile ?? suggested;

    public ImportDecision AskApplyImport(string fileName, ResourceImportPlan plan) {
      this.Preview = plan;
      return this.ImportAnswer;
    }

    public void ShowError(string message) => this.Errors.Add(message);

    public Queue<IReadOnlyList<string>?> Files { get; } = new();
    public string? SaveFile { get; set; }
    public List<string> OpenedFolders { get; } = [];

    public IReadOnlyList<string>? AskFiles(string title, bool multiple) => this.Files.Count > 0 ? this.Files.Dequeue() : null;

    public string? AskSaveFile(string title, string suggested) => this.SaveFile;

    public void OpenFolder(string folder) => this.OpenedFolders.Add(folder);

    public IReadOnlyList<ResourceKeyUsage>? ShownUsages { get; private set; }
    public int PickUsage { get; set; } = -1;
    public List<(string File, int Line)> OpenedCode { get; } = [];

    public ResourceKeyUsage? ShowUsages(string key, IReadOnlyList<ResourceKeyUsage> usages) {
      this.ShownUsages = usages;
      return this.PickUsage >= 0 && this.PickUsage < usages.Count ? usages[this.PickUsage] : null;
    }

    public void OpenCode(string file, int line) => this.OpenedCode.Add((file, line));
  }

  private string _root = null!;

  [SetUp]
  public void SetUp() {
    _root = Path.Combine(Path.GetTempPath(), "nf-resed-" + Guid.NewGuid().ToString("N")[..12]);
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

  private (ResourceEditorWindow Window, ScriptedPrompts Prompts) Open() {
    var neutral = this.Write("Strings.resx", ("Save", "Save"), ("Open", "Open"), ("Menu.File", "File"), ("Menu.Edit", "Edit"));
    this.Write("Strings.de.resx", ("Save", "Speichern"), ("Open", "Open"), ("Menu.File", "Datei"));
    var prompts = new ScriptedPrompts();
    return (ResourceEditorWindow.Open(prompts, neutral), prompts);
  }

  [Test]
  public void Given_ASet_When_Opened_Then_KeyTypeCommentNeutralAndACulturePerColumn() {
    var (window, _) = this.Open();

    Assert.Multiple(() => {
      Assert.That(window.Grid.Columns.Select(c => c.HeaderText).Take(4), Is.EqualTo(new[] { "Key", "Type", "Comment", "Neutral" }));
      Assert.That(window.Grid.Columns[4].HeaderText, Does.StartWith("de"));
      Assert.That(window.Grid.Columns[0].Frozen, Is.True);
      Assert.That(window.ColumnCultures, Is.EqualTo(new[] { "de" }));
      Assert.That(window.VisibleKeys, Is.EqualTo(new[] { "Save", "Open", "Menu.File", "Menu.Edit" }));
      Assert.That(window.Text, Is.EqualTo("Strings.resx - " + ResourceEditorWindow.AppName));
      Assert.That(window.StatusText, Is.EqualTo("4 keys"));
      Assert.That(window.StatisticsOf("de"), Is.EqualTo("de 50 % (2/4)"));
    });
  }

  [Test]
  public void Given_AKeyMissingInDe_When_Shown_Then_ItsCellIsHighlighted_AndTheFilterShowsOnlySuchRows() {
    var (window, _) = this.Open();

    var missing = window.CellBackColor("Menu.Edit", "de");
    var untranslated = window.CellBackColor("Open", "de");
    var translated = window.CellBackColor("Save", "de");
    window.Filter = new(ResourceMissingFilter.SelectedCulture, "de", IncludeUntranslated: false);

    Assert.Multiple(() => {
      Assert.That(missing, Is.Not.Null);
      Assert.That(untranslated, Is.Not.Null.And.Not.EqualTo(missing));
      Assert.That(translated, Is.Null);
      Assert.That(window.VisibleKeys, Is.EqualTo(new[] { "Menu.Edit" }));
      Assert.That(window.StatusText, Is.EqualTo("1 of 4 keys shown"));
      Assert.That(window.Grid.Columns[4].DisplayTextSelector!(new ResourceRow("Menu.Edit")), Is.EqualTo("Edit"), "a missing cell shows the neutral value it falls back to");
    });
  }

  [Test]
  public void Given_ACultureAdded_When_Saved_Then_ANewColumnAndAFileWithOnlyTheEditedEntries() {
    var (window, prompts) = this.Open();

    Assert.That(window.AddCulture("fr"), Is.True);
    Assert.That(window.ColumnCultures, Is.EqualTo(new[] { "de", "fr" }));
    Assert.That(window.Grid.Columns.Count, Is.EqualTo(6));
    Assert.That(window.SetCell("Save", "fr", "Enregistrer"), Is.True);
    Assert.That(window.Text, Does.Contain("Strings.resx *"));
    Assert.That(window.Save(), Is.True);

    var fr = ResxDocument.Load(Path.Combine(_root, "Strings.fr.resx"));
    Assert.Multiple(() => {
      Assert.That(fr.Entries.Select(e => (e.Name, e.Value)), Is.EqualTo(new[] { ("Save", "Enregistrer") }));
      Assert.That(window.Table.IsDirty, Is.False);
      Assert.That(window.StatisticsOf("fr"), Is.EqualTo("fr 25 % (1/4)"));
      Assert.That(prompts.Errors, Is.Empty);
    });
  }

  [Test]
  public void Given_AnEditThenUndo_When_Saved_Then_TheFileIsByteIdentical() {
    var (window, _) = this.Open();
    var path = Path.Combine(_root, "Strings.de.resx");
    var before = File.ReadAllBytes(path);

    window.SetCell("Menu.Edit", "de", "Bearbeiten");
    window.Undo();
    window.Save();

    Assert.Multiple(() => {
      Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
      Assert.That(window.Table.IsDirty, Is.False);
      Assert.That(window.Table.CanRedo, Is.True);
    });
  }

  [Test]
  public void Given_ASearchForSpeichern_When_Run_Then_TheRowIsShownAndTheDeCellSelected() {
    var (window, _) = this.Open();

    Assert.That(window.Search("Speichern"), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.VisibleKeys, Is.EqualTo(new[] { "Save" }));
      Assert.That(window.SelectedKey, Is.EqualTo("Save"));
      Assert.That(window.Grid.CurrentColumnIndex, Is.EqualTo(window.ColumnOf("de")));
      Assert.That(window.CurrentCulture, Is.EqualTo("de"));
    });

    Assert.That(window.Search("^menu\\.", useRegex: true), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.VisibleKeys, Is.EqualTo(new[] { "Menu.File", "Menu.Edit" }));
      Assert.That(window.Grid.CurrentColumnIndex, Is.EqualTo(0), "a key match selects the key cell");
      Assert.That(window.Search("(", useRegex: true), Is.False, "a half-typed expression shows nothing and does not throw");
    });
  }

  [Test]
  public void Given_GroupingByPrefix_When_On_Then_HeadersPrecedeTheirKeys() {
    var (window, _) = this.Open();
    window.GroupByPrefix = true;

    Assert.Multiple(() => {
      Assert.That(window.Rows.Select(r => r.Header is null ? r.Key : "# " + r.Key), Is.EqualTo(new[] { "# ", "Open", "Save", "# Menu", "Menu.Edit", "Menu.File" }));
      Assert.That(window.Rows[3].Header, Does.Contain("2 keys"));
      Assert.That(window.Grid.Columns.All(c => c.SortMode == DataGridViewColumnSortMode.NotSortable), Is.True);
    });

    window.GroupByPrefix = false;
    Assert.That(window.Rows.All(r => r.Header is null), Is.True);
  }

  [Test]
  public void Given_KeyCommands_When_Answered_Then_TheTableFollows_AndOneUndoRevertsEach() {
    var (window, prompts) = this.Open();
    prompts.Names.Enqueue("Menu.Close");
    Assert.That(window.AddKey(), Is.True);
    Assert.That(window.SelectedKey, Is.EqualTo("Menu.Close"));

    prompts.Names.Enqueue("Menu.Quit");
    Assert.That(window.RenameKey().Result, Is.True);
    prompts.Names.Enqueue("Save");
    Assert.That(window.DuplicateKey(), Is.False, "a clash is refused");
    Assert.That(prompts.Errors.Single(), Does.Contain("already exists"));

    Assert.That(window.Table.Keys, Does.Contain("Menu.Quit").And.Not.Contain("Menu.Close"));
    window.Undo();
    Assert.That(window.Table.Keys, Does.Contain("Menu.Close"));
    Assert.That(window.SelectCell("Menu.Close", null), Is.True);
    Assert.That(window.RemoveKey(), Is.True);
    Assert.That(window.Table.Keys, Does.Not.Contain("Menu.Close"));
  }

  [Test]
  public void Given_AMultiLineEdit_When_TheWindowAccepts_Then_TheCultureValueIsSet() {
    var (window, prompts) = this.Open();
    window.Search("Datei");
    prompts.ValueAnswer = "Datei\nmenü";

    Assert.That(window.EditInWindow(), Is.True);
    Assert.Multiple(() => {
      Assert.That(prompts.ValueQuestion, Is.EqualTo(("Menu.File", "de", (string?)"File", "Datei")));
      Assert.That(window.Table.GetValue("Menu.File", "de"), Is.EqualTo("Datei\nmenü"));
    });
  }

  [Test]
  public void Given_UnsavedChanges_When_Closing_Then_TheUserIsAsked() {
    var (window, prompts) = this.Open();
    Assert.That(window.ConfirmDiscard(), Is.True);
    Assert.That(prompts.SaveQuestions, Is.Zero);

    window.SetCell("Save", "de", "Sichern");
    prompts.SaveAnswer = SaveChoice.Cancel;
    Assert.That(window.ConfirmDiscard(), Is.False);
    prompts.SaveAnswer = SaveChoice.Save;
    Assert.That(window.ConfirmDiscard(), Is.True);
    Assert.That(ResxDocument.Load(Path.Combine(_root, "Strings.de.resx")).Find("Save")!.Value, Is.EqualTo("Sichern"));
  }

  [Test]
  public void Given_ARemovedCulture_When_Undone_Then_ItsColumnReturns() {
    var (window, _) = this.Open();
    Assert.That(window.RemoveCulture("de"), Is.True);
    Assert.That(window.Grid.Columns.Count, Is.EqualTo(4));

    window.Undo();
    Assert.That(window.ColumnCultures, Is.EqualTo(new[] { "de" }));
  }

  [Test]
  public void Given_WrapLongValues_When_On_Then_ValueColumnsWrapAndMultiLineRowsGrow() {
    var (window, _) = this.Open();
    window.SetCell("Open", "de", "Öffnen\nzweite Zeile");
    window.WrapValues = true;

    Assert.Multiple(() => {
      Assert.That(window.Grid.Columns.Skip(2).All(c => c.WrapText), Is.True);
      Assert.That(window.Grid.Columns[0].WrapText, Is.False);
      Assert.That(window.Grid.Columns[1].WrapText, Is.False, "the type summary stays on one line");
      Assert.That(window.Grid.AutoSizeRowsMode, Is.EqualTo(DataGridViewAutoSizeRowsMode.AllCells));
      Assert.That(window.Grid.RowHeightSelector, Is.Null);
    });
    window.WrapValues = false;
    Assert.That(window.Grid.AutoSizeRowsMode, Is.EqualTo(DataGridViewAutoSizeRowsMode.None));
  }

  [TestCase("resx", "Strings.resx")]
  [TestCase("Strings.de.resx")]
  public void Given_AResourceFile_When_Parsed_Then_TheResourceEditorOpens(params string[] args) {
    var line = DesignerCommandLine.Parse(args);
    Assert.Multiple(() => {
      Assert.That(line.Resources, Is.True);
      Assert.That(line.File, Does.EndWith(".resx"));
      Assert.That(line.Error, Is.Null);
    });
  }

  [Test]
  public void Given_ResxWithoutAFile_When_Parsed_Then_ItIsRefused()
    => Assert.That(DesignerCommandLine.Parse(["resx"]).Error, Does.Contain("needs a .resx file"));

  [Test]
  public void Given_ChangedCells_When_Painted_Then_TheyAreMarked() {
    var (window, _) = this.Open();
    window.SetCell("Save", "de", "Sichern");

    Assert.That(window.CellBackColor("Save", "de"), Is.Not.Null.And.Not.EqualTo(Color.Empty));
  }

  [Test]
  public void Given_AnExportedXliff_When_TranslatedAndImported_Then_ThePreviewListsItAndOneUndoRevertsIt() {
    var (window, prompts) = this.Open();
    window.SelectCell("Save", "de");
    Assert.That(window.Export(ResourceExchangeFormat.Xliff20), Is.True);
    var path = Path.Combine(_root, "Strings.de.xlf");
    var xliff = File.ReadAllText(path);
    Assert.That(xliff, Does.Contain("trgLang=\"de\""));

    // A translator fills in the missing unit.
    File.WriteAllText(path, xliff.Replace("<source xml:space=\"preserve\">Edit</source>", "<source xml:space=\"preserve\">Edit</source><target>Bearbeiten</target>"));
    Assert.That(window.Import(path), Is.True);

    Assert.Multiple(() => {
      Assert.That(prompts.Preview!.Changes.Single(), Is.EqualTo(new ResourceImportChange("Menu.Edit", "de", ResourceImportChangeKind.Added, null, "Bearbeiten")));
      Assert.That(window.Table.GetValue("Menu.Edit", "de"), Is.EqualTo("Bearbeiten"));
      Assert.That(window.Table.UndoDescription, Is.EqualTo("Import Strings.de.xlf"));
    });

    window.Undo();
    Assert.That(window.Table.GetValue("Menu.Edit", "de"), Is.Null);
  }

  [Test]
  public void Given_ACsvRoundTrip_When_ImportedUnchanged_Then_NothingChanges() {
    var (window, prompts) = this.Open();
    Assert.That(window.Export(ResourceExchangeFormat.Csv), Is.True);

    Assert.That(window.Import(Path.Combine(_root, "Strings.csv")), Is.False);
    Assert.Multiple(() => {
      Assert.That(prompts.Preview!.IsEmpty, Is.True);
      Assert.That(window.Table.IsDirty, Is.False);
      Assert.That(prompts.Errors, Is.Empty);
    });
  }

  [Test]
  public void Given_ABrokenImport_When_Read_Then_TheUserIsTold() {
    var (window, prompts) = this.Open();
    var path = Path.Combine(_root, "broken.xlf");
    File.WriteAllText(path, "<html/>");

    Assert.That(window.Import(path), Is.False);
    Assert.That(prompts.Errors.Single(), Does.Contain("broken.xlf could not be imported"));
  }

  private sealed class SpyProvider : ITranslationSuggestionProvider {
    public int Calls { get; private set; }

    public string Name => "spy";

    public Task<IReadOnlyList<string?>> SuggestAsync(IReadOnlyList<TranslationRequest> items, string sourceCulture, string targetCulture, IReadOnlyDictionary<string, string> glossary, CancellationToken cancellationToken = default) {
      ++this.Calls;
      return Task.FromResult<IReadOnlyList<string?>>([.. items.Select(_ => (string?)null)]);
    }
  }

  [Test]
  public void Given_NoProviderConfigured_Then_TheSuggestCommandsAreHidden_AndNothingIsCalled() {
    var neutral = this.Write("Strings.resx", ("Save", "Save"));
    var settings = new DesignerSettings();
    var window = new ResourceEditorWindow(new ScriptedPrompts(), ResourceTable.Load(neutral), ResourceEditorWindow.Providers.Create(settings.TranslationProvider));

    Assert.Multiple(() => {
      Assert.That(window.SuggestionProvider, Is.Null);
      Assert.That(window.SuggestMenuItems, Is.Empty);
      Assert.That(window.SuggestAsync().GetAwaiter().GetResult(), Is.Zero);
    });

    var spy = new SpyProvider();
    var spied = new ResourceEditorWindow(new ScriptedPrompts(), ResourceTable.Load(neutral), spy);
    Assert.That(spied.SuggestMenuItems, Has.Count.EqualTo(2));
    Assert.That(spy.Calls, Is.Zero, "nothing is sent until the user asks");
  }

  [Test]
  public void Given_ThePseudoProvider_When_SuggestingTheMissingCells_Then_SaveBecomesPseudoLocalizedAndMarkedForReview() {
    var (window, _) = this.Open();
    var pseudo = new ResourceEditorWindow(new ScriptedPrompts(), window.Table, ResourceEditorWindow.Providers.Create("pseudo"));
    pseudo.AddCulture("fr");
    pseudo.Grid.SelectedRowIndex = -1;
    pseudo.Grid.CurrentColumnIndex = pseudo.ColumnOf("fr");

    Assert.That(pseudo.SuggestAsync().GetAwaiter().GetResult(), Is.EqualTo(4));
    Assert.Multiple(() => {
      Assert.That(pseudo.Table.GetValue("Save", "fr"), Is.EqualTo("[Šåvé !!!]"));
      Assert.That(TranslationSuggestions.NeedsReview(pseudo.Table, "Save", "fr"), Is.True);
      Assert.That(pseudo.CellBackColor("Save", "fr"), Is.Not.Null);
    });

    pseudo.SelectCell("Save", "fr");
    Assert.That(pseudo.AcceptSuggestion(), Is.True);
    Assert.That(TranslationSuggestions.NeedsReview(pseudo.Table, "Save", "fr"), Is.False);
  }

  [Test]
  public void Given_ATranslationProviderInTheSettings_When_SavedAndLoaded_Then_ItIsKept() {
    var path = Path.Combine(_root, "settings.json");
    new DesignerSettings { TranslationProvider = "pseudo" }.Save(path);
    Assert.That(DesignerSettings.Load(path).TranslationProvider, Is.EqualTo("pseudo"));
    new DesignerSettings().Save(path);
    Assert.That(File.ReadAllText(path), Does.Not.Contain("translationProvider"));
  }

  private string Png(string name, string icon = "Save", int size = 16) {
    var path = Path.Combine(_root, name);
    File.WriteAllBytes(path, DesignerIcons.Png(icon, size));
    return path;
  }

  [Test]
  public void Given_APngDroppedOntoTheGrid_Then_AnImageEntryWithAThumbnailIsAdded_AndLinkedOrEmbeddedAsChosen() {
    var (window, _) = this.Open();
    var png = this.Png("logo.png");

    Assert.That(window.DropFiles(new[] { png }), Is.True);
    var info = window.Table.Describe("logo")!;
    Assert.Multiple(() => {
      Assert.That(window.SelectedKey, Is.EqualTo("logo"));
      Assert.That(info.Type, Is.EqualTo(ResourceValueType.Image));
      Assert.That(window.Grid.Columns[1].ValueSelector(new ResourceRow("logo")), Is.EqualTo("Image, 16 × 16 PNG, linked"));
      Assert.That(ResourceThumbnails.Pixels(window.Table.GetEntry("logo")!, _root, 16)!.Any(p => p != 0), Is.True, "a thumbnail");
      Assert.That(window.DropFiles("not files"), Is.False);
    });

    window.EmbedFiles = true;
    window.DropFiles(new[] { this.Png("embedded.png", "Undo") });
    Assert.That(window.Save(), Is.True);
    var saved = File.ReadAllText(Path.Combine(_root, "Strings.resx"));
    Assert.Multiple(() => {
      Assert.That(saved, Does.Contain("<value>logo.png;System.Drawing.Bitmap, System.Drawing"), "linked by default");
      Assert.That(window.Table.GetEntry("embedded")!.MimeType, Is.EqualTo(ResxEntry.ByteArrayMimeType));
      Assert.That(window.Table.GetEntry("embedded")!.GetBytes(), Is.EqualTo(DesignerIcons.Png("Undo", 16)));
    });
  }

  [Test]
  public void Given_AMissingLinkedFile_Then_ItIsFlagged_AndRelinkFixesIt() {
    var (window, prompts) = this.Open();
    var png = this.Png("logo.png");
    window.AddFiles([png]);
    File.Move(png, Path.Combine(_root, "moved.png"));

    var missing = window.CellBackColor("logo", "");
    Assert.Multiple(() => {
      Assert.That(window.Table.Describe("logo")!.IsMissing, Is.True);
      Assert.That(missing, Is.Not.Null);
      Assert.That(window.Grid.Columns[3].TooltipSelector!(new ResourceRow("logo")), Does.Contain("missing"));
    });

    window.SelectCell("logo", "");
    prompts.Files.Enqueue([Path.Combine(_root, "moved.png")]);
    Assert.That(window.Relink(), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Table.Describe("logo")!.IsMissing, Is.False);
      Assert.That(window.Table.GetValue("logo"), Does.StartWith("moved.png;System.Drawing.Bitmap, System.Drawing"));
      Assert.That(window.CellBackColor("logo", ""), Is.Not.EqualTo(missing), "changed since save, no longer missing");
      Assert.That(window.OpenContainingFolder(), Is.True);
      Assert.That(prompts.OpenedFolders.Single(), Is.EqualTo(Path.GetFullPath(_root)));
    });
  }

  [Test]
  public void Given_AnIcoEntry_When_Selected_Then_AllItsSizesAreListed() {
    var (window, _) = this.Open();
    var ico = Path.Combine(_root, "app.ico");
    File.WriteAllBytes(ico, Icon(16, 32));
    window.AddFiles([ico]);
    window.SelectCell("app", "");

    var rows = window.Details.Rows.Where(r => r.Category == "Icon sizes").Select(r => r.Get()).ToList();
    Assert.Multiple(() => {
      Assert.That(rows, Is.EqualTo(new[] { "32 × 32, 32 bpp", "16 × 16, 32 bpp" }), "largest first");
      Assert.That(window.Table.Describe("app")!.Type, Is.EqualTo(ResourceValueType.Icon));
      Assert.That(window.Grid.Columns[1].ValueSelector(new ResourceRow("app")), Is.EqualTo("Icon, 32 × 32 ICO, 2 sizes, linked"));
    });
  }

  /// <summary>An ICO directory with one 32-bit entry per size; the image data is only a placeholder.</summary>
  private static byte[] Icon(params int[] sizes) {
    const int imageLength = 40;
    var data = new byte[6 + sizes.Length * (16 + imageLength)];
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(2), 1);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4), (ushort)sizes.Length);
    for (var i = 0; i < sizes.Length; ++i) {
      var entry = data.AsSpan(6 + i * 16, 16);
      entry[0] = entry[1] = (byte)sizes[i];
      System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(entry[4..], 1);
      System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(entry[6..], 32);
      System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(entry[8..], imageLength);
      System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(entry[12..], 6 + sizes.Length * 16 + i * imageLength);
    }

    return data;
  }

  [Test]
  public void Given_TypedValues_When_Edited_Then_TheyAreCheckedAndNormalized() {
    var neutral = Path.Combine(_root, "Settings.resx");
    var document = ResxDocument.CreateEmpty();
    document.Set(new ResxEntry("Retries", "3", TypeName: "System.Int32, mscorlib"));
    document.Set(new ResxEntry("Accent", "Blue", TypeName: "System.Drawing.Color, System.Drawing"));
    document.Save(neutral);
    var prompts = new ScriptedPrompts();
    var window = ResourceEditorWindow.Open(prompts, neutral);

    window.SelectCell("Retries", "");
    var retries = window.Details.Rows.Single(r => r.Name == "Neutral");
    Assert.Multiple(() => {
      Assert.That(retries.Editor, Is.EqualTo(PropertyGridEditor.Number));
      Assert.That(retries.Validate!("abc"), Does.Contain("not a Int32"));
      Assert.That(retries.Validate!("42"), Is.Null);
    });
    retries.Set!("42");
    Assert.That(window.Table.GetValue("Retries"), Is.EqualTo("42"));

    window.SelectCell("Accent", "");
    var accent = window.Details.Rows.Single(r => r.Name == "Neutral");
    Assert.Multiple(() => {
      Assert.That(accent.Editor, Is.EqualTo(PropertyGridEditor.Color));
      Assert.That(accent.Get(), Is.EqualTo("#0000FF"));
    });
    accent.Set!("#FF0000");
    Assert.That(window.Table.GetValue("Accent"), Is.EqualTo("Red"));
  }

  [Test]
  public void Given_TheGallery_When_On_Then_ItShowsOnlyImagesAndIcons_AndAGermanImageIsItsOwnValue() {
    var (window, prompts) = this.Open();
    window.AddFiles([this.Png("logo.png"), this.Png("banner.png", "Redo")]);
    window.Gallery = true;

    Assert.Multiple(() => {
      Assert.That(window.GalleryView.Items.Select(i => i.Text), Is.EqualTo(new[] { "logo", "banner" }));
      Assert.That(window.GalleryView.LargeImageList!.Count, Is.EqualTo(2));
      Assert.That(window.Grid.Visible, Is.False);
    });

    window.Gallery = false;
    window.SelectCell("logo", "de");
    prompts.Files.Enqueue([this.Png("logo-de.png", "Copy", 32)]);
    Assert.That(window.ReplaceFromFile(), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Table.Describe("logo", "de")!.Image, Is.EqualTo(new ResourceImageInfo("PNG", 32, 32)));
      Assert.That(window.Table.Describe("logo")!.Image, Is.EqualTo(new ResourceImageInfo("PNG", 16, 16)));
      Assert.That(window.Table.GetState("logo", "de"), Is.EqualTo(ResourceCellState.Translated));
    });

    prompts.SaveFile = Path.Combine(_root, "export.png");
    Assert.That(window.ExportValue(), Is.True);
    Assert.That(File.ReadAllBytes(prompts.SaveFile), Is.EqualTo(DesignerIcons.Png("Copy", 32)));
  }

  [Test]
  public void Given_ThumbnailScaling_Then_TheImageIsCentredAndKeepsItsAspect() {
    // A 4×2 red image into a 4×4 box: rows 1 and 2 are red, rows 0 and 3 transparent.
    var red = unchecked((int)0xFFFF0000);
    var pixels = ResourceThumbnails.Fit(Enumerable.Repeat(red, 8).ToArray(), 4, 2, 4, 4);

    Assert.Multiple(() => {
      Assert.That(pixels[..4], Is.All.EqualTo(0));
      Assert.That(pixels[4..12], Is.All.EqualTo(red));
      Assert.That(pixels[12..], Is.All.EqualTo(0));
    });
  }

  #region Key rename across the code (#230)

  private const string CodeProgram = """
    namespace App;

    internal static class Program {
      public static string? Title => Strings.Greeting;
      public static string? ByName => Strings.GetString("Greeting");
      public static string? Other => Strings.Farewell;
    }
    """;

  private (ResourceEditorWindow Window, ScriptedPrompts Prompts, string Program) OpenWithCode() {
    File.WriteAllText(Path.Combine(_root, "App.csproj"), """
      <Project Sdk="Microsoft.NET.Sdk">
        <ItemGroup>
          <AdditionalFiles Include="Strings*.resx" />
        </ItemGroup>
      </Project>
      """);
    var program = Path.Combine(_root, "Program.cs");
    File.WriteAllText(program, CodeProgram);
    var neutral = this.Write("Strings.resx", ("Greeting", "Hello"), ("Farewell", "Bye"), ("Unused", "x"));
    this.Write("Strings.de.resx", ("Greeting", "Hallo"), ("Farewell", "Tschüss"));
    this.Write("Strings.fr.resx", ("Greeting", "Bonjour"));
    var prompts = new ScriptedPrompts();
    var scope = new WorkspaceCodeScope(Path.Combine(_root, "App.csproj"), new() {
      UseMSBuild = false,
      AdditionalAnalyzers = [typeof(global::NativeForms.Generators.ResxAccessorGenerator).Assembly.Location],
    });
    return (new ResourceEditorWindow(prompts, ResourceTable.Load(neutral), code: scope), prompts, program);
  }

  [Test]
  public async Task Given_AProject_When_AKeyIsRenamed_Then_EveryCultureAndEveryUseFollows_AndOneUndoTakesAllBack() {
    var (window, prompts, program) = this.OpenWithCode();

    var renamed = await window.RenameKeyTo("Greeting", "WelcomeText");
    var code = File.ReadAllText(program);
    var cultures = new[] { "", "de", "fr" }.Select(c => window.Table.GetValue("WelcomeText", c)).ToList();

    Assert.Multiple(() => {
      Assert.That(renamed, Is.True, string.Join(Environment.NewLine, prompts.Errors));
      Assert.That(cultures, Is.EqualTo(new[] { "Hello", "Hallo", "Bonjour" }));
      Assert.That(code, Does.Contain("Title => Strings.WelcomeText;"));
      Assert.That(code, Does.Contain("Strings.GetString(\"WelcomeText\")"));
      Assert.That(window.SelectedKey, Is.EqualTo("WelcomeText"));
    });

    window.Undo();
    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(program), Is.EqualTo(CodeProgram));
      Assert.That(window.Table.Keys, Does.Contain("Greeting").And.Not.Contain("WelcomeText"));
    });

    window.Redo();
    Assert.That(File.ReadAllText(program), Does.Contain("Strings.WelcomeText"));

    Assert.That(window.Save(), Is.True);
    var saved = new[] { "Strings.resx", "Strings.de.resx", "Strings.fr.resx" }.Select(f => ResxDocument.Load(Path.Combine(_root, f)).Contains("WelcomeText"));
    Assert.That(saved, Is.All.True, "every culture file is written with the new key");
  }

  [Test]
  public async Task Given_AProject_When_RenamedToAnExistingKey_Then_ItIsRefused_AndNeitherTableNorCodeChange() {
    var (window, prompts, program) = this.OpenWithCode();

    var renamed = await window.RenameKeyTo("Greeting", "Farewell");

    Assert.Multiple(() => {
      Assert.That(renamed, Is.False);
      Assert.That(prompts.Errors.Single(), Does.Contain("'Farewell' already exists"));
      Assert.That(window.Table.CanUndo, Is.False);
      Assert.That(File.ReadAllText(program), Is.EqualTo(CodeProgram));
    });
  }

  [Test]
  public async Task Given_AProject_Then_TheUsesColumnCountsUses_AndFindUsagesOpensThePickedOne() {
    var (window, prompts, program) = this.OpenWithCode();

    await window.RefreshUsagesAsync();
    window.SelectCell("Greeting", "");
    prompts.PickUsage = 1;
    var usages = await window.FindUsagesAsync();
    var uses = window.Grid.Columns.Single(c => c.HeaderText == "Uses");

    Assert.Multiple(() => {
      Assert.That(window.HasCode, Is.True);
      Assert.That(window.UsageCount("Greeting"), Is.EqualTo(2));
      Assert.That(window.UsageCount("Farewell"), Is.EqualTo(1));
      Assert.That(window.UsageCount("Unused"), Is.EqualTo(0));
      Assert.That(uses.ValueSelector(new ResourceRow("Unused")), Is.EqualTo("unused"));
      Assert.That(uses.ValueSelector(new ResourceRow("Greeting")), Is.EqualTo("2"));
      Assert.That(usages, Has.Count.EqualTo(2));
      Assert.That(prompts.ShownUsages, Is.SameAs(usages));
      Assert.That(prompts.OpenedCode.Single(), Is.EqualTo((program, 5)));
    });
  }

  [Test]
  public async Task Given_ACodeFileEditedElsewhere_When_TheRenameIsUndone_Then_ThatFileIsLeftAlone_AndNamed() {
    var (window, prompts, program) = this.OpenWithCode();
    Assert.That(await window.RenameKeyTo("Greeting", "WelcomeText"), Is.True);
    File.WriteAllText(program, "// edited in another editor");

    window.Undo();

    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(program), Is.EqualTo("// edited in another editor"));
      Assert.That(prompts.Errors.Single(), Does.Contain("Program.cs"));
      Assert.That(window.Table.Keys, Does.Contain("Greeting"));
    });
  }

  [Test]
  public void Given_NoProject_Then_ThereIsNoUsesColumn_AndRenameStaysInTheResx() {
    var (window, _) = this.Open();

    Assert.Multiple(() => {
      Assert.That(window.HasCode, Is.False);
      Assert.That(window.UsageCount("Save"), Is.Null);
      Assert.That(window.Grid.Columns.Select(c => c.HeaderText), Does.Not.Contain("Uses"));
      Assert.That(window.RenameKeyTo("Save", "Store").Result, Is.True);
    });
  }

  #endregion
}
