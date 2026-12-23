using System.Diagnostics;
using System.Xml.Linq;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>Real projects pinned in tests/import-corpus. No network or external builds in the ordinary unit suite.</summary>
[TestFixture, NonParallelizable]
internal sealed class ImportCorpusTests {
  [Test]
  public void A_mapping_change_names_the_project_file_and_item() {
    var changes = Differences(["Form.cs | Click | Mapped | 1"], ["Form.cs | Click | Fallback | 1"]);
    Assert.That(changes, Is.EqualTo(new[] { "- Form.cs | Click | Mapped | 1", "+ Form.cs | Click | Fallback | 1" }));
  }

  [Test]
  public void A_compatibility_note_does_not_count_a_mapped_statement_twice_or_hide_a_fallback() {
    var rows = ReportRows([
      new("Main.cs", 15, "button.Click", MigrationOutcome.Mapped, "Hooked"),
      new("Main.cs", 15, "button.Click", MigrationOutcome.Adjusted, "Compatibility helper"),
      new("Main.cs", 16, "button.Click", MigrationOutcome.Adjusted, "Changed handler"),
      new("Main.cs", 16, "button.Click", MigrationOutcome.Fallback, "Unsupported"),
    ]);
    Assert.That(rows, Is.EquivalentTo(new[] { "Main.cs | button.Click | Mapped", "Main.cs | button.Click | Adjusted", "Main.cs | button.Click | Fallback" }));
  }

  private static string[] Differences(string[] expected, string[] actual) =>
    [.. expected.Except(actual).Select(row => "- " + row), .. actual.Except(expected).Select(row => "+ " + row)];

  [TestCase("matching", "samples/upgrades/matching-game-netframework/winforms/cs/MatchingGame.sln", 1)]
  [TestCase("grid", "samples/windowsforms/datagridview/CSWinFormDataGridView/CSWinFormDataGridView.csproj", 5)]
  [TestCase("control", "winforms/pkg/Microsoft.Dotnet.WinForms.ProjectTemplates/content/WinFormsControlLibrary-CSharp/net6.0/Company.ControlLibrary1.csproj", 1)]
  [TestCase("wpf", "WPF-Samples/Getting Started/HelloWorld/HelloWorld.csproj", 1)]
  [TestCase("layout", "WPF-Samples/Getting Started/SimpleLayout/SimpleLayout.csproj", 1)]
  [TestCase("maui", "maui-samples/10.0/Apps/Calculator/src/Calculator/Calculator.csproj", 1)]
  [TestCase("winui", "WindowsAppSDK-Samples/Samples/AppLifecycle/RestartRegistration/cs-winui-packaged/cs-winui-packaged.csproj", 6)]
  [TestCase("web", "AspNetDocs/aspnet/config-builder/MyConfigBuilders/Default.aspx", 1)]
  public async Task Pinned_project_builds_opens_and_renders(string sample, string source, int expectedForms) {
    var corpus = Environment.GetEnvironmentVariable("NATIVEFORMS_CORPUS");
    if (string.IsNullOrEmpty(corpus))
      Assert.Ignore("Run tests/import-corpus/run.py to fetch the pinned sources and run the corpus.");

    var packages = Environment.GetEnvironmentVariable("NATIVEFORMS_CORPUS_PACKAGES");
    var version = Environment.GetEnvironmentVariable("NATIVEFORMS_CORPUS_VERSION");
    if (string.IsNullOrEmpty(packages) || string.IsNullOrEmpty(version))
      Assert.Fail("Run tests/import-corpus/run.py: it packs the toolkit from this tree for the converted projects.");

    var output = Directory.CreateDirectory(Path.Combine(corpus, "artifacts", sample)).FullName;
    using var scratch = new ScratchFolder();
    TreePackages(scratch.Path, packages!);
    var converted = scratch.File("converted");
    var result = await ProjectMigration.RunAsync(new(Path.Combine(corpus, "sources", source), converted, PackageVersion: version));
    var project = result.Project;
    File.Copy(result.ReportPath, Path.Combine(output, "report.json"), overwrite: true);
    Assert.That(result.Built, Is.True, project.Report.ToMarkdown());
    Assert.That(project.Forms, Has.Count.EqualTo(expectedForms), project.Report.ToMarkdown());

    var rows = ReportRows(project.Report.Items);
    foreach (var form in project.Forms.Order(StringComparer.Ordinal)) {
      var prompts = new SmokePrompts();
      var window = new DesignerWindow(prompts, ToolkitCatalog.Catalog, loadProjectCatalogs: false);
      Assert.That(window.Open(form), Is.True, string.Join(Environment.NewLine, prompts.Errors));
      var relative = Path.GetRelativePath(converted, form).Replace('\\', '/');
      var surface = window.Surface!;
      Assert.That(surface.History.Document.Diagnostics, Is.Empty, relative);
      var scene = surface.Scene;
      foreach (var component in surface.History.Document.Components) {
        Assert.That(scene.Find(component.Name), Is.Not.TypeOf<DesignPlaceholder>(), $"{relative}: {component}");
        var type = component.TypeName.Split('.').Last();
        rows.Add($"{relative} | component | {type}");
        if (sample is "matching" or "grid" or "control") {
          var mapping = WinFormsMapping.Default;
          foreach (var property in component.Properties)
            if (mapping.FindProperty(type, property.Name) is { } member)
              rows.Add($"{relative} | {type}.{member.Source} | {member.Kind}");
          foreach (var binding in component.Events)
            if (mapping.FindEvent(type, binding.Name) is { } member)
              rows.Add($"{relative} | {type}.{member.Source} | {member.Kind}");
        }
      }

      var png = (byte[])surface.Commands.Execute("form.render").Value!;
      var (width, height, _) = ImageDecoder.DecodePng(png);
      Assert.That((width, height), Is.EqualTo((scene.Root.Width, scene.Root.Height)));
      var snapshot = Path.Combine(output, relative.Replace('/', '_') + ".png");
      File.WriteAllBytes(snapshot, png);
      window.Close();
      if (Environment.GetEnvironmentVariable("NATIVEFORMS_NATIVE_SMOKE") == "1")
        await NativeScreenshot(form, snapshot);
    }

    var actual = rows.GroupBy(row => row).Select(group => $"{group.Key} | {group.Count()}").Order(StringComparer.Ordinal).ToArray();
    File.WriteAllLines(Path.Combine(output, "actual.txt"), actual);
    var baseline = Path.Combine(corpus, "baselines", sample + ".txt");
    var changes = Differences(File.Exists(baseline) ? File.ReadAllLines(baseline) : [], actual);
    Assert.That(changes, Is.Empty, $"{sample} migration changed. Review artifacts/{sample}/actual.txt.\n" + string.Join('\n', changes.Take(12)));
  }

  /// <summary>
  /// Restores the converted projects above <paramref name="folder"/> with the NativeForms packages packed from this
  /// tree, never the published ones: a member mapped in this tree compiles before it is released.
  /// Other packages still come from nuget.org.
  /// </summary>
  private static void TreePackages(string folder, string packages) {
    var config = new XElement("configuration",
      new XElement("config", Add("globalPackagesFolder", Path.Combine(packages, "cache"))),
      new XElement("packageSources", new XElement("clear"),
        Add("tree", Path.Combine(packages, "feed")), Add("nuget.org", "https://api.nuget.org/v3/index.json")),
      new XElement("packageSourceMapping",
        Source("tree", "Hawkynt.NativeForms*"), Source("nuget.org", "*")));
    config.Save(Path.Combine(folder, "NuGet.config"));

    static XElement Add(string key, string value)
      => new("add", new XAttribute("key", key), new XAttribute("value", value));
    static XElement Source(string key, string pattern)
      => new("packageSource", new XAttribute("key", key),
        new XElement("package", new XAttribute("pattern", pattern)));
  }

  // Compare source operations. A mapped statement can have an extra shim note at the same
  // location. Keep every fallback and manual action. Platform analyzer output stays in report.json.
  private static List<string> ReportRows(IEnumerable<MigrationItem> items) {
    var rows = new List<string>();
    foreach (var group in items.Where(i => i.Item != "CA1416").GroupBy(i => (i.File, i.Line, i.Item))) {
      var mapped = group.Any(i => i.Outcome == MigrationOutcome.Mapped);
      foreach (var item in group)
        if (!mapped || item.Outcome != MigrationOutcome.Adjusted)
          rows.Add($"{item.File} | {item.Item} | {item.Outcome}".Replace('\\', '/'));
    }

    return rows;
  }

  private static async Task NativeScreenshot(string form, string snapshot) {
    var file = Path.Combine(Path.GetDirectoryName(form)!, "capture-" + Guid.NewGuid().ToString("N") + ".png");
    var info = new ProcessStartInfo("dotnet") {
      ArgumentList = { Path.Combine(TestContext.CurrentContext.TestDirectory, "Hawkynt.NativeForms.Designer.dll"), "--smoke", form },
      Environment = { ["NATIVEFORMS_SMOKE_PNG"] = file },
      UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
    };
    using var process = Process.Start(info)!;
    var stdout = process.StandardOutput.ReadToEndAsync();
    var stderr = process.StandardError.ReadToEndAsync();
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
    try {
      await process.WaitForExitAsync(timeout.Token);
    } catch (OperationCanceledException) {
      process.Kill(entireProcessTree: true);
      throw;
    }

    Assert.That(process.ExitCode, Is.Zero, await stdout + await stderr);
    Assert.That(File.Exists(file), Is.True, form);
    var (width, height, _) = ImageDecoder.DecodePng(File.ReadAllBytes(file));
    Assert.That(width > 0 && height > 0, Is.True);
    File.Copy(file, snapshot, overwrite: true);
  }
}
