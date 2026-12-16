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

  protected Task<ProjectImportResult> Import(string entry = "Store.csproj")
    => ProjectImporter.ImportAsync(Path.Combine(this.Input, entry), new() { OutputDirectory = this.Output });

  protected const string WinFormsProject = """
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <UseWindowsForms>true</UseWindowsForms>
        <TargetFramework>net8.0-windows</TargetFramework>
      </PropertyGroup>
    </Project>
    """;
}
