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

  /// <summary>
  /// The core set runs on every change; the wide set (category <c>Wide</c>) covers every control family
  /// and runs on a schedule. A sample is a WinForms project when its member coverage counts.
  /// </summary>
  private static IEnumerable<TestCaseData> Samples() {
    yield return Core("matching", "samples/upgrades/matching-game-netframework/winforms/cs/MatchingGame.sln", winForms: true);
    yield return Core("grid", "samples/windowsforms/datagridview/CSWinFormDataGridView/CSWinFormDataGridView.csproj", winForms: true);
    yield return Core("control", "winforms/pkg/Microsoft.Dotnet.WinForms.ProjectTemplates/content/WinFormsControlLibrary-CSharp/net6.0/Company.ControlLibrary1.csproj", winForms: true);
    yield return Core("wpf", "WPF-Samples/Getting Started/HelloWorld/HelloWorld.csproj");
    yield return Core("layout", "WPF-Samples/Getting Started/SimpleLayout/SimpleLayout.csproj");
    yield return Core("maui", "maui-samples/10.0/Apps/Calculator/src/Calculator/Calculator.csproj");
    yield return Core("winui", "WindowsAppSDK-Samples/Samples/AppLifecycle/RestartRegistration/cs-winui-packaged/cs-winui-packaged.csproj");
    yield return Core("web", "AspNetDocs/aspnet/config-builder/MyConfigBuilders/Default.aspx");

    // Wide set: run weekly by import-corpus-wide.yml, one sample per control family and import feature.
    yield return Wide("controls", "winforms/src/test/integration/WinformsControlsTest/WinformsControlsTest.csproj"); // Every control family: menus, tool strips, MDI, dialogs, lists, trees, grids, charts, splitters, scrolling
    yield return Wide("charts", "winforms-datavisualization/sample/ChartSamples/ChartSamples.csproj"); // DataVisualization chart samples
    yield return Wide("docking", "dockpanelsuite/WinFormsUI.Docking.sln"); // MDI docking on .NET Framework 4.6.2 with a custom control library
    yield return Wide("localized", "AutoUpdater.NET/AutoUpdater.NET/AutoUpdater.NET.csproj"); // Forms in a multi-targeted library, localized into many cultures
    yield return Wide("darkui", "DarkUI/DarkUI.sln"); // Owner-drawn control library and its example
    yield return Wide("material", "MaterialSkin/MaterialSkin.sln"); // Owner-drawn themed controls and form inheritance
    yield return Wide("ookii", "ookii-dialogs-winforms/Ookii.Dialogs.WinForms.sln"); // Task, progress, credential and folder dialogs
    yield return Wide("fctb", "FastColoredTextBox/FastColoredTextBox.sln"); // A .NET Framework owner-drawn editor control and its sample forms
    yield return Wide("spyuo", "SpyUO/SpyUO.sln"); // .NET 1.x forms with InitializeComponent in the form file, a list view and a library
    yield return Wide("taskdialog", "samples/windowsforms/TaskDialogDemo/cs/TaskDialogDemo.csproj"); // TaskDialog
    yield return Wide("formatting", "samples/windowsforms/formatting-utility/cs/FormatUtility.csproj"); // Formatting utility
    yield return Wide("graphics", "samples/windowsforms/graphics/WinFormGraphics/WinFormGraphics.csproj"); // GDI+ drawing
    yield return Wide("framework", "samples/windowsforms/helloworld-links/FullFxApp/FullFxApp.csproj"); // .NET Framework project with linked sources
    yield return Wide("flexgrid", "samples/windowsforms/FlexGridShowcaseDemo/cs/FlexGridShowcaseDemo.csproj"); // Third-party grid suite
    yield return Wide("sudoku-vb", "samples/windowsforms/Sudoku/VB/sudoku/sudoku.vbproj"); // VB.NET
    yield return Wide("print", "docs-desktop/dotnet-desktop-guide/winforms/printing/snippets/overview/csharp/Sample_Print_Application.csproj"); // Printing
    yield return Wide("print-preview", "docs-desktop/dotnet-desktop-guide/winforms/printing/snippets/how-to-print-in-windows-forms-using-print-preview/csharp/Sample_print_winform_print_preview.csproj"); // Print preview
    yield return Wide("print-form", "docs-desktop/dotnet-desktop-guide/winforms/printing/snippets/how-to-print-windows-form/csharp/Sample_print_win_form1.csproj"); // Printing a form
    yield return Wide("print-text", "docs-desktop/dotnet-desktop-guide/winforms/printing/snippets/how-to-print-text-document/csharp/Sample_Print_Application.csproj"); // Printing a text document
    yield return Wide("invoke", "docs-desktop/dotnet-desktop-guide/winforms/controls/snippets/how-to-make-thread-safe-calls/cs/ThreadSafeCalls.csproj"); // Invoke and BackgroundWorker
    yield return Wide("async", "docs-desktop/dotnet-desktop-guide/winforms/forms/snippets/events/cs/AsyncEventHandlers.csproj"); // Async event handlers
    yield return Wide("binding", "docs-desktop/dotnet-desktop-guide/winforms/data/snippets/how-to-synchronize-multiple-controls/csharp/binding_control_example.csproj"); // BindingSource shared by several controls
    yield return Wide("binding-grid", "docs-desktop/dotnet-desktop-guide/winforms/data/snippets/work-with-data-grid/csharp/Navigate_data.csproj"); // Navigating data in a grid
    yield return Wide("binding-source", "docs-desktop/dotnet-desktop-guide/winforms/data/snippets/design-great-data-sources/csharp/binding_control_example.csproj"); // Data source design
    yield return Wide("painting", "docs-desktop/dotnet-desktop-guide/winforms/controls/snippets/custom-painting-drawing/cs/project.csproj"); // Custom painting
    yield return Wide("extend", "docs-desktop/dotnet-desktop-guide/winforms/controls-design/snippets/extend-existing/csharp/CustomControlProject.csproj"); // Extending an existing control
    yield return Wide("usercontrol", "docs-desktop/dotnet-desktop-guide/winforms/controls-design/snippets/how-to-create-usercontrol/csharp/UserControlProject.csproj"); // User control
    yield return Wide("usercontrol-guidelines", "docs-desktop/dotnet-desktop-guide/winforms/controls-design/snippets/usercontrol-guidelines/csharp/WinFormsProject1.csproj"); // User control guidelines
    yield return Wide("trackbar", "docs-desktop/dotnet-desktop-guide/samples/snippets/csharp/VS_Snippets_Winforms/System.Windows.Forms.FlashTrackBar/CS/Project.csproj"); // Owner-drawn control, legacy project
    yield return Wide("vertical-tabs", "docs-desktop/dotnet-desktop-guide/samples/snippets/csharp/VS_Snippets_Winforms/TabControl.RightAlignedTabs/CS/TestVerticalTabsCS.csproj"); // Owner-drawn tabs, legacy project
    yield return Wide("settings", "docs-desktop/dotnet-desktop-guide/samples/snippets/csharp/VS_Snippets_Winforms/ApplicationSettings.Create/CS/AppSettingsArchitectureProject.csproj"); // Application settings, legacy project
    yield return Wide("names-vb", "docs-desktop/dotnet-desktop-guide/winforms/get-started/snippets/create-app-visual-studio/vb/Names.vbproj"); // VB.NET

    static TestCaseData Core(string sample, string source, bool winForms = false)
      => new TestCaseData(sample, source, winForms).SetName($"Pinned_project_builds_opens_and_renders({sample})");
  }

  private static TestCaseData Wide(string sample, string source)
    => new TestCaseData(sample, source, true).SetCategory("Wide").SetName($"Pinned_project_builds_opens_and_renders({sample})");

  /// <summary>
  /// Converts, builds, opens and renders one pinned project and compares every outcome with its baseline:
  /// the build result, the form count, each report item, each component and, for WinForms sources, the
  /// mapping row of every designer property and event. A form that fails to open or render is recorded
  /// in the baseline too, so the ratchet sees it get fixed.
  /// </summary>
  [TestCaseSource(nameof(Samples))]
  public async Task Pinned_project_builds_opens_and_renders(string sample, string source, bool winForms) {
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
    var input = Path.Combine(corpus, "sources", source);
    MigrationResult result;
    try {
      result = await ProjectMigration.RunAsync(new(input, converted, PackageVersion: version));
    } catch (Exception e) when (e is not AssertionException) {
      // A project the importer cannot read at all (a VB.NET project, say) is a baseline row too.
      File.WriteAllText(Path.Combine(output, "exception.txt"), e.ToString());
      Compare(corpus, output, sample, [$"{Path.GetFileName(input)} | import | {e.GetType().Name} | 1"]);
      return;
    }
    var project = result.Project;
    File.Copy(result.ReportPath, Path.Combine(output, "report.json"), overwrite: true);
    // run.py --visual runs the converted forms from their build after this test (#477).
    if (winForms && result.Built is true && Environment.GetEnvironmentVariable("NATIVEFORMS_KEEP_CONVERTED") == "1")
      CopyFolder(converted, Path.Combine(corpus, "converted", sample));
    // The visual comparison with the original build (#477, run.py --visual) reads the project to build from here.
    if (winForms)
      File.WriteAllText(Path.Combine(output, "source.txt"), source);

    var rows = ReportRows(project.Report.Items);
    var entry = Path.GetFileName(project.EntryPoint);
    rows.Add($"{entry} | build | {(result.Built is true ? "Succeeded" : "Failed")}");
    rows.Add($"{entry} | forms | {project.Forms.Count}");
    foreach (var form in project.Forms.Order(StringComparer.Ordinal)) {
      var relative = Path.GetRelativePath(converted, form).Replace('\\', '/');
      var original = winForms ? Path.Combine(Path.GetDirectoryName(input)!, relative) : null;
      if (original is not null)
        rows.AddRange(SourceRows(original, relative));
      var snapshot = Path.Combine(output, relative.Replace('/', '_') + ".png");
      try {
        if (!OpenAndRender(form, relative, snapshot, original, rows))
          continue;
      } catch (Exception e) when (e is not AssertionException) {
        rows.Add($"{relative} | exception | {e.GetType().Name}");
        continue;
      }
      if (Environment.GetEnvironmentVariable("NATIVEFORMS_NATIVE_SMOKE") == "1")
        await NativeScreenshot(form, snapshot);
    }

    Compare(corpus, output, sample, [.. rows.GroupBy(row => row).Select(group => $"{group.Key} | {group.Count()}")]);
  }

  private static void CopyFolder(string from, string to) {
    foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories)) {
      var target = Path.Combine(to, Path.GetRelativePath(from, file));
      Directory.CreateDirectory(Path.GetDirectoryName(target)!);
      File.Copy(file, target, overwrite: true);
    }
  }

  private static void Compare(string corpus, string output, string sample, string[] rows) {
    var actual = rows.Order(StringComparer.Ordinal).ToArray();
    File.WriteAllLines(Path.Combine(output, "actual.txt"), actual);
    var baseline = Path.Combine(corpus, "baselines", sample + ".txt");
    var changes = Differences(File.Exists(baseline) ? File.ReadAllLines(baseline) : [], actual);
    Assert.That(changes, Is.Empty, $"{sample} migration changed. Review artifacts/{sample}/actual.txt.\n" + string.Join('\n', changes.Take(12)));
  }

  /// <summary>Opens one converted form in the designer and renders it; records every way it falls short.</summary>
  private static bool OpenAndRender(string form, string relative, string snapshot, string? original, List<string> rows) {
    var winForms = original is not null;
    var prompts = new SmokePrompts();
    var window = new DesignerWindow(prompts, ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    if (!window.Open(form)) {
      rows.Add($"{relative} | open | Failed");
      return false;
    }
    try {
      var surface = window.Surface!;
      foreach (var diagnostic in surface.History.Document.Diagnostics)
        rows.Add($"{relative} | diagnostic | {diagnostic.Id}");
      var scene = surface.Scene;
      var mapping = WinFormsMapping.Default;
      var document = surface.History.Document;
      if (winForms)
        rows.Add($"{relative} | source | {document.RootType}");
      foreach (var component in document.Components.Prepend(document.RootComponent)) {
        var type = component.TypeName.Split('.').Last();
        if (component != document.RootComponent) {
          rows.Add($"{relative} | component | {type}");
          if (scene.Find(component.Name) is DesignPlaceholder)
            rows.Add($"{relative} | placeholder | {type}");
        }
        if (!winForms)
          continue;
        foreach (var property in component.Properties)
          if (mapping.FindProperty(type, property.Name) is { } member)
            rows.Add($"{relative} | {type}.{member.Source} | {member.Kind}");
        foreach (var binding in component.Events)
          if (mapping.FindEvent(type, binding.Name) is { } member)
            rows.Add($"{relative} | {type}.{member.Source} | {member.Kind}");
      }

      var png = (byte[])surface.Commands.Execute("form.render").Value!;
      var (width, height, _) = ImageDecoder.DecodePng(png);
      Assert.That((width, height), Is.EqualTo((scene.Root.Width, scene.Root.Height)), relative);
      File.WriteAllBytes(snapshot, png);
      if (original is not null)
        WriteBounds(original, document.Header, scene, Path.ChangeExtension(snapshot, ".bounds.txt"));
      return true;
    } finally {
      window.Close();
    }
  }

  /// <summary>
  /// Writes where the converted form shows each component the original designer code creates, in client
  /// coordinates, under the original form's type name and the converted one:
  /// <c>type | Namespace.MainForm</c>, <c>converted | Namespace.MainForm</c>, <c>client | width | height</c>,
  /// then <c>name | x | y | width | height</c> or <c>name | missing</c>. The visual comparison (#477) opens
  /// both types from their builds and compares the controls the original designer code creates.
  /// </summary>
  private static void WriteBounds(string original, DesignTypeHeader converted, DesignScene scene, string file) {
    if (!File.Exists(original) || !original.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
      return;

    var source = DesignDocument.Parse(File.ReadAllText(original));
    var lines = new List<string> {
      "type | " + FullName(source.Header),
      "converted | " + FullName(converted),
      FormattableString.Invariant($"client | {scene.Root.Width} | {scene.Root.Height}"),
    };
    foreach (var component in source.Components) {
      var bounds = scene.BoundsOf(component.Name);
      lines.Add(bounds.IsEmpty
        ? component.Name + " | missing"
        : FormattableString.Invariant($"{component.Name} | {bounds.X} | {bounds.Y} | {bounds.Width} | {bounds.Height}"));
    }

    File.WriteAllLines(file, lines);

    static string FullName(DesignTypeHeader header) => (header.Namespace.Length > 0 ? header.Namespace + "." : "") + header.Name;
  }

  /// <summary>
  /// The WinForms types the original designer code creates, <c>source | Button</c>; the converted form
  /// names the toolkit type each became, and adds the root (<c>Form</c> or <c>UserControl</c>).
  /// docs/import-corpus-coverage.md counts these rows.
  /// </summary>
  private static IEnumerable<string> SourceRows(string original, string relative) {
    if (!File.Exists(original))
      yield break;
    foreach (var component in DesignDocument.Parse(File.ReadAllText(original)).Components)
      yield return $"{relative} | source | {component.TypeName.Split('.').Last()}";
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
          rows.Add($"{Relative(item.File)} | {item.Item} | {item.Outcome}".Replace('\\', '/'));
    }

    return rows;
  }

  // An SDK target outside the converted tree (NETSDK1136 in Microsoft.NET.Sdk.DefaultItems.targets) is named
  // without the host's SDK folder and version, so the baselines stay the same on every machine.
  private static string Relative(string file) {
    file = file.Replace('\\', '/');
    return file.StartsWith("../", StringComparison.Ordinal) ? file[(file.LastIndexOf('/') + 1)..] : file;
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
