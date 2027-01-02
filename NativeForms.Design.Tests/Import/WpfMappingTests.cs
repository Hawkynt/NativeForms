namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#480: the WPF mapping table against WPF, against the import that reads it, and as a document.</summary>
[TestFixture]
internal sealed class WpfMappingTests : ImportFixture {
  private static WpfMapping Mapping => WpfMapping.Default;
  private static WpfReference Reference => WpfReference.Instance;

  [Test]
  public void Given_TheTable_When_CheckedAgainstWpf_Then_EveryNameInItExists() {
    var members = Reference.All.SelectMany(static t => t.Members.Select(m => $"{t.Name}.{m.Name}")).ToHashSet(StringComparer.Ordinal);
    var names = Reference.All.SelectMany(static t => t.Members.Select(static m => m.Name)).ToHashSet(StringComparer.Ordinal);
    var wrong = Mapping.Types.Select(static t => t.Name).Where(static n => Reference.Find(n) is not { IsElement: true })
      .Concat(Mapping.Members.Select(static m => $"{m.Owner}.{m.Name}").Where(m => !members.Contains(m)))
      .Concat(Mapping.Members.SelectMany(static m => m.On ?? []).Where(static n => Mapping.Find(n) is null))
      .Concat(Mapping.OutOfScope.Select(static o => o.Name).Where(n => !(n.Contains('.') ? members.Contains(n) : Reference.Names.Contains(n))))
      .Concat(Mapping.Areas.SelectMany(static a => a.Types).Where(static n => !Reference.Names.Contains(n)))
      .Concat(Mapping.Areas.SelectMany(static a => a.Members).Where(n => !names.Contains(n)));
    Assert.That(wrong, Is.Empty);
  }

  [Test]
  public void Given_TheTable_When_CheckedAgainstTheImport_Then_ItHasWhatTheImportReads() {
    var problems = new List<string>();
    foreach (var map in Mapping.Types.Where(static t => t.Kind != WpfElementKind.Text)) {
      var type = Reference.Find(map.Name)!;
      // An attached member of a part or of the window has no meaning.
      var uses = WpfProbe.Uses(Reference, type).Where(u => type.Is(u.Owner) && u.Form != WpfMemberForm.Attached || map.Kind == WpfElementKind.Control && u.Form == WpfMemberForm.Attached)
        .Where(static u => !Mapping.Find(u.Owner, u.Name).Any(static m => m.IsContent)).ToArray();
      var unread = WpfProbe.Unread(map, uses);
      foreach (var use in uses.GroupBy(static u => (u.Owner, u.Name))) {
        var known = Mapping.Find(use.Key.Owner, use.Key.Name).FirstOrDefault(m => m.IsOn(map));
        var read = use.Count(u => !unread.Contains(u));
        var expected = known is null ? read == 0 : known.IsPartial ? read > 0 : read == use.Count();
        if (!expected)
          problems.Add($"{map.Name}: {use.Key.Owner}.{use.Key.Name} is {(known is null ? "not in the table" : "in the table")}, and the import reads {read} of {use.Count()} values");
      }
    }

    Assert.That(problems, Is.Empty);
  }

  [Test]
  public void Given_AMemberAddedToTheTable_When_Measured_Then_ItsRowFlipsAndTheSummaryImproves() {
    var before = new WpfCoverage(new([new("CheckBox", "CheckBox")], [], [], Areas), Reference).Measure();
    var after = new WpfCoverage(new([new("CheckBox", "CheckBox")], [new("ToggleButton", "IsChecked", "Checked")], [], Areas), Reference).Measure();
    var comparison = WinFormsCoverage.Compare(before, after);
    using (Assert.EnterMultipleScope()) {
      Assert.That(comparison.Better, Is.EqualTo(new[] { "member ToggleButton.IsChecked: not mapped → mapped" }));
      Assert.That(comparison.Worse, Is.Empty);
      Assert.That(after.Counts["members mapped"], Is.EqualTo(1));
      // And the other way round it is a regression.
      Assert.That(WinFormsCoverage.Compare(after, before).Worse, Is.EqualTo(new[] { "member ToggleButton.IsChecked: mapped → not mapped" }));
    }
  }

  private static WpfArea[] Areas => [new(482, "The control set", [], [])];

  [Test]
  public void Given_TheTable_Then_CoverageDoesNotFallBehindTheBaseline() {
    const string file = "NativeForms.Design.Tests/Import/WpfCoverage.baseline";
    var root = WinFormsShippedMappingTests.RepositoryRoot();
    var current = new WpfCoverage(Mapping, Reference).Measure();
    var path = Path.Combine(root, file);
    if (File.Exists(path))
      Assert.That(WinFormsCoverage.Compare(WinFormsCoverage.Read(File.ReadAllText(path)), current).Worse, Is.Empty,
        "WPF import coverage regressed (if that is deliberate, edit WpfCoverage.baseline by hand)");
    Assert.That(GeneratedDocument.Problem(root, file, WinFormsCoverage.Write(current, WpfCoverage.Header).ReplaceLineEndings("\n")), Is.Null);
  }

  [Test]
  public void Given_TheTable_Then_TheCommittedCoverageDocumentIsCurrent() {
    var root = WinFormsShippedMappingTests.RepositoryRoot();
    var samples = WpfSamples.Read(File.ReadAllText(Path.Combine(root, "NativeForms.Design.Tests", "Import", "WpfSamples.txt")));
    var expected = new WpfCoverage(Mapping, Reference).Render(samples, this.Converts).ReplaceLineEndings("\n");
    Assert.That(GeneratedDocument.Problem(root, "docs/wpf-import.md", expected), Is.Null);
  }

  [Test]
  public async Task Given_AViewWithEveryConvertedElement_When_Imported_Then_ItBuildsAndOpensAndTheRestIsReportedWithItsLine() {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    var controls = Mapping.Types.Where(static t => t.Kind == WpfElementKind.Control).ToArray();
    var elements = string.Concat(controls.Select(static (t, i) => $"<{t.Name} x:Name=\"part{i}\" Width=\"90\" Margin=\"3\" Opacity=\"0.5\"/>\n"));
    this.Write("MainWindow.xaml", $"<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" x:Class=\"Store.MainWindow\"><StackPanel>\n{elements}</StackPanel></Window>");
    this.Write("MainWindow.xaml.cs", "namespace Store; public partial class MainWindow { public MainWindow() { InitializeComponent(); } }");

    var result = await this.Import();
    var file = result.Forms.Single();
    var designer = File.ReadAllText(file);
    var document = DesignDocument.Parse(designer);
    var errors = WinFormsReference.Instance.Toolkit.WithOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(
      Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(designer),
      Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(File.ReadAllText(file.Replace(".Designer.cs", ".cs"))),
      Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("global using System; global using System.Drawing; global using Hawkynt.NativeForms;"))
      .GetDiagnostics().Where(static d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
    using (Assert.EnterMultipleScope()) {
      Assert.That(errors, Is.Empty);
      Assert.That(document.HasErrors, Is.False);
      Assert.That(document.Components.Select(static c => c.Name), Is.SupersetOf(controls.Select(static (_, i) => "part" + i)));
      Assert.That(result.Report.Items.Where(static i => i.Item == "Opacity").Select(static i => i.Line), Is.EqualTo(Enumerable.Range(2, controls.Length).Where(l => controls[l - 2].Target != "ShapeBox")), "the colours of a shape have it");
    }
  }

  /// <summary>Whether the import makes something of an element: a control, or part of one.</summary>
  private bool Converts(string dialect, string element) {
    if (element is "ContentPage" or "ContentView" or "Page" or "Window" or "UserControl" or "FlyoutPage" or "TabbedPage" or "BoxView" or "FormattedString" || Mapping.Find(element) is { Kind: not WpfElementKind.Control })
      return true;

    var (space, form) = dialect == "MAUI" ? ("http://schemas.microsoft.com/dotnet/2021/maui", XamlDialect.Maui) : ("http://schemas.microsoft.com/winfx/2006/xaml/presentation", XamlDialect.WinUI);
    var root = dialect == "MAUI" ? "ContentPage" : "Page";
    return WpfProbe.Report($"<{root} xmlns=\"{space}\"><Grid><{element}/></Grid></{root}>", this.Input, form).Any(i => i.Outcome == MigrationOutcome.Mapped && i.Detail.StartsWith(element + " ", StringComparison.Ordinal));
  }

  /// <summary>Counts the samples again: <c>NATIVEFORMS_XAML_SAMPLES</c> names the folder with the clones.</summary>
  [Test]
  public void Recount_the_samples() {
    if (Environment.GetEnvironmentVariable("NATIVEFORMS_XAML_SAMPLES") is not { Length: > 0 } folder) {
      Assert.Ignore("NATIVEFORMS_XAML_SAMPLES is not set.");
      return;
    }

    var samples = WpfSamples.Count(folder, static root => File.ReadAllText(Path.Combine(root, ".git", File.ReadAllText(Path.Combine(root, ".git", "HEAD")).Trim() is var head && head.StartsWith("ref: ", StringComparison.Ordinal) ? head[5..] : "HEAD")).Trim());
    File.WriteAllText(Path.Combine(WinFormsShippedMappingTests.RepositoryRoot(), "NativeForms.Design.Tests", "Import", "WpfSamples.txt"), samples.Write().ReplaceLineEndings("\n"));
    Assert.That(samples.Rows, Is.Not.Empty);
  }
}
