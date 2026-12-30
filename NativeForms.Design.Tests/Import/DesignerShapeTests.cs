using System.Globalization;
using System.Text;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// The designer-code shapes of older and other designers (#476): each one of <see cref="DesignerShapes"/> converts,
/// compiles and reopens in the designer, and <c>DesignerShapes.baseline</c> ratchets what is still left over.
/// </summary>
[TestFixture]
internal sealed class DesignerShapeTests : ImportFixture {
  // Statements the importer itself writes; they are not left-overs of the original shape.
  private static readonly string[] OwnStatements = ["DisposeImportedComponents", WinFormsFallbacks.UnsupportedMethod];

  private static WinFormsConversionResult Convert(DesignerShapes.Shape shape)
    => WinFormsConverter.Convert(shape.Files, referenceDirectory: WinFormsReference.Instance.Folder, implicitUsings: shape.ImplicitUsings);

  /// <summary>What a converted shape leaves over, as ratchet rows: counts, then one row per item that needs attention.</summary>
  private static SortedDictionary<string, string> Measure(string name, DesignerShapes.Shape shape) {
    var result = Convert(shape);
    var rows = new SortedDictionary<string, string>(StringComparer.Ordinal);
    var attention = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).ToList();
    var trees = result.Files.Select(p => CSharpSyntaxTree.ParseText(p.Value, path: p.Key)).ToList();
    if (shape.ImplicitUsings)
      trees.Add(CSharpSyntaxTree.ParseText("global using System;"));
    // The preview has no platform backends; the real build references them.
    var errors = WinFormsReference.Instance.Toolkit.AddSyntaxTrees(trees).WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
      .GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error && !(d.Id == "CS0234" && d.GetMessage(CultureInfo.InvariantCulture).Contains("Backends", StringComparison.Ordinal))).ToList();
    int parse = 0, opaque = 0, foreign = 0;
    foreach (var form in result.Forms) {
      var doc = DesignDocument.Parse(result.Files[form]);
      parse += doc.Diagnostics.Count;
      foreach (var s in doc.Statements.Where(s => s.Kind is DesignStatementKind.Opaque or DesignStatementKind.Foreign && !OwnStatements.Any(s.Original!.ToString().Contains))) {
        if (s.Kind == DesignStatementKind.Opaque)
          ++opaque;
        else
          ++foreign;
        rows[$"{name} {s.Kind.ToString().ToLowerInvariant()}: {s.Original!.ToString().Split('\n')[0].Trim()}"] = "left";
      }
    }

    rows[$"{name}: forms"] = result.Forms.Count.ToString(CultureInfo.InvariantCulture);
    rows[$"{name}: guarded"] = result.Files.Values.Sum(f => f.Split("#if " + WinFormsFallbacks.OriginalSymbol).Length - 1).ToString(CultureInfo.InvariantCulture);
    rows[$"{name}: attention"] = attention.Count.ToString(CultureInfo.InvariantCulture);
    rows[$"{name}: compile errors"] = errors.Count.ToString(CultureInfo.InvariantCulture);
    rows[$"{name}: parse diagnostics"] = parse.ToString(CultureInfo.InvariantCulture);
    rows[$"{name}: opaque"] = opaque.ToString(CultureInfo.InvariantCulture);
    rows[$"{name}: foreign"] = foreign.ToString(CultureInfo.InvariantCulture);
    foreach (var item in attention)
      rows[$"{name} attention: {item.File} {item.Item} {item.Detail.Split(" Original statement", 2)[0]}".TrimEnd()] = "left";
    foreach (var error in errors)
      rows[$"{name} compile: {error.Id} {error.GetMessage(CultureInfo.InvariantCulture)}"] = "left";
    return rows;
  }

  [Test]
  public void Given_EveryShape_Then_WhatIsLeftDoesNotGrowBeyondTheBaseline() {
    var path = Path.Combine(RepositoryRoot(), "NativeForms.Design.Tests", "Import", "DesignerShapes.baseline");
    var current = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var (name, shape) in DesignerShapes.All)
      foreach (var (key, value) in Measure(name, shape))
        current[key] = value;

    var regenerate = Environment.GetEnvironmentVariable("NATIVEFORMS_REGENERATE_DOCS") == "1";
    if (regenerate && !File.Exists(path))
      File.WriteAllText(path, WriteBaseline(current));
    Assert.That(File.Exists(path), Is.True, $"{path} is missing; write it with NATIVEFORMS_REGENERATE_DOCS=1.");

    var committed = ReadBaseline(File.ReadAllText(path));
    List<string> worse = [], better = [];
    // A shape the baseline does not know yet is recorded as it is, by a regenerating run.
    var added = DesignerShapes.Names.Where(n => !committed.ContainsKey($"{n}: forms")).ToList();
    if (added.Count > 0 && !regenerate)
      Assert.Fail($"DesignerShapes.baseline has no rows for {string.Join(", ", added)}; record them with NATIVEFORMS_REGENERATE_DOCS=1.");
    foreach (var key in committed.Keys.Union(current.Keys).Where(k => !added.Exists(n => k.StartsWith(n + ":", StringComparison.Ordinal) || k.StartsWith(n + " ", StringComparison.Ordinal))).Order(StringComparer.Ordinal)) {
      var was = committed.GetValueOrDefault(key);
      var now = current.GetValueOrDefault(key);
      if (was == now)
        continue;
      // A count is worse when it grows (forms: when it shrinks); an item row is worse when it appears.
      var isCount = int.TryParse(was ?? now, out _);
      var grew = isCount ? int.Parse(now ?? "0", CultureInfo.InvariantCulture) > int.Parse(was ?? "0", CultureInfo.InvariantCulture) : was is null;
      (grew != key.EndsWith(": forms", StringComparison.Ordinal) ? worse : better).Add($"{key}: {was ?? "-"} → {now ?? "-"}");
    }

    Assert.That(worse, Is.Empty, "A designer-code shape converts worse than DesignerShapes.baseline records:" + Environment.NewLine + string.Join(Environment.NewLine, worse));
    if (better.Count > 0 || added.Count > 0) {
      if (regenerate)
        File.WriteAllText(path, WriteBaseline(current));
      else
        TestContext.Out.WriteLine("A shape converts better; rewrite DesignerShapes.baseline with NATIVEFORMS_REGENERATE_DOCS=1:" + Environment.NewLine + string.Join(Environment.NewLine, better));
    }
  }

  /// <summary>
  /// The guarded members of the shapes: the WinForms look, text renderer and initialization brackets NativeForms has no
  /// counterpart for on purpose. Everything else the shapes set converts (#590).
  /// </summary>
  private static readonly string[] WithoutCounterpart = ["BeginInit", "EndInit", "UseCompatibleTextRendering", "UseVisualStyleBackColor"];

  [TestCaseSource(typeof(DesignerShapes), nameof(DesignerShapes.Names))]
  public void Given_AShape_Then_OnlyMembersWithoutACounterpartAreGuarded(string name) {
    var result = Convert(DesignerShapes.All[name]);
    var guarded = result.Files.Values.SelectMany(f => CSharpSyntaxTree.ParseText(f).GetRoot().DescendantTrivia())
      .Where(t => t.IsKind(SyntaxKind.DisabledTextTrivia))
      .SelectMany(t => t.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToList();
    var dropped = result.Report.Items.Where(i => i.Detail.StartsWith("Dropped: ", StringComparison.Ordinal)).ToList();

    Assert.Multiple(() => {
      Assert.That(guarded, Is.All.Matches<string>(line => WithoutCounterpart.Any(m => line.Contains("." + m, StringComparison.Ordinal))));
      Assert.That(dropped, Has.Count.EqualTo(guarded.Count), "each one is reported with its reason");
    });
  }

  private static string WriteBaseline(SortedDictionary<string, string> rows) {
    var text = new StringBuilder("""
      # The designer-code shapes ratchet (#476), checked by DesignerShapeTests against DesignerShapes.cs.
      # Per shape: forms found, #if WINFORMS_ORIGINAL blocks (dropped and unsupported members), report entries that
      # need attention, compile errors, designer parse diagnostics and statements the designer shows read-only
      # (opaque) or would move on save (foreign); then every such item by name. A row that gets worse fails the
      # test; NATIVEFORMS_REGENERATE_DOCS=1 rewrites the file once a shape converts better or a new shape is added.

      """).Append('\n');
    foreach (var (key, value) in rows)
      text.Append(CultureInfo.InvariantCulture, $"{key} = {value}\n");
    return text.ToString();
  }

  private static SortedDictionary<string, string> ReadBaseline(string text) {
    var rows = new SortedDictionary<string, string>(StringComparer.Ordinal);
    foreach (var raw in text.ReplaceLineEndings("\n").Split('\n')) {
      var line = raw.Trim();
      if (line.Length == 0 || line.StartsWith('#'))
        continue;
      var at = line.LastIndexOf(" = ", StringComparison.Ordinal);
      if (at < 0)
        throw new FormatException($"Not a baseline line: '{line}'.");
      rows[line[..at]] = line[(at + 3)..];
    }
    return rows;
  }

  [TestCaseSource(typeof(DesignerShapes), nameof(DesignerShapes.Names))]
  public void Given_AShape_Then_ItCompilesAndReopensInTheDesigner(string name) {
    var result = Convert(DesignerShapes.All[name]);
    var rows = Measure(name, DesignerShapes.All[name]);
    Assert.Multiple(() => {
      Assert.That(result.Forms, Has.Count.EqualTo(1), name);
      Assert.That(rows[$"{name}: compile errors"], Is.EqualTo("0"), string.Join("\n", rows.Keys));
      Assert.That(rows[$"{name}: parse diagnostics"], Is.EqualTo("0"));
      Assert.That(rows[$"{name}: foreign"], Is.EqualTo("0"), string.Join("\n", rows.Keys));
    });
    var designer = result.Files[result.Forms[0]];
    var doc = DesignDocument.Parse(designer);
    Assert.That(doc.Write(), Is.EqualTo(designer), "an unedited save writes the file back unchanged");
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    Assert.That(doc.Components.Where(c => c.Parent is not null).Select(c => c.Name), Is.All.Matches<string>(scene.Contains), "every placed control shows on the surface");
  }

  [Test]
  public void Given_ANet11FormWithTheDesignerRegionInForm1_Then_TheImportYieldsForm1AndAPartialDesignerFile() {
    var result = Convert(DesignerShapes.All["net11-single-file"]);
    var designer = result.Files["Form1.Designer.cs"];
    var code = result.Files["Form1.cs"];
    var doc = DesignDocument.Parse(designer);
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    var split = result.Report.Items.Single(i => i.MovedTo == "Form1.Designer.cs");
    var scale = result.Report.Items.Single(i => i.Item == "AutoScaleBaseSize");
    var splitDesigner = LegacyDesignerCode.Split("Form1.cs", DesignerShapes.Net11, new())!.Value.Designer;

    Assert.Multiple(() => {
      Assert.That(result.Forms, Is.EqualTo(new[] { "Form1.Designer.cs" }));
      Assert.That(doc.Diagnostics, Is.Empty, designer);
      Assert.That(designer, Does.Contain("partial class Form1").And.Contain("#region Windows Form Designer generated code").And.Contain("private void InitializeComponent()"));
      Assert.That(designer, Does.Contain("this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);").And.Contain("AutoScaleMode.Font;").And.Not.Contain("AutoScaleBaseSize"));
      Assert.That(designer, Does.Contain("this.numericUpDown1.Maximum = 50M;"));
      Assert.That(code, Does.Contain("public partial class Form1 : global::Hawkynt.NativeForms.Form").And.Contain("static void Main()").And.Contain("void button1_Click("));
      Assert.That(code, Does.Not.Contain("void InitializeComponent()").And.Not.Contain("#region").And.Not.Contain("private global::Hawkynt.NativeForms.Button button1;"));
      Assert.That(code.ReplaceLineEndings("\n"), Does.Contain("\t{\n\t\tpublic Form1()"), "no blank line is left where the fields were");
      Assert.That((split.File, split.Line, split.Outcome), Is.EqualTo(("Form1.cs", 13, MigrationOutcome.Adjusted)));
      Assert.That(split.Detail, Does.Contain("button1").And.Contain("components").And.Contain("Dispose()").And.Contain("InitializeComponent()"));
      Assert.That((scale.File, splitDesigner.Split('\n')[scale.Line - 1].Trim()), Is.EqualTo(("Form1.Designer.cs", "this.AutoScaleBaseSize = new System.Drawing.Size(5, 13);")));
      Assert.That(((ListBox)scene.Find("listBox1")!).Items.Cast<object>(), Is.EqualTo(new[] { "One", "Two", "Three" }));
      Assert.That(((NumericUpDown)scene.Find("numericUpDown1")!).Maximum, Is.EqualTo(50M));
      Assert.That(scene.Find("button1")!.Parent, Is.SameAs(scene.Root));
      Assert.That(doc.FindComponent("button1")!.Events.Single().Handler, Is.EqualTo("button1_Click"));
    });
  }

  [Test]
  public void Given_AHandWrittenLoopInInitializeComponent_Then_ItMovesToTheCodeBehindAndTheDesignerStillOpens() {
    var result = Convert(DesignerShapes.All["hand-edited"]);
    var designer = result.Files["Keypad.Designer.cs"];
    var code = result.Files["Keypad.cs"];
    var doc = DesignDocument.Parse(designer);
    var moved = result.Report.Items.Where(i => i.MovedTo == "Keypad.cs" && i.Item == "InitializeComponent").ToList();

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty, designer);
      Assert.That(doc.Statements.Select(s => s.Kind), Has.None.EqualTo(DesignStatementKind.Foreign));
      Assert.That(designer, Does.Not.Contain("for (int i").And.Not.Contain("ApplyTheme").And.Contain("this.OnComponentsInitialized();"));
      Assert.That(code, Does.Contain("partial void OnComponentsInitialized()").And.Contain("// keys 1-9, added by hand").And.Contain("for (int i = 1; i <= 9; i++)").And.Contain("ApplyTheme();"));
      Assert.That(moved.Select(m => (m.File, m.Line)), Is.EqualTo(new[] { ("Keypad.Designer.cs", 28), ("Keypad.Designer.cs", 37) }));
      Assert.That(moved.Select(m => m.Original), Is.EqualTo(new[] { "for (int i = 1; i <= 9; i++)", "ApplyTheme();" }));
      Assert.That(DesignScene.Build(doc, ToolkitCatalog.Catalog).Find("display"), Is.TypeOf<TextBox>());
    });
  }

  [Test]
  public void Given_ADesignerFileWithAStatementThatCannotMove_Then_ItStaysAndIsReportedWithFileAndLine() {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> {
      ["Gate.Designer.cs"] = """
        namespace Store;
        partial class Gate {
          private void InitializeComponent() {
            this.ok = new System.Windows.Forms.Button();
            if (System.DateTime.Now.Year < 2000)
              return;
            this.ok.Text = "OK";
            this.Controls.Add(this.ok);
          }
          private System.Windows.Forms.Button ok;
        }
        """,
      ["Gate.cs"] = """
        namespace Store;
        public partial class Gate : System.Windows.Forms.Form {
          public Gate() { InitializeComponent(); }
        }
        """,
    }, referenceDirectory: WinFormsReference.Instance.Folder);

    var kept = result.Report.Items.Single(i => i.File == "Gate.Designer.cs" && i.Outcome == MigrationOutcome.NeedsAttention);
    Assert.Multiple(() => {
      Assert.That(kept.Line, Is.EqualTo(5));
      Assert.That(kept.Detail, Does.Contain("it changes the control flow").And.Contain("Gate.cs"));
      Assert.That(result.Files["Gate.Designer.cs"], Does.Contain("return;"), "kept, never lost");
      Assert.That(DesignDocument.Parse(result.Files["Gate.Designer.cs"]).Diagnostics, Is.Empty);
    });
  }

  [TestCase("this.AutoScale = false;\n    this.AutoScaleBaseSize = new System.Drawing.Size(5, 13);", "this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;", TestName = "AutoScale off: no scaling")]
  [TestCase("AutoScaleBaseSize = new Size(6, 15);", "AutoScaleDimensions = new SizeF(7.2F, 15F);\n    AutoScaleMode = AutoScaleMode.Font;", TestName = "Unqualified base size: six fifths of the width")]
  [TestCase("this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);\n    this.AutoScaleBaseSize = new System.Drawing.Size(5, 13);", "this.AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);\n  }", TestName = "Dimensions already set: the base size goes")]
  public void Given_Net11Scaling_Then_ItBecomesAutoScaleDimensionsAndMode(string written, string expected) {
    var designer = $$"""
      partial class Old {
        private void InitializeComponent() {
          this.ok = new System.Windows.Forms.Button();
          {{written}}
        }
        private System.Windows.Forms.Button ok;
      }
      """;
    var report = new MigrationReport();
    var (normalized, _) = LegacyDesignerCode.Normalize("Old.Designer.cs", designer, "Old.cs", "", report);
    Assert.Multiple(() => {
      Assert.That(normalized.ReplaceLineEndings("\n"), Does.Contain(expected).And.Not.Contain("AutoScaleBaseSize").And.Not.Contain("AutoScale ="));
      Assert.That(report.Items.Select(i => i.Line), Has.All.EqualTo(4).Or.EqualTo(5));
      Assert.That(report.Items, Is.Not.Empty.And.All.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.Adjusted && i.File == "Old.Designer.cs"));
    });
  }

  [TestCase("new decimal(new int[] { 50, 0, 0, 0 })", "50M")]
  [TestCase("new System.Decimal(new int[] {\n 25,\n 0,\n 0,\n 65536})", "2.5M")]
  [TestCase("new decimal(new int[] { 100, 0, 0, -2147483648 })", "-100M")]
  [TestCase("new decimal(new int[] { 1, 0, 0, 1835008 })", "0.0000000000000000000000000001M")]
  public void Given_ADecimalAsCodeDomBits_Then_ItBecomesALiteralTheDesignerEdits(string bits, string literal) {
    var designer = $$"""
      partial class Old {
        private void InitializeComponent() {
          this.count = new System.Windows.Forms.NumericUpDown();
          this.count.Maximum = {{bits}};
        }
        private System.Windows.Forms.NumericUpDown count;
      }
      """;
    var (normalized, _) = LegacyDesignerCode.Normalize("Old.Designer.cs", designer, "Old.cs", "", new());
    var statement = DesignDocument.Parse(normalized).Statements.Single(s => s.Member == "Maximum");
    Assert.Multiple(() => {
      Assert.That(normalized, Does.Contain($"this.count.Maximum = {literal};"));
      Assert.That(statement.Kind, Is.EqualTo(DesignStatementKind.Property));
    });
  }

  [Test]
  public void Given_ASingleFileFormThatIsNested_Then_ItIsLeftAsItIsAndReported() {
    var report = new MigrationReport();
    var split = LegacyDesignerCode.Split("Outer.cs", """
      class Outer {
        class Inner : System.Windows.Forms.Form {
          private void InitializeComponent() { }
        }
      }
      """, report);
    Assert.Multiple(() => {
      Assert.That(split, Is.Null);
      Assert.That(report.Items.Single().Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
      Assert.That((report.Items.Single().File, report.Items.Single().Line), Is.EqualTo(("Outer.cs", 2)));
    });
  }

  [TestCase("System.Windows.Forms.Form", TestName = "A form without fields")]
  [TestCase("UserControl", TestName = "A user control without fields")]
  public void Given_ASingleFileFormWithoutDesignerFields_Then_ItsBaseTypeMakesItAForm(string baseType) {
    // A form is known by its base type, not by its fields or a partner file (#600).
    var code = $$"""
      using System.Windows.Forms;
      public class About : {{baseType}} {
        public About() {
          InitializeComponent();
        }

        private void InitializeComponent() {
          this.Text = "About";
          this.ClientSize = new System.Drawing.Size(200, 100);
        }
      }
      """;
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["About.cs"] = code }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.Multiple(() => {
      Assert.That(result.Files.Keys, Is.EquivalentTo(new[] { "About.cs", "About.Designer.cs" }));
      Assert.That(result.Forms, Is.EqualTo(new[] { "About.Designer.cs" }));
      Assert.That(DesignDocument.Parse(result.Files["About.Designer.cs"]).Diagnostics, Is.Empty, result.Files["About.Designer.cs"]);
    });
  }

  [TestCase("class Helper { void InitializeComponent() { } }", TestName = "No base type: no form")]
  [TestCase("class Wizard : Base { void InitializeComponent() { Prepare(); } void Prepare() { } } class Base { }", TestName = "No designer fields: no form")]
  public void Given_AClassThatOnlyNamesAMethodInitializeComponent_Then_ItIsNotSplit(string code) {
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Helper.cs"] = code }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.Multiple(() => {
      Assert.That(result.Files.Keys, Is.EqualTo(new[] { "Helper.cs" }));
      Assert.That(result.Forms, Is.Empty);
    });
  }

  [Test]
  public void Given_ASingleFileUserControlWithItsContainerAfterABlankLine_Then_EveryDesignerFieldLeavesTheCodeBehind() {
    // The shape of the DataVisualization chart samples (#600): the component fields, one blank line, then
    // components under its own comment. Both removals claimed that blank line, and the second was lost.
    const string code = """
      namespace Charts
      {
      	public class Sample : System.Windows.Forms.UserControl
      	{
      		private System.Windows.Forms.Label label1;
      		private System.Windows.Forms.Panel panel1;

      		/// <summary> 
      		/// Required designer variable.
      		/// </summary>
      		private System.ComponentModel.Container components = null;

      		public Sample()
      		{
      			InitializeComponent();
      		}

      		protected override void Dispose( bool disposing )
      		{
      			if( disposing )
      			{
      				if(components != null)
      				{
      					components.Dispose();
      				}
      			}
      			base.Dispose( disposing );
      		}

      		#region Component Designer generated code
      		private void InitializeComponent()
      		{
      			this.label1 = new System.Windows.Forms.Label();
      			this.panel1 = new System.Windows.Forms.Panel();
      			this.panel1.Controls.Add(this.label1);
      			this.Controls.Add(this.panel1);
      		}
      		#endregion

      		private void Sample_Load(object sender, System.EventArgs e)
      		{
      		}
      	}
      }
      """;
    var split = LegacyDesignerCode.Split("Sample.cs", code, new());
    Assert.That(split, Is.Not.Null);
    var (designer, codeBehind) = split!.Value;
    Assert.Multiple(() => {
      Assert.That(codeBehind, Does.Not.Contain("components = null").And.Not.Contain("label1").And.Not.Contain("panel1"), codeBehind);
      Assert.That(codeBehind.ReplaceLineEndings("\n"), Does.Contain("\t{\n\t\tpublic Sample()"), "no blank line is left where the fields were");
      Assert.That(designer, Does.Contain("private System.ComponentModel.Container components = null;").And.Contain("Required designer variable."), designer);
      Assert.That(designer.Split("components = null").Length + codeBehind.Split("components = null").Length, Is.EqualTo(3), "components is declared once");
    });
  }

  [Test]
  public void Given_AFileScopedSingleFileForm_Then_TheDesignerFileUsesTheSameNamespaceShape() {
    var split = LegacyDesignerCode.Split("Tiny.cs", """
      using System.Windows.Forms;
      namespace Store;
      public class Tiny : Form {
        private Button ok;
        public Tiny() { InitializeComponent(); }
        private void InitializeComponent() {
          ok = new Button();
          Controls.Add(ok);
        }
      }
      """, new());
    Assert.That(split, Is.Not.Null);
    Assert.Multiple(() => {
      Assert.That(split!.Value.Designer, Is.EqualTo("""
        using System.Windows.Forms;

        namespace Store;

        partial class Tiny {
          private Button ok;

          private void InitializeComponent() {
            ok = new Button();
            Controls.Add(ok);
          }
        }

        """));
      Assert.That(split.Value.CodeBehind, Is.EqualTo("""
        using System.Windows.Forms;
        namespace Store;
        public partial class Tiny : Form {
          public Tiny() { InitializeComponent(); }
        }
        """));
    });
  }

  [Test]
  public async Task Given_AnUpgradedNet11ProjectWithAResourceManager_Then_TheFormIsSplitNestedAndItsResourcesRead() {
    this.Write("Legacy.csproj", """
      <?xml version="1.0" encoding="utf-8"?>
      <Project DefaultTargets="Build" xmlns="http://schemas.microsoft.com/developer/msbuild/2003" ToolsVersion="3.5">
        <PropertyGroup>
          <OutputType>WinExe</OutputType>
          <RootNamespace>Legacy</RootNamespace>
          <TargetFrameworkVersion>v2.0</TargetFrameworkVersion>
        </PropertyGroup>
        <ItemGroup>
          <Reference Include="System" />
          <Reference Include="System.Drawing" />
          <Reference Include="System.Windows.Forms" />
        </ItemGroup>
        <ItemGroup>
          <Compile Include="Form1.cs">
            <SubType>Form</SubType>
          </Compile>
          <EmbeddedResource Include="Form1.resx">
            <DependentUpon>Form1.cs</DependentUpon>
          </EmbeddedResource>
        </ItemGroup>
        <Import Project="$(MSBuildBinPath)\Microsoft.CSharp.targets" />
      </Project>
      """);
    this.Write("Form1.cs", """
      using System;
      using System.Windows.Forms;

      namespace Legacy
      {
      	public class Form1 : System.Windows.Forms.Form
      	{
      		private System.Windows.Forms.Label label1;
      		private System.ComponentModel.Container components = null;

      		public Form1()
      		{
      			InitializeComponent();
      		}

      		#region Windows Form Designer generated code
      		private void InitializeComponent()
      		{
      			System.Resources.ResourceManager resources = new System.Resources.ResourceManager(typeof(Form1));
      			this.label1 = new System.Windows.Forms.Label();
      			this.SuspendLayout();
      			this.label1.Location = new System.Drawing.Point(8, 8);
      			this.label1.Name = "label1";
      			this.label1.Text = resources.GetString("label1.Text");
      			this.AutoScaleBaseSize = new System.Drawing.Size(5, 13);
      			this.Controls.Add(this.label1);
      			this.Name = "Form1";
      			this.Text = ((string)(resources.GetObject("$this.Text")));
      			this.ResumeLayout(false);
      		}
      		#endregion

      		[STAThread]
      		static void Main()
      		{
      			Application.Run(new Form1());
      		}
      	}
      }
      """);
    this.Write("Form1.resx", """
      <?xml version="1.0" encoding="utf-8"?>
      <root>
        <data name="label1.Text"><value>Hello</value></data>
        <data name="$this.Text"><value>Greeter</value></data>
      </root>
      """);

    var result = await this.Import("Legacy.csproj");
    var designer = this.Read("Form1.Designer.cs");
    var project = XElement.Parse(this.Read("Legacy.csproj"));
    var item = project.Descendants("Compile").Single(c => (string?)c.Attribute("Include") == "Form1.Designer.cs");
    var doc = DesignDocument.Parse(designer);

    Assert.Multiple(() => {
      Assert.That(result.Forms.Select(Path.GetFileName), Is.EqualTo(new[] { "Form1.Designer.cs" }));
      Assert.That(item.Element("DependentUpon")?.Value, Is.EqualTo("Form1.cs"));
      Assert.That(designer, Does.Contain("this.label1.Text = \"Hello\";").And.Contain("this.Text = \"Greeter\";").And.Not.Contain("ResourceManager"));
      Assert.That(designer, Does.Contain("AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);"));
      Assert.That(this.Read("Form1.cs").ReplaceLineEndings("\n"), Does.Contain("partial class Form1").And.Contain("static void Main()").And.Not.Contain("InitializeComponent()\n"));
      Assert.That(doc.Diagnostics, Is.Empty, designer);
      Assert.That(doc.Statements.Select(s => s.Kind), Has.None.EqualTo(DesignStatementKind.Opaque).Or.EqualTo(DesignStatementKind.Foreign), designer);
      Assert.That(result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.File.StartsWith("Form1", StringComparison.Ordinal)), Is.Empty,
        string.Join("\n", result.Report.Items));
    });
  }

  private static string RepositoryRoot() {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;
    return root?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
  }
}
