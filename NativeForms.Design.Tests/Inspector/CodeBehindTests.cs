namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#113: handler stubs and renames in the hand-written half, inserted minimally and only inside the designed type.</summary>
[TestFixture]
internal sealed class CodeBehindTests {
  private static DesignTypeHeader EditorHeader => DesignDocument.Parse(InspectorSamples.Editor).Header;

  private static DesignTypeHeader GenericHeader => DesignDocument.Parse(InspectorSamples.Generic).Header;

  private static void AssertParses(string text)
    => Assert.That(Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(text).GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error), Is.Empty, text);

  #region AddHandler

  [Test]
  public void Given_ExistingPart_When_AddingAHandler_Then_OnlyTheStubIsInsertedBeforeTheClosingBrace() {
    var result = CodeBehind.AddHandler(InspectorSamples.EditorCode, EditorHeader, "Form", "button1_Click", "System.EventArgs");

    var expected = InspectorSamples.EditorCode.Replace(
      "    private void Shadow(Button button1) => button1.Focus();\n}",
      "    private void Shadow(Button button1) => button1.Focus();\n\n    private void button1_Click(object? sender, EventArgs e)\n    {\n    }\n}");
    Assert.That(result, Is.EqualTo(expected));
  }

  [Test]
  public void Given_GenericNestedPartWithKAndRBraces_When_AddingAHandler_Then_TheStubLandsInPickerOfTInItsStyle() {
    var result = CodeBehind.AddHandler(InspectorSamples.GenericCode, GenericHeader, "Form", "ok_Click", "System.EventArgs");

    var expected = InspectorSamples.GenericCode.Replace(
      "        InitializeComponent();\n      }\n    }",
      "        InitializeComponent();\n      }\n\n      private void ok_Click(object? sender, System.EventArgs e) {\n      }\n    }");
    Assert.That(result, Is.EqualTo(expected));
    AssertParses(result);
  }

  [Test]
  public void Given_CrlfFile_When_AddingAHandler_Then_TheStubUsesCrlf() {
    var crlf = InspectorSamples.EditorCode.Replace("\n", "\r\n");
    var result = CodeBehind.AddHandler(crlf, EditorHeader, "Form", "button1_Click", "System.EventArgs");
    Assert.That(result.Replace("\r\n", ""), Does.Not.Contain("\n"));
  }

  [Test]
  public void Given_ExistingMethod_When_AddingAHandlerOfThatName_Then_TheTextIsUnchanged()
    => Assert.That(CodeBehind.AddHandler(InspectorSamples.EditorCode, EditorHeader, "Form", "Existing_Click", "System.EventArgs"), Is.SameAs(InspectorSamples.EditorCode));

  [Test]
  public void Given_NoFile_When_AddingAHandler_Then_ANewFileHasTheMatchingHeader() {
    var result = CodeBehind.AddHandler(null, GenericHeader, "Form", "ok_Click", "Hawkynt.NativeForms.MouseEventArgs");

    Assert.That(result, Is.EqualTo("""
      using Hawkynt.NativeForms;

      namespace Sample;

      partial class Outer
      {
          partial class Picker<T> : Form where T : class
          {
              private void ok_Click(object? sender, MouseEventArgs e)
              {
              }
          }
      }

      """.Replace("\r\n", "\n")));
    AssertParses(result);
  }

  [Test]
  public void Given_FileWithoutThePart_When_AddingAHandler_Then_APartIsAppendedInsideTheNamespace() {
    var other = """
      using System;

      namespace Sample;

      internal static class Helpers
      {
          public static void Help() { }
      }
      """.ReplaceLineEndings("\n");

    var result = CodeBehind.AddHandler(other, EditorHeader, "Form", "button1_Click", "System.EventArgs");

    Assert.Multiple(() => {
      Assert.That(result, Does.StartWith(other));
      Assert.That(result[other.Length..], Is.EqualTo("\n\npartial class Editor : Form\n{\n    private void button1_Click(object? sender, EventArgs e)\n    {\n    }\n}\n"));
      Assert.That(CodeBehind.Methods(result, EditorHeader).Select(m => m.Name), Is.EqualTo(new[] { "button1_Click" }));
    });
  }

  [Test]
  public void Given_FileWithABlockNamespace_When_AddingAPart_Then_ItGoesInsideTheBlock() {
    const string other = "namespace Sample\n{\n    class Helpers\n    {\n    }\n}\n";
    var result = CodeBehind.AddHandler(other, EditorHeader, "Form", "button1_Click", "System.EventArgs");
    Assert.Multiple(() => {
      AssertParses(result);
      Assert.That(result, Does.EndWith("    }\n}\n"));
      Assert.That(CodeBehind.Methods(result, EditorHeader).Select(m => m.Name), Is.EqualTo(new[] { "button1_Click" }));
    });
  }

  [Test]
  public void Given_FileInAnotherFileScopedNamespace_When_AddingAPart_Then_Refused()
    => Assert.Throws<InvalidOperationException>(() => CodeBehind.AddHandler("namespace Elsewhere;\n", EditorHeader, "Form", "x_Click", "System.EventArgs"));

  [Test]
  public void Given_AnEmptyOneLineClass_When_AddingAHandler_Then_TheBraceMovesToItsOwnLine() {
    const string oneLine = "namespace Sample;\n\npartial class Editor { }\n";
    var result = CodeBehind.AddHandler(oneLine, EditorHeader, "Form", "button1_Click", "System.EventArgs");
    Assert.That(result, Is.EqualTo("namespace Sample;\n\npartial class Editor { \n    private void button1_Click(object? sender, System.EventArgs e) {\n    }\n}\n"));
  }

  [TestCase("1x")]
  [TestCase("")]
  [TestCase("on click")]
  public void Given_AnInvalidMethodName_When_AddingAHandler_Then_Refused(string name)
    => Assert.Throws<ArgumentException>(() => CodeBehind.AddHandler(InspectorSamples.EditorCode, EditorHeader, "Form", name, "System.EventArgs"));

  #endregion

  #region Methods

  [Test]
  public void Given_CodeBehind_When_ListingMethods_Then_OnlyTheDesignedTypesMethodsAreListed() {
    var methods = CodeBehind.Methods(InspectorSamples.EditorCode + "\nclass Other { void Other_Click(object s, EventArgs e) { } }", EditorHeader);
    Assert.That(methods.Select(m => m.Name), Is.EqualTo(new[] { "Existing_Click", "Shadow" }));
  }

  [TestCase("void M(object? sender, EventArgs e)", "System.EventArgs", true)]
  [TestCase("void M(object sender, System.EventArgs e)", "Hawkynt.NativeForms.MouseEventArgs", true, TestName = "EventArgs handles every event")]
  [TestCase("void M(object sender, MouseEventArgs e)", "Hawkynt.NativeForms.MouseEventArgs", true)]
  [TestCase("void M(object sender, MouseEventArgs e)", "System.EventArgs", false, TestName = "A narrower argument type does not fit")]
  [TestCase("int M(object sender, EventArgs e)", "System.EventArgs", false)]
  [TestCase("static void M(object sender, EventArgs e)", "System.EventArgs", false)]
  [TestCase("void M<X>(object sender, EventArgs e)", "System.EventArgs", false)]
  [TestCase("void M(EventArgs e)", "System.EventArgs", false)]
  [TestCase("void M(string sender, EventArgs e)", "System.EventArgs", false)]
  public void Given_AMethod_When_CheckingCompatibility_Then_OnlyVoidObjectArgsInstanceMethodsFit(string signature, string args, bool expected) {
    var text = $"namespace Sample; partial class Editor {{ {signature} {{ }} }}";
    Assert.That(CodeBehind.Methods(text, EditorHeader).Single().IsCompatibleWith(args), Is.EqualTo(expected));
  }

  [Test]
  public void Given_NoText_When_Reading_Then_Empty() {
    Assert.Multiple(() => {
      Assert.That(CodeBehind.Methods(null, EditorHeader), Is.Empty);
      Assert.That(CodeBehind.MemberNames("", EditorHeader), Is.Empty);
    });
  }

  [Test]
  public void Given_CodeBehind_When_ListingMemberNames_Then_FieldsPropertiesMethodsEventsAndTypesAreIncluded() {
    const string text = "namespace Sample; partial class Editor { int a, b; string P { get; set; } void M() { } event EventHandler E; class N { } }";
    Assert.That(CodeBehind.MemberNames(text, EditorHeader), Is.EquivalentTo(new[] { "a", "b", "P", "M", "E", "N" }));
  }

  #endregion

  #region Rename

  [Test]
  public void Given_CodeBehind_When_Renamed_Then_OnlyTheFieldUsesChange() {
    var result = CodeBehind.Rename(InspectorSamples.EditorCode, EditorHeader, "button1", "okButton");

    var expected = InspectorSamples.EditorCode
      .Replace("this.button1.Enabled", "this.okButton.Enabled")
      .Replace("        button1.Focus();", "        okButton.Focus();");
    Assert.That(result, Is.EqualTo(expected), "the shadowing parameter and its use stay");
  }

  [Test]
  public void Given_DesignerFile_When_RenamedWithExtras_Then_FieldUsesBannerAndNameLiteralChange() {
    var result = CodeBehind.Rename(InspectorSamples.Editor, EditorHeader, "button1", "okButton", designerExtras: true);

    Assert.Multiple(() => {
      Assert.That(result, Does.Not.Contain("button1"));
      Assert.That(result, Does.Contain("        // okButton\n"));
      Assert.That(result, Does.Contain("this.okButton.Name = \"okButton\";"));
      Assert.That(result, Does.Contain("private Button okButton;"));
      Assert.That(result, Does.Contain("this.Controls.Add(this.okButton);"));
      Assert.That(result.Length, Is.EqualTo(InspectorSamples.Editor.Length + 9 * ("okButton".Length - "button1".Length)));
    });
  }

  [TestCase("other.button1 = null;", TestName = "A member of another object")]
  [TestCase("var x = new Holder { button1 = 1 };", TestName = "An object-initializer member")]
  [TestCase("Call(button1: 1);", TestName = "A named argument")]
  [TestCase("var button1 = 2; Use(button1);", TestName = "A local of the same name")]
  [TestCase("foreach (var button1 in list) Use(button1);", TestName = "A foreach variable")]
  [TestCase("if (o is int button1) Use(button1);", TestName = "A pattern variable")]
  [TestCase("Use((Func<int, int>)(button1 => button1));", TestName = "A lambda parameter")]
  public void Given_ANameThatIsNotTheField_When_Renamed_Then_ItStays(string statement) {
    var text = $"namespace Sample; partial class Editor {{ void M() {{ {statement} }} }}";
    Assert.That(CodeBehind.Rename(text, EditorHeader, "button1", "okButton"), Is.EqualTo(text));
  }

  [TestCase("Use(nameof(button1));", "Use(nameof(okButton));")]
  [TestCase("button1?.Focus();", "okButton?.Focus();")]
  [TestCase("Use(this.button1.Text);", "Use(this.okButton.Text);")]
  public void Given_AUseOfTheField_When_Renamed_Then_ItChanges(string statement, string expected) {
    var text = $"namespace Sample; partial class Editor {{ void M() {{ {statement} }} }}";
    Assert.That(CodeBehind.Rename(text, EditorHeader, "button1", "okButton"), Is.EqualTo(text.Replace(statement, expected)));
  }

  [Test]
  public void Given_AnotherTypeUsingTheName_When_Renamed_Then_ItStays() {
    const string text = "namespace Sample; partial class Editor { void M() => button1.Focus(); } class Other { void M() => button1.Focus(); }";
    Assert.That(CodeBehind.Rename(text, EditorHeader, "button1", "okButton"), Is.EqualTo(text.Replace("Editor { void M() => button1", "Editor { void M() => okButton")));
  }

  [Test]
  public void Given_AKeywordName_When_Renamed_Then_ItIsEscaped() {
    const string text = "namespace Sample; partial class Editor { void M() => this.button1.Focus(); }";
    Assert.That(CodeBehind.Rename(text, EditorHeader, "button1", "class"), Does.Contain("this.@class.Focus()"));
  }

  [Test]
  public void Given_TheSameName_When_Renamed_Then_TheTextIsUnchanged()
    => Assert.That(CodeBehind.Rename(InspectorSamples.EditorCode, EditorHeader, "button1", "button1"), Is.SameAs(InspectorSamples.EditorCode));

  [TestCase("ok button")]
  [TestCase("1ok")]
  public void Given_AnInvalidNewName_When_Renamed_Then_Refused(string name)
    => Assert.Throws<ArgumentException>(() => CodeBehind.Rename(InspectorSamples.EditorCode, EditorHeader, "button1", name));

  #endregion

  #region RootType

  [TestCase("partial class MainForm : UserControl { }", "UserControl")]
  [TestCase("partial class MainForm : Hawkynt.NativeForms.UserControl, System.IDisposable { }", "UserControl")]
  [TestCase("partial class MainForm : Form { }", "Form")]
  [TestCase("partial class MainForm : MyBaseForm { }", "Form")]
  [TestCase("partial class MainForm { } partial class MainForm : UserControl { }", "UserControl")]
  [TestCase("partial class MainForm { }", null)]
  [TestCase("partial class Other : UserControl { }", null)]
  [TestCase("namespace Elsewhere { partial class MainForm : UserControl { } }", null)]
  [TestCase("", null)]
  [TestCase(null, null)]
  public void Given_ACodeBehind_When_AskedForTheRootType_Then_ItIsReadFromTheTypesBaseList(string? code, string? expected)
    => Assert.That(CodeBehind.RootType(code, DesignDocument.Parse("partial class MainForm { private void InitializeComponent() { } }").Header), Is.EqualTo(expected));

  #endregion

  #region RenameType

  private const string RenameCode = """
    using Hawkynt.NativeForms;

    namespace App;

    public partial class MainForm : Form
    {
        public static MainForm Create() => new MainForm();

        public MainForm()
        {
            InitializeComponent();
        }

        ~MainForm() { }

        private string Label => nameof(MainForm) + other.MainForm + Settings.MainForm;

        private void Call() => Show(MainForm: 1);

        private Other other = new();
    }

    public class Other { public int MainForm; }
    """;

  private const string RenameDesigner = """
    namespace App;

    partial class MainForm
    {
        private void InitializeComponent()
        {
            // MainForm
            this.Name = "MainForm";
            this.Text = "MainForm";
        }
    }
    """;

  private static DesignTypeHeader RenameHeader => DesignDocument.Parse(RenameDesigner).Header;

  [Test]
  public void Given_ACodeBehind_When_TheTypeIsRenamed_Then_ItsPartConstructorsFinalizerAndUsesChangeButOtherMembersNot() {
    var result = CodeBehind.RenameType(RenameCode, RenameHeader, "Editor");

    var expected = RenameCode
      .Replace("public partial class MainForm", "public partial class Editor")
      .Replace("static MainForm Create() => new MainForm()", "static Editor Create() => new Editor()")
      .Replace("public MainForm()", "public Editor()")
      .Replace("~MainForm()", "~Editor()")
      .Replace("nameof(MainForm)", "nameof(Editor)");
    Assert.That(result, Is.EqualTo(expected));
    AssertParses(result);
  }

  [Test]
  public void Given_TheDesignerFile_When_RenamedWithItsExtras_Then_TheBannerAndTheNameLiteralFollowButTheCaptionNot() {
    var result = CodeBehind.RenameType(RenameDesigner, RenameHeader, "Editor", designerExtras: true);

    Assert.That(result, Is.EqualTo(RenameDesigner
      .Replace("partial class MainForm", "partial class Editor")
      .Replace("// MainForm", "// Editor")
      .Replace("this.Name = \"MainForm\"", "this.Name = \"Editor\"")));
  }

  [Test]
  public void Given_AGenericPart_When_Renamed_Then_ItsTypeParametersStay() {
    var result = CodeBehind.RenameType(InspectorSamples.GenericCode, GenericHeader, "Chooser");

    Assert.Multiple(() => {
      Assert.That(result, Does.Not.Contain("Picker"));
      Assert.That(result.Replace("Chooser", "Picker"), Is.EqualTo(InspectorSamples.GenericCode));
    });
    AssertParses(result);
  }

  [Test]
  public void Given_AKeywordName_When_Renamed_Then_ItIsEscapedOrRefused() {
    Assert.That(CodeBehind.RenameType(RenameDesigner, RenameHeader, "class"), Does.Contain("partial class @class"));
    Assert.Throws<ArgumentException>(() => CodeBehind.RenameType(RenameDesigner, RenameHeader, "1x"));
  }

  [Test]
  public void Given_TheSameNameOrAnEmptyFile_When_Renamed_Then_TheTextIsUnchanged() {
    Assert.That(CodeBehind.RenameType(RenameCode, RenameHeader, "MainForm"), Is.SameAs(RenameCode));
    Assert.That(CodeBehind.RenameType("", RenameHeader, "Editor"), Is.Empty);
  }

  #endregion
}
