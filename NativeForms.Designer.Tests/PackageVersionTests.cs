using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>
/// #1185: the build number a release stamps into each package. The designer package carries the importer, the toolkit and the
/// backends, so a change anywhere gives it a new number; nuget.org keeps the old package under a number it already has.
/// </summary>
[TestFixture]
internal sealed class PackageVersionTests {
  private const string _Versioner = ".github/workflows/scripts/version.pl";
  private const string _Designer = "NativeForms.Designer/NativeForms.Designer.csproj";
  private const string _Core = "NativeForms.Core/NativeForms.Core.csproj";

  private static string RepositoryRoot() {
    var folder = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (!File.Exists(Path.Combine(folder.FullName, "NativeForms.sln")))
      folder = folder.Parent!;
    return folder.FullName;
  }

  private static string Run(string folder, string program, params string[] arguments) {
    var start = new ProcessStartInfo(program, arguments) { WorkingDirectory = folder, RedirectStandardOutput = true, RedirectStandardError = true };
    // The throwaway repository takes nothing from the machine's git settings (signing, hooks, line ends).
    start.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(folder, "none");
    start.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
    foreach (var role in new[] { "AUTHOR", "COMMITTER" }) {
      start.Environment[$"GIT_{role}_NAME"] = "Test";
      start.Environment[$"GIT_{role}_EMAIL"] = "test@example.invalid";
    }

    using var process = Process.Start(start)!;
    var errors = process.StandardError.ReadToEndAsync();
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    Assert.That(process.ExitCode, Is.Zero, errors.Result);
    return output;
  }

  private static void Commit(string folder, string file) {
    var path = Path.Combine(folder, file);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.AppendAllText(path, "// change\n");
    Run(folder, "git", "add", "-A");
    Run(folder, "git", "commit", "-q", "-m", "* " + file);
  }

  /// <summary>The build number of each project, by its path, as the release stamps it.</summary>
  private static Dictionary<string, int> Numbers(string folder) {
    var root = new DirectoryInfo(folder).FullName.Replace('\\', '/');
    return Run(folder, "perl", _Versioner, "--list").Split('\n', StringSplitOptions.RemoveEmptyEntries)
      .Select(static line => line.TrimEnd('\r').Split('\t'))
      .ToDictionary(p => p[0].Replace('\\', '/').Split(Path.GetFileName(root) + "/", 2)[1], static p => Version.Parse(p[1]).Revision);
  }

  [Test]
  public void Given_AChangeOutsideTheDesignersFolder_When_AReleaseNumbersThePackages_Then_TheDesignerGetsANewNumberAndUntouchedPackagesKeepTheirs() {
    var source = RepositoryRoot();
    using var scratch = new ScratchFolder();
    var folder = Directory.CreateDirectory(scratch.File("release")).FullName;
    foreach (var file in new[] { _Versioner, "Directory.Build.props", _Designer, _Core, "NativeForms.Flags/NativeForms.Flags.csproj" }) {
      Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, file))!);
      // In a tree a release has stamped already, the versions have their build number; version.pl reads those without one.
      File.WriteAllText(Path.Combine(folder, file), Regex.Replace(File.ReadAllText(Path.Combine(source, file)), @"(<Version>\d+\.\d+\.\d+)\.\d+(</Version>)", "$1$2"));
    }

    Run(folder, "git", "init", "-q");
    Commit(folder, "NativeForms.Designer/Program.cs");
    var before = Numbers(folder);

    foreach (var changed in new[] { "NativeForms.Core/Button.cs", "NativeForms.Design/Import/ProjectImporter.cs", "Directory.Build.targets" }) {
      Commit(folder, changed);
      var after = Numbers(folder);
      Assert.Multiple(() => {
        Assert.That(after[_Designer], Is.EqualTo(before[_Designer] + 1), changed);
        Assert.That(after[_Core], Is.EqualTo(before[_Core] + (changed.StartsWith("NativeForms.Core/", StringComparison.Ordinal) ? 1 : 0)), changed);
        Assert.That(after["NativeForms.Flags/NativeForms.Flags.csproj"], Is.EqualTo(before["NativeForms.Flags/NativeForms.Flags.csproj"]), changed);
      });
      before = after;
    }
  }
}
