using Hawkynt.NativeForms.Design;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Hawkynt.NativeForms.Designer.Tests;

[TestFixture]
[NonParallelizable]
internal sealed class DesignerDiagnosticsTests {
#pragma warning disable RS1001, RS2008 // Test-only in-memory analyzer, never discovered or packaged.
  private sealed class TestAnalyzer : DiagnosticAnalyzer {
    private static readonly DiagnosticDescriptor _rule = new("TEST001", "Review", "Review this source", "Tests", DiagnosticSeverity.Warning, true);
    public override System.Collections.Immutable.ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [_rule];
    public override void Initialize(AnalysisContext context) {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterSyntaxTreeAction(c =>
        c.ReportDiagnostic(Diagnostic.Create(_rule, c.Tree.GetRoot(c.CancellationToken).GetFirstToken().GetLocation())));
    }
  }
#pragma warning restore RS1001, RS2008

  [Test]
  public async Task Project_analyzers_only_populate_rows_for_open_files() {
    using var scratch = new ScratchFolder();
    scratch.MainForm();
    var code = new CodeDocument(CodeDocumentKind.CodeBehind, scratch.File("MainForm.cs"), "\r\n");
    using var workspace = await DesignWorkspace.LoadAsync(scratch.Path);
    var project = workspace.Project.AddDocument("Other.cs", "class Other {}", filePath: scratch.File("Other.cs")).Project
      .AddAnalyzerReference(new AnalyzerImageReference([new TestAnalyzer()]));
    var results = await DesignerWindow.CollectDiagnosticsAsync(project, [code], CancellationToken.None);
    var review = results.Single(d => d.Code == "TEST001");
    Assert.That(review.Document, Is.SameAs(code));
    Assert.That(review.Severity, Is.EqualTo("Warning"));
    Assert.That(review.Line, Is.EqualTo(1));
  }

  [Test]
  public async Task Closing_the_last_editor_drops_pending_diagnostics_and_markers() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    try {
      var code = window.ViewCode()!;
      code.Editor.Text += "\n#error OldTab";
      await window.PendingDiagnostics;
      Assert.That(code.Editor.Markers, Is.Not.Empty);
      code.Editor.Text += "WithPendingEdit";
      window.Panes.Close(code.Pane);
      await window.PendingDiagnostics;
      Assert.That(code.Editor.Markers, Is.Empty);
      Assert.That(window.ErrorList.Items.Cast<ErrorRow>().Select(r => r.Code), Has.No.Member("CS1029"));
    } finally {
      window.StopCodeDiagnostics();
    }
  }

  private static DesignerWindow Open(ScratchFolder scratch) {
    var window = new DesignerWindow(new SmokePrompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    File.WriteAllText(scratch.File("Usings.cs"), "global using Hawkynt.NativeForms; global using System.Drawing;");
    Assert.That(window.Open(scratch.MainForm()), Is.True);
    window.EnableCodeDiagnostics();
    return window;
  }

  [Test]
  public async Task Unsaved_identifiers_are_marked_navigable_and_cleared_on_correction() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    try {
      var editor = window.ViewCode()!.Editor;
      var original = editor.Text;
      editor.Text = original.Replace("InitializeComponent();", "InitializeComponent();\n        UnknownName();");
      var unrelated = editor.AddMarker(0, 3, TextMarkerKind.Background);
      var bookmark = editor.AddGutterMarker(0, GutterMarkerKind.Bookmark);
      await window.PendingDiagnostics;
      var row = window.ErrorList.Items.Cast<ErrorRow>().Single(r => r.Code == "CS0103");
      var marker = editor.Markers.Single(m => m.ToolTipText?.Contains("CS0103") == true);
      Assert.Multiple(() => {
        Assert.That(row.File, Is.EqualTo("MainForm.cs"));
        Assert.That(row.Line, Is.EqualTo(8));
        Assert.That(row.Severity, Is.EqualTo("Error"));
        Assert.That(row.Message, Does.Contain("UnknownName"));
        Assert.That(marker.Kind, Is.EqualTo(TextMarkerKind.Squiggle));
        Assert.That(marker.StartOffset, Is.EqualTo(editor.Text.IndexOf("UnknownName", StringComparison.Ordinal)));
        Assert.That(editor.ShowMarkerMargin, Is.True);
        Assert.That(editor.GetGutterMarkers(7).Single().Kind, Is.EqualTo(GutterMarkerKind.Error));
        Assert.That(File.ReadAllText(scratch.File("MainForm.cs")), Is.EqualTo(DesignerSamples.Code));
      });
      window.ViewDesigner();
      window.ErrorList.SelectedItem = row;
      Assert.That(window.OpenSelectedError(), Is.True);
      Assert.That(editor.SelectedText, Is.EqualTo("UnknownName"));
      editor.SelectedText = "AnotherMissingName";
      editor.Text = original;
      await window.PendingDiagnostics;
      Assert.Multiple(() => {
        Assert.That(editor.Markers, Is.EquivalentTo(new[] { unrelated }));
        Assert.That(editor.GutterMarkers, Is.EquivalentTo(new[] { bookmark }));
        Assert.That(window.ErrorList.Items.Cast<ErrorRow>().Select(r => r.Code), Has.No.Member("CS0103"));
      });
    } finally {
      window.StopCodeDiagnostics();
    }
  }

  [Test]
  public async Task Filters_follow_the_active_tab_and_diagnostics_use_both_unsaved_partials() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    try {
      var code = window.ViewCode()!;
      code.Editor.Text += "\n#warning review";
      var designer = window.ViewDesignerFile()!;
      designer.Editor.Text = designer.Editor.Text.Replace("this.SuspendLayout();", "MissingHelper();");
      await window.PendingDiagnostics;
      string[] Codes() => [.. window.ErrorList.Items.Cast<ErrorRow>().Select(r => r.Code)];
      Assert.That(Codes(), Is.SupersetOf(new[] { "CS0103", "CS1030" }));
      window.CurrentErrorsOnly.Checked = true;
      Assert.That(Codes(), Has.No.Member("CS1030"));
      window.ViewCode();
      Assert.That(Codes(), Has.Member("CS1030"));
      Assert.That(Codes(), Has.No.Member("CS0103"));
      window.CurrentErrorsOnly.Checked = false;
      window.ErrorSeverity.SelectedIndex = 1;
      Assert.That(Codes(), Has.No.Member("CS1030"));
      Assert.That(Codes(), Has.Member("CS0103"));
      code.Editor.Text = code.Editor.Text.Replace("public MainForm()", "void MissingHelper() { }\n    public MainForm()");
      await window.PendingDiagnostics;
      Assert.That(Codes(), Has.No.Member("CS0103"));
      Assert.That(designer.Editor.Markers.Any(m => m.ToolTipText?.Contains("CS0103") == true), Is.False);
    } finally {
      window.StopCodeDiagnostics();
    }
  }
}
