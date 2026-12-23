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

  protected Task<ProjectImportResult> Import(string entry = "Store.csproj", string? packageVersion = null)
    => ProjectImporter.ImportAsync(Path.Combine(this.Input, entry), new() { OutputDirectory = this.Output, PackageVersion = packageVersion });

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
