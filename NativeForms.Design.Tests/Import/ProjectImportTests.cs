using System.Xml.Linq;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class ProjectImportTests {
  private string _root = null!;
  private string Input => Path.Combine(_root, "Existing app");
  private string Output => Path.Combine(_root, "Converted");

  [SetUp]
  public void SetUp() {
    _root = Directory.CreateTempSubdirectory("nf-import-").FullName;
    Directory.CreateDirectory(this.Input);
  }

  [TearDown]
  public void TearDown() => Directory.Delete(_root, true);

  private string Write(string relative, string source) {
    var file = Path.Combine(this.Input, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllText(file, source);
    return file;
  }

  private const string Sdk = """
    <Project Sdk="Microsoft.NET.Sdk.WindowsDesktop">
      <PropertyGroup>
        <TargetFramework>net8.0-windows</TargetFramework>
        <UseWindowsForms>true</UseWindowsForms>
        <OutputType>WinExe</OutputType>
      </PropertyGroup>
    </Project>
    """;

  [Test]
  public async Task Legacy_project_keeps_explicit_items_and_custom_build_steps() {
    var file = this.Write("Shop.csproj", """
      <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <Import Project="$(MSBuildToolsPath)\Microsoft.Common.props" />
        <PropertyGroup>
          <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
          <OutputType>WinExe</OutputType>
          <AssemblyName>Shop.App</AssemblyName>
          <RootNamespace>Client</RootNamespace>
          <ApplicationIcon>app.ico</ApplicationIcon>
          <ApplicationManifest>app.manifest</ApplicationManifest>
        </PropertyGroup>
        <ItemGroup>
          <Reference Include="System.Windows.Forms" />
          <Reference Include="System" />
          <Reference Include="System.Drawing" />
          <Reference Include="Newtonsoft.Json, Version=13.0.0.0"><HintPath>..\packages\Newtonsoft.Json.13.0.3\lib\net45\Newtonsoft.Json.dll</HintPath></Reference>
          <Compile Include="Properties\AssemblyInfo.cs" />
          <Compile Include="Home.cs" />
          <Compile Include="Home.Designer.cs"><DependentUpon>Home.cs</DependentUpon></Compile>
          <EmbeddedResource Include="Home.fr.resx" />
          <None Include="packages.config" />
        </ItemGroup>
        <Import Project="$(MSBuildToolsPath)\Microsoft.CSharp.targets" />
        <Import Project="custom.targets" Condition="Exists('custom.targets')" />
        <Target Name="MyTask" AfterTargets="Build" />
      </Project>
      """);
    this.Write("Properties/AssemblyInfo.cs", "[assembly: System.Reflection.AssemblyTitle(\"Shop\")]");
    this.Write("Home.cs", "partial class Home {}");
    this.Write("Home.Designer.cs", "partial class Home {}");
    this.Write("Home.fr.resx", "<root/>");
    this.Write("packages.config", """<packages><package id="Newtonsoft.Json" version="13.0.3" targetFramework="net48" /></packages>""");
    this.Write("obj/generated.cs", "broken");
    this.Write(".git/config", "private");
    var original = File.ReadAllBytes(file);

    var result = await ProjectImporter.ImportAsync(file, new() { OutputDirectory = this.Output });
    var xml = XElement.Load(result.EntryPoint);
    Assert.Multiple(() => {
      Assert.That(File.ReadAllBytes(file), Is.EqualTo(original));
      Assert.That(result.EntryPoint, Is.EqualTo(Path.Combine(this.Output, "Shop.csproj")));
      Assert.That(xml.Name, Is.EqualTo(XName.Get("Project")));
      Assert.That((string?)xml.Attribute("Sdk"), Is.EqualTo("Microsoft.NET.Sdk"));
      Assert.That(xml.Descendants("TargetFramework").Single().Value, Is.EqualTo("net10.0"));
      Assert.That(xml.Descendants("GenerateAssemblyInfo").Single().Value, Is.EqualTo("false"));
      Assert.That(xml.Descendants("EnableDefaultCompileItems").Single().Value, Is.EqualTo("false"));
      Assert.That(xml.Descendants("TargetFrameworkVersion"), Is.Empty);
      Assert.That(xml.Descendants("Reference"), Is.Empty);
      Assert.That(xml.Descendants("PackageReference").Select(p => (string?)p.Attribute("Include")),
        Is.EquivalentTo(new[] { "Newtonsoft.Json", "Hawkynt.NativeForms", "Hawkynt.NativeForms.Backends.Windows", "Hawkynt.NativeForms.Backends.Gtk", "Hawkynt.NativeForms.Backends.MacOS" }));
      Assert.That((string?)xml.Descendants("PackageReference").Single(p => (string?)p.Attribute("Include") == "Newtonsoft.Json").Attribute("Version"), Is.EqualTo("13.0.3"));
      Assert.That(xml.Descendants("ApplicationIcon").Single().Value, Is.EqualTo("app.ico"));
      Assert.That(xml.Descendants("ApplicationManifest").Single().Value, Is.EqualTo("app.manifest"));
      Assert.That(xml.Descendants("RootNamespace").Single().Value, Is.EqualTo("Client"));
      Assert.That(xml.Descendants("DependentUpon").Select(x => x.Value), Has.Exactly(2).EqualTo("Home.cs"));
      Assert.That(xml.Descendants("Import").Single().Attribute("Project")!.Value, Is.EqualTo("custom.targets"));
      Assert.That(xml.Descendants("Target").Single().Attribute("Name")!.Value, Is.EqualTo("MyTask"));
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => i.Item),
        Does.Contain("custom.targets").And.Contain("MyTask"));
      Assert.That(Directory.Exists(Path.Combine(this.Output, "obj")), Is.False);
      Assert.That(Directory.Exists(Path.Combine(this.Output, ".git")), Is.False);
    });
  }

  [TestCase("sln")]
  [TestCase("slnx")]
  public async Task Solutions_preserve_references_and_reimport_is_a_no_op(string format) {
    var file = this.Write("Client." + format, format == "slnx"
      ? """<Solution><Project Path="UI/UI.csproj" /><Project Path="Shared/Shared.csproj" /></Solution>"""
      : """
        Microsoft Visual Studio Solution File, Format Version 12.00
        # Visual Studio Version 17
        Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "UI", "UI\UI.csproj", "{190133A4-3FB1-4D0A-9868-83FBBB207E0B}"
        EndProject
        Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "Shared", "Shared\Shared.csproj", "{90D78857-46AF-4EF3-8BD4-42F153AD90A2}"
        EndProject
        Global
        EndGlobal
        """);
    this.Write("UI/UI.csproj", Sdk.Replace("</Project>", """<ItemGroup><ProjectReference Include="..\Shared\Shared.csproj" /></ItemGroup></Project>"""));
    this.Write("Shared/Shared.csproj", """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net48</TargetFramework></PropertyGroup></Project>""");
    var result = await ProjectImporter.ImportAsync(file);
    var app = result.Projects.Single(p => p.EndsWith("UI.csproj", StringComparison.Ordinal));
    var other = result.Projects.Single(p => p.EndsWith("Shared.csproj", StringComparison.Ordinal));
    var xml = XElement.Load(app);
    Assert.Multiple(() => {
      Assert.That(File.ReadAllBytes(result.EntryPoint), Is.EqualTo(File.ReadAllBytes(file)));
      Assert.That(xml.Descendants("UseWindowsForms"), Is.Empty);
      Assert.That(xml.Descendants("TargetFramework").Single().Value, Is.EqualTo("net10.0"));
      Assert.That(xml.Descendants("ProjectReference").Single().Attribute("Include")!.Value.Replace('\\', '/'), Is.EqualTo("../Shared/Shared.csproj"));
      Assert.That(File.ReadAllText(other), Does.Contain("net10.0").And.Not.Contain("Backends"));
      Assert.That(File.ReadAllText(Path.Combine(this.Input, "Shared", "Shared.csproj")), Does.Contain("net48"));
    });

    var stamp = File.GetLastWriteTimeUtc(app);
    var again = await ProjectImporter.ImportAsync(result.EntryPoint);
    Assert.That(again.AlreadyImported, Is.True);
    Assert.That(again.EntryPoint, Is.EqualTo(result.EntryPoint));
    Assert.That(File.GetLastWriteTimeUtc(app), Is.EqualTo(stamp));
  }

  [Test]
  public async Task A_type_of_a_referenced_project_named_like_a_toolkit_type_keeps_its_binding() {
    var file = this.Write("Suite.slnx", """<Solution><Project Path="App/App.csproj" /><Project Path="Docking/Docking.csproj" /></Solution>""");
    this.Write("App/App.csproj", Sdk.Replace("</Project>", """<ItemGroup><ProjectReference Include="..\Docking\Docking.csproj" /></ItemGroup></Project>"""));
    this.Write("Docking/Docking.csproj", Sdk.Replace("<OutputType>WinExe</OutputType>", ""));
    this.Write("Docking/DockContent.cs", """
      using System.Windows.Forms;
      namespace Suite.Docking {
        public enum DockState { Unknown, DockLeft }
        public class DockContent : Form { public string TabText { get; set; } }
      }
      """);
    this.Write("App/Document.cs", """
      using System.Windows.Forms;
      using Suite.Docking;
      namespace App {
        public class Document : DockContent {
          public Document() { TabText = "Notes"; Text = TabText; }
          public static bool Docked(DockState state) => state == DockState.DockLeft;
        }
      }
      """);

    var result = await ProjectImporter.ImportAsync(file, new() { OutputDirectory = this.Output });
    var sources = Directory.EnumerateFiles(this.Output, "*.cs", SearchOption.AllDirectories)
      .ToDictionary(f => Path.GetRelativePath(this.Output, f), File.ReadAllText);
    sources.Remove(Path.Combine("Docking", "WindowsFormsBehavior.cs")); // one per assembly, and this compiles both projects as one
    WinFormsConversionTests.Compile(sources);
    var document = File.ReadAllText(Path.Combine(this.Output, "App", "Document.cs"));
    Assert.That(document, Does.Contain("global::Suite.Docking.DockContent").And.Contain("global::Suite.Docking.DockState.DockLeft").And.Not.Contain("#if WINFORMS_ORIGINAL"));
    Assert.That(result.Report.Items.Where(i => i.Item is "DockState" or "DockContent").Select(i => i.Item), Is.EquivalentTo(new[] { "DockState", "DockContent" }));
    Assert.That(result.Report.Items.Where(i => i.File.EndsWith("Document.cs", StringComparison.Ordinal) && i.Outcome == MigrationOutcome.NeedsAttention),
      Is.Empty, "the check sees the converted referenced project, though the solution lists it later");
  }

  // The shape of dockpanelsuite (#666): one folder, two projects, each with its own item list.
  private void WriteSharedFolder() {
    static string Project(string items) => Sdk.Replace("<OutputType>WinExe</OutputType>", "<RootNamespace>Dock</RootNamespace><EnableDefaultItems>false</EnableDefaultItems>")
      .Replace("</Project>", $"<ItemGroup>{items}</ItemGroup></Project>");
    static string Strings(string ns) => $$"""
      namespace {{ns}} {
        internal class Strings {
          private static System.Resources.ResourceManager resourceMan;
          internal static System.Resources.ResourceManager ResourceManager => resourceMan ??= new System.Resources.ResourceManager("{{ns}}.Strings", typeof(Strings).Assembly);
          internal static string Close => ResourceManager.GetString("Close");
        }
      }
      """;
    const string resx = """<root><data name="Close" xml:space="preserve"><value>Close</value></data></root>""";
    this.Write("Dock.slnx", """<Solution><Project Path="UI/Core.csproj" /><Project Path="UI/Theme.csproj" /></Solution>""");
    this.Write("UI/Core.csproj", Project("""
      <Compile Include="Core\Strings.Designer.cs" /><Compile Include="Core\Pane.cs" /><EmbeddedResource Include="Core\Strings.resx" />
      """));
    this.Write("UI/Theme.csproj", Project("""
      <Compile Include="Old\Strings.Designer.cs" /><Compile Include="Old\OldPane.cs" /><Compile Include="New\NewPane.cs" />
      <EmbeddedResource Include="Old\Strings.resx" /><ProjectReference Include="Core.csproj" />
      """));
    this.Write("UI/Core/Strings.Designer.cs", Strings("Dock.Core"));
    this.Write("UI/Core/Strings.resx", resx);
    this.Write("UI/Core/Pane.cs", "using System.Windows.Forms; namespace Dock.Core { public class Pane : Panel { public string Tip => Strings.Close; } }");
    this.Write("UI/Old/Strings.Designer.cs", Strings("Dock.Old"));
    this.Write("UI/Old/Strings.resx", resx);
    this.Write("UI/Old/OldPane.cs", "using System.Windows.Forms; namespace Dock.Old { public class OldPane : Dock.Core.Pane { public string Old => Strings.Close; } }");
    this.Write("UI/New/NewPane.cs", "using System.Windows.Forms; using Dock.Old; namespace Dock.New { public class NewPane : OldPane { public string New => Strings.Close; } }");
    this.Write("UI/New/Unused.resx", resx);
  }

  [Test]
  public async Task Projects_that_share_a_folder_register_only_the_resources_they_include() {
    this.WriteSharedFolder();

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Dock.slnx"), new() { OutputDirectory = this.Output });
    string[] Items(string project, string item, string attribute) => [.. XElement.Load(Path.Combine(this.Output, "UI", project)).Descendants(item)
      .Select(e => (string?)e.Attribute(attribute)).OfType<string>().Select(p => p.Replace('\\', '/')).Order(StringComparer.Ordinal)];

    Assert.Multiple(() => {
      Assert.That(Items("Core.csproj", "AdditionalFiles", "Include"), Is.EqualTo(new[] { "Core/Strings.resx" }));
      Assert.That(Items("Core.csproj", "Compile", "Remove"), Is.EqualTo(new[] { "Core/Strings.Designer.cs" }));
      Assert.That(Items("Theme.csproj", "AdditionalFiles", "Include"), Is.EqualTo(new[] { "Old/Strings.resx" }));
      Assert.That(Items("Theme.csproj", "Compile", "Remove"), Is.EqualTo(new[] { "Old/Strings.Designer.cs" }));
      Assert.That(Items("Theme.csproj", "EmbeddedResource", "Remove"), Is.EqualTo(new[] { "Old/Strings.resx" }));
    });
  }

  [Test]
  public async Task A_generated_accessor_named_like_a_toolkit_type_is_qualified_where_a_using_imports_it() {
    this.WriteSharedFolder();

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Dock.slnx"), new() { OutputDirectory = this.Output });
    string Read(string file) => File.ReadAllText(Path.Combine(this.Output, "UI", file));

    Assert.Multiple(() => {
      Assert.That(Read("New/NewPane.cs"), Does.Contain("New => global::Dock.Old.Strings.Close"));
      Assert.That(Read("Old/OldPane.cs"), Does.Contain("Old => Strings.Close"), "its own namespace wins over the import");
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => $"{i.File}:{i.Line} {i.Item} {i.Detail}"), Is.Empty);
    });
  }

  [Test]
  public async Task Files_a_project_removes_from_its_build_stay_out_of_the_conversion() {
    const string designer = """
      namespace Shop {
        partial class Main {
          private void InitializeComponent() {
            this.Text = "Shop";
          }
        }
      }
      """;
    const string code = "using System.Windows.Forms; namespace Shop { public partial class Main : Form { public Main() { InitializeComponent(); } } }";
    this.Write("Shop.csproj", Sdk.Replace("</Project>", """<ItemGroup><Compile Remove="Utilities\Main\**" /><EmbeddedResource Remove="Utilities\Main\**" /></ItemGroup></Project>"""));
    foreach (var folder in new[] { "Main", "Utilities/Main" }) {
      this.Write(folder + "/Main.cs", code);
      this.Write(folder + "/Main.Designer.cs", designer);
      this.Write(folder + "/Main.resx", "<root/>");
    }

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Shop.csproj"), new() { OutputDirectory = this.Output });

    Assert.Multiple(() => {
      Assert.That(result.Forms, Is.EqualTo(new[] { Path.Combine(this.Output, "Main", "Main.Designer.cs") }));
      Assert.That(File.ReadAllText(Path.Combine(this.Output, "Utilities", "Main", "Main.cs")), Is.EqualTo(code));
      Assert.That(File.ReadAllText(Path.Combine(this.Output, "Utilities", "Main", "Main.Designer.cs")), Is.EqualTo(designer));
      Assert.That(result.Report.Items.Where(i => i.File.Contains("Utilities", StringComparison.Ordinal)), Is.Empty);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).Select(i => $"{i.File}:{i.Line} {i.Item} {i.Detail}"), Is.Empty);
      Assert.That(XElement.Load(result.EntryPoint).ToString().Replace('\\', '/'), Does.Not.Contain("Utilities/Main/Main"));
    });
  }

  [Test]
  public async Task The_resources_of_a_form_that_is_not_compiled_leave_the_build_with_it() {
    this.Write("Shop.csproj", Sdk.Replace("</Project>", """<ItemGroup><Compile Remove="Old\**" /></ItemGroup></Project>"""));
    this.Write("Program.cs", "class Program { static void Main() { } }");
    this.Write("Old/Main.cs", "using System.Windows.Forms; partial class Main : Form { }");
    this.Write("Old/Main.Designer.cs", "partial class Main { private void InitializeComponent() { } }");
    this.Write("Old/Main.resx", "<root/>");

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Shop.csproj"), new() { OutputDirectory = this.Output });
    var xml = XElement.Load(result.EntryPoint);

    Assert.Multiple(() => {
      Assert.That(xml.Descendants("EmbeddedResource").Select(e => ((string?)e.Attribute("Remove"))?.Replace('\\', '/')), Is.EqualTo(new[] { "Old/Main.resx" }));
      Assert.That(xml.Descendants("AdditionalFiles"), Is.Empty);
      Assert.That(result.Report.Items.Select(i => i.Item), Does.Contain("Old/Main.resx".Replace('/', Path.DirectorySeparatorChar)));
    });
  }

  [Test]
  public async Task The_resources_of_a_single_file_form_stay_with_it() {
    this.Write("Shop.csproj", """
      <Project><PropertyGroup><OutputType>WinExe</OutputType></PropertyGroup>
        <ItemGroup><Reference Include="System.Windows.Forms" /><Compile Include="Main.cs" /><EmbeddedResource Include="Main.resx" /></ItemGroup></Project>
      """);
    this.Write("Main.cs", """
      using System.Windows.Forms;
      public class Main : Form {
        private Button ok;
        public Main() { InitializeComponent(); }
        private void InitializeComponent() {
          this.ok = new Button();
          this.ok.Name = "ok";
          this.Controls.Add(this.ok);
        }
      }
      """);
    this.Write("Main.resx", "<root/>");

    var result = await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Shop.csproj"), new() { OutputDirectory = this.Output });

    Assert.Multiple(() => {
      Assert.That(result.Forms, Has.Count.EqualTo(1));
      Assert.That(result.Report.Items.Select(i => i.Detail), Has.None.Contains("Kept outside the build"));
      Assert.That(XElement.Load(result.EntryPoint).Descendants("AdditionalFiles").Select(e => (string?)e.Attribute("Include")), Is.EqualTo(new[] { "Main.resx" }));
    });
  }

  [TestCase("""<Project />""", "A.cs Sub/B.cs Sub/.git/C.cs", TestName = "No item list: every file")]
  [TestCase("""<Project Sdk="x" />""", "A.cs Sub/B.cs", TestName = "SDK defaults without hidden folders")]
  [TestCase("""<Project><ItemGroup><Compile Include="Sub\b.cs" /></ItemGroup></Project>""", "Sub/B.cs", TestName = "Explicit list, another case")]
  [TestCase("""<Project><ItemGroup><Compile Include="**\*.cs" Exclude="Sub\**;x.cs" /></ItemGroup></Project>""", "A.cs", TestName = "Pattern with Exclude")]
  [TestCase("""<Project><ItemGroup><Compile Include="?.cs" /></ItemGroup></Project>""", "A.cs", TestName = "A pattern stays in its folder")]
  [TestCase("""<Project Sdk="x"><ItemGroup><Compile Remove="Sub\*.cs" /><Compile Include="Sub\B.cs" /></ItemGroup></Project>""", "A.cs Sub/B.cs", TestName = "Removed, then included again")]
  [TestCase("""<Project Sdk="x"><ItemGroup Condition="'$(X)'=='1'"><Compile Remove="Sub\*.cs" /></ItemGroup></Project>""", "A.cs Sub/B.cs", TestName = "A conditional Remove does not count")]
  [TestCase("""<Project Sdk="x"><Target Name="T"><ItemGroup><Compile Remove="**" /></ItemGroup></Target></Project>""", "A.cs Sub/B.cs", TestName = "A target's items do not count")]
  [TestCase("""<Project><ItemGroup><Compile Include="A.cs" /><Compile Include="$(Extra)\*.cs" /></ItemGroup></Project>""", "A.cs Sub/B.cs Sub/.git/C.cs", TestName = "An unknown property may name any file")]
  [TestCase("""<Project Sdk="x"><PropertyGroup><DefaultItemExcludes>$(DefaultItemExcludes);Sub/**</DefaultItemExcludes></PropertyGroup></Project>""", "A.cs", TestName = "DefaultItemExcludes")]
  [TestCase("""<Project><ItemGroup><Compile Include="A.cs" /></ItemGroup><Import Project="more.props" /></Project>""", "A.cs Sub/B.cs", TestName = "Items of an imported file")]
  public void A_project_takes_the_files_its_item_lists_name(string project, string expected) {
    foreach (var file in new[] { "A.cs", "Sub/B.cs", "Sub/.git/C.cs" })
      this.Write(file, "");
    this.Write("more.props", """<Project><ItemGroup><Compile Include="$(MSBuildThisFileDirectory)Sub\B.cs" /></ItemGroup></Project>""");
    var files = ProjectConversion.Files(this.Input, default).ToList();
    var items = new ProjectItems(this.Input, XElement.Parse(project), files);

    Assert.That(files.Where(f => f.EndsWith(".cs", StringComparison.Ordinal) && items.Takes(f)).Select(f => Path.GetRelativePath(this.Input, f).Replace('\\', '/')),
      Is.EquivalentTo(expected.Split(' ')));
  }

  [Test]
  public void Default_sources_do_not_embed_the_resources_a_project_lists_itself() {
    foreach (var file in new[] { "A.cs", "A.resx", "B.resx" })
      this.Write(file, "");
    var files = ProjectConversion.Files(this.Input, default).ToList();
    var items = new ProjectItems(this.Input, XElement.Parse("""
      <Project Sdk="x"><PropertyGroup><EnableDefaultEmbeddedResourceItems>false</EnableDefaultEmbeddedResourceItems></PropertyGroup>
        <ItemGroup><EmbeddedResource Include="A.resx" /></ItemGroup></Project>
      """), files);

    Assert.That(files.Where(items.Takes).Select(f => Path.GetFileName(f)), Is.EqualTo(new[] { "A.cs", "A.resx" }));
  }

  [Test]
  public async Task In_place_makes_a_sibling_backup_and_preserves_a_second_run() {
    var original = this.Write("Ui.csproj", Sdk);
    this.Write("nested/Readme.txt", "keep");
    var result = await ProjectImporter.ImportAsync(original, new() { InPlace = true });
    Assert.That(result.EntryPoint, Is.EqualTo(original));
    Assert.That(result.BackupDirectory, Is.Not.Null);
    Assert.That(File.ReadAllText(Path.Combine(result.BackupDirectory!, "Ui.csproj")), Is.EqualTo(Sdk));
    Assert.That(File.ReadAllText(Path.Combine(result.BackupDirectory!, "nested/Readme.txt")), Is.EqualTo("keep"));
    var again = await ProjectImporter.ImportAsync(original, new() { InPlace = true });
    Assert.That(again.AlreadyImported, Is.True);
    Assert.That(again.BackupDirectory, Is.Null);
  }

  [Test]
  public async Task An_executable_without_a_manifest_gets_the_common_controls_and_dpi_manifest() {
    var file = this.Write("Shop.csproj", Sdk);
    var result = await ProjectImporter.ImportAsync(file, new() { OutputDirectory = this.Output });
    var xml = XElement.Load(result.EntryPoint);
    var manifest = Path.Combine(this.Output, "app.manifest");
    Assert.That(File.Exists(manifest), Is.True);
    XNamespace asm = "urn:schemas-microsoft-com:asm.v1";
    XNamespace windowsSettings = "http://schemas.microsoft.com/SMI/2016/WindowsSettings";
    var document = XElement.Load(manifest);
    Assert.Multiple(() => {
      Assert.That(xml.Descendants("ApplicationManifest").Single().Value, Is.EqualTo("app.manifest"));
      Assert.That(document.Descendants(asm + "assemblyIdentity").Any(e => (string?)e.Attribute("name") == "Microsoft.Windows.Common-Controls"
        && (string?)e.Attribute("version") == "6.0.0.0"), Is.True, "the themed common controls");
      Assert.That(document.Descendants(windowsSettings + "dpiAwareness").Single().Value, Does.StartWith("PerMonitorV2"));
      Assert.That(result.Report.Items.Any(i => i.Item == "app.manifest" && i.Outcome == MigrationOutcome.Adjusted), Is.True);
    });
  }

  [Test]
  public async Task A_converted_library_asks_for_the_event_behaviour_of_Windows_Forms() {
    var library = this.Write("Lib/Lib.csproj", Sdk.Replace("<OutputType>WinExe</OutputType>", ""));
    this.Write("Lib/Pane.cs", "using System.Windows.Forms; namespace Lib { public class Pane : UserControl { } }");
    var output = Path.Combine(_root, "LibOut");
    var result = await ProjectImporter.ImportAsync(library, new() { OutputDirectory = output, PackageVersion = "1.0.0.99999" });
    var code = File.ReadAllText(Path.Combine(output, "WindowsFormsBehavior.cs"));
    WinFormsConversionTests.Compile(new Dictionary<string, string> { ["WindowsFormsBehavior.cs"] = code, ["Pane.cs"] = File.ReadAllText(Path.Combine(output, "Pane.cs")) });
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("[ModuleInitializer]"), "a library has no Main");
      Assert.That(code, Does.Contain("SetDefaultControlBehavior(global::Hawkynt.NativeForms.ControlBehavior.WindowsForms)"));
      Assert.That(result.Report.Items.Count(i => i.Item == "WindowsFormsBehavior.cs" && i.Outcome == MigrationOutcome.Adjusted), Is.EqualTo(1));
    });
  }

  [TestCase("1.0.0.693", true)]
  [TestCase("1.0.0.692", false, Description = "the release of 2026-12-30, which has no switch")]
  [TestCase("1.0.0", false, Description = "no stamped version: the last released toolkit, which has no switch")]
  public async Task The_behaviour_file_follows_the_toolkit_the_importer_was_built_with(string built, bool written) {
    this.Write("Store.csproj", Sdk);
    this.Write("Main.cs", "using System.Windows.Forms; public class Main : Form { }");
    var toolkit = new ToolkitPackages(string.Join(' ', ToolkitPackages.Current.Built.Keys.Select(id => id + "=" + built)));

    await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Store.csproj"), new() { OutputDirectory = this.Output, Toolkit = toolkit });

    Assert.That(File.Exists(Path.Combine(this.Output, "WindowsFormsBehavior.cs")), Is.EqualTo(written));
  }

  [Test]
  public async Task Projects_that_list_their_sources_in_one_folder_compile_the_behaviour_each() {
    const string project = """
      <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><UseWindowsForms>true</UseWindowsForms><EnableDefaultCompileItems>false</EnableDefaultCompileItems>
      <TargetFramework>net8.0-windows</TargetFramework></PropertyGroup><ItemGroup><Compile Include="NAME.cs" /></ItemGroup></Project>
      """;
    foreach (var name in (string[])["A", "B"]) {
      this.Write($"{name}.csproj", project.Replace("NAME", name));
      this.Write($"{name}.cs", $"using System.Windows.Forms; public class {name} : UserControl {{ }}");
    }
    this.Write("Both.slnx", """<Solution><Project Path="A.csproj" /><Project Path="B.csproj" /></Solution>""");
    await ProjectImporter.ImportAsync(Path.Combine(this.Input, "Both.slnx"), new() { OutputDirectory = this.Output, PackageVersion = "1.0.0.99999" });
    foreach (var name in (string[])["A", "B"])
      Assert.That(XElement.Load(Path.Combine(this.Output, name + ".csproj")).Descendants("Compile").Count(c => (string?)c.Attribute("Include") == "WindowsFormsBehavior.cs"), Is.EqualTo(1), name);
  }

  [Test]
  public async Task A_project_on_a_toolkit_without_the_switch_is_told_that_the_behaviour_file_is_left_out_and_one_without_forms_is_not() {
    var app = this.Write("App/App.csproj", Sdk);
    this.Write("App/Main.cs", "using System.Windows.Forms; public class Main : Form { }");
    var plain = this.Write("Plain/Plain.csproj", Sdk);
    this.Write("Plain/Sum.cs", "public class Sum { }");
    var old = Path.Combine(_root, "Old");
    var none = Path.Combine(_root, "None");
    var released = await ProjectImporter.ImportAsync(app, new() { OutputDirectory = old, PackageVersion = "1.0.0.336" });
    var without = await ProjectImporter.ImportAsync(plain, new() { OutputDirectory = none, PackageVersion = "1.0.0.99999" });
    Assert.Multiple(() => {
      Assert.That(File.Exists(Path.Combine(old, "WindowsFormsBehavior.cs")), Is.False);
      Assert.That(File.Exists(Path.Combine(none, "WindowsFormsBehavior.cs")), Is.False);
      var entry = released.Report.Items.Single(i => i.Item == "WindowsFormsBehavior.cs");
      Assert.That(entry.Outcome, Is.EqualTo(MigrationOutcome.Adjusted));
      Assert.That(entry.Detail, Does.StartWith("Left out: Hawkynt.NativeForms 1.0.0.336"));
      Assert.That(without.Report.Items.Any(i => i.Item == "WindowsFormsBehavior.cs"), Is.False);
    });
  }

  [Test]
  public async Task A_library_or_a_project_with_its_own_manifest_file_gets_none_added() {
    var library = this.Write("Lib/Lib.csproj", Sdk.Replace("<OutputType>WinExe</OutputType>", ""));
    var app = this.Write("App/App.csproj", Sdk);
    this.Write("App/app.manifest", "<assembly/>");
    var libraryOutput = Path.Combine(_root, "LibOut");
    var appOutput = Path.Combine(_root, "AppOut");
    var libraryResult = await ProjectImporter.ImportAsync(library, new() { OutputDirectory = libraryOutput });
    var appResult = await ProjectImporter.ImportAsync(app, new() { OutputDirectory = appOutput });
    Assert.Multiple(() => {
      Assert.That(File.Exists(Path.Combine(libraryOutput, "app.manifest")), Is.False);
      Assert.That(XElement.Load(libraryResult.EntryPoint).Descendants("ApplicationManifest"), Is.Empty);
      Assert.That(File.ReadAllText(Path.Combine(appOutput, "app.manifest")), Is.EqualTo("<assembly/>"));
      Assert.That(XElement.Load(appResult.EntryPoint).Descendants("ApplicationManifest"), Is.Empty);
    });
  }

  [Test]
  public void Refuse_overlaps_existing_output_and_an_incomplete_source_before_writing() {
    var file = this.Write("Shop.csproj", Sdk);
    Directory.CreateDirectory(this.Output);
    var existing = Path.Combine(this.Output, "user.txt");
    File.WriteAllText(existing, "keep");
    Assert.ThrowsAsync<IOException>(() => ProjectImporter.ImportAsync(file, new() { OutputDirectory = this.Output }));
    Assert.ThrowsAsync<ArgumentException>(() => ProjectImporter.ImportAsync(file, new() { OutputDirectory = Path.Combine(this.Input, "nested") }));
    Assert.ThrowsAsync<ArgumentException>(() => ProjectImporter.ImportAsync(file, new() { InPlace = true, OutputDirectory = this.Output }));
    var invalid = this.Write("Broken.csproj", "<Project>");
    Assert.CatchAsync<Exception>(() => ProjectImporter.ImportAsync(invalid, new() { InPlace = true }));
    Assert.That(File.ReadAllText(existing), Is.EqualTo("keep"));
    Assert.That(File.ReadAllText(file), Is.EqualTo(Sdk));
    Assert.That(File.ReadAllText(invalid), Is.EqualTo("<Project>"));
  }

  [Test]
  public void In_place_never_overwrites_a_project_edited_during_conversion() {
    var file = this.Write("Shop.csproj", Sdk);
    var progress = new DuringConversion(() => File.AppendAllText(file, "<!-- user edit -->"));
    Assert.ThrowsAsync<IOException>(() => ProjectImporter.ImportAsync(file, new() { InPlace = true, Progress = progress }));
    Assert.That(File.ReadAllText(file), Is.EqualTo(Sdk + "<!-- user edit -->"));
  }

  private sealed class DuringConversion(Action action) : IProgress<string> {
    private int _calls;
    public void Report(string value) {
      if (++_calls == 2)
        action();
    }
  }

  [Test]
  public async Task A_project_can_refer_to_another_project_even_with_an_existing_cycle() {
    var app = this.Write("UI.csproj", Sdk.Replace("</Project>", """<ItemGroup><ProjectReference Include="Services/Services.csproj"/></ItemGroup></Project>"""));
    this.Write("Services/Services.csproj", """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><ProjectReference Include="../UI.csproj" /></ItemGroup></Project>""");
    var result = await ProjectImporter.ImportAsync(app);
    Assert.That(result.Projects, Has.Count.EqualTo(2));
    foreach (var project in result.Projects)
      Assert.That(XElement.Load(project).Descendants("ProjectReference").Count(), Is.EqualTo(1));
  }

  [Test]
  public void Cancellation_does_not_publish_a_partial_result() {
    var app = this.Write("Shop.csproj", Sdk);
    using var cancel = new CancellationTokenSource();
    cancel.Cancel();
    Assert.CatchAsync<OperationCanceledException>(() => ProjectImporter.ImportAsync(app, new() { OutputDirectory = this.Output }, cancel.Token));
    Assert.That(Directory.Exists(this.Output), Is.False);
  }

  private string WriteOutside(string relative, string source) {
    var file = Path.Combine(_root, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllText(file, source);
    return file;
  }

  private const string Library = """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net48</TargetFramework></PropertyGroup></Project>""";

  [Test]
  public async Task Projects_and_files_outside_the_selected_folder_are_pulled_in_and_reported() {
    var app = this.Write("App.csproj", Sdk.Replace("</Project>", """
      <ItemGroup>
        <ProjectReference Include="..\Library\Library.csproj" />
        <Compile Include="..\Common\Version.cs" Link="Version.cs" />
      </ItemGroup>
      <Import Project="..\Common\Shared.props" />
      </Project>
      """));
    this.Write("Main.cs", "class Main {}");
    this.WriteOutside("Library/Library.csproj", Library);
    this.WriteOutside("Library/Helper.cs", "class Helper {}");
    this.WriteOutside("Common/Version.cs", "class Version {}");
    this.WriteOutside("Common/Shared.props", "<Project />");
    this.WriteOutside("Common/Unused.txt", "not referenced");
    this.WriteOutside("Unrelated/Notes.txt", "not referenced");

    var result = await ProjectImporter.ImportAsync(app, new() { OutputDirectory = this.Output });
    var converted = Path.Combine(this.Output, "Existing app", "App.csproj");
    var library = Path.Combine(this.Output, "Library", "Library.csproj");
    var xml = XElement.Load(converted);
    Assert.Multiple(() => {
      Assert.That(result.EntryPoint, Is.EqualTo(converted));
      Assert.That(result.Projects, Is.EquivalentTo(new[] { converted, library }));
      Assert.That(File.ReadAllText(library), Does.Contain("net10.0"));
      Assert.That(File.Exists(Path.Combine(this.Output, "Library", "Helper.cs")), Is.True);
      Assert.That(File.Exists(Path.Combine(this.Output, "Common", "Version.cs")), Is.True);
      Assert.That(File.Exists(Path.Combine(this.Output, "Common", "Shared.props")), Is.True);
      Assert.That(File.Exists(Path.Combine(this.Output, "Common", "Unused.txt")), Is.False);
      Assert.That(Directory.Exists(Path.Combine(this.Output, "Unrelated")), Is.False);
      Assert.That(xml.Descendants("ProjectReference").Single().Attribute("Include")!.Value, Is.EqualTo("..\\Library\\Library.csproj"));
      Assert.That(File.ReadAllText(Path.Combine(this.Input, "App.csproj")), Does.Contain("net8.0-windows"));
      // Report paths stay relative to the folder of the converted entry point.
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.Adjusted && i.Detail.Contains("outside the selected folder", StringComparison.Ordinal))
        .Select(i => i.File.Replace('\\', '/')), Is.EquivalentTo(new[] { "../Library/Library.csproj", "../Common/Version.cs", "../Common/Shared.props" }));
      Assert.That(result.Report.Items.Select(i => i.File), Has.Some.EqualTo("App.csproj"));
    });

    var again = await ProjectImporter.ImportAsync(result.EntryPoint);
    Assert.That(again.AlreadyImported, Is.True);
  }

  [Test]
  public async Task A_solution_entry_outside_its_folder_is_imported_and_the_default_output_holds_both() {
    var name = "Client" + Guid.NewGuid().ToString("N")[..8];
    var file = this.Write(name + ".slnx", """<Solution><Project Path="../Outside/Outside.csproj" /></Solution>""");
    this.WriteOutside("Outside/Outside.csproj", Sdk);
    var result = await ProjectImporter.ImportAsync(file);
    // The common folder of both is the root of the copy; its default place is next to that folder.
    var output = Path.Combine(Path.GetDirectoryName(_root)!, name + ".NativeForms");
    try {
      Assert.Multiple(() => {
        Assert.That(result.EntryPoint, Is.EqualTo(Path.Combine(output, "Existing app", name + ".slnx")));
        Assert.That(result.Projects.Single(), Is.EqualTo(Path.Combine(output, "Outside", "Outside.csproj")));
        Assert.That(File.ReadAllText(result.Projects.Single()), Does.Contain("net10.0"));
      });
    } finally {
      Directory.Delete(output, true);
    }
  }

  [Test]
  public async Task Missing_and_framework_projects_and_missing_imports_are_removed_with_their_line() {
    var app = this.Write("App.csproj", Sdk.Replace("</Project>", """
      <ItemGroup>
        <ProjectReference Include="..\..\System.Windows.Forms\System.Windows.Forms.csproj" />
        <ProjectReference Include="..\Gone\Gone.csproj" />
        <ProjectReference Include="..\Tools\Build.msbuildproj" />
      </ItemGroup>
      <Import Project="..\..\pkg\Missing.props" />
      <Import Project="Optional.props" Condition="Exists('Optional.props')" />
      </Project>
      """));
    var result = await ProjectImporter.ImportAsync(app, new() { OutputDirectory = this.Output });
    var xml = XElement.Load(result.EntryPoint);
    var items = result.Report.Items.Where(i => i.File == "App.csproj").ToArray();
    Assert.Multiple(() => {
      Assert.That(xml.Descendants("ProjectReference"), Is.Empty);
      Assert.That(xml.Descendants("Import").Select(i => (string?)i.Attribute("Project")), Is.EqualTo(new[] { "Optional.props" }));
      Assert.That(items.Single(i => i.Detail.Contains("NativeForms replaces", StringComparison.Ordinal)).Outcome, Is.EqualTo(MigrationOutcome.Adjusted));
      var missing = items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Detail.Contains("does not exist", StringComparison.Ordinal)).ToArray();
      Assert.That(missing.Select(i => i.Item.Replace('\\', '/')),
        Is.EquivalentTo(new[] { "../Gone/Gone.csproj", "../Tools/Build.msbuildproj", "../../pkg/Missing.props" }));
      Assert.That(missing.Select(i => i.Line), Is.EquivalentTo(new[] { 9, 10, 12 }));
    });
  }

  [Test]
  public async Task In_place_keeps_a_project_outside_the_selected_folder_pointing_at_the_original() {
    var app = this.Write("App.csproj", Sdk.Replace("</Project>", """<ItemGroup><ProjectReference Include="..\Library\Library.csproj" /></ItemGroup></Project>"""));
    var library = this.WriteOutside("Library/Library.csproj", Library);
    var result = await ProjectImporter.ImportAsync(app, new() { InPlace = true });
    Assert.Multiple(() => {
      Assert.That(result.Projects, Is.EqualTo(new[] { app }));
      Assert.That(File.ReadAllText(library), Is.EqualTo(Library));
      Assert.That(XElement.Load(app).Descendants("ProjectReference").Single().Attribute("Include")!.Value, Is.EqualTo("..\\Library\\Library.csproj"));
      Assert.That(result.Report.Items.Single(i => i.Item.Replace('\\', '/') == "../Library/Library.csproj").Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
    });
    Directory.Delete(result.BackupDirectory!, true);
  }

  [Test]
  public async Task Item_paths_take_the_casing_of_the_files_on_disk() {
    var file = this.Write("Skin.csproj", """
      <Project ToolsVersion="15.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
        <PropertyGroup>
          <TargetFrameworkVersion>v4.8</TargetFrameworkVersion>
          <OutputType>Library</OutputType>
        </PropertyGroup>
        <ItemGroup>
          <Reference Include="System.Windows.Forms" />
          <Compile Include="Controls\MaterialCheckBox.cs"><SubType>Component</SubType></Compile>
          <Compile Include="home.cs"><SubType>Form</SubType></Compile>
          <Compile Include="Home.Designer.CS"><DependentUpon>HOME.cs</DependentUpon></Compile>
          <EmbeddedResource Include="HOME.resx" />
          <None Include="readme.TXT" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Controls/MaterialCheckbox.cs", "class MaterialCheckbox {}");
    this.Write("Home.cs", "partial class Home {}");
    this.Write("Home.designer.cs", "partial class Home {}");
    this.Write("Home.resx", "<root/>");
    this.Write("ReadMe.txt", "");
    var result = await ProjectImporter.ImportAsync(file, new() { OutputDirectory = this.Output });
    var xml = XElement.Load(result.EntryPoint);
    var fixes = result.Report.Items.Where(i => i.Detail.StartsWith("Matched to the file on disk", StringComparison.Ordinal)).ToArray();
    Assert.Multiple(() => {
      Assert.That(xml.Descendants("Compile").Select(c => (string?)c.Attribute("Include")),
        Is.EqualTo(new[] { "Controls\\MaterialCheckbox.cs", "Home.cs", "Home.designer.cs" }));
      Assert.That(xml.Descendants("EmbeddedResource").Single().Attribute("Include")!.Value, Is.EqualTo("Home.resx"));
      Assert.That(xml.Descendants("None").Single().Attribute("Include")!.Value, Is.EqualTo("ReadMe.txt"));
      Assert.That(xml.Descendants("DependentUpon").Select(d => d.Value), Is.EqualTo(new[] { "Home.cs", "Home.cs" }));
      Assert.That(fixes.Select(i => i.Item), Is.EquivalentTo(new[] { "Controls\\MaterialCheckBox.cs", "home.cs", "Home.Designer.CS", "HOME.cs", "HOME.resx", "readme.TXT" }));
      Assert.That(fixes.Select(i => i.Line), Is.EquivalentTo(new[] { 8, 9, 10, 10, 11, 12 }));
      Assert.That(fixes.Select(i => i.Outcome).Distinct(), Is.EqualTo(new[] { MigrationOutcome.Adjusted }));
    });
  }

  [Test]
  public async Task A_mixed_WinForms_and_WPF_project_drops_UseWpf_and_reports_the_WPF_parts() {
    var app = this.Write("Updater.csproj", Sdk.Replace("<UseWindowsForms>", "<UseWpf>true</UseWpf><UseWindowsForms>"));
    this.Write("Owner.cs", "using System;\nusing System.Windows;\nusing System.Windows.Interop;\nclass Owner { }\n");
    this.Write("Plain.cs", "using System.Windows.Forms;\nclass Plain { }\n");
    this.Write("Views/Prompt.xaml", "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" />");
    var result = await ProjectImporter.ImportAsync(app, new() { OutputDirectory = this.Output });
    var xml = XElement.Load(result.EntryPoint);
    var wpf = result.Report.Items.Where(i => i.Detail.Contains("#491", StringComparison.Ordinal)).ToArray();
    Assert.Multiple(() => {
      Assert.That(xml.Descendants().Where(e => e.Name.LocalName.Equals("UseWPF", StringComparison.OrdinalIgnoreCase)), Is.Empty);
      Assert.That(File.ReadAllText(Path.Combine(this.Output, "Owner.cs")), Does.Contain("using System.Windows.Interop;"));
      Assert.That(File.Exists(Path.Combine(this.Output, "Views", "Prompt.xaml")), Is.True);
      Assert.That(wpf.Select(i => (i.File.Replace('\\', '/'), i.Line, i.Item, i.Outcome)), Is.EquivalentTo(new[] {
        ("Updater.csproj", 4, "UseWpf", MigrationOutcome.NeedsAttention),
        ("Owner.cs", 2, "System.Windows", MigrationOutcome.NeedsAttention),
        ("Views/Prompt.xaml", 0, "XAML", MigrationOutcome.NeedsAttention),
      }));
    });
  }

  [Test]
  public async Task UseWpf_without_WPF_content_is_dropped() {
    var app = this.Write("Updater.csproj", Sdk.Replace("<UseWindowsForms>", "<UseWPF>true</UseWPF><UseWindowsForms>"));
    this.Write("Plain.cs", "using System.Windows.Forms;\nclass Plain { }\n");
    var result = await ProjectImporter.ImportAsync(app, new() { OutputDirectory = this.Output });
    Assert.That(XElement.Load(result.EntryPoint).Descendants("UseWPF"), Is.Empty);
    Assert.That(result.Report.Items.Single(i => i.Item == "UseWPF").Outcome, Is.EqualTo(MigrationOutcome.Adjusted));
  }

  [Test]
  public async Task Packages_that_cannot_restore_for_net10_are_removed_with_the_code_that_used_them() {
    var app = this.Write("Grid.csproj", Sdk.Replace("</Project>", """
      <ItemGroup>
        <PackageReference Include="C1.Win.FlexGrid" Version="8.0.20242.700" />
        <PackageReference Include="C1.Win.Ribbon" Version="8.0.20242.700" />
        <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
        <PackageReference Include="System.Management" />
        <PackageReference Include="Contoso.Data" />
      </ItemGroup>
      </Project>
      """));
    this.WriteOutside("Directory.Packages.props", """
      <Project><ItemGroup><PackageVersion Include="Contoso.Data" Version="2.1.0" /></ItemGroup></Project>
      """);
    this.Write("Main.cs", "using System;\nusing C1.Win.FlexGrid;\nclass Main { C1.Win.FlexGrid.C1FlexGrid grid; }\n");
    this.Write("Other.cs", "class Other { }\n");
    var result = await ProjectImporter.ImportAsync(app, new() { OutputDirectory = this.Output });
    var packages = XElement.Load(result.EntryPoint).Descendants("PackageReference")
      .ToDictionary(p => (string)p.Attribute("Include")!, p => (string?)p.Attribute("Version"));
    var items = result.Report.Items;
    Assert.Multiple(() => {
      Assert.That(packages.Keys, Does.Not.Contain("C1.Win.FlexGrid").And.Not.Contain("System.Management"));
      Assert.That(packages["Newtonsoft.Json"], Is.EqualTo("13.0.3"));
      Assert.That(packages["Contoso.Data"], Is.EqualTo("2.1.0"));
      Assert.That(items.Single(i => i.Item == "C1.Win.FlexGrid").Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
      Assert.That(items.Single(i => i.Item == "System.Management").Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
      Assert.That(items.Single(i => i.Item == "Contoso.Data").Outcome, Is.EqualTo(MigrationOutcome.Adjusted));
      var uses = items.Where(i => i.Detail.Contains("C1.Win.FlexGrid", StringComparison.Ordinal) && i.File == "Main.cs").ToArray();
      Assert.That(uses.Select(i => (i.Line, i.Item, i.Outcome)), Is.EqualTo(new[] { (2, "C1.Win", MigrationOutcome.NeedsAttention) }));
      Assert.That(uses[0].Detail, Does.Contain("C1.Win.FlexGrid, C1.Win.Ribbon").And.Contain("2 lines"));
    });
  }

  [Test]
  public async Task A_project_whose_conversion_stops_is_reported_and_left_as_it_was() {
    var file = this.Write("Client.slnx", """<Solution><Project Path="Good/Good.csproj" /><Project Path="Bad/Bad.csproj" /></Solution>""");
    this.Write("Good/Good.csproj", Sdk);
    var bad = this.Write("Bad/Bad.csproj", Sdk);
    const string Setting = """
      <SettingsFile xmlns="http://schemas.microsoft.com/VisualStudio/2004/01/settings"><Settings>
        <Setting Name="Last" Type="System.String" Scope="User"><Value Profile="(Default)">a</Value></Setting>
      </Settings></SettingsFile>
      """;
    // A.settings converts first; B's converted file already exists, so the conversion stops after writing A's.
    this.Write("Bad/A.settings", Setting);
    this.Write("Bad/B.settings", Setting);
    this.Write("Bad/B.NativeForms.cs", "// hand-written");
    var result = await ProjectImporter.ImportAsync(file, new() { OutputDirectory = this.Output });
    var stopped = result.Report.Items.Single(i => i.Item == nameof(IOException));
    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(Path.Combine(this.Output, "Good", "Good.csproj")), Does.Contain("net10.0"));
      Assert.That(File.ReadAllText(Path.Combine(this.Output, "Bad", "Bad.csproj")), Is.EqualTo(File.ReadAllText(bad)));
      Assert.That(File.Exists(Path.Combine(this.Output, "Bad", "A.NativeForms.cs")), Is.False);
      Assert.That(File.ReadAllText(Path.Combine(this.Output, "Bad", "B.NativeForms.cs")), Is.EqualTo("// hand-written"));
      Assert.That((stopped.File.Replace('\\', '/'), stopped.Outcome), Is.EqualTo(("Bad/Bad.csproj", MigrationOutcome.NeedsAttention)));
      Assert.That(stopped.Detail, Does.Contain("left as it was"));
    });
  }

  [Test]
  public async Task A_referenced_project_that_is_not_XML_is_reported_with_its_line() {
    var app = this.Write("App.csproj", Sdk.Replace("</Project>", """<ItemGroup><ProjectReference Include="Broken/Broken.csproj" /></ItemGroup></Project>"""));
    this.Write("Broken/Broken.csproj", "<Project>\n  <PropertyGroup>\n</Project>");
    var result = await ProjectImporter.ImportAsync(app, new() { OutputDirectory = this.Output });
    var broken = result.Report.Items.Single(i => i.Item == "XmlException");
    Assert.Multiple(() => {
      Assert.That(result.Projects, Is.EqualTo(new[] { Path.Combine(this.Output, "App.csproj") }));
      Assert.That((broken.File.Replace('\\', '/'), broken.Line, broken.Outcome), Is.EqualTo(("Broken/Broken.csproj", 3, MigrationOutcome.NeedsAttention)));
    });
  }

  [Test]
  public async Task An_FSharp_project_is_reported_instead_of_refused() {
    var fs = this.Write("Names.fsproj", Sdk);
    this.Write("Form1.fs", "module Form1\n");
    var result = await ProjectImporter.ImportAsync(fs, new() { OutputDirectory = this.Output });
    Assert.Multiple(() => {
      Assert.That(result.EntryPoint, Is.EqualTo(Path.Combine(this.Output, "Names.fsproj")));
      Assert.That(result.Projects, Is.Empty);
      Assert.That(File.ReadAllText(result.EntryPoint), Is.EqualTo(Sdk));
      Assert.That(result.Report.Items.Single().Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
      Assert.That(result.Report.Items.Single().File, Is.EqualTo("Names.fsproj"));
    });
  }

  [Test]
  public async Task A_project_that_references_WinForms_as_a_project_converts_as_WinForms() {
    // dotnet/winforms' own test apps set UseWindowsForms in a Directory.Build.props and reference the sources.
    var app = this.Write("Controls/Controls.csproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup><OutputType>WinExe</OutputType></PropertyGroup>
        <ItemGroup>
          <ProjectReference Include="..\..\System.Windows.Forms\System.Windows.Forms.csproj" />
          <ProjectReference Include="..\System.Windows.Forms.IntegrationTests.Common\System.Windows.Forms.IntegrationTests.Common.csproj" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Controls/Home.cs", "namespace App;\npartial class Home : System.Windows.Forms.Form {\n  public Home() { InitializeComponent(); }\n}\n");
    this.Write("Controls/Home.Designer.cs", """
      namespace App;
      partial class Home {
        private System.Windows.Forms.Button go;
        void InitializeComponent() {
          go = new System.Windows.Forms.Button();
          go.Text = "Go";
          Controls.Add(go);
        }
      }
      """);
    var result = await ProjectImporter.ImportAsync(app, new() { OutputDirectory = this.Output });
    var references = result.Report.Items.Where(i => i.Item.Contains("System.Windows.Forms", StringComparison.Ordinal)).ToDictionary(i => i.Item.Replace('\\', '/'), i => i.Outcome);
    Assert.Multiple(() => {
      Assert.That(result.Forms, Has.Count.EqualTo(1));
      Assert.That(references["../../System.Windows.Forms/System.Windows.Forms.csproj"], Is.EqualTo(MigrationOutcome.Adjusted));
      Assert.That(references["../System.Windows.Forms.IntegrationTests.Common/System.Windows.Forms.IntegrationTests.Common.csproj"], Is.EqualTo(MigrationOutcome.NeedsAttention));
    });
  }
}
