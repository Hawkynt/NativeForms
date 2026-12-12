using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#265: breakpoints and per-breakpoint property overrides in <c>InitializeComponent</c>.</summary>
[TestFixture]
internal sealed class DesignBreakpointTests {
  private const string Form = """
    using System.Drawing;
    using Hawkynt.NativeForms;

    namespace Sample;

    partial class ShellForm
    {
        private void InitializeComponent()
        {
            this.sidePanel = new Panel();
            this.SuspendLayout();
            //
            // sidePanel
            //
            this.sidePanel.Location = new Point(0, 0);
            this.sidePanel.Size = new Size(200, 400);
            //
            // ShellForm
            //
            this.Controls.Add(this.sidePanel);
            this.ResumeLayout(false);
        }

        private Panel sidePanel;
    }

    """;

  private static string With(params string[] statements)
    => Form.ReplaceLineEndings("\n").Replace("this.ResumeLayout(false);\n", "this.ResumeLayout(false);\n" + string.Concat(statements.Select(s => "        " + s + "\n")));

  private const string Narrow = "this.Breakpoints.Add(new Breakpoint(\"Narrow\", 0));";
  private const string Wide = "this.Breakpoints.Add(new Breakpoint(\"Wide\", 800) { MinDpiScale = 1.5, Orientation = BreakpointOrientation.Landscape });";
  private const string HidePanel = "this.AddBreakpointOverride(\"Narrow\", this.sidePanel, \"Visible\", static c => c.Visible, static (c, v) => c.Visible = v, false);";

  [Test]
  public void Given_BreakpointsAndOverrides_When_Read_Then_TheyAreModeled_AndAnUneditedFileIsByteIdentical() {
    var text = With(Narrow, Wide, HidePanel);
    var document = DesignDocument.Parse(text);

    Assert.Multiple(() => {
      Assert.That(document.Breakpoints, Is.EqualTo(new[] { new DesignBreakpoint("Narrow", 0), new DesignBreakpoint("Wide", 800, 1.5, "Landscape") }));
      Assert.That(document.BreakpointOverrides.Single(), Is.EqualTo(new DesignBreakpointOverride("Narrow", "sidePanel", "Visible", DesignValue.Bool(false))));
      Assert.That(document.FindComponent("sidePanel")!.BreakpointOverrides, Has.Count.EqualTo(1));
      Assert.That(document.FindComponent("sidePanel")!.Properties.Select(p => p.Name), Does.Not.Contain("Visible"));
      Assert.That(document.Write(), Is.EqualTo(text));
    });
  }

  [Test]
  public void Given_NarrowActive_When_SidePanelVisibleIsSetFalse_Then_OnlyAnOverrideIsWritten_AndTheBaseValueStays() {
    var text = With(Narrow);
    var session = DesignSession.Open(text, null, designerFileName: "ShellForm.Designer.cs");
    session.Commands.Execute("breakpoint.activate", """{ "name": "Narrow" }""");
    session.Commands.Execute("property.set", """{ "component": "sidePanel", "property": "Visible", "value": "False" }""");

    var diff = LineDiff.Of(text, session.History.Text);
    Assert.Multiple(() => {
      Assert.That(diff.Removed, Is.Empty);
      Assert.That(diff.Added, Is.EqualTo(new[] { "        " + HidePanel }));
      Assert.That(session.History.Document.FindComponent("sidePanel")!.Properties.Select(p => p.Name), Does.Not.Contain("Visible"));
      Assert.That(session.History.UndoDescription, Is.EqualTo("Set Visible at Narrow"));
    });

    // A second value replaces only the value; a reset removes the override.
    session.Commands.Execute("property.set", """{ "component": "sidePanel", "property": "Size", "value": "120, 400" }""");
    Assert.That(session.History.Document.FindBreakpointOverride("Narrow", "sidePanel", "Size")!.Value, Is.EqualTo(DesignValue.Size(120, 400)));
    session.Commands.Execute("property.reset", """{ "component": "sidePanel", "property": "Visible" }""");
    session.Commands.Execute("property.reset", """{ "component": "sidePanel", "property": "Size" }""");
    Assert.That(session.History.Text, Is.EqualTo(text));

    // With the base values designed again, property.set edits the base assignment.
    session.Commands.Execute("breakpoint.activate", """{ "name": "" }""");
    session.Commands.Execute("property.set", """{ "component": "sidePanel", "property": "Visible", "value": "False" }""");
    Assert.That(session.History.Document.FindComponent("sidePanel")!.Properties.Single(p => p.Name == "Visible").Value, Is.EqualTo(DesignValue.Bool(false)));
    Assert.That(session.History.Document.BreakpointOverrides, Is.Empty);
  }

  [Test]
  public void Given_AnOverrideWithAnotherValue_When_Set_Then_OnlyTheValueTextChanges() {
    var text = With(Narrow, "this.AddBreakpointOverride(\"Narrow\",  this.sidePanel, \"Size\", c => c.Size, (c, v) => c.Size = v, new Size(1, 1));");
    var document = DesignDocument.Parse(text);
    document.SetBreakpointOverride("Narrow", "sidePanel", "Size", DesignValue.Size(80, 400));

    var diff = LineDiff.Of(text, document.Write());
    Assert.That(diff.Added, Is.EqualTo(new[] { "        this.AddBreakpointOverride(\"Narrow\",  this.sidePanel, \"Size\", c => c.Size, (c, v) => c.Size = v, new Size(80, 400));" }));
  }

  [Test]
  public void Given_BreakpointCommands_Then_TheyAreUndoSteps_AndARenameCarriesTheOverrides() {
    var session = DesignSession.Open(Form.ReplaceLineEndings("\n"), null, designerFileName: "ShellForm.Designer.cs");
    var commands = session.Commands;
    commands.Execute("breakpoint.add", """{ "name": "Narrow", "minWidth": 0 }""");
    commands.Execute("breakpoint.add", """{ "name": "Wide", "minWidth": 800, "minDpiScale": 1.5, "orientation": "Landscape" }""");
    commands.Execute("breakpoint.activate", """{ "name": "Narrow" }""");
    commands.Execute("property.set", """{ "component": "sidePanel", "property": "Visible", "value": "False" }""");
    Assert.That(session.History.Text, Is.EqualTo(With(Narrow, Wide, HidePanel)));

    commands.Execute("breakpoint.edit", """{ "name": "Narrow", "newName": "Compact", "minWidth": 10 }""");
    Assert.Multiple(() => {
      Assert.That(session.History.Document.Breakpoints[0], Is.EqualTo(new DesignBreakpoint("Compact", 10)));
      Assert.That(session.History.Document.BreakpointOverrides.Single().Breakpoint, Is.EqualTo("Compact"));
      Assert.That(commands.ActiveBreakpoint, Is.EqualTo("Compact"));
    });

    commands.Execute("breakpoint.remove", """{ "name": "Compact" }""");
    Assert.Multiple(() => {
      Assert.That(session.History.Document.BreakpointOverrides, Is.Empty);
      Assert.That(commands.ActiveBreakpoint, Is.Null);
    });

    while (session.History.CanUndo)
      session.History.Undo();
    Assert.That(session.History.Text, Is.EqualTo(Form.ReplaceLineEndings("\n")));

    Assert.Multiple(() => {
      Assert.That(() => commands.Execute("breakpoint.activate", """{ "name": "Nope" }"""), Throws.TypeOf<DesignerCommandException>());
      Assert.That(() => commands.Execute("breakpoint.add", """{ "name": "", "minWidth": 0 }"""), Throws.TypeOf<DesignerCommandException>());
      Assert.That(() => commands.Execute("breakpoint.add", """{ "name": "X", "minWidth": 0, "orientation": "Sideways" }"""), Throws.TypeOf<DesignerCommandException>());
    });
  }

  [Test]
  public void Given_ARemovedComponent_Then_ItsOverridesGoWithIt() {
    var document = DesignDocument.Parse(With(Narrow, HidePanel));
    document.RemoveComponent("sidePanel");

    Assert.Multiple(() => {
      Assert.That(document.BreakpointOverrides, Is.Empty);
      Assert.That(document.Breakpoints, Has.Count.EqualTo(1));
      Assert.That(document.Write(), Does.Not.Contain("sidePanel"));
    });
  }

  [TestCase("this.AddBreakpointOverride(\"Narrow\", this.sidePanel, \"Visible\", c => c.Enabled, (c, v) => c.Visible = v, false);")]
  [TestCase("this.AddBreakpointOverride(\"Narrow\", this.sidePanel, \"Visible\", c => c.Visible, (c, v) => c.Visible = !v, false);")]
  [TestCase("this.Breakpoints.Add(new Breakpoint(\"Narrow\", 0) { MinDpiScale = this.Scale });")]
  public void Given_AShapeTheWriterDoesNotProduce_When_Read_Then_ItIsKeptVerbatim(string statement) {
    var text = With(Narrow.Replace("Narrow", "Other"), statement);
    var document = DesignDocument.Parse(text);

    Assert.Multiple(() => {
      Assert.That(document.Statements.Count(s => s.Kind is DesignStatementKind.Opaque or DesignStatementKind.Foreign), Is.EqualTo(1));
      Assert.That(document.Write(), Is.EqualTo(text));
    });
  }

  [Test]
  public void Given_TheWrittenTable_Then_ItCompilesAgainstTheToolkit() {
    var document = DesignDocument.Parse(Form);
    document.AddBreakpoint(new("Narrow", 0));
    document.AddBreakpoint(new("Wide", 800, 1.5, "Portrait"));
    document.SetBreakpointOverride("Narrow", "sidePanel", "Visible", DesignValue.Bool(false));
    document.SetBreakpointOverride("Wide", "sidePanel", "Size", DesignValue.Size(300, 400));
    document.SetBreakpointOverride("Narrow", DesignDocument.RootName, "Text", DesignValue.String("Compact"));
    const string codeBehind = """
      using Hawkynt.NativeForms;

      namespace Sample;

      partial class ShellForm : Form {
        public ShellForm() => this.InitializeComponent();
      }
      """;
    var compilation = CSharpCompilation.Create("Responsive",
      [CSharpSyntaxTree.ParseText(document.Write()), CSharpSyntaxTree.ParseText(codeBehind)],
      References(),
      new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Disable));
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    Assert.Multiple(() => {
      Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors) + Environment.NewLine + document.Write());
      Assert.That(DesignDocument.Parse(document.Write()).BreakpointOverrides, Has.Count.EqualTo(3));
    });
  }

  private static IEnumerable<MetadataReference> References() {
    var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).ToHashSet(StringComparer.OrdinalIgnoreCase);
    paths.Add(typeof(Control).Assembly.Location);
    return paths.Where(File.Exists).Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
  }
}
