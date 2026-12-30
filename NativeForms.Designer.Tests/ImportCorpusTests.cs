using System.Diagnostics;
using System.Xml.Linq;
using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Design.VisualBasic;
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

  [Test]
  public void Regressions_only_fails_when_a_build_that_succeeded_fails() {
    var (regressions, _) = Regressions(["App.sln | build | Succeeded | 1", "App.sln | forms | 2 | 1"], ["App.sln | build | Failed | 1", "App.sln | forms | 2 | 1"]);
    Assert.That(regressions, Is.EqualTo(new[] { "App.sln build: Succeeded → Failed" }));
  }

  [Test]
  public void Regressions_only_fails_when_a_sample_no_longer_converts() {
    var (regressions, _) = Regressions(["App.sln | build | Failed | 1", "App.sln | forms | 2 | 1"], ["App.sln | import | ArgumentException | 1"]);
    Assert.That(regressions, Is.EqualTo(new[] { "App.sln build: Failed → no longer converts", "forms: 2 → 0" }));
  }

  [Test]
  public void Regressions_only_fails_when_the_number_of_converted_forms_drops() {
    var (regressions, _) = Regressions(["App.sln | build | Failed | 1", "App.sln | forms | 17 | 1"], ["App.sln | build | Failed | 1", "App.sln | forms | 16 | 1"]);
    Assert.That(regressions, Is.EqualTo(new[] { "forms: 17 → 16" }));
  }

  [Test]
  public void Regressions_only_names_the_form_that_no_longer_converts() {
    var (regressions, _) = Regressions(
      ["App.sln | build | Failed | 1", "App.sln | forms | 3 | 1", "Main.cs | source | Form | 1", "Old/Main.cs | source | Form | 1", "Other.cs | open | Failed | 1"],
      ["App.sln | build | Failed | 1", "App.sln | forms | 1 | 1", "Main.cs | source | Form | 1"], ["Old/Main.cs"]);
    Assert.That(regressions, Is.EqualTo(new[] { "Other.cs: no longer converts" }), "the project does not compile Old/Main.cs");
  }

  [Test]
  public void Regressions_only_counts_a_form_once_however_many_projects_converted_it() {
    var (regressions, drift) = Regressions(
      ["App.sln | build | Failed | 1", "App.sln | forms | 7 | 1", "Main.cs | source | Form | 7"],
      ["App.sln | build | Failed | 1", "App.sln | forms | 1 | 1", "Main.cs | source | Form | 1"]);
    Assert.Multiple(() => {
      Assert.That(regressions, Is.Empty);
      Assert.That(drift, Has.Length.EqualTo(4));
    });
  }

  [Test]
  public void Regressions_only_fails_when_a_form_no_longer_opens_or_throws() {
    var (regressions, _) = Regressions(
      ["App.sln | build | Failed | 1", "App.sln | forms | 3 | 1", "Main.cs | source | Form | 1", "Other.cs | source | Form | 1"],
      ["App.sln | build | Failed | 1", "App.sln | forms | 3 | 1", "Main.cs | open | Failed | 1", "Other.cs | exception | NullReferenceException | 1", "New.cs | open | Failed | 1"]);
    Assert.That(regressions, Is.EqualTo(new[] { "Main.cs: open | Failed", "Other.cs: exception | NullReferenceException" }), "New.cs is a form the baseline does not know");
  }

  [Test]
  public void Regressions_only_reports_more_attention_rows_without_failing() {
    var baseline = new[] { "App.sln | build | Failed | 1", "App.sln | forms | 1 | 1", "Form1.cs | CS1061 | NeedsAttention | 14" };
    var actual = new[] { "App.sln | build | Failed | 1", "App.sln | forms | 1 | 1", "Form1.cs | CS1061 | NeedsAttention | 17", "Form1.cs | Form.Text | Same | 1" };
    var (regressions, drift) = Regressions(baseline, actual);
    Assert.Multiple(() => {
      Assert.That(regressions, Is.Empty);
      Assert.That(drift, Is.EqualTo(new[] { "- Form1.cs | CS1061 | NeedsAttention | 14", "+ Form1.cs | CS1061 | NeedsAttention | 17", "+ Form1.cs | Form.Text | Same | 1" }));
    });
  }

  [Test]
  public void Regressions_only_reports_an_improvement_without_failing() {
    var (regressions, drift) = Regressions(
      ["App.sln | import | ArgumentException | 1"],
      ["App.sln | build | Succeeded | 1", "App.sln | forms | 3 | 1", "Main.cs | open | Failed | 1"]);
    Assert.Multiple(() => {
      Assert.That(regressions, Is.Empty, "a sample that converts for the first time has nothing to regress from");
      Assert.That(drift, Has.Length.EqualTo(4));
    });
  }

  [Test]
  public void The_generated_file_list_takes_every_wide_baseline_and_leaves_every_core_baseline_to_its_pull_request() {
    // The wide baselines follow main (generate.yml writes them after each landing); the core ones are exact
    // and each pull request owns them, so strip-generated.sh must never reset one.
    var list = GeneratedFileList.Load();
    Assert.Multiple(() => {
      foreach (var sample in Samples()) {
        var (name, wide) = ((string)sample.Arguments[0]!, (bool)sample.Arguments[3]!);
        Assert.That(list.Matches($"tests/import-corpus/baselines/{name}.txt"), Is.EqualTo(wide), name);
      }
    });
  }

  /// <summary>
  /// The comparison the wide set uses in CI and the merge train (<c>run.py --regressions-only</c>). Only coarse
  /// outcomes fail: a build that succeeded no longer does, a sample that converted no longer converts at all
  /// (its <c>build</c> row is gone), a form no longer converts (by its file, so one that several projects
  /// converted counts once; a sample without rows per form by the number of forms), or a form the baseline knows now fails to open or
  /// throws. Every other difference, the attention and diagnostic rows above all, is drift: reported, never
  /// failing, because those rows move both ways when one error unmasks another and two changes that each
  /// match their own baseline produce a third outcome together.
  /// </summary>
  /// <param name="baseline">The committed rows.</param>
  /// <param name="actual">The rows of this run.</param>
  /// <param name="notCompiled">Forms the source project removes from its build, so they may leave the baseline.</param>
  private static (string[] Regressions, string[] Drift) Regressions(string[] baseline, string[] actual, string[]? notCompiled = null) {
    var before = baseline.Select(Parse).ToArray();
    var after = actual.Select(Parse).ToArray();
    var regressions = new List<string>();
    foreach (var build in before.Where(row => row.Kind == "build")) {
      var now = after.FirstOrDefault(row => row.Kind == "build" && row.File == build.File).Value
        ?? after.FirstOrDefault(row => row.Kind == "build").Value;
      if (now is null)
        regressions.Add($"{build.File} build: {build.Value} → no longer converts");
      else if (build.Value == "Succeeded" && now != "Succeeded")
        regressions.Add($"{build.File} build: {build.Value} → {now}");
    }
    var (forms, files) = (Forms(before), FormFiles(before));
    if (files.Count > 0 && Forms(after) > 0)
      regressions.AddRange(files.Except(FormFiles(after)).Except(notCompiled ?? []).Order(StringComparer.Ordinal).Select(file => $"{file}: no longer converts"));
    else if (Forms(after) < forms)
      regressions.Add($"forms: {forms} → {Forms(after)}");
    var known = before.Select(row => row.File).ToHashSet(StringComparer.Ordinal);
    var failures = before.Where(IsFormFailure).Select(row => (row.File, row.Kind, row.Value)).ToHashSet();
    foreach (var row in after.Where(IsFormFailure))
      if (known.Contains(row.File) && !failures.Contains((row.File, row.Kind, row.Value)))
        regressions.Add($"{row.File}: {row.Kind} | {row.Value}");

    return ([.. regressions], Differences(baseline, actual));

    static (string File, string Kind, string Value) Parse(string row) {
      var parts = row.Split(" | ");
      return parts.Length < 3 ? (row, "", "") : (parts[0], parts[1], parts[2]);
    }
    static int Forms((string File, string Kind, string Value)[] rows)
      => rows.Where(row => row.Kind == "forms").Sum(row => int.TryParse(row.Value, out var count) ? count : 0);
    static HashSet<string> FormFiles((string File, string Kind, string Value)[] rows)
      => rows.Where(row => row.Kind is "source" or "open" or "exception").Select(row => row.File).ToHashSet(StringComparer.Ordinal);
    static bool IsFormFailure((string File, string Kind, string Value) row)
      => row.Kind is "open" or "exception";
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
    // The repository's own samples (tests/import-corpus/local): custom controls, a user control composite, inherited forms.
    yield return Core("custom-controls", "local/controls/Shapes/Shapes.csproj", winForms: true);
    yield return Core("custom-composite", "local/composite/AddressBook/AddressBook.csproj", winForms: true);
    yield return Core("custom-inherit", "local/inherit/Editor/Editor.csproj", winForms: true);
    // An application that uses a control the toolkit ports as a package (#755).
    yield return Core("custom-fctb", "local/fctb/Snippets/Snippets.csproj", winForms: true);
    yield return Core("custom-fctb-vb", "local/fctb/SnippetsVb/SnippetsVb.vbproj", winForms: true);

    // Wide set: run weekly by import-corpus-wide.yml, one sample per control family and import feature.
    yield return Wide("controls", "winforms/src/test/integration/WinformsControlsTest/WinformsControlsTest.csproj"); // Every control family: menus, tool strips, MDI, dialogs, lists, trees, grids, charts, splitters, scrolling
    yield return Wide("charts", "winforms-datavisualization/sample/ChartSamples/ChartSamples.csproj"); // DataVisualization chart samples
    yield return Wide("docking", "dockpanelsuite/WinFormsUI.Docking.sln"); // MDI docking on .NET Framework 4.6.2 with a custom control library
    yield return Wide("localized", "AutoUpdater.NET/AutoUpdater.NET/AutoUpdater.NET.csproj"); // Forms in a multi-targeted library, localized into many cultures
    yield return Wide("darkui", "DarkUI/DarkUI.sln"); // Owner-drawn control library and its example
    yield return Wide("material", "MaterialSkin/MaterialSkin.sln"); // Owner-drawn themed controls and form inheritance
    yield return Wide("ookii", "ookii-dialogs-winforms/Ookii.Dialogs.WinForms.sln"); // Task, progress, credential and folder dialogs
    yield return Wide("fctb", "FastColoredTextBox/FastColoredTextBox.sln"); // A .NET Framework owner-drawn editor control and its sample forms
    yield return Wide("fctb-package", "FastColoredTextBox-package/Tester/Tester.csproj"); // The same sample forms with the control as a package
    yield return Wide("fctb-package-vb", "FastColoredTextBox-package/TesterVB/TesterVB.vbproj"); // VB.NET, the control as a package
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
    yield return Wide("potplayer-tray", "Jellyfin-PotPlayer-Bridge/windows-potplayer-client/PotPlayerBridge/PotPlayerBridge.csproj"); // Tray application on a custom ApplicationContext
    yield return Wide("names-vb", "docs-desktop/dotnet-desktop-guide/winforms/get-started/snippets/create-app-visual-studio/vb/Names.vbproj"); // VB.NET
    yield return Wide("passbycode-vb", "PassByCode/source/PassByCode.vbproj"); // VB.NET Declare statements in a class and a module, the application framework
    yield return Wide("rct2launcher-vb", "OpenRCT2Launcher/Launcher/Launcher/Launcher.vbproj"); // VB.NET, Exit Try in nested blocks
    yield return Wide("cncviewer-vb", "Basic_CNC_Viewer/CNCViewer/ViewCNC.vbproj"); // VB.NET, application framework UnhandledException
    yield return Wide("basicbrowser-vb", "BasicBrowser/BasicBrowser.vbproj"); // VB.NET, single instance with StartupNextInstance
    yield return Wide("terraingen-vb", "swTerrainGenerator/swTerrainGenerator.vbproj"); // VB.NET, On Error Resume Next before declarations with values
    yield return Wide("giftomp4-vb", "GifToMP4/GIFtoMP4/GIFtoMP4.vbproj"); // VB.NET, an XML literal with CDATA
    yield return Wide("viewport-vb", "Viewport/Viewport (1.0.0) Revival.vbproj"); // VB.NET, End with several forms open
    yield return Wide("gridpainter-vb", "Irregular-Grid-Painter/src/Patterns.vbproj"); // VB.NET, the obsolete Form.Closing event
    yield return Wide("jellyfin-tray", "jellyfin-server-windows/Jellyfin.Windows.Tray/Jellyfin.Windows.Tray.csproj"); // a tray ApplicationContext under AnalysisMode=AllEnabledByDefault and TreatWarningsAsErrors

    static TestCaseData Core(string sample, string source, bool winForms = false)
      => new TestCaseData(sample, source, winForms, false).SetName($"Pinned_project_builds_opens_and_renders({sample})");
  }

  /// <summary>Forms in a sample's folder that its project removes from the build: the importer leaves them alone (#666).</summary>
  private static string[] NotCompiled(string sample) => sample switch {
    "charts" => ["Utilities/SampleMain/MainForm.Designer.cs"], // ChartSamples.csproj: <Compile Remove="Utilities\SampleMain\**" />
    _ => [],
  };

  private static TestCaseData Wide(string sample, string source)
    => new TestCaseData(sample, source, true, true).SetCategory("Wide").SetName($"Pinned_project_builds_opens_and_renders({sample})");

  /// <summary>
  /// Converts, builds, opens and renders one pinned project and compares every outcome with its baseline:
  /// the build result, the form count, each report item, each component and, for WinForms sources, the
  /// mapping row of every designer property and event. A form that fails to open or render is recorded
  /// in the baseline too, so the ratchet sees it get fixed.
  /// </summary>
  [TestCaseSource(nameof(Samples))]
  public async Task Pinned_project_builds_opens_and_renders(string sample, string source, bool winForms, bool wide) {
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
      result = await ProjectMigration.RunAsync(new(input, converted, PackageVersion: version) { BuildTimeout = BuildTimeout() });
    } catch (Exception e) when (e is not AssertionException) {
      // A project the importer cannot read at all (a VB.NET project, say) is a baseline row too.
      File.WriteAllText(Path.Combine(output, "exception.txt"), e.ToString());
      Compare(corpus, output, sample, wide, [$"{Path.GetFileName(input)} | import | {e.GetType().Name} | 1"]);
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
    rows.Add($"{entry} | build | {result.Built switch { true => "Succeeded", false => "Failed", null => "Skipped" }}");
    rows.Add($"{entry} | forms | {project.Forms.Count}");
    foreach (var form in project.Forms.Order(StringComparer.Ordinal)) {
      var relative = Path.GetRelativePath(converted, form).Replace('\\', '/');
      var original = winForms ? Path.Combine(Path.GetDirectoryName(input)!, relative) : null;
      if (original is not null)
        rows.AddRange(SourceRows(original, relative));
      var snapshot = Path.Combine(output, relative.Replace('/', '_') + ".png");
      try {
        if (!OpenAndRender(form, relative, snapshot, original, rows, projectCatalogs: sample.StartsWith("custom-", StringComparison.Ordinal)))
          continue;
      } catch (Exception e) when (e is not AssertionException) {
        rows.Add($"{relative} | exception | {e.GetType().Name}");
        continue;
      }
      if (Environment.GetEnvironmentVariable("NATIVEFORMS_NATIVE_SMOKE") == "1")
        await NativeScreenshot(form, snapshot);
    }

    string[] api = winForms ? [.. ApiRows(entry, input)] : [];
    Compare(corpus, output, sample, wide, [.. rows.GroupBy(row => row).Select(group => $"{group.Key} | {group.Count()}"), .. api]);
  }

  /// <summary>
  /// The WinForms API the original sources call (#435), one <c>Entry | api | Key | count</c> row per member or type:
  /// every C# file under the project's folder, or the C# the Visual Basic conversion makes of its files, bound
  /// against the runtime and the WinForms reference pack. docs/winforms-api-coverage.md ranks the members by them.
  /// </summary>
  internal static IEnumerable<string> ApiRows(string entry, string input) {
    var folder = Path.GetDirectoryName(Path.GetFullPath(input))!;
    using var scratch = new ScratchFolder();
    if (VisualBasicProject.IsVisualBasic(input)) {
      CopyFolder(folder, scratch.Path);
      VisualBasicProject.ConvertAll(scratch.Path, [Path.GetFileName(input)], new MigrationReport(), CancellationToken.None);
      folder = scratch.Path;
    }

    var sources = Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
      .Select(f => (Path.GetRelativePath(folder, f).Replace('\\', '/'), File.ReadAllText(f))).ToList();
    // A WinForms project with ImplicitUsings gets the SDK's global usings, System.Drawing and System.Windows.Forms among them.
    if (Directory.EnumerateFiles(folder, "*.csproj", SearchOption.AllDirectories).Any(p => XDocument.Load(p).Descendants()
          .Any(e => e.Name.LocalName == "ImplicitUsings" && e.Value.Trim().ToLowerInvariant() is "enable" or "true")))
      sources.Add(("(implicit usings)", ImportDiagnostics.SdkImplicitUsings + "global using global::System.Drawing;\nglobal using global::System.Windows.Forms;\n"));
    var compilation = Design.Tests.WinFormsApiUses.Compile(sources, WinFormsConverter.DesktopReferences());
    return [.. Design.Tests.WinFormsApiUses.Rows(entry, Design.Tests.WinFormsApiUses.Count(compilation))];
  }

  private static void CopyFolder(string from, string to) {
    foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories)) {
      var target = Path.Combine(to, Path.GetRelativePath(from, file));
      Directory.CreateDirectory(Path.GetDirectoryName(target)!);
      File.Copy(file, target, overwrite: true);
    }
  }

  private static void Compare(string corpus, string output, string sample, bool wide, string[] rows) {
    var actual = rows.Order(StringComparer.Ordinal).ToArray();
    File.WriteAllLines(Path.Combine(output, "actual.txt"), actual);
    var path = Path.Combine(corpus, "baselines", sample + ".txt");
    string[] baseline = File.Exists(path) ? File.ReadAllLines(path) : [];
    // The core set stays exact everywhere: it is small, and each pull request owns its baselines.
    if (wide && Environment.GetEnvironmentVariable("NATIVEFORMS_CORPUS_REGRESSIONS_ONLY") == "1") {
      var (regressions, drift) = Regressions(baseline, actual, NotCompiled(sample));
      if (drift.Length > 0) {
        File.WriteAllLines(Path.Combine(output, "drift.txt"), drift);
        TestContext.Out.WriteLine($"{sample}: {drift.Length} row(s) differ from the baseline (not gating); see artifacts/{sample}/drift.txt.");
      }
      Assert.That(regressions, Is.Empty, $"{sample} regressed against its baseline. Review artifacts/{sample}/actual.txt.\n" + string.Join('\n', regressions));
      return;
    }

    var changes = Differences(baseline, actual);
    Assert.That(changes, Is.Empty, $"{sample} migration changed. Review artifacts/{sample}/actual.txt.\n" + string.Join('\n', changes.Take(12)));
  }

  /// <summary>Opens one converted form in the designer and renders it; records every way it falls short.</summary>
  /// <param name="projectCatalogs">Whether the toolbox reads the project's own controls from the converted sources, as the self-made samples use them.</param>
  /// <param name="form">The converted form's path.</param>
  /// <param name="relative">The form's path relative to the sample, as the report names it.</param>
  /// <param name="snapshot">Where the rendered PNG is written.</param>
  /// <param name="original">The original form's designer source, whose components get their bounds written next to the image; <see langword="null"/> for a sample that is not WinForms.</param>
  /// <param name="rows">Receives a row for every way the form falls short.</param>
  private static bool OpenAndRender(string form, string relative, string snapshot, string? original, List<string> rows, bool projectCatalogs = false) {
    var winForms = original is not null;
    var prompts = new SmokePrompts();
    var window = new DesignerWindow(prompts, ToolkitCatalog.Catalog, loadProjectCatalogs: projectCatalogs);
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
  // A build that does not finish is recorded as such and the run goes on (#736); NATIVEFORMS_CORPUS_BUILD_TIMEOUT
  // sets the limit in seconds.
  private static TimeSpan BuildTimeout()
    => int.TryParse(Environment.GetEnvironmentVariable("NATIVEFORMS_CORPUS_BUILD_TIMEOUT"), out var seconds) && seconds > 0
      ? TimeSpan.FromSeconds(seconds) : TimeSpan.FromMinutes(10);

  private static List<string> ReportRows(IEnumerable<MigrationItem> items) {
    var rows = new List<string>();
    foreach (var group in items.Where(i => i.Item != "CA1416").GroupBy(i => (i.File, i.Line, i.Item))) {
      var mapped = group.Any(i => i.Outcome == MigrationOutcome.Mapped);
      foreach (var item in group)
        if (!mapped || item.Outcome != MigrationOutcome.Adjusted)
          rows.Add($"{Relative(item.File)} | {OneLine(item.Item)} | {item.Outcome}".Replace('\\', '/'));
    }

    return rows;
  }

  // A baseline holds one row per line: an item spanning lines (a statement broken after +=) becomes one line.
  private static string OneLine(string item)
    => item.Contains('\n', StringComparison.Ordinal) ? string.Join(' ', item.Split('\n').Select(part => part.Trim())) : item;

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
