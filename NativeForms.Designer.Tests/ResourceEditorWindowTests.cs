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
  public void Given_ASet_When_Opened_Then_KeyCommentNeutralAndACulturePerColumn() {
    var (window, _) = this.Open();

    Assert.Multiple(() => {
      Assert.That(window.Grid.Columns.Select(c => c.HeaderText).Take(3), Is.EqualTo(new[] { "Key", "Comment", "Neutral" }));
      Assert.That(window.Grid.Columns[3].HeaderText, Does.StartWith("de"));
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
      Assert.That(window.Grid.Columns[3].DisplayTextSelector!(new ResourceRow("Menu.Edit")), Is.EqualTo("Edit"), "a missing cell shows the neutral value it falls back to");
    });
  }

  [Test]
  public void Given_ACultureAdded_When_Saved_Then_ANewColumnAndAFileWithOnlyTheEditedEntries() {
    var (window, prompts) = this.Open();

    Assert.That(window.AddCulture("fr"), Is.True);
    Assert.That(window.ColumnCultures, Is.EqualTo(new[] { "de", "fr" }));
    Assert.That(window.Grid.Columns.Count, Is.EqualTo(5));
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
    Assert.That(window.RenameKey(), Is.True);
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
    Assert.That(window.Grid.Columns.Count, Is.EqualTo(3));

    window.Undo();
    Assert.That(window.ColumnCultures, Is.EqualTo(new[] { "de" }));
  }

  [Test]
  public void Given_WrapLongValues_When_On_Then_ValueColumnsWrapAndMultiLineRowsGrow() {
    var (window, _) = this.Open();
    window.SetCell("Open", "de", "Öffnen\nzweite Zeile");
    window.WrapValues = true;

    Assert.Multiple(() => {
      Assert.That(window.Grid.Columns.Skip(1).All(c => c.WrapText), Is.True);
      Assert.That(window.Grid.Columns[0].WrapText, Is.False);
      Assert.That(window.Grid.RowHeightSelector!(new ResourceRow("Open")), Is.GreaterThan(window.Grid.RowHeight));
      Assert.That(window.Grid.RowHeightSelector!(new ResourceRow("Save")), Is.Null);
    });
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
}
