namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#230: renaming a resource key across its culture files and the code that uses it.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class ResourceKeyRefactoringTests {
  private static readonly string _Generators = Path.Combine(AppContext.BaseDirectory, "NativeForms.Generators.dll");

  private const string Project = """
    <Project Sdk="Microsoft.NET.Sdk">
      <ItemGroup>
        <AdditionalFiles Include="Resources\Strings*.resx" />
      </ItemGroup>
    </Project>
    """;

  private const string Program = """
    namespace App;

    internal static class Program {
      public static string? Title => Strings.Greeting;
      public static string Key => Strings.Keys.Greeting;
      public static string? ByName => Strings.GetString("Greeting");
      public static string? Other => Strings.Farewell;
      public static string? Managed => new System.Resources.ResourceManager("App.Strings", typeof(Program).Assembly).GetString("Greeting");
      public static string Unrelated => "Greeting";
    }
    """;

  private string _root = null!;
  private string _project = null!;
  private string _program = null!;
  private string _neutral = null!;

  [SetUp]
  public void SetUp() {
    _root = Path.Combine(Path.GetTempPath(), "nf-rename-" + Guid.NewGuid().ToString("N")[..12]);
    _project = Write("App.csproj", Project);
    _program = Write("Program.cs", Program);
    _neutral = Resx("Strings.resx", ("Greeting", "Hello"), ("Farewell", "Bye"));
    Resx("Strings.de.resx", ("Greeting", "Hallo"), ("Farewell", "Tschüss"));
    Resx("Strings.fr.resx", ("Greeting", "Bonjour"));
  }

  [TearDown]
  public void TearDown() {
    try {
      Directory.Delete(_root, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }

  private string Write(string file, string text) {
    var path = Path.Combine(_root, file);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, text);
    return path;
  }

  private string Resx(string file, params (string Key, string Value)[] rows) {
    var document = ResxDocument.CreateEmpty();
    foreach (var (key, value) in rows)
      document.Set(ResxEntry.String(key, value));

    return this.Write(Path.Combine("Resources", file), document.ToText());
  }

  private Task<DesignWorkspace> Load() => DesignWorkspace.LoadAsync(_project, new() { UseMSBuild = false, AdditionalAnalyzers = [_Generators] });

  [Test]
  public async Task Given_TheAdHocWorkspace_Then_ItSeesTheProjectsResxFiles_AndTheGeneratedAccessorCompiles() {
    using var workspace = await Load();
    var compilation = await workspace.Project.GetCompilationAsync();

    Assert.Multiple(() => {
      Assert.That(workspace.Project.AdditionalDocuments.Select(d => Path.GetFileName(d.FilePath)), Is.EquivalentTo(new[] { "Strings.resx", "Strings.de.resx", "Strings.fr.resx" }));
      Assert.That(compilation!.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error && d.Location.SourceTree?.FilePath == _program), Is.Empty);
    });
  }

  [Test]
  public async Task Given_AKey_When_ItsUsesAreFound_Then_AccessorKeyConstantAndLookupsAreListed_AndNothingElse() {
    using var workspace = await Load();
    var table = ResourceTable.Load(_neutral);

    var usages = await ResourceKeyRefactoring.FindUsagesAsync(workspace.CurrentSolution, table, "Greeting");

    Assert.Multiple(() => {
      Assert.That(usages.Select(u => (u.Line, u.Kind)), Is.EqualTo(new[] {
        (4, ResourceKeyUsageKind.Accessor),
        (5, ResourceKeyUsageKind.KeyConstant),
        (6, ResourceKeyUsageKind.Lookup),
        (8, ResourceKeyUsageKind.Lookup),
      }), "a plain string \"Greeting\" is not a lookup");
      Assert.That(usages.All(u => u.File == _program), Is.True);
      Assert.That(usages[0].LineText, Does.StartWith("public static string? Title"));
    });
  }

  [Test]
  public async Task Given_ARename_When_Planned_Then_EveryUseChanges_AndTheProjectStillCompiles() {
    using var workspace = await Load();
    var table = ResourceTable.Load(_neutral);

    var rename = await ResourceKeyRefactoring.PlanRenameAsync(workspace.CurrentSolution, table, "Greeting", "WelcomeText");
    var text = rename.Files[_program];

    Assert.Multiple(() => {
      Assert.That(rename.Succeeded, Is.True, string.Join(Environment.NewLine, rename.Conflicts));
      Assert.That(rename.Usages, Has.Count.EqualTo(4));
      Assert.That(text, Does.Contain("Title => Strings.WelcomeText;"));
      Assert.That(text, Does.Contain("Key => Strings.Keys.WelcomeText;"));
      Assert.That(text, Does.Contain("Strings.GetString(\"WelcomeText\")"));
      Assert.That(text, Does.Contain(".GetString(\"WelcomeText\");"));
      Assert.That(text, Does.Contain("Unrelated => \"Greeting\";"));
      Assert.That(text, Does.Contain("Other => Strings.Farewell;"));
      Assert.That(rename.Originals[_program], Is.EqualTo(Program));
    });
  }

  [Test]
  public async Task Given_ANameThatExists_When_Planned_Then_ItIsRefused_AndNothingChanges() {
    using var workspace = await Load();
    var table = ResourceTable.Load(_neutral);

    var rename = await ResourceKeyRefactoring.PlanRenameAsync(workspace.CurrentSolution, table, "Greeting", "Farewell");

    Assert.Multiple(() => {
      Assert.That(rename.Succeeded, Is.False);
      Assert.That(rename.Conflicts.Single(), Does.Contain("'Farewell' already exists"));
      Assert.That(rename.Files, Is.Empty);
    });
  }

  [Test]
  public async Task Given_ANameWhoseAccessorWouldClash_When_Planned_Then_ItIsRefused() {
    using var workspace = await Load();
    var table = ResourceTable.Load(_neutral);

    // "Fare well" is a new key, but its accessor would be Fare_well; "GetString" is the lookup method itself.
    var clash = await ResourceKeyRefactoring.PlanRenameAsync(workspace.CurrentSolution, table, "Greeting", "GetString");
    var empty = await ResourceKeyRefactoring.PlanRenameAsync(workspace.CurrentSolution, table, "Greeting", " ");

    Assert.Multiple(() => {
      Assert.That(clash.Succeeded, Is.False);
      Assert.That(clash.Conflicts, Has.Some.Contains("Strings.GetString"));
      Assert.That(empty.Conflicts.Single(), Does.Contain("cannot be empty"));
    });
  }

  [Test]
  public async Task Given_ARenameStartedOnTheAccessorInCode_Then_TheKeyIsRenamedInEveryCultureFile_AndEveryUse() {
    using var workspace = await Load();
    var compilation = await workspace.Project.GetCompilationAsync();
    var accessor = compilation!.GetSymbolsWithName("Strings", Microsoft.CodeAnalysis.SymbolFilter.Type).OfType<Microsoft.CodeAnalysis.INamedTypeSymbol>().Single();

    var result = await DesignRename.RenameAsync(workspace.CurrentSolution, accessor.GetMembers("Greeting").Single(), "WelcomeText", null, CancellationToken.None);
    var cultures = new[] { "Strings.resx", "Strings.de.resx", "Strings.fr.resx" }.Select(f => Path.Combine(_root, "Resources", f)).ToList();

    Assert.Multiple(() => {
      Assert.That(result.Succeeded, Is.True, string.Join(Environment.NewLine, result.Conflicts));
      Assert.That(result.Files.Keys, Is.SupersetOf(cultures.Append(_program)));
      Assert.That(cultures.Select(f => ResxDocument.Parse(result.Files[f]).Find("WelcomeText")?.Value), Is.EqualTo(new[] { "Hello", "Hallo", "Bonjour" }));
      Assert.That(result.Files[_program], Does.Contain("Strings.GetString(\"WelcomeText\")"));
    });
  }

  [Test]
  public void Given_Keys_Then_TheAccessorNameFollowsTheGenerator() {
    Assert.Multiple(() => {
      Assert.That(ResourceKeyRefactoring.AccessorName("button1.Text"), Is.EqualTo("button1_Text"));
      Assert.That(ResourceKeyRefactoring.AccessorName("1st"), Is.EqualTo("_1st"));
      Assert.That(ResourceKeyRefactoring.AccessorName("class"), Is.EqualTo("@class"));
    });
  }

  [Test]
  public async Task Given_AnUnsavedRename_When_TheWorkspaceGetsTheNewResx_Then_TheRenamedCodeCompiles() {
    using var workspace = await Load();
    var table = ResourceTable.Load(_neutral);
    var rename = await ResourceKeyRefactoring.PlanRenameAsync(workspace.CurrentSolution, table, "Greeting", "WelcomeText");

    table.RenameKey("Greeting", "WelcomeText");
    workspace.UpdateText(_program, rename.Files[_program]);
    var known = workspace.UpdateAdditionalText(_neutral, table.Neutral.ToText());
    var unknown = workspace.UpdateAdditionalText(_program, "x");
    var compilation = await workspace.Project.GetCompilationAsync();

    Assert.Multiple(() => {
      Assert.That(known, Is.True);
      Assert.That(unknown, Is.False, "a code file is not an additional file");
      Assert.That(compilation!.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error && d.Location.SourceTree?.FilePath == _program), Is.Empty);
    });
  }

  [Test]
  public void Given_AdditionalFilesItems_Then_WildcardsAndPlainPathsAreExpanded() {
    this.Write("Other/Deep/Texts.resx", ResxDocument.CreateEmpty().ToText());
    this.Write("Notes.txt", "x");
    this.Write("Two.csproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <ItemGroup>
          <AdditionalFiles Include="Resources/Strings.resx;Notes.txt" />
          <AdditionalFiles Include="Other\**\*.resx" />
          <AdditionalFiles Include="$(Missing)\x.resx;Gone.txt" />
        </ItemGroup>
      </Project>
      """);

    var files = ProjectCatalog.AdditionalFiles(Path.Combine(_root, "Two.csproj")).Select(f => Path.GetRelativePath(_root, f).Replace('\\', '/'));

    Assert.That(files, Is.EquivalentTo(new[] { "Resources/Strings.resx", "Notes.txt", "Other/Deep/Texts.resx" }));
  }
}
