using Hawkynt.NativeForms.ComponentModel;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#220: data bindings as <c>Bind</c> statements in <c>InitializeComponent</c>.</summary>
[TestFixture]
internal sealed class DesignBindingTests {
  private const string Form = """
    using System.Drawing;
    using Hawkynt.NativeForms;

    namespace Sample;

    partial class PersonForm
    {
        private void InitializeComponent()
        {
            this.nameTextBox = new TextBox();
            this.nameLabel = new Label();
            this.SuspendLayout();
            //
            // nameTextBox
            //
            this.nameTextBox.Location = new Point(10, 10);
            //
            // nameLabel
            //
            this.nameLabel.Location = new Point(10, 40);
            //
            // PersonForm
            //
            this.Controls.Add(this.nameTextBox);
            this.Controls.Add(this.nameLabel);
            this.ResumeLayout(false);
        }

        private TextBox nameTextBox;
        private Label nameLabel;
    }

    """;

  private static readonly DesignBinding _TwoWay = new("nameTextBox", "Text", "ViewModel", "Name", BindingMode.TwoWay, "PersonViewModel");

  private static string Bound(params string[] statements) {
    var text = Form.ReplaceLineEndings("\n").Replace("this.ResumeLayout(false);\n", "this.ResumeLayout(false);\n" + string.Concat(statements.Select(s => "        " + s + "\n")));
    return text.Replace("using Hawkynt.NativeForms;\n", "using Hawkynt.NativeForms;\nusing Hawkynt.NativeForms.ComponentModel;\n");
  }

  [Test]
  public void Given_ATwoWayBindingAdded_Then_ExactlyOneBindStatementIsWrittenAndReadsBackTheSame() {
    var document = DesignDocument.Parse(Form);
    document.AddBinding(_TwoWay);
    var text = document.Write();
    var diff = LineDiff.Of(Form, text);

    Assert.Multiple(() => {
      Assert.That(diff.Removed, Is.Empty);
      Assert.That(diff.Added, Is.EqualTo(new[] {
        "using Hawkynt.NativeForms.ComponentModel;",
        "        this.nameTextBox.Bind(this.ViewModel, nameof(PersonViewModel.Name), m => m.Name, (c, v) => c.Text = v, (m, v) => m.Name = v, c => c.Text, (c, h) => c.TextChanged += h, (c, h) => c.TextChanged -= h, BindingMode.TwoWay);",
      }));
      Assert.That(DesignDocument.Parse(text).Bindings, Is.EqualTo(new[] { _TwoWay }));
      Assert.That(DesignDocument.Parse(text).FindComponent("nameTextBox")!.Bindings, Is.EqualTo(new[] { _TwoWay }));
    });
  }

  [Test]
  public void Given_TheWrittenBinding_Then_ItCompilesAgainstTheToolkit() {
    var document = DesignDocument.Parse(Form);
    document.AddBinding(_TwoWay);
    document.AddBinding(new("nameLabel", "Text", "ViewModel", "Name", Converter: "Shout", DefaultValue: "\"?\"", NullReplacement: "\"-\""));
    const string codeBehind = """
      using Hawkynt.NativeForms;
      using Hawkynt.NativeForms.ComponentModel;

      namespace Sample;

      public sealed class PersonViewModel : ObservableObject {
        private string _name = "";
        public string Name { get => _name; set => this.SetProperty(ref _name, value); }
      }

      partial class PersonForm : Form {
        public PersonViewModel ViewModel { get; } = new();
        private string Shout(string text) => text.ToUpperInvariant();
        public PersonForm() => this.InitializeComponent();
      }
      """;
    var compilation = CSharpCompilation.Create("Bound",
      [CSharpSyntaxTree.ParseText(document.Write()), CSharpSyntaxTree.ParseText(codeBehind)],
      References(),
      new(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Disable));
    var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

    Assert.That(errors, Is.Empty, string.Join(Environment.NewLine, errors) + Environment.NewLine + document.Write());
  }

  [Test]
  public void Given_OneWayWithConverterAndFallbacks_When_Written_Then_ItReadsBackTheSame() {
    var binding = new DesignBinding("nameLabel", "Text", "ViewModel", "Address.City", BindingMode.OneTime, null, null, "Shout", null, "\"?\"", "string.Empty");
    var document = DesignDocument.Parse(Form);
    document.AddBinding(binding);
    var text = document.Write();

    Assert.Multiple(() => {
      Assert.That(text, Does.Contain("this.nameLabel.Bind(this.ViewModel, \"Address\", m => this.Shout(m.Address.City), (c, v) => c.Text = v, BindingMode.OneTime, defaultValue: \"?\", nullReplacement: string.Empty);"));
      Assert.That(DesignDocument.Parse(text).Bindings.Single(), Is.EqualTo(binding));
    });
  }

  [TestCase("this.nameLabel.Bind(this.ViewModel, nameof(PersonViewModel.Name), vm => vm.Name, (label, text) => label.Text = text);")]
  [TestCase("nameLabel.Bind(ViewModel, \"Name\", x => x.Name, (a, b) => a.Text = b, mode: BindingMode.OneWay);")]
  [TestCase("this.nameTextBox.Bind(this.ViewModel, nameof(Name), m => m.Name, (c, v) => c.Text = v, (m, v) => m.Name = this.Parse(v), c => c.Text, (c, h) => c.Leave += h, (c, h) => c.Leave -= h, Hawkynt.NativeForms.ComponentModel.BindingMode.OneWayToSource);")]
  public void Given_AHandWrittenBindingInTheModeledShape_Then_ItIsReadAndKeptVerbatim(string statement) {
    var text = Bound(statement);
    var document = DesignDocument.Parse(text);

    Assert.Multiple(() => {
      Assert.That(document.Bindings, Has.Count.EqualTo(1));
      Assert.That(document.UnmodeledBindings, Is.Empty);
      Assert.That(document.Write(), Is.EqualTo(text));
    });
  }

  [Test]
  public void Given_AReadBinding_Then_ItsPartsAreModeled() {
    var document = DesignDocument.Parse(Bound("this.nameTextBox.Bind(this.ViewModel, nameof(Name), m => m.Name, (c, v) => c.Text = v, (m, v) => m.Name = this.Parse(v), c => c.Text, (c, h) => c.Leave += h, (c, h) => c.Leave -= h, BindingMode.OneWayToSource);"));

    Assert.That(document.Bindings.Single(), Is.EqualTo(new DesignBinding("nameTextBox", "Text", "ViewModel", "Name", BindingMode.OneWayToSource, null, "Leave", null, "Parse")));
  }

  [TestCase("this.nameLabel.Bind(this.ViewModel, nameof(PersonViewModel.Name), m => m.Name.Trim(), (c, v) => c.Text = v);")]
  [TestCase("this.nameLabel.Bind(this.ViewModel, nameof(PersonViewModel.Name), m => m.Name, v => this.nameLabel.Text = v);")]
  [TestCase("this.nameLabel.Bind(this.ViewModel, nameof(PersonViewModel.Other), m => m.Name, (c, v) => c.Text = v);")]
  [TestCase("this.nameLabel.Bind(new PersonViewModel(), \"Name\", m => m.Name, (c, v) => c.Text = v);")]
  [TestCase("this.nameLabel.Bind(this.ViewModel, \"Name\", m => m.Name, (c, v) => c.Text = v, onError: e => { });")]
  [TestCase("this.nameLabel.Bind(this.ViewModel, \"Name\", m => m.Name, (c, v) => c.Text = v, BindingMode.TwoWay);")]
  public void Given_AHandWrittenBindingInAnUnknownShape_Then_ItIsKeptVerbatimAndReadOnly(string statement) {
    var text = Bound(statement);
    var document = DesignDocument.Parse(text);
    document.SetProperty("nameLabel", "Text", DesignValue.String("x"));
    document.RemoveProperty("nameLabel", "Text");

    Assert.Multiple(() => {
      Assert.That(document.Bindings, Is.Empty);
      Assert.That(document.UnmodeledBindings, Is.EqualTo(new[] { statement }));
      Assert.That(document.Write(), Is.EqualTo(text));
    });
  }

  [Test]
  public void Given_ABindingRemoved_Then_OnlyItsStatementsLinesAreDeleted() {
    const string first = "this.nameTextBox.Bind(this.ViewModel, \"Name\", m => m.Name, (c, v) => c.Text = v);";
    const string second = "this.nameLabel.Bind(this.ViewModel, \"Name\", m => m.Name, (c, v) => c.Text = v);";
    var text = Bound(first, second);
    var document = DesignDocument.Parse(text);

    Assert.That(document.RemoveBinding("nameTextBox", "Text"), Is.True);
    var diff = LineDiff.Of(text, document.Write());
    Assert.Multiple(() => {
      Assert.That(diff.Removed, Is.EqualTo(new[] { "        " + first }));
      Assert.That(diff.Added, Is.Empty);
      Assert.That(document.RemoveBinding("nameTextBox", "Text"), Is.False);
    });
  }

  [Test]
  public void Given_ABindingEdited_Then_OnlyItsStatementChanges() {
    const string statement = "this.nameLabel.Bind(this.ViewModel, \"Name\", m => m.Name, (c, v) => c.Text = v);";
    var text = Bound(statement);
    var document = DesignDocument.Parse(text);
    var edited = document.FindBinding("nameLabel", "Text")! with { Mode = BindingMode.OneTime, TargetProperty = "Tag" };
    document.SetBinding("nameLabel", "Text", edited);
    var written = document.Write();
    var diff = LineDiff.Of(text, written);

    Assert.Multiple(() => {
      Assert.That(diff.Removed, Is.EqualTo(new[] { "        " + statement }));
      Assert.That(diff.Added, Is.EqualTo(new[] { "        this.nameLabel.Bind(this.ViewModel, \"Name\", m => m.Name, (c, v) => c.Tag = v, BindingMode.OneTime);" }));
      Assert.That(DesignDocument.Parse(written).FindBinding("nameLabel", "Tag"), Is.EqualTo(edited));
      Assert.That(document.FindBinding("nameLabel", "Text"), Is.Null);
    });
  }

  [Test]
  public void Given_BindingCommandsThroughTheHistory_Then_EachIsOneStepAndUndoIsByteExact() {
    var history = new DesignHistory(DesignDocument.Parse(Form));
    history.Execute("Bind", d => d.AddBinding(_TwoWay));
    var bound = history.Text;
    history.Execute("Edit", d => d.SetBinding("nameTextBox", "Text", _TwoWay with { Mode = BindingMode.OneWay }));
    history.Execute("Unbind", d => d.RemoveBinding("nameTextBox", "Text"));

    Assert.That(history.Document.Bindings, Is.Empty);
    history.Undo();
    history.Undo();
    Assert.That(history.Text, Is.EqualTo(bound));
    history.Undo();
    Assert.That(history.Text, Is.EqualTo(Form));
  }

  [Test]
  public void Given_AComponentRemoved_Then_ItsBindingGoesWithIt() {
    var document = DesignDocument.Parse(Form);
    document.AddBinding(_TwoWay);
    document.RemoveComponent("nameTextBox");

    Assert.That(DesignDocument.Parse(document.Write()).Bindings, Is.Empty);
  }

  [Test]
  public void Given_AFileWithTheUsingOrAnOnComponentsInitializedCall_Then_TheBindingGoesBeforeTheCallAndNoUsingIsAdded() {
    var text = Bound().Replace("this.ResumeLayout(false);\n", "this.ResumeLayout(false);\n        this.OnComponentsInitialized();\n");
    var document = DesignDocument.Parse(text);
    document.AddBinding(_TwoWay with { Mode = BindingMode.OneWay });
    var written = document.Write();

    Assert.Multiple(() => {
      Assert.That(written.Split("using Hawkynt.NativeForms.ComponentModel;").Length, Is.EqualTo(2));
      Assert.That(written.IndexOf(".Bind(", StringComparison.Ordinal), Is.LessThan(written.IndexOf("OnComponentsInitialized", StringComparison.Ordinal)));
    });
  }

  [Test]
  public void Given_ANewDocument_When_ABindingIsAdded_Then_TheFileImportsTheBindingNamespace() {
    var document = DesignDocument.Create("PersonForm", namespaceName: "Sample");
    document.AddComponent("box", "TextBox", DesignDocument.RootName);
    document.AddBinding(_TwoWay with { Target = "box" });
    var text = document.Write();

    Assert.Multiple(() => {
      Assert.That(text, Does.StartWith("using Hawkynt.NativeForms.ComponentModel;\n"));
      Assert.That(DesignDocument.Parse(text).Bindings.Single().Target, Is.EqualTo("box"));
    });
  }

  [Test]
  public void Given_InvalidBindings_Then_TheyAreRefused() {
    var document = DesignDocument.Parse(Form);
    document.AddBinding(_TwoWay);

    Assert.Multiple(() => {
      Assert.That(() => document.AddBinding(_TwoWay), Throws.InvalidOperationException, "bound already");
      Assert.That(() => document.AddBinding(_TwoWay with { Target = "ghost" }), Throws.ArgumentException);
      Assert.That(() => document.AddBinding(_TwoWay with { Target = "nameLabel", SourcePath = "1x" }), Throws.ArgumentException);
      Assert.That(() => document.AddBinding(_TwoWay with { Target = "nameLabel", DefaultValue = "1 +" }), Throws.ArgumentException);
      Assert.That(() => document.SetBinding("nameLabel", "Text", _TwoWay), Throws.InvalidOperationException, "not bound");
      Assert.That(() => document.SetBinding("nameTextBox", "Text", _TwoWay with { Target = "nameLabel" }), Throws.ArgumentException);
    });
  }

  [Test]
  public void Given_TheBindingCommands_Then_TheyAddEditAndRemoveAsUndoSteps() {
    var session = DesignSession.Open(Form, null, designerFileName: "PersonForm.Designer.cs");
    var commands = session.Commands;
    commands.Execute("binding.add", """{ "component": "nameTextBox", "property": "Text", "source": "ViewModel", "path": "Name", "mode": "TwoWay", "sourceType": "PersonViewModel" }""");
    Assert.That(session.History.Document.Bindings, Is.EqualTo(new[] { _TwoWay }));

    commands.Execute("binding.edit", """{ "component": "nameTextBox", "property": "Text", "mode": "OneWay", "sourceType": "" }""");
    Assert.That(session.History.Document.Bindings.Single(), Is.EqualTo(_TwoWay with { Mode = BindingMode.OneWay, SourceType = null }));

    commands.Execute("binding.remove", """{ "component": "nameTextBox", "property": "Text" }""");
    Assert.That(session.History.Document.Bindings, Is.Empty);

    var e = Assert.Throws<DesignerCommandException>(() => commands.Execute("binding.add", """{ "component": "nameTextBox", "property": "NoSuch", "source": "ViewModel", "path": "Name" }"""))!;
    Assert.That(e.Field, Is.EqualTo("property"));
    e = Assert.Throws<DesignerCommandException>(() => commands.Execute("binding.add", """{ "component": "nameTextBox", "property": "Text", "source": "View Model", "path": "Name" }"""))!;
    Assert.That(e.Field, Is.EqualTo("source"));

    session.History.Undo();
    session.History.Undo();
    session.History.Undo();
    Assert.That(session.History.Text, Is.EqualTo(Form));
  }

  [Test]
  public void Given_ACodeBehindWithAViewModel_Then_ItIsOfferedAsABindingSourceWithItsProperties() {
    const string code = """
      using Hawkynt.NativeForms;
      using Hawkynt.NativeForms.ComponentModel;

      namespace Sample;

      public sealed class PersonViewModel : ObservableObject {
        public string Name { get; set; } = "";
        public int Age { get; private set; }
      }

      partial class PersonForm : Form {
        public PersonViewModel ViewModel { get; } = new();
        private readonly PersonViewModel _other = new();
        private string _notASource = "";
        public static PersonViewModel Shared { get; } = new();
      }
      """;
    var compilation = CSharpCompilation.Create("Sources", [CSharpSyntaxTree.ParseText(code)], References());
    var sources = DesignBindingSources.Find(compilation, "Sample.PersonForm");

    Assert.Multiple(() => {
      Assert.That(sources.Select(s => s.Name), Is.EqualTo(new[] { "ViewModel", "_other" }));
      Assert.That(sources[0].TypeName, Is.EqualTo("PersonViewModel"));
      Assert.That(sources[0].Properties, Does.Contain(("Name", "string", true)).And.Contain(("Age", "int", false)));
      Assert.That(DesignBindingSources.Find(compilation, "Sample.Missing"), Is.Empty);
    });
  }

  private static IEnumerable<MetadataReference> References() {
    var paths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).ToHashSet(StringComparer.OrdinalIgnoreCase);
    paths.Add(typeof(Control).Assembly.Location);
    return paths.Where(File.Exists).Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
  }
}
