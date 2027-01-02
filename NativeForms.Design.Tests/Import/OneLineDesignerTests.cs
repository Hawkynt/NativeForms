using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// Designer code without the line breaks a designer writes (#1017): <c>InitializeComponent</c>, the class or the whole
/// file on one line converts to code that parses, compiles and reopens in the designer.
/// </summary>
[TestFixture]
internal sealed class OneLineDesignerTests : ImportFixture {
  private const string OneLineMethod = """
    namespace Store {
      partial class Home {
        private System.Windows.Forms.Button ok;
        private void InitializeComponent() { this.ok = new System.Windows.Forms.Button(); this.ok.Text = "OK"; this.ok.UseVisualStyleBackColor = true; this.ok.AccessibleDefaultActionDescription = "go"; this.ok.Click += new System.EventHandler(this.ok_Click); this.Controls.Add(this.ok); this.IsMdiContainer = true; }
      }
    }
    """;

  private const string OneLineClass = """
    namespace Store {
      partial class Home { private System.Windows.Forms.Button ok; private void InitializeComponent() { this.ok = new System.Windows.Forms.Button(); this.ok.Text = "OK"; this.ok.UseVisualStyleBackColor = true; this.Controls.Add(this.ok); this.ok.Click += new System.EventHandler(this.ok_Click); } }
    }
    """;

  private const string OneLineFile = """
    namespace Store { partial class Home { private System.Windows.Forms.Button ok; private void InitializeComponent() { this.ok = new System.Windows.Forms.Button(); this.ok.Text = "OK"; this.ok.UseVisualStyleBackColor = true; this.Controls.Add(this.ok); this.ok.Click += new System.EventHandler(this.ok_Click); } } }
    """;

  // A component without a counterpart: its field, its statements and the code that uses it are guarded.
  private const string OneLineMissing = """
    namespace Store { partial class Home { private System.Windows.Forms.Button ok; private System.Windows.Forms.HelpProvider help; private System.Windows.Forms.PrintPreviewControl preview; private System.IO.FileSystemWatcher watcher; private void InitializeComponent() { this.ok = new System.Windows.Forms.Button(); this.help = new System.Windows.Forms.HelpProvider(); this.preview = new System.Windows.Forms.PrintPreviewControl(); this.watcher = new System.IO.FileSystemWatcher(); this.preview.Zoom = 1; this.ok.Text = "OK"; this.Controls.Add(this.preview); this.Controls.Add(this.ok); this.ok.Click += new System.EventHandler(this.ok_Click); } } }
    """;

  private const string Code = """
    namespace Store { public partial class Home : System.Windows.Forms.Form { public Home() { InitializeComponent(); } private void ok_Click(object sender, System.EventArgs e) { this.Text = "clicked"; } } }
    """;

  private const string SingleFile = """
    namespace Store { public class Home : System.Windows.Forms.Form { private System.Windows.Forms.Button ok; public Home() { InitializeComponent(); } private void InitializeComponent() { this.ok = new System.Windows.Forms.Button(); this.ok.Text = "OK"; this.AutoScaleBaseSize = new System.Drawing.Size(5, 13); this.Controls.Add(this.ok); this.ok.Click += new System.EventHandler(this.ok_Click); } private void ok_Click(object sender, System.EventArgs e) { this.Text = "clicked"; } } }
    """;

  [TestCase(OneLineMethod, TestName = "InitializeComponent on one line")]
  [TestCase(OneLineClass, TestName = "The class on one line")]
  [TestCase(OneLineFile, TestName = "The file on one line")]
  [TestCase(OneLineMissing, TestName = "Controls without a counterpart on one line")]
  public void Given_ADesignerFileOnOneLine_When_Converted_Then_ItCompilesAndReopens(string designer)
    => AssertConverts(new Dictionary<string, string> { ["Home.Designer.cs"] = designer, ["Home.cs"] = Code });

  [Test]
  public void Given_ASingleFileFormOnOneLine_When_Converted_Then_ItIsSplitAndCompiles() {
    var files = AssertConverts(new Dictionary<string, string> { ["Home.cs"] = SingleFile });
    Assert.Multiple(() => {
      Assert.That(files["Home.cs"], Does.Contain("ok_Click(").And.Not.Contain("void InitializeComponent"));
      Assert.That(files["Home.Designer.cs"], Does.Contain("this.ok.Text = \"OK\";").And.Not.Contain("void ok_Click"));
    });
  }

  [Test]
  public void Given_OneLineCodeUsingAControlWithoutACounterpart_When_Converted_Then_TheGuardsKeepItsNeighbours() {
    var files = AssertConverts(new Dictionary<string, string> {
      ["Home.Designer.cs"] = OneLineMissing.Replace(" { ", " {\r\n", StringComparison.Ordinal).Replace("{\r\nthis.ok", "{ this.ok", StringComparison.Ordinal),
      ["Home.cs"] = """
        namespace Store { public partial class Home : System.Windows.Forms.Form { public Home() { InitializeComponent(); } private void ok_Click(object sender, System.EventArgs e) { this.Text = "clicked"; if (this.Text.Length > 0) this.preview.Zoom = 2; else this.Text = ""; this.preview.Zoom = 3; this.Text = "done"; } } }
        """,
    });
    Assert.That(files["Home.cs"], Does.Contain("this.Text = \"clicked\";").And.Contain("this.Text = \"done\";"));
  }

  [TestCaseSource(typeof(DesignerShapes), nameof(DesignerShapes.Names))]
  public void Given_AnyDesignersCodeWithoutLineBreaks_When_Converted_Then_ItCompilesAndReopens(string name) {
    var shape = DesignerShapes.All[name];
    AssertConverts(shape.Files.ToDictionary(f => f.Key, f => Flatten(f.Value)), shape.ImplicitUsings);
  }

  [Test]
  public void Given_AStatementAfterAnotherOnItsLine_When_Converted_Then_OnlyThatLineIsBroken() {
    const string designer = """
      partial class Home {
        private System.Windows.Forms.Button ok; // the button

        private void InitializeComponent() {
          this.ok = new System.Windows.Forms.Button(); /* first */ this.ok.Text = "OK"; // second
          this.Controls.Add(this.ok);
        }
      }
      """;
    Assert.That(LegacyDesignerCode.BreakLines(designer), Is.EqualTo("""
      partial class Home {
        private System.Windows.Forms.Button ok; // the button

        private void InitializeComponent() {
          this.ok = new System.Windows.Forms.Button(); /* first */
          this.ok.Text = "OK"; // second
          this.Controls.Add(this.ok);
        }
      }
      """));
  }

  [Test]
  public void Given_DesignerCodeWithItsLineBreaks_Then_ItStaysByteForByte() {
    foreach (var (name, shape) in DesignerShapes.All)
      foreach (var (file, text) in shape.Files)
        Assert.That(LegacyDesignerCode.BreakLines(text), Is.SameAs(text), $"{name}: {file}");
  }

  [Test]
  public async Task Given_AProjectWithAOneLineDesignerFileAndResources_When_Imported_Then_ItCompiles() {
    this.Write("Store.csproj", WinFormsProject);
    this.Write("Home.Designer.cs", """
      namespace Store { partial class Home { private System.Windows.Forms.Label title; private void InitializeComponent() { System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(Home)); this.title = new System.Windows.Forms.Label(); resources.ApplyResources(this.title, "title"); this.title.Name = "title"; this.Controls.Add(this.title); resources.ApplyResources(this, "$this"); } } }
      """);
    this.Write("Home.cs", "namespace Store { public partial class Home : System.Windows.Forms.Form { public Home() { InitializeComponent(); } } }");
    this.Write("Home.resx", """
      <?xml version="1.0" encoding="utf-8"?>
      <root>
        <data name="title.Text"><value>Hello</value></data>
        <data name="title.TabIndex" type="System.Int32, mscorlib"><value>3</value></data>
        <data name="$this.Text"><value>Greeter</value></data>
      </root>
      """);

    var result = await this.Import();

    Assert.That(result.Forms.Select(Path.GetFileName), Is.EqualTo(new[] { "Home.Designer.cs" }));
    // The import's own check runs the resource generators, which declare what the designer file calls.
    Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention), Is.Empty, this.Read("Home.Designer.cs"));
    Assert.That(DesignDocument.Parse(this.Read("Home.Designer.cs")).Diagnostics, Is.Empty);
    Assert.That(this.Read("Home.Designer.cs"), Does.Contain("this.title.Text = \"Hello\";").And.Contain("this.Text = \"Greeter\";"));
  }

  [TestCase("Private Sub InitializeComponent() : ok = New Button() : ok.Text = \"OK\" : ok.UseVisualStyleBackColor = True : Controls.Add(ok) : Text = \"Home\" : End Sub", TestName = "VB: InitializeComponent on one line")]
  [TestCase("Private Sub InitializeComponent()\n        Me.ok = New System.Windows.Forms.Button() : Me.ok.Text = \"OK\" : Me.ok.UseVisualStyleBackColor = True : Me.Controls.Add(Me.ok) : Me.Text = \"Home\"\n    End Sub", TestName = "VB: its statements on one line")]
  public async Task Given_AVisualBasicDesignerFileOnOneLine_When_Imported_Then_ItCompiles(string method) {
    await this.ImportVisualBasic($"""
      Partial Class Home
          Inherits System.Windows.Forms.Form
          {method}
          Friend WithEvents ok As Button
      End Class
      """);
  }

  [Test]
  public async Task Given_AVisualBasicDesignerClassOnOneLine_When_Imported_Then_ItCompiles()
    => await this.ImportVisualBasic("Partial Class Home : Inherits System.Windows.Forms.Form : Friend WithEvents ok As Button : Private Sub InitializeComponent() : ok = New Button() : ok.Text = \"OK\" : ok.UseVisualStyleBackColor = True : Controls.Add(ok) : Text = \"Home\" : End Sub : End Class");

  private async Task ImportVisualBasic(string designer) {
    this.Write("Store.vbproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup>
          <TargetFramework>net8.0-windows</TargetFramework>
          <UseWindowsForms>true</UseWindowsForms>
          <RootNamespace>Store</RootNamespace>
        </PropertyGroup>
        <ItemGroup>
          <Import Include="System.Windows.Forms" />
        </ItemGroup>
      </Project>
      """);
    this.Write("Home.Designer.vb", designer);
    this.Write("Home.vb", """
      Public Class Home
          Private Sub ok_Click(sender As Object, e As System.EventArgs) Handles ok.Click
              Text = "clicked"
          End Sub
      End Class
      """);

    var result = await this.Import("Store.vbproj");

    var files = Directory.EnumerateFiles(this.Output, "*.cs", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(this.Output, f), File.ReadAllText);
    Assert.That(result.Forms.Select(Path.GetFileName), Is.EqualTo(new[] { "Home.Designer.cs" }), string.Join("\n", result.Report.Items));
    AssertSound(files, result.Report);
    Assert.That(files["Home.Designer.cs"], Does.Contain("ok.Text = \"OK\";").And.Contain("Text = \"Home\";"));
  }

  private static IReadOnlyDictionary<string, string> AssertConverts(Dictionary<string, string> files, bool implicitUsings = false) {
    var result = WinFormsConverter.Convert(files, referenceDirectory: WinFormsReference.Instance.Folder, implicitUsings: implicitUsings);
    Assert.That(result.Forms, Has.Count.EqualTo(1), string.Join("\n", result.Report.Items));
    AssertSound(result.Files, result.Report, implicitUsings);
    return result.Files;
  }

  /// <summary>No file was broken by the converter, everything compiles, and the designer reads every form without left-overs.</summary>
  private static void AssertSound(IReadOnlyDictionary<string, string> files, MigrationReport report, bool implicitUsings = false) {
    var text = string.Join("\n----\n", files.Select(f => f.Key + "\n" + f.Value));
    Assert.That(report.Items.Where(i => i.Detail.Contains("converter fault", StringComparison.Ordinal)), Is.Empty, text);
    var trees = files.Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)).ToList();
    if (implicitUsings)
      trees.Add(CSharpSyntaxTree.ParseText("global using System;"));
    // The preview has no platform backends; the real build references them.
    var errors = WinFormsReference.Instance.Toolkit.AddSyntaxTrees(trees).WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
      .GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error && !(d.Id == "CS0234" && d.GetMessage(CultureInfo.InvariantCulture).Contains("Backends", StringComparison.Ordinal)));
    Assert.That(errors, Is.Empty, text);
    foreach (var (_, designer) in files.Where(f => f.Key.EndsWith(".Designer.cs", StringComparison.Ordinal))) {
      var doc = DesignDocument.Parse(designer);
      Assert.That(doc.Diagnostics, Is.Empty, designer);
      Assert.That(doc.Write(), Is.EqualTo(designer), "an unedited save writes the file back unchanged");
    }
  }

  /// <summary>The code on one line: line breaks become blanks, comments and regions go.</summary>
  private static string Flatten(string code) {
    var root = CSharpSyntaxTree.ParseText(code).GetCompilationUnitRoot();
    return root.ReplaceTrivia(root.DescendantTrivia(), (trivia, _)
      => trivia.IsKind(SyntaxKind.WhitespaceTrivia) || trivia.IsKind(SyntaxKind.EndOfLineTrivia) || trivia.IsDirective || trivia.HasStructure
        || trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(SyntaxKind.MultiLineCommentTrivia) ? SyntaxFactory.Space : trivia).ToFullString().Trim();
  }
}
