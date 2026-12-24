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
    WinFormsConversionTests.Compile(sources);
    var document = File.ReadAllText(Path.Combine(this.Output, "App", "Document.cs"));
    Assert.That(document, Does.Contain("global::Suite.Docking.DockContent").And.Contain("global::Suite.Docking.DockState.DockLeft").And.Not.Contain("#if WINFORMS_ORIGINAL"));
    Assert.That(result.Report.Items.Where(i => i.Item is "DockState" or "DockContent").Select(i => i.Item), Is.EquivalentTo(new[] { "DockState", "DockContent" }));
    Assert.That(result.Report.Items.Where(i => i.File.EndsWith("Document.cs", StringComparison.Ordinal) && i.Outcome == MigrationOutcome.NeedsAttention),
      Is.Empty, "the check sees the converted referenced project, though the solution lists it later");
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
  public void Cancellation_and_traversal_do_not_publish_a_partial_result() {
    var file = this.Write("Client.slnx", """<Solution><Project Path="../Outside.csproj" /></Solution>""");
    File.WriteAllText(Path.Combine(_root, "Outside.csproj"), Sdk);
    Assert.ThrowsAsync<InvalidDataException>(() => ProjectImporter.ImportAsync(file, new() { OutputDirectory = this.Output }));
    var app = this.Write("Shop.csproj", Sdk);
    using var cancel = new CancellationTokenSource();
    cancel.Cancel();
    Assert.CatchAsync<OperationCanceledException>(() => ProjectImporter.ImportAsync(app, new() { OutputDirectory = this.Output }, cancel.Token));
    Assert.That(Directory.Exists(this.Output), Is.False);
  }
}
