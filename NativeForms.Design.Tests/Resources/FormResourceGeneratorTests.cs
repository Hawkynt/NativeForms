using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using NativeForms.Generators;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#231: <c>ApplyCultureResources</c> generated from a localizable form's <c>.resx</c> files.</summary>
[TestFixture]
internal sealed class FormResourceGeneratorTests {
  private static readonly CSharpParseOptions _ParseOptions = new(LanguageVersion.Preview);
  private static ImmutableArray<MetadataReference>? _references;

  private const string Form = """
    using System.Drawing;
    using Hawkynt.NativeForms;

    namespace App;

    public partial class MainForm : Form {
      private Button saveButton = null!;
      private Label title = null!;

      public MainForm() => this.InitializeComponent();

      private void InitializeComponent() {
        this.saveButton = new Button();
        this.title = new Label();
        this.SuspendLayout();
        this.saveButton.Text = "Save";
        this.Controls.Add(this.saveButton);
        this.Controls.Add(this.title);
        this.Text = "Main";
        this.ApplyCultureResources();
        this.ResumeLayout(false);
      }
    }
    """;

  private static string Resx(params string[] rows) => ResxDocument.CreateEmpty("\n").ToText().Replace("</root>", string.Concat(rows) + "</root>");

  private static string Row(string name, string value, string? type = null)
    => $"  <data name=\"{name}\"{(type is null ? " xml:space=\"preserve\"" : $" type=\"{type}\"")}>\n    <value>{value}</value>\n  </data>\n";

  private const string Localizable = "  <metadata name=\"$this.Localizable\" type=\"System.Boolean, mscorlib\">\n    <value>True</value>\n  </metadata>\n";

  private static readonly (string Path, string Text)[] _Files = [
    ("/src/App/MainForm.resx", Resx(Localizable)),
    ("/src/App/MainForm.de.resx", Resx(
      Row("saveButton.Text", "Speichern"),
      Row("saveButton.Size", "96, 23", "System.Drawing.Size, System.Drawing"),
      Row("saveButton.Anchor", "Top, Right", "Hawkynt.NativeForms.AnchorStyles, Hawkynt.NativeForms"),
      Row("saveButton.Padding", "3, 4, 3, 4", "Hawkynt.NativeForms.Padding, Hawkynt.NativeForms"),
      Row("title.Font", "Segoe UI, 9.75pt, style=Bold, Italic", "Hawkynt.NativeForms.Drawing.Font, Hawkynt.NativeForms"),
      Row("title.ForeColor", "255, 128, 0", "System.Drawing.Color, System.Drawing"),
      Row("title.BackColor", "Control", "System.Drawing.Color, System.Drawing"),
      Row("$this.Text", "Haupt"),
      Row(">>saveButton.Name", "saveButton"))),
    ("/src/App/MainForm.de-CH.resx", Resx(Row("title.Text", "Grüezi"))),
  ];

  [Test]
  public void Given_ALocalizableForm_Then_EachCultureGetsTypedAssignments() {
    var run = Run(Form, _Files);

    Assert.Multiple(() => {
      Assert.That(run.Generated, Does.Contain("this.saveButton.Text = \"Speichern\";"));
      Assert.That(run.Generated, Does.Contain("this.saveButton.Size = new global::System.Drawing.Size(96, 23);"));
      Assert.That(run.Generated, Does.Contain("this.saveButton.Anchor = global::Hawkynt.NativeForms.AnchorStyles.Top | global::Hawkynt.NativeForms.AnchorStyles.Right;"));
      Assert.That(run.Generated, Does.Contain("this.saveButton.Padding = new global::Hawkynt.NativeForms.Padding(3, 4, 3, 4);"));
      Assert.That(run.Generated, Does.Contain("this.title.Font = new global::Hawkynt.NativeForms.Drawing.Font(\"Segoe UI\", 9.75F, global::Hawkynt.NativeForms.Drawing.FontStyle.Bold | global::Hawkynt.NativeForms.Drawing.FontStyle.Italic);"));
      Assert.That(run.Generated, Does.Contain("this.title.ForeColor = global::System.Drawing.Color.FromArgb(255, 128, 0);"));
      Assert.That(run.Generated, Does.Contain("this.title.BackColor = global::System.Drawing.SystemColors.Control;"));
      Assert.That(run.Generated, Does.Contain("this.Text = \"Haupt\";"));
      Assert.That(run.Generated, Does.Contain("case \"de-ch\": this.__ApplyCulture_de_ch(); break;"));
      Assert.That(run.Generated, Does.Not.Contain("Name ="), ">> rows are WinForms' own bookkeeping");
    });
  }

  [Test]
  public void Given_TheGeneratedCode_Then_ItCompilesWithoutWarnings_AndUsesNoReflection() {
    var run = Run(Form, _Files);
    var problems = run.Output.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning).ToList();

    Assert.Multiple(() => {
      Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems) + Environment.NewLine + run.Generated);
      Assert.That(run.Diagnostics, Is.Empty);
      Assert.That(run.Generated, Does.Not.Contain("ResourceManager").And.Not.Contain("System.Reflection").And.Not.Contain("GetType("));
    });
  }

  [Test]
  public void Given_ACultureValue_Then_TheNeutralValueIsRecordedFirst_SoASwitchCanRestoreIt() {
    var run = Run(Form, _Files);

    Assert.Multiple(() => {
      Assert.That(run.Generated, Does.Contain("this._0 = form.saveButton.Text;"));
      Assert.That(run.Generated, Does.Contain("form.saveButton.Text = this._0;"));
      Assert.That(run.Generated, Does.Contain("Hawkynt.NativeForms.Application.UICultureChanged += handler;"));
      Assert.That(run.Generated, Does.Contain("this.FormClosed +="), "a form unsubscribes when it closes");
    });
  }

  [Test]
  public void Given_RowsTheFormCannotTake_Then_EachIsReported_AndTheRestStillCompiles() {
    var run = Run(Form, [
      _Files[0],
      ("/src/App/MainForm.fr.resx", Resx(
        Row("saveButton.Text", "Enregistrer"),
        Row("missing.Text", "x"),
        Row("saveButton.Nope", "x"),
        Row("saveButton.Size", "wide", "System.Drawing.Size, System.Drawing"),
        Row("saveButton.Anchor", "Sideways", "Hawkynt.NativeForms.AnchorStyles, Hawkynt.NativeForms"),
        Row("saveButton.Bounds.Width", "5"))),
    ]);
    var reasons = run.Diagnostics.Where(d => d.Id == "NFG024").Select(d => d.GetMessage()).ToList();

    Assert.Multiple(() => {
      Assert.That(reasons, Has.Count.EqualTo(5));
      Assert.That(reasons, Has.Some.Contains("'missing.Text'").And.Contain("no member 'missing'"));
      Assert.That(reasons, Has.Some.Contains("no member 'Nope'"));
      Assert.That(reasons, Has.Some.Contains("'wide' is not 2 numbers"));
      Assert.That(reasons, Has.Some.Contains("'Sideways' is not a member of 'AnchorStyles'"));
      Assert.That(reasons, Has.Some.Contains("is a value type"));
      Assert.That(run.Generated, Does.Contain("this.saveButton.Text = \"Enregistrer\";"));
      Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
    });
  }

  [Test]
  public void Given_AFormResxThatIsNotLocalizable_Then_NothingIsGenerated_AndNoAccessorClassEither() {
    var files = new[] {
      ("/src/App/MainForm.resx", Resx(Row("$this.Text", "Main"))),
      ("/src/App/MainForm.de.resx", Resx(Row("$this.Text", "Haupt"))),
    };
    var run = Run(Form.Replace("this.ApplyCultureResources();", ""), files);

    Assert.Multiple(() => {
      Assert.That(run.Generated, Is.Empty, "an accessor class MainForm would clash with the form");
      Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error), Is.Empty);
    });
  }

  [Test]
  public void Given_ALocalizableResxWithoutItsForm_Then_AWarningSaysSo() {
    var run = Run("namespace App; public static class Other { }", _Files);

    Assert.That(run.Diagnostics.Single(d => d.Id == "NFG023").GetMessage(), Does.Contain("MainForm"));
  }

  [Test]
  public void Given_ALocalizableFormWithoutCultureFilesYet_Then_TheMethodStillCompilesCleanly() {
    var run = Run(Form, [_Files[0]]);

    Assert.Multiple(() => {
      Assert.That(run.Generated, Does.Contain("private void ApplyCultureResources(string culture)"));
      Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning), Is.Empty, run.Generated);
    });
  }

  [Test]
  public void Given_ANestedGenericForm_Then_TheContainingTypesAreRepeated() {
    const string source = """
      using Hawkynt.NativeForms;
      namespace App;
      public partial class Outer {
        public partial class MainForm<T> : Form {
          private void InitializeComponent() => this.ApplyCultureResources();
        }
      }
      """;
    var run = Run(source, [_Files[0], ("/src/App/MainForm.de.resx", Resx(Row("$this.Text", "Haupt")))]);

    Assert.Multiple(() => {
      Assert.That(run.Generated, Does.Contain("partial class Outer {"));
      Assert.That(run.Generated, Does.Contain("partial class MainForm<T> {"));
      Assert.That(run.Output.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning), Is.Empty);
    });
  }

  private sealed record GeneratorRun(Compilation Output, ImmutableArray<Diagnostic> Diagnostics, string Generated);

  private sealed class Text(string path, string text) : AdditionalText {
    public override string Path => path;

    public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(text);
  }

  private static GeneratorRun Run(string source, (string Path, string Text)[] files) {
    var compilation = CSharpCompilation.Create(
        "FormSample" + Guid.NewGuid().ToString("N"),
        [CSharpSyntaxTree.ParseText(source, _ParseOptions, path: "/src/App/MainForm.cs")],
        References(),
        new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

    GeneratorDriver driver = CSharpGeneratorDriver.Create(
        [new FormResourceGenerator().AsSourceGenerator(), new ResxAccessorGenerator().AsSourceGenerator()],
        files.Select(f => (AdditionalText)new Text(f.Path, f.Text)),
        _ParseOptions);
    driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
    var generated = string.Join(Environment.NewLine, output.SyntaxTrees.Skip(1).Select(t => t.ToString()));
    return new(output, diagnostics, generated);
  }

  private static ImmutableArray<MetadataReference> References() => _references ??= BuildReferences();

  private static ImmutableArray<MetadataReference> BuildReferences() {
    var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).ToHashSet(StringComparer.OrdinalIgnoreCase);
    paths.Add(typeof(Control).Assembly.Location);
    return [.. paths.Where(File.Exists).Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))];
  }
}
