namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>Code under <c>#if</c> is converted and checked with the constants its project is compiled with.</summary>
[TestFixture]
internal sealed class ConditionalCodeImportTests {
  private string _source = "";
  private string _destination = "";

  [SetUp]
  public void Prepare() {
    var root = Path.Combine(TestContext.CurrentContext.WorkDirectory, "conditional-code", Guid.NewGuid().ToString("N"));
    _source = Path.Combine(root, "source");
    _destination = Path.Combine(root, "converted");
    Directory.CreateDirectory(_source);
  }

  [TearDown]
  public void Remove() => Directory.Delete(Path.GetDirectoryName(_source)!, true);

  private void Write(string file, string text) {
    var path = Path.Combine(_source, file);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, text);
  }

  private static string Project(string properties = "", string items = "") => $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup><UseWindowsForms>true</UseWindowsForms><TargetFramework>net48</TargetFramework>{properties}</PropertyGroup>
      <ItemGroup>{items}</ItemGroup>
    </Project>
    """;

  private async Task<MigrationReport> Import(string entry) {
    var result = await ProjectImporter.ImportAsync(Path.Combine(_source, entry), new() { OutputDirectory = _destination });
    return result.Report;
  }

  private string Read(string file) => File.ReadAllText(Path.Combine(_destination, file));

  private const string Texts = """
    #if SHOP
    namespace Shop
    #else
    namespace Elsewhere
    #endif
    {
      internal class SR { public static string Title { get { return "Shop"; } } }
    }
    """;

  /// <summary>A resource class in a namespace a constant picks: the same name inside the framework is internal and is not meant.</summary>
  [Test]
  public async Task Given_ANamespaceUnderAConstant_When_Imported_Then_ItsClassIsFound() {
    this.Write("Shop.csproj", Project("<DefineConstants>$(DefineConstants);SHOP</DefineConstants>"));
    this.Write("SR.cs", Texts);
    this.Write("Main.cs", "using System.Windows.Forms;\nnamespace Shop { public class Main : Form { public Main() { Text = SR.Title; } } }");
    var report = await this.Import("Shop.csproj");
    Assert.Multiple(() => {
      Assert.That(report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", report.Items));
      Assert.That(this.Read("Main.cs"), Does.Contain("Text = SR.Title;").And.Not.Contain("#if"));
    });
  }

  [Test]
  public async Task Given_FormCodeUnderAConstant_When_Imported_Then_ItIsConverted() {
    this.Write("Shop.csproj", Project("<DefineConstants>SHOP;TRACE</DefineConstants>"));
    this.Write("Main.cs", """
      using System.Windows.Forms;
      namespace Shop {
        public class Main : Form {
      #if SHOP
          private readonly System.Windows.Forms.Button pay = new System.Windows.Forms.Button();
      #endif
      #if NETFRAMEWORK
          private readonly System.Windows.Forms.Button old = new System.Windows.Forms.Button();
      #endif
        }
      }
      """);
    await this.Import("Shop.csproj");
    Assert.That(this.Read("Main.cs"), Does.Not.Contain("System.Windows.Forms.Button pay").And.Contain("System.Windows.Forms.Button old"),
      "the converted project is no .NET Framework one, so that code is not compiled");
  }

  [Test]
  public async Task Given_AReferencedProjectWithItsOwnConstant_When_Imported_Then_ItsTypesAreFound() {
    this.Write("Store.slnx", """<Solution><Project Path="App/App.csproj" /><Project Path="Lib/Lib.csproj" /></Solution>""");
    this.Write("Lib/Lib.csproj", Project("<DefineConstants>SHOP</DefineConstants>"));
    this.Write("Lib/SR.cs", Texts.Replace("internal class", "public class"));
    this.Write("App/App.csproj", Project(items: """<ProjectReference Include="../Lib/Lib.csproj" />"""));
    this.Write("App/Main.cs", "using System.Windows.Forms;\nnamespace Shop { public class Main : Form { public Main() { Text = SR.Title; } } }");
    var report = await this.Import("Store.slnx");
    Assert.That(report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", report.Items));
  }

  /// <summary>The errors the converted C# files have with the given constants.</summary>
  private string[] Errors(params string[] symbols) {
    var options = Microsoft.CodeAnalysis.CSharp.CSharpParseOptions.Default.WithPreprocessorSymbols(symbols);
    var trees = Directory.GetFiles(_destination, "*.cs", SearchOption.AllDirectories)
      .Select(f => Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(File.ReadAllText(f), options, Path.GetFileName(f)));
    return [.. Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create("Converted", trees,
        [.. WinFormsConverter.Platform.Value, ImportDiagnostics.Toolkit, ImportDiagnostics.Compat], new(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary))
      .GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error && !d.GetMessage().Contains("Backends", StringComparison.Ordinal)).Select(d => d.ToString())];
  }

  [Test]
  public async Task Given_DebugCode_When_Imported_Then_BothBuildsOfTheConvertedProjectCompile() {
    this.Write("Shop.csproj", Project());
    this.Write("Main.cs", """
      using System;
      using System.Windows.Forms;
      namespace Shop {
        public class Main : Form {
          public Main() {
            Text = "Shop";
      #if DEBUG
            Text += " (debug)";
            MessageBox.Show(this, "debug", "Shop", MessageBoxButtons.YesNo, MessageBoxIcon.Asterisk);
            var flow = new System.Windows.Forms.TableLayoutPanel();
            Controls.Add(flow);
      #else
            Controls.Add(new System.Windows.Forms.TableLayoutPanel { ColumnCount = 2 });
      #endif
          }
        }
      }
      """);
    var report = await this.Import("Shop.csproj");
    var text = this.Read("Main.cs");
    Assert.Multiple(() => {
      Assert.That(text, Does.Not.Contain("System.Windows.Forms"));
      Assert.That(this.Errors(), Is.Empty);
      Assert.That(this.Errors("DEBUG"), Is.Empty);
      Assert.That(text.Split('\n').Count(l => l.StartsWith("#", StringComparison.Ordinal)), Is.EqualTo(3), text);
      Assert.That(report.Items.Where(i => i.File == "Main.cs" && i.Line == 10).Select(i => i.Detail), Has.Some.StartsWith("With DEBUG: "), string.Join("\n", report.Items));
    });
  }

  [Test]
  public async Task Given_NestedAndExclusiveBranches_When_Imported_Then_EachIsConverted() {
    this.Write("Shop.csproj", Project("<DefineConstants>FULL</DefineConstants>"));
    this.Write("Main.cs", """
      using System.Windows.Forms;
      namespace Shop {
        public class Main : Form {
      #if FULL
          private System.Windows.Forms.Button full = new System.Windows.Forms.Button();
      #if TRIAL || DEBUG
          private System.Windows.Forms.Label note = new System.Windows.Forms.Label();
      #endif
      #elif TRIAL
          private System.Windows.Forms.CheckBox trial = new System.Windows.Forms.CheckBox();
      #else
          private System.Windows.Forms.TextBox none = new System.Windows.Forms.TextBox();
      #endif
      #if NETFRAMEWORK && DEBUG
          private System.Windows.Forms.Panel old = new System.Windows.Forms.Panel();
      #endif
        }
      }
      """);
    await this.Import("Shop.csproj");
    var text = this.Read("Main.cs");
    Assert.Multiple(() => {
      foreach (var type in new[] { "Button", "Label", "CheckBox", "TextBox" })
        Assert.That(text, Does.Not.Contain("System.Windows.Forms." + type));
      Assert.That(text, Does.Contain("System.Windows.Forms.Panel old"), "no build of the converted project compiles it");
      foreach (var symbols in new string[][] { ["FULL"], ["FULL", "TRIAL"], ["FULL", "DEBUG"], ["TRIAL"], [] })
        Assert.That(this.Errors(symbols), Is.Empty, string.Join(",", symbols));
    });
  }

  /// <summary>An override only one build has needs a relay in the class, which the other build must not see.</summary>
  [Test]
  public async Task Given_AnOverrideInOneBranch_When_ItNeedsCodeOutside_Then_ThatCodeIsUnderTheSameCondition() {
    this.Write("Shop.csproj", Project());
    this.Write("Main.cs", """
      using System;
      using System.Windows.Forms;
      namespace Shop {
        public class Main : Form {
          public Main() { Text = "Shop"; }
      #if DEBUG
          protected override void OnHelpButtonClicked(System.ComponentModel.CancelEventArgs e) { Text = "help"; }
          protected override void OnInputLanguageChanged(InputLanguageChangedEventArgs e) { Text = "language"; }
          protected override void OnResizeBegin(EventArgs e) { Text = "resize"; }
      #endif
        }
      }
      """);
    await this.Import("Shop.csproj");
    Assert.Multiple(() => {
      Assert.That(this.Errors(), Is.Empty);
      Assert.That(this.Errors("DEBUG"), Is.Empty);
    });
  }

  /// <summary>Visual Basic the conversion kept is no C#, whatever the constants.</summary>
  [Test]
  public void Given_OriginalCodeTheImportKept_When_BuildsAreChosen_Then_NoneCompilesIt() {
    var files = new Dictionary<string, string> { ["A.cs"] = "class A {\n#if VISUALBASIC_ORIGINAL\n  Dim a\n#endif\n#if WINFORMS_ORIGINAL\n  int b;\n#endif\n#if NET48\n  int c;\n#endif\n}\n" };
    Assert.That(ConditionalCode.Builds(files, [], new(), "", default), Is.Empty);
  }

  /// <summary>An entry of shared code whose line number falls into a branch of the converted file is still reported once.</summary>
  [Test]
  public void Given_AnEntryBothBuildsHave_When_TheReportsAreMerged_Then_ItIsKeptOnce() {
    MigrationItem shared = new("A.cs", 3, "shared", MigrationOutcome.Adjusted, "both"), branch = new("A.cs", 3, "branch", MigrationOutcome.Adjusted, "debug only");
    var other = new MigrationReport();
    other.Add(shared);
    other.Add(branch);
    var files = new Dictionary<string, string> { ["A.cs"] = "class A {\n#if DEBUG\n  int a;\n#endif\n}\n" };
    var entries = ConditionalCode.Entries(other, new HashSet<MigrationItem> { shared }, new(["DEBUG"], [("DEBUG", true)]), [], files, files, default);
    Assert.That(entries.Select(e => (e.Item, e.Detail)), Is.EqualTo(new[] { ("branch", "With DEBUG: debug only") }));
  }

  [Test]
  public void Given_SharedLinesThatDiffer_When_Merged_Then_EachBuildReadsItsOwn() {
    const string own = "class A {\n  int one;\n#if X\n  Old x;\n#endif\n  int two;\n}\n";
    const string other = "class A {\n  int one;\n  int help;\n#if X\n  New x;\n#endif\n  long two;\n}\n";
    var merged = ConditionalCode.Merge(own, [], [(new(["X"], [("X", true)]), other)], default);
    Assert.That(merged, Is.EqualTo("class A {\n  int one;\n#if X\n  int help;\n#endif\n#if X\n  New x;\n#endif\n#if X\n  long two;\n#endif\n#if !X\n  int two;\n#endif\n}\n"));
  }

  [Test]
  public void Given_TextsWithoutACommonStructure_When_Merged_Then_ThereIsNoResult()
    => Assert.That(ConditionalCode.Merge("#if X\nOld x;\n#endif\n", [], [(new(["X"], [("X", true)]), "New x;\n")], default), Is.Null);
}
