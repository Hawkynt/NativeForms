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
}
