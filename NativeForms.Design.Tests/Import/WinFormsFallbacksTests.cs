using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#236: the importer's fallback policy and the migration report.</summary>
[TestFixture]
internal sealed class WinFormsFallbacksTests {
  // A form as the rewrite step leaves it: toolkit types by simple name, except what has no counterpart.
  private const string Designer = """
    using System.Drawing;
    using Hawkynt.NativeForms;

    namespace App;

    partial class MainForm {
      private System.Windows.Forms.ToolStripContainer container1;
      private Button button1;
      private ImageList images1;
      private System.Windows.Forms.ToolStripPanelRow row1;

      private void InitializeComponent() {
        this.container1 = new System.Windows.Forms.ToolStripContainer();
        this.button1 = new Button();
        this.images1 = new ImageList(16);
        this.row1 = new System.Windows.Forms.ToolStripPanelRow();
        ((System.ComponentModel.ISupportInitialize)(this.container1)).BeginInit();
        this.SuspendLayout();
        this.container1.Location = new Point(12, 40);
        this.container1.Name = "container1";
        this.container1.Size = new Size(300, 200);
        this.container1.Dock = DockStyle.Fill;
        this.container1.TopToolStripPanelVisible = "Orders";
        this.container1.Controls.Add(this.button1);
        this.button1.Text = "OK";
        this.images1.Images.SetKeyName(0, "open");
        this.row1.Text = "Ready";
        this.Controls.Add(this.container1);
        this.images1.Tag = "icons";
        this.container1.Tag = this.row1;
        this.images1.ImageStream = null;
        this.Text = "Main";
        ((System.ComponentModel.ISupportInitialize)(this.container1)).EndInit();
        this.ResumeLayout(false);
      }
    }
    """;

  private const string CodeBehind = """
    using Hawkynt.NativeForms;

    namespace App;

    public partial class MainForm : Form {
      public MainForm() {
        this.InitializeComponent();
        this.container1.BottomToolStripPanelVisible = false;
        this.container1.Visible = true;
        this.row1.Width = 5;
      }
    }
    """;

  // The fixture's examples of unsupported types and members, pinned here so the built-in table can map them later
  // without the fixture losing its examples (#349 maps ToolStripContainer and ToolStripPanelRow).
  private static readonly WinFormsMapping Mapping = WinFormsMappingFile.Merge(WinFormsMapping.Default, [WinFormsMappingFile.Parse("""
    { "format": 1, "name": "Fixture", "version": 1,
      "types": [ { "source": "System.Windows.Forms.ToolStripContainer", "base": "System.Windows.Forms.ContainerControl", "target": null, "fallback": "placeholder", "note": "The fixture's missing control." },
                 { "source": "System.Windows.Forms.ToolStripPanelRow", "base": "System.ComponentModel.Component", "target": null, "fallback": "conditionalCode", "note": "The fixture's missing component." },
                 { "source": "System.Windows.Forms.ImageList", "base": "System.ComponentModel.Component", "target": "ImageList",
                   "properties": [ { "source": "ImageStream", "kind": "unsupported", "fallback": "conditionalCode", "note": "The fixture's unsupported member." } ],
                   "methods": [ { "source": "Images.SetKeyName", "kind": "unsupported", "fallback": "conditionalCode", "note": "The fixture's unsupported member." } ] } ] }
    """, "fixture.json")]);

  // The expectations are written with \n; a checkout with \r\n gives the raw strings those.
  private static WinFormsFallbackResult Run()
    => WinFormsFallbacks.Apply("MainForm.Designer.cs", Designer.ReplaceLineEndings("\n"), "MainForm.cs", CodeBehind.ReplaceLineEndings("\n"), Mapping);

  [Test]
  public void Inline_statements_do_not_swallow_siblings_or_move_hooks_outside_the_class() {
    const string designer = "partial class Home { private System.Windows.Forms.ImageList images1; private void InitializeComponent() { Text = \"A\"; this.images1.ImageStream = null; this.TopMost = true; } }";
    const string code = "partial class Home : Form { public Home() { InitializeComponent(); } }";
    var result = WinFormsFallbacks.Apply("Home.Designer.cs", designer, "Home.cs", code, Mapping);
    Assert.Multiple(() => {
      Assert.That(result.Designer, Does.Contain("Text = \"A\";").And.Contain("this.TopMost = true;"));
      Assert.That(result.Designer, Does.Not.Contain("this.images1.ImageStream = null;"));
      Assert.That(result.CodeBehind, Does.Contain("this.images1.ImageStream = null;"));
      Assert.That(DesignDocument.Parse(result.Designer).HasInitializeComponent, Is.True);
      Assert.That(CSharpSyntaxTree.ParseText(result.Designer).GetDiagnostics(), Is.Empty);
      Assert.That(CSharpSyntaxTree.ParseText(result.CodeBehind).GetDiagnostics(), Is.Empty);
    });
  }

  [Test]
  public void Given_a_code_behind_whose_class_of_that_name_is_in_another_namespace_Then_the_moved_settings_go_to_the_designer_class() {
    // TesterVB of FastColoredTextBox: MainForm.Designer.vb declares App.MainForm, MainForm.vb an unrelated App.App.MainForm.
    const string designer = "namespace App { partial class MainForm { private System.Windows.Forms.ImageList images1; private void InitializeComponent() { this.images1.ImageStream = null; } } }";
    const string code = "namespace App { namespace App { public class MainForm : Form { } } }";
    var result = WinFormsFallbacks.Apply("MainForm.Designer.cs", designer, "MainForm.cs", code, Mapping);
    var root = CSharpSyntaxTree.ParseText(result.CodeBehind).GetCompilationUnitRoot();
    var holder = root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MethodDeclarationSyntax>().Single(m => m.Identifier.ValueText == "OnUnsupportedWinFormsMembers")
      .Parent as Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax;
    Assert.Multiple(() => {
      Assert.That(CSharpSyntaxTree.ParseText(result.CodeBehind).GetDiagnostics(), Is.Empty);
      Assert.That(holder!.Modifiers.Any(m => m.ValueText == "partial"), Is.True, result.CodeBehind);
      Assert.That(((Microsoft.CodeAnalysis.CSharp.Syntax.BaseNamespaceDeclarationSyntax)holder.Parent!).Name.ToString(), Is.EqualTo("App"), result.CodeBehind);
      Assert.That(holder.Parent!.Parent, Is.TypeOf<Microsoft.CodeAnalysis.CSharp.Syntax.CompilationUnitSyntax>(), result.CodeBehind);
    });
  }

  [Test]
  public void Given_AToolStripContainer_Then_APlaceholderPanelNamedContainer1WithTheSameBoundsExists_AndTheReportListsItWithItsLocation() {
    var result = Run();
    var entry = result.Report.Items.Single(i => i.Item == "container1 (ToolStripContainer)");

    Assert.Multiple(() => {
      Assert.That(result.Designer, Does.Contain("[global::Hawkynt.NativeForms.ComponentModel.MigratedFrom(\"System.Windows.Forms.ToolStripContainer\")]\n  private global::Hawkynt.NativeForms.Panel container1;"));
      Assert.That(result.Designer, Does.Contain("this.container1 = new global::Hawkynt.NativeForms.Panel();"));
      Assert.That(result.Designer, Does.Contain("this.container1.Location = new Point(12, 40);"));
      Assert.That(result.Designer, Does.Contain("this.container1.Size = new Size(300, 200);"));
      Assert.That(result.Designer, Does.Contain("this.container1.Dock = DockStyle.Fill;"));
      Assert.That(result.Designer, Does.Contain("this.container1.Controls.Add(this.button1);"), "children stay");
      Assert.That(entry.Outcome, Is.EqualTo(MigrationOutcome.Fallback));
      Assert.That((entry.File, entry.Line), Is.EqualTo(("MainForm.Designer.cs", 7)));
    });
  }

  [Test]
  public void Given_UnsupportedSettings_Then_TheyMoveToOnUnsupportedWinFormsMembers_UnderTheOriginalSymbol_WithFileAndLine() {
    var result = Run();
    var mdi = result.Report.Items.Single(i => i.Item == "images1.ImageStream");
    var keyName = result.Report.Items.Single(i => i.Item == "images1.Images.SetKeyName");
    var minExtra = result.Report.Items.Single(i => i.Item == "container1.TopToolStripPanelVisible");

    Assert.Multiple(() => {
      Assert.That(result.Designer, Does.Not.Contain("ImageStream").And.Not.Contain("SetKeyName").And.Not.Contain("TopToolStripPanelVisible").And.Not.Contain("BeginInit"));
      Assert.That(result.Designer, Does.Contain("this.OnUnsupportedWinFormsMembers();\n  }"));
      Assert.That(result.Designer, Does.Contain("partial void OnUnsupportedWinFormsMembers();"));
      Assert.That(result.CodeBehind, Does.Contain("partial void OnUnsupportedWinFormsMembers() {\n#if WINFORMS_ORIGINAL\n    ((System.ComponentModel.ISupportInitialize)(this.container1)).BeginInit();"));
      Assert.That(result.CodeBehind, Does.Contain("    this.images1.Images.SetKeyName(0, \"open\");\n    this.images1.ImageStream = null;\n    ((System.ComponentModel.ISupportInitialize)(this.container1)).EndInit();\n#endif\n  }"));
      Assert.That((mdi.File, mdi.Line, mdi.Outcome), Is.EqualTo(("MainForm.Designer.cs", 31, MigrationOutcome.Fallback)));
      Assert.That(mdi.Original, Is.EqualTo("this.images1.ImageStream = null;"));
      Assert.That(mdi.MovedTo, Does.StartWith("MainForm.cs:"));
      Assert.That(result.CodeBehind.Split('\n')[int.Parse(mdi.MovedTo!.Split(':')[1]) - 1].Trim(), Is.EqualTo("this.images1.ImageStream = null;"));
      Assert.That(keyName.Outcome, Is.EqualTo(MigrationOutcome.Fallback));
      Assert.That(minExtra.Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
      Assert.That(result.Report.Items.Where(i => i.Item.EndsWith("(as ISupportInitialize)", StringComparison.Ordinal)).Select(i => i.Item), Is.EqualTo(new[] { "container1.BeginInit (as ISupportInitialize)", "container1.EndInit (as ISupportInitialize)" }));
    });
  }

  [Test]
  public void Given_AMissingComponent_Then_ItAndEveryStatementUsingItAreKeptUnderTheOriginalSymbol() {
    var result = Run();

    Assert.Multiple(() => {
      Assert.That(result.Designer, Does.Contain("#if WINFORMS_ORIGINAL\n  private System.Windows.Forms.ToolStripPanelRow row1;\n#endif"));
      Assert.That(result.Designer, Does.Contain("#if WINFORMS_ORIGINAL\n    this.container1.Tag = this.row1;\n#endif"), "a placeholder statement that uses the component too");
      Assert.That(result.Designer, Does.Contain("#if WINFORMS_ORIGINAL\n    this.row1.Text = \"Ready\";\n#endif"));
      Assert.That(result.Report.Items.Single(i => i.Item == "row1 (ToolStripPanelRow)").Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
    });
  }

  [Test]
  public void Given_CodeBehindUsingWhatAPlaceholderLacks_Then_ItIsGuarded_AndWhatItHasStays() {
    var result = Run();
    var position = result.Report.Items.Single(i => i.Item == "this.container1.BottomToolStripPanelVisible = false;");

    Assert.Multiple(() => {
      Assert.That(result.CodeBehind, Does.Contain("#if WINFORMS_ORIGINAL\n    this.container1.BottomToolStripPanelVisible = false;\n#endif"));
      Assert.That(result.CodeBehind, Does.Contain("#if WINFORMS_ORIGINAL\n    this.row1.Width = 5;\n#endif"));
      Assert.That(result.CodeBehind, Does.Contain("\n    this.container1.Visible = true;"));
      Assert.That(result.CodeBehind, Does.Not.Contain("#if WINFORMS_ORIGINAL\n    this.container1.Visible"));
      Assert.That((position.File, position.Line, position.Outcome), Is.EqualTo(("MainForm.cs", 8, MigrationOutcome.NeedsAttention)));
    });
  }

  [Test]
  public void Given_AnUnbracedBodyUsingWhatAPlaceholderLacks_Then_TheGuardGetsABlock_AndTheFileParses() {
    const string code = """
      using Hawkynt.NativeForms;

      namespace App;

      public partial class MainForm : Form {
        public void Print(bool ok, int[] items, object gate) {
          if (ok)
            this.container1.BottomToolStripPanelVisible = false;
          else
            this.row1.Width = 5;
          foreach (var item in items)
            this.row1.Width = item;
          while (ok)
            this.container1.BottomToolStripPanelVisible = false;
          for (var i = 0; i < 2; ++i)
            this.container1.BottomToolStripPanelVisible = false;
          do
            this.container1.BottomToolStripPanelVisible = false;
          while (ok);
          using (new System.IO.MemoryStream())
            this.container1.BottomToolStripPanelVisible = false;
          lock (gate)
            this.container1.BottomToolStripPanelVisible = false;
          if (ok) this.container1.BottomToolStripPanelVisible = false; else this.container1.Visible = true;
          done: this.container1.BottomToolStripPanelVisible = false;
        }
      }
      """;

    var result = WinFormsFallbacks.Apply("MainForm.Designer.cs", Designer.ReplaceLineEndings("\n"), "MainForm.cs", code.ReplaceLineEndings("\n"), Mapping);
    var tree = CSharpSyntaxTree.ParseText(result.CodeBehind);
    var original = CSharpSyntaxTree.ParseText(result.CodeBehind, new CSharpParseOptions(preprocessorSymbols: [WinFormsFallbacks.OriginalSymbol]));
    var guarded = result.Report.Items.Where(i => i.File == "MainForm.cs").ToList();

    Assert.Multiple(() => {
      Assert.That(tree.GetDiagnostics(), Is.Empty, result.CodeBehind);
      Assert.That(original.GetDiagnostics(), Is.Empty, result.CodeBehind);
      Assert.That(guarded, Has.Count.EqualTo(10), result.CodeBehind);
      Assert.That(result.CodeBehind, Does.Contain("    if (ok) {\n#if WINFORMS_ORIGINAL\n      this.container1.BottomToolStripPanelVisible = false;\n#endif\n    }\n    else {\n"));
      Assert.That(result.CodeBehind, Does.Contain("else this.container1.Visible = true;"));
      // Built without the symbol, each body is an empty block; with it, the original statement is back in place.
      var bodies = original.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.BlockSyntax>()
        .Where(b => b.Parent is not Microsoft.CodeAnalysis.CSharp.Syntax.BaseMethodDeclarationSyntax).ToList();
      Assert.That(bodies.Select(b => b.Statements.Count), Is.All.EqualTo(1));
    });
  }

  [Test]
  public void Given_ControlFlowWhoseConditionUsesAMissingComponent_Then_TheWholeStatementIsGuarded() {
    // The shape of the printing sample (#600): if (printDialog1.ShowDialog() == DialogResult.OK) { ... }
    // with printDialog1 kept under #if. Guarding only the body left the condition naming a field that is gone.
    const string code = """
      using Hawkynt.NativeForms;

      namespace App;

      public partial class MainForm : Form {
        public void Print(object sender, System.EventArgs e) {
          if (this.row1.Height > 0) {
            this.Text = "Printing";
          } else
            this.Text = "Idle";
          while (row1.Visible)
            this.Text = "Waiting";
          switch (row1.Index) {
            case 0:
              break;
          }
          this.Show(this.row1);
          object kept = row1;
          if (this.Text == "") {
            this.Text = "None";
          } else if (row1.Visible) {
            this.Text = "Row";
          }
          this.Text = "Done";
        }
      }
      """;

    var result = WinFormsFallbacks.Apply("MainForm.Designer.cs", Designer.ReplaceLineEndings("\n"), "MainForm.cs", code.ReplaceLineEndings("\n"), Mapping);
    var tree = CSharpSyntaxTree.ParseText(result.CodeBehind);
    var compiled = tree.GetRoot().DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.IdentifierNameSyntax>().Select(i => i.Identifier.ValueText);
    var guarded = result.Report.Items.Where(i => i.File == "MainForm.cs").ToList();

    Assert.Multiple(() => {
      Assert.That(tree.GetDiagnostics(), Is.Empty, result.CodeBehind);
      Assert.That(compiled, Has.No.Member("row1"), result.CodeBehind);
      Assert.That(result.CodeBehind, Does.Contain("#if WINFORMS_ORIGINAL\n    if (this.row1.Height > 0) {"), result.CodeBehind);
      Assert.That(result.CodeBehind, Does.Contain("\n    this.Text = \"Done\";"));
      Assert.That(guarded.Select(i => i.Line), Is.EqualTo(new[] { 7, 11, 13, 17, 18, 21 }), string.Join("\n", guarded.Select(i => $"{i.Line} {i.Item}")));
      Assert.That(guarded, Has.All.Property("Outcome").EqualTo(MigrationOutcome.NeedsAttention));
    });
  }

  [Test]
  public void Given_TheRewrittenForm_Then_TheProjectStillBuilds_AndBuildsWithTheOriginalSymbolUndefined() {
    var result = Run();
    var parse = new CSharpParseOptions(LanguageVersion.Preview);
    var compilation = CSharpCompilation.Create("Fallbacks" + Guid.NewGuid().ToString("N"),
      [CSharpSyntaxTree.ParseText(result.Designer, parse, "MainForm.Designer.cs"), CSharpSyntaxTree.ParseText(result.CodeBehind, parse, "MainForm.cs")],
      References(), new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Disable));
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors) + Environment.NewLine + result.Designer + Environment.NewLine + result.CodeBehind);
  }

  [Test]
  public void Given_FilesWithCrLf_Then_TheRewrittenFilesKeepCrLf() {
    var result = WinFormsFallbacks.Apply("MainForm.Designer.cs", Designer.ReplaceLineEndings("\r\n"), "MainForm.cs", CodeBehind.ReplaceLineEndings("\r\n"), Mapping);

    Assert.Multiple(() => {
      Assert.That(result.Designer.Replace("\r\n", ""), Does.Not.Contain('\n'));
      Assert.That(result.CodeBehind.Replace("\r\n", ""), Does.Not.Contain('\n'));
      Assert.That(result.CodeBehind, Does.Contain("partial void OnUnsupportedWinFormsMembers() {\r\n#if WINFORMS_ORIGINAL\r\n"));
    });
  }

  [Test]
  public void Given_AFormWithNothingUnsupported_Then_BothFilesStayByteForByte() {
    const string designer = """
      using Hawkynt.NativeForms;
      namespace App;
      partial class Plain {
        private Button button1;
        private void InitializeComponent() {
          this.button1 = new Button();
          this.button1.Text = "OK";
          this.Controls.Add(this.button1);
        }
      }
      """;
    const string code = "using Hawkynt.NativeForms;\nnamespace App;\npublic partial class Plain : Form { }\n";

    var result = WinFormsFallbacks.Apply("Plain.Designer.cs", designer, "Plain.cs", code);

    Assert.Multiple(() => {
      Assert.That(result.Designer, Is.EqualTo(designer));
      Assert.That(result.CodeBehind, Is.EqualTo(code));
      Assert.That(result.Report.Items, Is.Empty);
    });
  }

  [Test]
  public void Given_AReport_Then_MarkdownListsEachFile_WithTheEntriesNeedingAttentionFirst() {
    var markdown = Run().Report.ToMarkdown();

    Assert.Multiple(() => {
      Assert.That(markdown, Does.StartWith("# Migration report\n"));
      Assert.That(markdown, Does.Contain("## MainForm.Designer.cs").And.Contain("## MainForm.cs"));
      Assert.That(markdown, Does.Contain("| 7 | container1 (ToolStripContainer) | fallback |"));
      Assert.That(markdown.IndexOf("needs attention |", StringComparison.Ordinal), Is.LessThan(markdown.IndexOf("| fallback |", StringComparison.Ordinal)));
    });
  }

  [Test]
  public void Given_AReport_Then_ItsJsonFollowsTheSchema_AndReadsBack() {
    var report = Run().Report;
    var json = report.ToJson();
    var back = MigrationReport.FromJson(json);

    using var schema = JsonDocument.Parse(MigrationReport.JsonSchema);
    using var document = JsonDocument.Parse(json);
    var problems = new List<string>();
    Validate(schema.RootElement, document.RootElement, "$", problems);

    Assert.Multiple(() => {
      Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
      Assert.That(back.Items, Is.EqualTo(report.Items));
      Assert.That(document.RootElement.GetProperty("summary").GetProperty("needsAttention").GetInt32(), Is.EqualTo(report.Count(MigrationOutcome.NeedsAttention)));
    });
  }

  [Test]
  public void Given_AnEntryOfAConvertedFile_Then_ItsJsonNamesBothPlaces_AndReadsBack() {
    // #620: an entry of a Visual Basic file names the converted C# line, and the other way round.
    var report = new MigrationReport();
    report.Add(new("Form1.vb", 6, "MsgBox", MigrationOutcome.NeedsAttention, "Choose.") { ConvertedTo = "Form1.cs:14" });
    report.Add(new("Form1.cs", 9, "CS1061", MigrationOutcome.NeedsAttention, "No Focus.") { ConvertedFrom = "Form1.vb:5" });
    var json = report.ToJson();

    using var schema = JsonDocument.Parse(MigrationReport.JsonSchema);
    using var document = JsonDocument.Parse(json);
    var problems = new List<string>();
    Validate(schema.RootElement, document.RootElement, "$", problems);

    Assert.Multiple(() => {
      Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
      Assert.That(MigrationReport.FromJson(json).Items, Is.EqualTo(report.Items));
      Assert.That(document.RootElement.GetProperty("items")[0].GetProperty("convertedTo").GetString(), Is.EqualTo("Form1.cs:14"));
      Assert.That(report.ToMarkdown(), Does.Contain("Choose. Converted to Form1.cs:14.").And.Contain("No Focus. Converted from Form1.vb:5."));
    });
  }

  [Test]
  public void Given_TheSchema_Then_ItRejectsAnUnknownOutcome_AndAMissingField() {
    using var schema = JsonDocument.Parse(MigrationReport.JsonSchema);
    using var bad = JsonDocument.Parse("""{ "version": 1, "summary": { "mapped": 0, "adjusted": 0, "fallback": 0, "needsAttention": 0 }, "items": [ { "file": "a", "line": 1, "item": "x", "outcome": "lost" } ] }""");
    var problems = new List<string>();
    Validate(schema.RootElement, bad.RootElement, "$", problems);

    Assert.Multiple(() => {
      Assert.That(problems, Has.Some.Contains("$.items[0].outcome"));
      Assert.That(problems, Has.Some.Contains("detail"));
      Assert.Throws<FormatException>(() => MigrationReport.FromJson("""{ "version": 2, "items": [] }"""));
    });
  }

  /// <summary>The part of JSON Schema the report's schema uses: type, const, enum, minimum, required, properties, additionalProperties, items.</summary>
  private static void Validate(JsonElement schema, JsonElement value, string path, List<string> problems) {
    if (schema.TryGetProperty("type", out var type)) {
      var ok = type.GetString() switch {
        "object" => value.ValueKind == JsonValueKind.Object,
        "array" => value.ValueKind == JsonValueKind.Array,
        "string" => value.ValueKind == JsonValueKind.String,
        "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        _ => false,
      };
      if (!ok) {
        problems.Add($"{path} is not {type.GetString()}");
        return;
      }
    }

    if (schema.TryGetProperty("const", out var constant) && constant.GetRawText() != value.GetRawText())
      problems.Add($"{path} is not {constant.GetRawText()}");
    if (schema.TryGetProperty("enum", out var values) && !values.EnumerateArray().Any(v => v.GetRawText() == value.GetRawText()))
      problems.Add($"{path} is not one of {values.GetRawText()}");
    if (schema.TryGetProperty("minimum", out var minimum) && value.GetInt64() < minimum.GetInt64())
      problems.Add($"{path} is below {minimum.GetInt64()}");

    if (value.ValueKind == JsonValueKind.Object) {
      if (schema.TryGetProperty("required", out var required))
        foreach (var name in required.EnumerateArray().Select(r => r.GetString()!))
          if (!value.TryGetProperty(name, out _))
            problems.Add($"{path} lacks {name}");

      var properties = schema.TryGetProperty("properties", out var p) ? p : default;
      foreach (var property in value.EnumerateObject())
        if (properties.ValueKind == JsonValueKind.Object && properties.TryGetProperty(property.Name, out var sub))
          Validate(sub, property.Value, path + "." + property.Name, problems);
        else if (schema.TryGetProperty("additionalProperties", out var additional) && additional.ValueKind == JsonValueKind.False)
          problems.Add($"{path} has {property.Name}");
    }

    if (value.ValueKind == JsonValueKind.Array && schema.TryGetProperty("items", out var items)) {
      var i = 0;
      foreach (var element in value.EnumerateArray())
        Validate(items, element, $"{path}[{i++}]", problems);
    }
  }

  private static IEnumerable<MetadataReference> References() {
    var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).ToHashSet(StringComparer.OrdinalIgnoreCase);
    paths.Add(typeof(Control).Assembly.Location);
    return paths.Where(File.Exists).Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
  }
}
