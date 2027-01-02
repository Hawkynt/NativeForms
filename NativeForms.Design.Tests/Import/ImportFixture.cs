namespace Hawkynt.NativeForms.Design.Tests;

internal abstract class ImportFixture {
  private DirectoryInfo _root = null!;
  protected string Input => Path.Combine(_root.FullName, "Original");
  protected string Output => Path.Combine(_root.FullName, "Converted");

  [SetUp]
  public void CreateProjectDirectory() {
    _root = Directory.CreateTempSubdirectory("nf-import-");
    Directory.CreateDirectory(this.Input);
  }

  [TearDown]
  public void RemoveProjectDirectory() => _root.Delete(true);

  protected string Write(string path, string content) {
    var file = Path.Combine(this.Input, path);
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllText(file, content);
    return file;
  }

  protected string Read(string path) => File.ReadAllText(Path.Combine(this.Output, path));

  private static readonly string[] _toolkitIds = [
    "Hawkynt.NativeForms", "Hawkynt.NativeForms.Backends.Windows", "Hawkynt.NativeForms.Backends.Gtk", "Hawkynt.NativeForms.Backends.MacOS",
    "Hawkynt.NativeForms.WinForms", "Hawkynt.NativeForms.Charting", "Hawkynt.NativeForms.Diagrams", "Hawkynt.NativeForms.FastColoredTextBox",
    "Hawkynt.NativeForms.Charting.WinForms", "Hawkynt.NativeForms.Diagrams.WinForms",
  ];

  /// <summary>
  /// The toolkit as a release compiles it in (#1185), each package with a build number of its own. Imports here run with it:
  /// a test build has no stamped versions and would report every package that was never released.
  /// </summary>
  internal static ToolkitPackages Released { get; } = new(string.Join(' ', _toolkitIds.Select(static (id, i) => $"{id}=1.2.0.{700 + i}")));

  protected Task<ProjectImportResult> Import(string entry = "Store.csproj", string? packageVersion = null)
    => ProjectImporter.ImportAsync(Path.Combine(this.Input, entry), new() { OutputDirectory = this.Output, PackageVersion = packageVersion, Toolkit = Released });

  /// <summary>Package name and version of every reference in a converted project.</summary>
  protected Dictionary<string, string?> Packages(string project = "Store.csproj")
    => System.Xml.Linq.XElement.Parse(this.Read(project)).Descendants("PackageReference")
      .ToDictionary(p => (string)p.Attribute("Include")!, p => (string?)p.Attribute("Version"));

  protected const string WinFormsProject = """
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <UseWindowsForms>true</UseWindowsForms>
        <TargetFramework>net8.0-windows</TargetFramework>
      </PropertyGroup>
    </Project>
    """;
}
