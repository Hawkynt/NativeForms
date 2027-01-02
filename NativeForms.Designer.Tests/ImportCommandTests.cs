using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

[TestFixture]
[NonParallelizable]
internal sealed class ImportCommandTests {
  [Test]
  public void Open_routes_project_and_view_files_to_the_wizard_without_building_them() {
    foreach (var name in new[] { "Sales.SLN", "Sales.slnx", "Sales.csproj", "Legacy.vbproj", "Main.xaml", "Contacts.aspx", "Toolbar.ascx" }) {
      var command = DesignerCommandLine.Parse([name]);
      Assert.That(command.Import, Is.Null);
      Assert.That(ImportWizard.Accepts(command.File!), Is.True);
    }
    Assert.That(ImportWizard.Accepts("Form.Designer.cs"), Is.False);
  }

  [Test]
  public void Import_parses_paths_and_flags_without_starting_the_window() {
    var cli = DesignerCommandLine.Parse(["import", "--no-build", "One Project.sln", "--out", "my dir", "--report=changes.json"]);
    Assert.Multiple(() => {
      Assert.That(cli.Error, Is.Null);
      Assert.That(cli.Import, Is.EqualTo(new ImportRequest("One Project.sln", "my dir", false, "changes.json", false)));
      Assert.That(DesignerCommandLine.Parse(["import", "Local.csproj", "--in-place"]).Import, Is.EqualTo(new ImportRequest("Local.csproj", InPlace: true)));
      Assert.That(DesignerCommandLine.Parse(["import", "--help"]).ShowHelp, Is.True);
      Assert.That(DesignerCommandLine.Usage, Does.Contain("import").And.Contain("--no-build").And.Contain("--in-place").And.Contain("--mapping"));
      Assert.That(DesignerCommandLine.Parse(["import", "App.csproj", "--mapping", "krypton.json", "--mapping=suites"]).Import!.Mappings,
        Is.EqualTo(new[] { "krypton.json", "suites" }), "#473: --mapping may be given more than once");
    });
  }

  [TestCase("1253", 1253)]
  [TestCase("shift_jis", 932)]
  [TestCase("Windows-1251", 1251)]
  public void Import_takes_the_code_page_of_legacy_sources_by_number_or_name(string value, int codePage) {
    // #600: a project that sets no CodePage was read in Windows-1252; the option names another ANSI code page.
    var cli = DesignerCommandLine.Parse(["import", "App.csproj", "--code-page", value]);
    Assert.Multiple(() => {
      Assert.That(cli.Error, Is.Null);
      Assert.That(cli.Import!.LegacyCodePage, Is.EqualTo(codePage));
      Assert.That(DesignerCommandLine.Parse(["import", "App.csproj", "--code-page=" + value]).Import!.LegacyCodePage, Is.EqualTo(codePage));
      Assert.That(DesignerCommandLine.Parse(["import", "App.csproj"]).Import!.LegacyCodePage, Is.Null, "no option: the importer's default");
      Assert.That(DesignerCommandLine.Usage, Does.Contain("--code-page"));
    });
  }

  [Test]
  public void Import_takes_the_decision_about_a_copy_of_the_chart_source() {
    Assert.Multiple(() => {
      Assert.That(DesignerCommandLine.Parse(["import", "App.sln"]).Import!.ChartSource, Is.EqualTo(ChartSourceHandling.Auto));
      Assert.That(DesignerCommandLine.Parse(["import", "App.sln", "--chart-source", "package"]).Import!.ChartSource, Is.EqualTo(ChartSourceHandling.Package));
      Assert.That(DesignerCommandLine.Parse(["import", "App.sln", "--chart-source=convert"]).Import!.ChartSource, Is.EqualTo(ChartSourceHandling.Convert));
      Assert.That(DesignerCommandLine.Parse(["import", "App.sln", "--chart-source", "both"]).Error, Does.Contain("package or convert"));
      Assert.That(DesignerCommandLine.Parse(["import", "App.sln", "--chart-source"]).Error, Does.Contain("package or convert"));
      Assert.That(DesignerCommandLine.Usage, Does.Contain("--chart-source"));
    });
  }

  [Test]
  public async Task The_code_page_option_decodes_sources_without_a_byte_order_mark() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch, winForms: true);
    var root = Path.GetDirectoryName(file)!;
    // "Καλημέρα" in Windows-1253, which is not valid UTF-8 and reads as Latin letters in Windows-1252.
    File.WriteAllBytes(Path.Combine(root, "Greeting.cs"),
      [.. "class Greeting { const string Text = \""u8, 0xCA, 0xE1, 0xEB, 0xE7, 0xEC, 0xDD, 0xF1, 0xE1, .. "\"; }"u8]);
    var output = scratch.File("Converted");
    var result = await ImportCommand.RunAsync(new(file, output, Build: false) { LegacyCodePage = 1253 }, TextWriter.Null, TextWriter.Null);
    Assert.Multiple(() => {
      Assert.That(result, Is.Zero);
      Assert.That(File.ReadAllText(Path.Combine(output, "Greeting.cs")), Does.Contain("Καλημέρα"));
    });
  }

  [TestCase("import")]
  [TestCase("import", "App.csproj", "--code-page")]
  [TestCase("import", "App.csproj", "--code-page", "klingon")]
  [TestCase("import", "App.csproj", "--code-page=0")]
  [TestCase("import", "App.csproj", "--code-page=1")]
  [TestCase("import", "App.csproj", "--code-page", "65001")]
  [TestCase("import", "App.csproj", "--out")]
  [TestCase("import", "App.csproj", "--out", "--no-build")]
  [TestCase("import", "App.csproj", "--report=")]
  [TestCase("import", "App.csproj", "--report", "one", "--report", "two")]
  [TestCase("import", "App.csproj", "--in-place", "--out", "place")]
  [TestCase("import", "App.csproj", "--in-place", "--in-place")]
  [TestCase("import", "App.csproj", "App.sln")]
  [TestCase("import", "App.csproj", "--smoke")]
  [TestCase("import", "App.csproj", "--mapping")]
  [TestCase("import", "App.csproj", "--mapping=")]
  public void Invalid_import_options_are_refused(params string[] args)
    => Assert.That(DesignerCommandLine.Parse(args).Error, Is.Not.Null.And.Not.Empty);

  private static string Project(ScratchFolder scratch, bool winForms = false) {
    var folder = Directory.CreateDirectory(scratch.File("Source files")).FullName;
    var file = Path.Combine(folder, "App.csproj");
    File.WriteAllText(file, winForms
      ? """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><UseWindowsForms>true</UseWindowsForms></PropertyGroup></Project>"""
      : """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>""");
    if (winForms) {
      File.WriteAllText(Path.Combine(folder, "Home.cs"), "namespace App;\r\npartial class Home : System.Windows.Forms.Form {\r\n  public Home() { InitializeComponent(); }\r\n}\r\n");
      File.WriteAllText(Path.Combine(folder, "Home.Designer.cs"), """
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
    }
    return file;
  }

  [TestCase(true)]
  [TestCase(false)]
  public async Task CLI_builds_the_converted_tree_and_returns_the_real_build_result(bool valid) {
    using var scratch = new ScratchFolder();
    var file = Project(scratch);
    var root = Path.GetDirectoryName(file)!;
    File.WriteAllText(Path.Combine(root, "NuGet.Config"), "<configuration><packageSources><clear/></packageSources></configuration>");
    File.WriteAllText(Path.Combine(root, "Source.cs"), valid ? "public class A {}" : "public class A {\n  BadType value;\n}");
    var output = scratch.File("Ready for use");
    var report = scratch.File("migration.json");
    var writer = new StringWriter();
    var result = await ImportCommand.RunAsync(new(file, output, ReportPath: report), writer, writer);
    var data = MigrationReport.FromJson(File.ReadAllText(report));
    Assert.Multiple(() => {
      Assert.That(result, Is.EqualTo(valid ? 0 : 1), writer.ToString());
      Assert.That(File.Exists(Path.Combine(output, "bin", "Release", "net10.0", "App.dll")), Is.EqualTo(valid));
      Assert.That(data.Items.Any(i => i.Item == "CS0246" && i.File.EndsWith("Source.cs", StringComparison.Ordinal) && i.Line == 2), Is.EqualTo(!valid));
      Assert.That(File.ReadAllText(file), Does.Contain("net8.0"));
      Assert.That(writer.ToString(), Does.Contain(output).And.Contain(report));
      Assert.That(Directory.Exists(Path.Combine(root, "obj")), Is.False);
    });
  }

  [Test]
  public async Task Successful_build_still_reports_platform_specific_registry_access() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch);
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(file)!, "Game.cs"), """
      using Microsoft.Win32;
      class Game {
        object Read() => Registry.CurrentUser;
      }
      """);
    var result = await ProjectMigration.RunAsync(new(file));
    Assert.That(result.Built, Is.True);
    Assert.That(result.Project.Report.Items.Any(i => i.Item == "CA1416" && i.Line == 3 && i.File == "Game.cs"), Is.True,
      result.Project.Report.ToMarkdown());
  }

  [Test]
  public async Task Given_strict_analysis_settings_When_imported_Then_they_are_kept_and_reported_and_the_check_build_ignores_them() {
    // #736: a faithful translation keeps the settings; the check build runs with the default analysis and
    // without warnings as errors, so a heavy analyzer configuration can neither hang nor fail it.
    using var scratch = new ScratchFolder();
    var file = Project(scratch);
    var folder = Path.GetDirectoryName(file)!;
    File.WriteAllText(file, """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <TargetFramework>net8.0</TargetFramework>
          <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
          <AnalysisMode>AllEnabledByDefault</AnalysisMode>
          <CodeAnalysisRuleSet>strict.ruleset</CodeAnalysisRuleSet>
        </PropertyGroup>
      </Project>
      """);
    File.WriteAllText(Path.Combine(folder, "strict.ruleset"), """
      <RuleSet Name="strict" ToolsVersion="16.0">
        <Rules AnalyzerId="Microsoft.CodeAnalysis.CSharp" RuleNamespace="Microsoft.CodeAnalysis.CSharp">
          <Rule Id="CS0168" Action="Error" />
        </Rules>
      </RuleSet>
      """);
    File.WriteAllText(Path.Combine(folder, "Source.cs"), "public class A { public void M() { int unused; } }");
    var output = scratch.File("converted");

    var result = await ProjectMigration.RunAsync(new(file, output));

    var items = result.Project.Report.Items;
    var project = File.ReadAllText(Path.Combine(output, "App.csproj"));
    Assert.Multiple(() => {
      Assert.That(result.Built, Is.True, result.Project.Report.ToMarkdown());
      Assert.That(project, Does.Contain("<TreatWarningsAsErrors>true</TreatWarningsAsErrors>")
        .And.Contain("<AnalysisMode>AllEnabledByDefault</AnalysisMode>").And.Contain("<CodeAnalysisRuleSet>strict.ruleset</CodeAnalysisRuleSet>"));
      foreach (var setting in (string[])["TreatWarningsAsErrors", "AnalysisMode", "CodeAnalysisRuleSet"])
        Assert.That(items.Any(i => i.Item == setting && i.Outcome == MigrationOutcome.Mapped && i.Detail.Contains("carried over", StringComparison.Ordinal)), Is.True, setting);
    });
  }

  [Test]
  public async Task Given_a_build_timeout_When_the_check_build_does_not_finish_Then_it_is_recorded_and_the_import_completes() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch);
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(file)!, "Source.cs"), "public class A {}");

    var result = await ProjectMigration.RunAsync(new(file, scratch.File("converted")) { BuildTimeout = TimeSpan.FromMilliseconds(1) });

    Assert.Multiple(() => {
      Assert.That(result.Built, Is.False);
      Assert.That(result.Project.Report.Items.Any(i => i.Item == "Build timeout" && i.Outcome == MigrationOutcome.NeedsAttention), Is.True,
        result.Project.Report.ToMarkdown());
      Assert.That(File.Exists(result.ReportPath), Is.True);
    });
  }

  [Test]
  public async Task Compiler_diagnostics_use_the_output_folder_even_when_a_parent_is_a_link() {
    if (OperatingSystem.IsWindows())
      Assert.Ignore("Creating directory links requires elevated privileges on some Windows hosts.");

    using var scratch = new ScratchFolder();
    var file = Project(scratch);
    File.WriteAllText(Path.Combine(Path.GetDirectoryName(file)!, "Game.cs"), "class Game { Missing type; }");
    // macOS /var is itself a link. The output link may also name its target through /var.
    var physical = Directory.CreateDirectory(scratch.File("physical/output-root"));
    var parent = Directory.CreateSymbolicLink(scratch.File("temporary"), physical.Parent!.FullName);
    var link = Directory.CreateSymbolicLink(scratch.File("alias"), Path.Combine(parent.FullName, physical.Name));
    var result = await ProjectMigration.RunAsync(new(file, Path.Combine(link.FullName, "output")));
    Assert.That(result.Built, Is.False);
    Assert.That(result.Project.Report.Items.Any(i => i.Item == "CS0246" && i.File == "Game.cs"), Is.True,
      result.Project.Report.ToMarkdown());
  }

  [Test]
  public void Real_path_resolves_every_linked_folder_and_keeps_a_missing_tail() {
    if (OperatingSystem.IsWindows())
      Assert.Ignore("Creating directory links requires elevated privileges on some Windows hosts.");

    using var scratch = new ScratchFolder();
    var physical = Directory.CreateDirectory(scratch.File("physical/inner")).FullName;
    var outer = Directory.CreateSymbolicLink(scratch.File("outer"), Path.GetDirectoryName(physical)!).FullName;
    File.WriteAllText(Path.Combine(physical, "App.csproj"), "");
    var expected = ProjectMigration.RealPath(Path.Combine(physical, "App.csproj"));
    Assert.Multiple(() => {
      Assert.That(ProjectMigration.RealPath(Path.Combine(outer, "inner", "App.csproj")), Is.EqualTo(expected));
      Assert.That(ProjectMigration.RealPath(Path.Combine(outer, "inner", "missing", "x.cs")), Is.EqualTo(Path.Combine(Path.GetDirectoryName(expected)!, "missing", "x.cs")));
    });
  }

  [Test]
  public async Task A_resource_class_in_a_subfolder_builds_when_the_output_runs_through_a_link() {
    if (OperatingSystem.IsWindows())
      Assert.Ignore("Creating directory links requires elevated privileges on some Windows hosts.");

    using var scratch = new ScratchFolder();
    var file = Project(scratch, winForms: true);
    var folder = Path.GetDirectoryName(file)!;
    Directory.CreateDirectory(Path.Combine(folder, "Texts"));
    File.WriteAllText(Path.Combine(folder, "Texts", "Resources.resx"), """
      <?xml version="1.0" encoding="utf-8"?>
      <root>
        <resheader name="resmimetype"><value>text/microsoft-resx</value></resheader>
        <resheader name="version"><value>2.0</value></resheader>
        <data name="Go" xml:space="preserve"><value>Go</value></data>
      </root>
      """);
    File.WriteAllText(Path.Combine(folder, "Home.cs"), "namespace App;\r\npartial class Home : System.Windows.Forms.Form {\r\n  public Home() { InitializeComponent(); this.Text = App.Texts.Resources.Go; }\r\n}\r\n");
    // macOS /var is itself a link: the build used to see ProjectDir through it and the resx without it.
    var physical = Directory.CreateDirectory(scratch.File("physical"));
    var link = Directory.CreateSymbolicLink(scratch.File("alias"), physical.FullName);
    // Built against nuget.org: a tree with stamped versions references packages that are published after its tests only (#1185).
    var released = new ToolkitPackages("Hawkynt.NativeForms=1.0.0").Find("Hawkynt.NativeForms").Version;
    var result = await ProjectMigration.RunAsync(new(file, Path.Combine(link.FullName, "output"), PackageVersion: released));
    Assert.That(result.Built, Is.True, result.Project.Report.ToMarkdown());
  }

  [Test]
  public async Task Skip_build_and_repeat_without_overwriting_the_report_or_project() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch, true);
    var first = await ProjectMigration.RunAsync(new(file, Build: false));
    Assert.That(first.Project.Forms, Has.Count.EqualTo(1));
    var output = Path.GetDirectoryName(first.Project.EntryPoint)!;
    Assert.That(first.ReportPath, Is.EqualTo(Path.Combine(output, "migration.json")));
    var before = Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
      .ToDictionary(f => f, f => (File.GetLastWriteTimeUtc(f), File.ReadAllText(f)));
    var second = await ProjectMigration.RunAsync(new(first.Project.EntryPoint));
    var after = Directory.EnumerateFiles(output, "*", SearchOption.AllDirectories)
      .ToDictionary(f => f, f => (File.GetLastWriteTimeUtc(f), File.ReadAllText(f)));
    Assert.Multiple(() => {
      Assert.That(second.Project.AlreadyImported, Is.True);
      Assert.That(after, Is.EqualTo(before));
      Assert.That(Directory.Exists(Path.Combine(output, "obj")), Is.False);
      Assert.That(first.Project.Report.Items.Count, Is.GreaterThan(1));
      Assert.That(second.Project.Report.Items.Count, Is.EqualTo(first.Project.Report.Items.Count));
      Assert.That(second.Project.Forms, Is.EqualTo(first.Project.Forms));
    });
  }

  [Test]
  public async Task A_mapping_file_named_on_the_command_line_maps_a_third_party_control_and_a_broken_one_stops_with_its_line() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch, true);
    var folder = Path.GetDirectoryName(file)!;
    File.WriteAllText(Path.Combine(folder, "Home.Designer.cs"), """
      namespace App;
      partial class Home {
        private Acme.Gauge level;
        void InitializeComponent() {
          level = new Acme.Gauge();
          level.Reading = 40;
          Controls.Add(level);
        }
      }
      """);
    var mapping = scratch.File("acme.json");
    File.WriteAllText(mapping, """
      { "format": 1, "name": "Acme", "version": 1, "packages": { "remove": ["Acme.Gauges"] },
        "types": [ { "source": "Acme.Gauge", "base": "System.Windows.Forms.Control", "target": "ProgressBar",
                     "properties": [ { "source": "Reading", "kind": "rename", "target": "Value" } ] } ] }
      """);
    var output = scratch.File("Converted");

    var result = await ImportCommand.RunAsync(new(file, output, Build: false) { Mappings = [mapping] }, TextWriter.Null, TextWriter.Null);

    Assert.That(result, Is.Zero);
    Assert.That(File.ReadAllText(Path.Combine(output, "Home.Designer.cs")), Does.Contain("level.Value = 40;").And.Not.Contain("Acme."));

    File.WriteAllText(mapping, "{ \"format\": 1, \"name\": \"Acme\", \"version\": 1,\n  \"types\": [ { \"source\": \"Acme.Gauge\", \"target\": 7 } ] }");
    var errors = new StringWriter();
    var failed = await ImportCommand.RunAsync(new(file, scratch.File("Again"), Build: false) { Mappings = [mapping] }, TextWriter.Null, errors);

    Assert.That(failed, Is.EqualTo(1));
    Assert.That(errors.ToString(), Does.Contain(mapping + "(2,").And.Contain("target must be a string"));
  }

  [Test]
  public async Task A_project_nothing_converts_in_writes_its_report_without_a_build() {
    using var scratch = new ScratchFolder();
    var folder = Directory.CreateDirectory(scratch.File("Source files")).FullName;
    var file = Path.Combine(folder, "Names.fsproj");
    File.WriteAllText(file, """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>""");
    using var output = new StringWriter();
    using var errors = new StringWriter();
    var code = await ImportCommand.RunAsync(new(file), output, errors);
    var converted = scratch.File("Names.NativeForms");
    Assert.Multiple(() => {
      Assert.That(code, Is.EqualTo(1));
      Assert.That(errors.ToString(), Does.Contain("Nothing was converted"));
      Assert.That(File.Exists(Path.Combine(converted, "migration.json")), Is.True);
      Assert.That(Directory.Exists(Path.Combine(converted, "obj")), Is.False);
    });
  }

  [Test]
  public async Task Requested_report_must_not_overwrite_unrelated_files() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch, true);
    var before = File.ReadAllText(file);
    var result = await ImportCommand.RunAsync(new(file, ReportPath: file, Build: false), TextWriter.Null, TextWriter.Null);
    Assert.That(result, Is.Not.Zero);
    Assert.That(File.ReadAllText(file), Is.EqualTo(before));
    Assert.That(Directory.Exists(scratch.File("App.NativeForms")), Is.False);
  }

  [Test]
  public async Task Reusing_an_existing_report_refuses_before_import_unless_it_is_the_converted_tree() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch);
    var report = scratch.File("previous.json");
    var first = await ProjectMigration.RunAsync(new(file, ReportPath: report, Build: false));
    var other = scratch.File("other copy");
    var bytes = File.ReadAllText(report);
    var result = await ImportCommand.RunAsync(new(file, other, ReportPath: report, Build: false), TextWriter.Null, TextWriter.Null);
    var same = await ProjectMigration.RunAsync(new(first.Project.EntryPoint, ReportPath: report));
    Assert.Multiple(() => {
      Assert.That(result, Is.Not.Zero);
      Assert.That(Directory.Exists(other), Is.False);
      Assert.That(File.ReadAllText(report), Is.EqualTo(bytes));
      Assert.That(same.Project.AlreadyImported, Is.True);
      Assert.That(same.Project.Report.Items, Is.EqualTo(first.Project.Report.Items));
    });
  }

  [Test]
  public async Task Default_report_avoids_existing_files_and_an_in_place_import_explains_the_backup() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch);
    var folder = Path.GetDirectoryName(file)!;
    File.WriteAllText(Path.Combine(folder, "migration.json"), "my data");
    File.WriteAllText(Path.Combine(folder, "migration.nativeforms.json"), "other data");
    var first = await ProjectMigration.RunAsync(new(file, InPlace: true, Build: false));
    var same = await ProjectMigration.RunAsync(new(file));
    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(Path.Combine(folder, "migration.json")), Is.EqualTo("my data"));
      Assert.That(File.ReadAllText(Path.Combine(folder, "migration.nativeforms.json")), Is.EqualTo("other data"));
      Assert.That(File.Exists(first.ReportPath), Is.True);
      Assert.That(first.Project.Report.Items.Any(i => i.Detail.Contains(first.Project.BackupDirectory!, StringComparison.Ordinal)), Is.True);
      Assert.That(same.ReportPath, Is.EqualTo(first.ReportPath));
    });
  }

  [Test]
  public async Task Explicit_markdown_report_can_be_reused_on_the_imported_copy() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch);
    var report = scratch.File("migration.md");
    var first = await ProjectMigration.RunAsync(new(file, ReportPath: report, Build: false));
    var time = File.GetLastWriteTimeUtc(report);
    var second = await ProjectMigration.RunAsync(new(first.Project.EntryPoint, ReportPath: report));
    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(report), Does.StartWith("# Migration report").And.Contain("App.csproj"));
      Assert.That(second.Project.AlreadyImported, Is.True);
      Assert.That(File.GetLastWriteTimeUtc(report), Is.EqualTo(time));
    });
  }

  [Test]
  public async Task Wizard_reports_progress_opens_the_first_form_and_navigates_from_report() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch, true);
    var window = new DesignerWindow(new DesignerWindowTests.ScriptedPrompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    Assert.That(window.Commands.ContainsKey("file.import"), Is.True);
    Assert.That(window.Backstage.Items.Any(i => i.Text.Contains("Import", StringComparison.Ordinal)), Is.True);
    var wizard = new ImportWizard(window) { SourcePath = file, OutputDirectory = scratch.File("Output"), Build = false };
    var result = await wizard.ImportAsync();
    Assert.That(result, Is.Not.Null);
    var report = window.OpenMigration(result!);
    Assert.That(window.Session?.Paths.DesignerFile, Is.EqualTo(result!.Project.Forms.Single()));
    var item = report.VisibleItems.Single(i => i.Item == "go.Text");
    report.Grid.SelectedItem = item;
    Assert.That(report.OpenSelected(), Is.True);
    var document = window.CodeDocuments.Single();
    Assert.Multiple(() => {
      Assert.That(document.Kind, Is.EqualTo(CodeDocumentKind.Designer));
      Assert.That(document.Editor.CaretLine, Is.EqualTo(item.Line - 1));
      Assert.That(document.Editor.Text.Split('\n')[document.Editor.CaretLine], Does.Contain("go.Text"));
      Assert.That(wizard.Busy, Is.False);
      Assert.That(wizard.StatusText, Does.Contain("migration.json"));
    });
  }

  [Test]
  public async Task Cancelled_conversion_does_not_publish_a_report() {
    using var scratch = new ScratchFolder();
    var file = Project(scratch, true);
    using var stop = new CancellationTokenSource();
    stop.Cancel();
    var code = await ImportCommand.RunAsync(new(file), TextWriter.Null, TextWriter.Null, stop.Token);
    Assert.That(code, Is.EqualTo(130));
    Assert.That(Directory.Exists(scratch.File("App.NativeForms")), Is.False);
  }
}
