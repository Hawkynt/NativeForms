using System.Diagnostics;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#226: culture files grouped by base name, and the satellite assemblies the SDK builds from them.</summary>
[TestFixture]
internal sealed class ResxCultureSetTests {
  private string _root = null!;

  [SetUp]
  public void SetUp() {
    _root = Path.Combine(Path.GetTempPath(), "nf-resx-" + Guid.NewGuid().ToString("N")[..12]);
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

  [TestCase("Strings.resx", "Strings", null)]
  [TestCase("Strings.de.resx", "Strings", "de")]
  [TestCase("Strings.fr-CA.resx", "Strings", "fr-CA")]
  [TestCase("Strings.zh-Hans.resx", "Strings", "zh-Hans")]
  [TestCase("Main.Designer.resx", "Main.Designer", null)]
  [TestCase("My.Form.de-DE.resx", "My.Form", "de-DE")]
  [TestCase("Form1.Properties.resx", "Form1.Properties", null)]
  public void Given_FileName_When_Split_Then_BaseNameAndCultureAreRecognized(string file, string baseName, string? culture)
    => Assert.That(ResxCultureSet.Split(file), Is.EqualTo((baseName, culture)));

  [Test]
  public void Given_AFolder_When_Discovered_Then_FilesAreGroupedByBaseName() {
    foreach (var name in new[] { "Strings.resx", "Strings.de.resx", "Strings.fr-CA.resx", "MainForm.resx", "Other.txt" })
      File.WriteAllText(Path.Combine(_root, name), "<root/>");

    var sets = ResxCultureSet.Discover(_root);
    var strings = sets.Single(s => s.BaseName == "Strings");

    Assert.Multiple(() => {
      Assert.That(sets.Select(s => s.BaseName), Is.EqualTo(new[] { "MainForm", "Strings" }));
      Assert.That(strings.NeutralPath, Is.EqualTo(Path.Combine(_root, "Strings.resx")));
      Assert.That(strings.Cultures.Keys, Is.EqualTo(new[] { "de", "fr-CA" }));
      Assert.That(strings.PathOf("it"), Is.EqualTo(Path.Combine(_root, "Strings.it.resx")));
      Assert.That(ResxCultureSet.Of(Path.Combine(_root, "Strings.de.resx")).Cultures.Count, Is.EqualTo(2));
    });
  }

  [Test]
  [Category("Build")]
  public void Given_AGermanCultureFile_When_TheProjectIsBuilt_Then_ASatelliteAssemblyIsProduced() {
    File.WriteAllText(Path.Combine(_root, "App.csproj"), """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <TargetFramework>net10.0</TargetFramework>
          <OutputType>Library</OutputType>
          <ImplicitUsings>enable</ImplicitUsings>
        </PropertyGroup>
      </Project>
      """);
    var neutral = ResxDocument.CreateEmpty();
    neutral.SetValue("Greeting", "Hello");
    neutral.Save(Path.Combine(_root, "Strings.resx"));
    var german = ResxDocument.CreateEmpty();
    german.SetValue("Greeting", "Hallo");
    german.Save(Path.Combine(_root, "Strings.de.resx"));

    var (exitCode, output) = Dotnet(_root, "build", "-c", "Release", "--nologo", "-p:TreatWarningsAsErrors=true");

    Assert.That(exitCode, Is.Zero, output);
    Assert.That(File.Exists(Path.Combine(_root, "bin", "Release", "net10.0", "de", "App.resources.dll")), Is.True, output);
  }

  private static (int ExitCode, string Output) Dotnet(string workingDirectory, params string[] args) {
    var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet") {
      WorkingDirectory = workingDirectory,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
      UseShellExecute = false,
    };
    foreach (var arg in args)
      start.ArgumentList.Add(arg);
    start.Environment["DOTNET_NOLOGO"] = "1";
    start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
    start.Environment["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1";

    using var process = Process.Start(start)!;
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(TimeSpan.FromMinutes(4))) {
      process.Kill(entireProcessTree: true);
      return (-1, "dotnet build timed out");
    }

    return (process.ExitCode, stdout.Result + stderr.Result);
  }
}
