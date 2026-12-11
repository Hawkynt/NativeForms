namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#218: organize usings, format document and selection, format on type and paste in the code view.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class CSharpFormattingTests {
  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-format-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(_folder);
  }

  [TearDown]
  public void DeleteFolder() {
    try {
      Directory.Delete(_folder, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }

  private static string Lf(string text) => text.ReplaceLineEndings("\n");

  private async Task<(DesignWorkspace Workspace, DesignCodeServices Services, CodeTextBox Editor)> Open(string code, string? editorConfig = null) {
    code = Lf(code);
    if (editorConfig is not null)
      File.WriteAllText(Path.Combine(_folder, ".editorconfig"), "root = true\n\n[*.cs]\n" + Lf(editorConfig));

    var file = Path.Combine(_folder, "MyForm.cs");
    File.WriteAllText(file, code);
    var toolkit = Path.Combine(AppContext.BaseDirectory, "Hawkynt.NativeForms.dll");
    var workspace = await DesignWorkspace.LoadAsync(_folder, new() { AdditionalReferences = [toolkit] });
    var editor = new CodeTextBox { Text = code };
    return (workspace, DesignCodeServices.Attach(editor, workspace, file), editor);
  }

  [Test]
  public async Task Given_UnusedAndUnsortedUsings_When_Organized_Then_OnlyTheUsedOnesRemainSortedSystemFirst() {
    var (workspace, services, editor) = await this.Open("""
      using System.Text;
      using Hawkynt.NativeForms;
      using System.Collections.Concurrent;
      using System.Globalization;

      namespace App;

      public partial class MyForm : Form {
        private readonly StringBuilder _log = new();

        public string Stamp() => 1.5.ToString(CultureInfo.InvariantCulture);
      }
      """);
    using (workspace)
    using (services) {
      var changed = await services.OrganizeUsingsAsync();

      Assert.Multiple(() => {
        Assert.That(changed, Is.True);
        Assert.That(editor.Text, Does.StartWith("using System.Globalization;\nusing System.Text;\nusing Hawkynt.NativeForms;\n\nnamespace App;\n"));
        Assert.That(editor.Text, Does.Not.Contain("Concurrent"));
      });

      editor.Undo();
      Assert.That(editor.Text, Does.StartWith("using System.Text;\nusing Hawkynt.NativeForms;\nusing System.Collections.Concurrent;\n"), "one undo step");
    }
  }

  [Test]
  public async Task Given_SystemNotFirstInTheEditorConfig_When_Organized_Then_UsingsAreSortedPlainly() {
    var (workspace, services, editor) = await this.Open("""
      using System.Text;
      using Hawkynt.NativeForms;

      namespace App;

      public partial class MyForm : Form {
        private readonly StringBuilder _log = new();
      }
      """, "dotnet_sort_system_directives_first = false\n");
    using (workspace)
    using (services) {
      await services.OrganizeUsingsAsync();

      Assert.That(editor.Text, Does.StartWith("using Hawkynt.NativeForms;\nusing System.Text;\n"));
    }
  }

  [Test]
  public async Task Given_OnlyUnusedUsings_When_Organized_Then_TheFileStartsWithItsNamespace() {
    var (workspace, services, editor) = await this.Open("""
      using System.Collections.Concurrent;
      using System.Text;

      namespace App;

      public partial class MyForm {
      }
      """);
    using (workspace)
    using (services) {
      await services.OrganizeUsingsAsync();

      Assert.That(editor.Text, Does.StartWith("namespace App;\n"));
    }
  }

  [Test]
  public async Task Given_AUsingOnlyADocumentationCommentNeeds_When_Organized_Then_ItStays() {
    var (workspace, services, editor) = await this.Open("""
      using System.Collections.Concurrent;
      using System.Text;

      namespace App;

      /// <summary>Logs into a <see cref="StringBuilder"/>.</summary>
      public partial class MyForm {
      }
      """);
    using (workspace)
    using (services) {
      await services.OrganizeUsingsAsync();

      Assert.That(editor.Text, Does.StartWith("using System.Text;\n\nnamespace App;\n"));
    }
  }

  [Test]
  public async Task Given_AnEditorConfigWithKAndRBraces_When_TheDocumentIsFormatted_Then_BracesStayOnTheirLine() {
    var (workspace, services, editor) = await this.Open("""
      namespace App;

      public partial class MyForm
      {
          public void Run()
          {
              if (true)
              {
                  Run();
              }
          }
      }
      """, "csharp_new_line_before_open_brace = none\nindent_size = 2\n");
    using (workspace)
    using (services) {
      var changed = await services.FormatDocumentAsync();

      Assert.Multiple(() => {
        Assert.That(changed, Is.True);
        Assert.That(editor.Text, Is.EqualTo(Lf("""
          namespace App;

          public partial class MyForm {
            public void Run() {
              if (true) {
                Run();
              }
            }
          }
          """)));
      });
    }
  }

  [Test]
  public async Task Given_NoEditorConfig_When_TheDocumentIsFormatted_Then_RoslynsDefaultsApply() {
    var (workspace, services, editor) = await this.Open("""
      namespace App;

      public partial class MyForm {
        public void Run() {
        int x=1+2;  }
      }
      """);
    using (workspace)
    using (services) {
      await services.FormatDocumentAsync();

      Assert.That(editor.Text, Does.Contain("    public void Run()\n    {\n        int x = 1 + 2;\n    }\n"));
    }
  }

  [Test]
  public async Task Given_ASelectedLine_When_TheSelectionIsFormatted_Then_OnlyThatLineChanges() {
    const string Messy = "    int a=1;\n    int b=2;\n";
    var (workspace, services, editor) = await this.Open("namespace App;\n\npublic class C\n{\n  void M()\n  {\n" + Messy + "  }\n}\n");
    using (workspace)
    using (services) {
      var text = editor.Text;
      editor.Select(text.IndexOf("int b", StringComparison.Ordinal) + 2, 3);

      await services.FormatSelectionAsync();

      Assert.Multiple(() => {
        Assert.That(editor.Text, Does.Contain("int a=1;"), "outside the selection");
        Assert.That(editor.Text, Does.Contain("int b = 2;"));
      });
    }
  }

  [Test]
  public async Task Given_FormatOnType_When_ASemicolonIsTyped_Then_TheStatementIsFormatted() {
    var (workspace, services, editor) = await this.Open("namespace App;\n\npublic class C\n{\n    void M()\n    {\n        int x=1+2\n    }\n}\n");
    using (workspace)
    using (services) {
      services.FormatOnType = true;
      await Type(services, editor, editor.Text.IndexOf("1+2", StringComparison.Ordinal) + 3, ';');

      Assert.Multiple(() => {
        Assert.That(editor.Text, Does.Contain("        int x = 1 + 2;\n"));
        Assert.That(editor.SelectionStart, Is.EqualTo(editor.Text.IndexOf("2;", StringComparison.Ordinal) + 2), "the caret stays after the semicolon");
      });
    }
  }

  [Test]
  public async Task Given_FormatOnType_When_AClosingBraceIsTyped_Then_TheBlockIsFormatted() {
    var (workspace, services, editor) = await this.Open("namespace App;\n\npublic class C\n{\n    void M()\n    {\n        if (true) {   M();\n        \n    }\n}\n", "csharp_new_line_before_open_brace = none\n");
    using (workspace)
    using (services) {
      services.FormatOnType = true;
      var caret = editor.Text.IndexOf("M();\n", StringComparison.Ordinal) + "M();\n        ".Length;
      await Type(services, editor, caret, '}');

      Assert.That(editor.Text, Does.Contain("        if (true) {\n            M();\n        }\n"));
    }
  }

  [Test]
  public async Task Given_FormatOnTypeOff_When_ASemicolonIsTyped_Then_NothingElseChanges() {
    var (workspace, services, editor) = await this.Open("namespace App;\n\npublic class C\n{\n    void M()\n    {\n        int x=1+2\n    }\n}\n");
    using (workspace)
    using (services) {
      await Type(services, editor, editor.Text.IndexOf("1+2", StringComparison.Ordinal) + 3, ';');

      Assert.That(editor.Text, Does.Contain("int x=1+2;"));
    }
  }

  [Test]
  public async Task Given_ASemicolonInAString_When_Typed_Then_NothingIsFormatted() {
    var (workspace, services, editor) = await this.Open("namespace App;\n\npublic class C\n{\n    string s=\"a\";\n}\n");
    using (workspace)
    using (services) {
      services.FormatOnType = true;
      var edits = await services.FormatOnTypeEditsAsync(editor.CurrentSnapshot, editor.Text.IndexOf("a\"", StringComparison.Ordinal), CancellationToken.None);

      Assert.That(edits, Is.Empty);
    }
  }

  [Test]
  public async Task Given_FormatOnPaste_When_CodeIsPasted_Then_ThePastedTextIsFormatted() {
    var (workspace, services, editor) = await this.Open("namespace App;\n\npublic class C\n{\n    void M()\n    {\n        int a=1;\n        \n    }\n}\n");
    using (workspace)
    using (services) {
      services.FormatOnPaste = true;
      editor.Select(editor.Text.IndexOf("1;\n", StringComparison.Ordinal) + 3 + 8, 0);
      services.OnFormatKeyDown(editor, new KeyEventArgs(Keys.V, KeyModifiers.Control));
      editor.SelectedText = "int b=2;";
      await services.PendingFormat;

      Assert.Multiple(() => {
        Assert.That(editor.Text, Does.Contain("int b = 2;"));
        Assert.That(editor.Text, Does.Contain("int a=1;"), "only the pasted text");
      });
    }
  }

  [TestCase(10, 12)]
  [TestCase(3, 3)]
  [TestCase(6, 8)]
  [TestCase(5, 8)]
  public void Given_EditsAroundTheCaret_When_Mapped_Then_ItKeepsItsPlaceInTheText(int caret, int expected)
    => Assert.That(DesignCodeServices.MapOffset(caret, [new TextEdit(4, 2, "abcd"), new TextEdit(8, 0, "")]), Is.EqualTo(expected));

  [Test]
  public void Given_KAndRInTheEditorConfig_When_AStubIsAdded_Then_ItsBracesStayOnTheirLine() {
    File.WriteAllText(Path.Combine(_folder, ".editorconfig"), "root = true\n\n[*.cs]\ncsharp_new_line_before_open_brace = none\n");
    var style = CodeStyle.ForFile(Path.Combine(_folder, "MyForm.cs"));
    var header = DesignDocument.Parse(InspectorSamples.Editor).Header;

    var stub = CodeBehind.AddHandler(InspectorSamples.EditorCode, header, "Form", "button1_Click", "System.EventArgs", style: style);
    var fresh = CodeBehind.AddHandler(null, header, "Form", "button1_Click", "System.EventArgs", style: style);

    Assert.Multiple(() => {
      Assert.That(style.MethodBraceOnNewLine, Is.False);
      Assert.That(stub, Does.Contain("private void button1_Click(object? sender, EventArgs e) {\n    }\n"));
      Assert.That(fresh, Does.Contain("partial class Editor : Form {\n"));
      Assert.That(fresh, Does.Contain("private void button1_Click(object? sender, EventArgs e) {\n"));
    });
  }

  [Test]
  public void Given_KAndRInTheEditorConfig_When_TheEventsTabWiresAHandler_Then_TheStubFollowsIt() {
    File.WriteAllText(Path.Combine(_folder, ".editorconfig"), "root = true\n\n[*.cs]\ncsharp_new_line_before_open_brace = none\n");
    var surface = InspectorSamples.Surface(InspectorSamples.Editor, InspectorSamples.EditorCode);
    surface.Commands.CodeStyle = CodeStyle.ForFile(Path.Combine(_folder, "Editor.cs"));

    surface.Commands.Execute("event.wire", """{ "component": "button1", "event": "Click", "handler": "button1_Click" }""");

    Assert.That(surface.History.CodeBehind, Does.Contain("private void button1_Click(object? sender, EventArgs e) {\n"));
  }

  [Test]
  public void Given_NoEditorConfig_When_AStubIsAdded_Then_TheFileStyleWins() {
    var style = CodeStyle.ForFile(Path.Combine(_folder, "Sub", "MyForm.cs"));
    var header = DesignDocument.Parse(InspectorSamples.Editor).Header;

    var stub = CodeBehind.AddHandler(InspectorSamples.EditorCode, header, "Form", "button1_Click", "System.EventArgs", style: style);

    Assert.That(stub, Does.Contain("private void button1_Click(object? sender, EventArgs e)\n    {\n    }\n"));
  }

  [TestCase("csharp_new_line_before_open_brace = all", true, true)]
  [TestCase("csharp_new_line_before_open_brace = none", false, false)]
  [TestCase("csharp_new_line_before_open_brace = types, properties", false, true)]
  [TestCase("csharp_new_line_before_open_brace = methods", true, false)]
  public void Given_ABraceSetting_When_Read_Then_MethodsAndTypesFollowIt(string line, bool methods, bool types) {
    File.WriteAllText(Path.Combine(_folder, ".editorconfig"), "root = true\n[*.cs]\n" + line + "\n");

    var style = CodeStyle.ForFile(Path.Combine(_folder, "MyForm.cs"));

    Assert.Multiple(() => {
      Assert.That(style.MethodBraceOnNewLine, Is.EqualTo(methods));
      Assert.That(style.TypeBraceOnNewLine, Is.EqualTo(types));
    });
  }

  [Test]
  public void Given_NestedEditorConfigs_When_Read_Then_TheNearerOneWinsAndTheIndentAndLineEndingAreRead() {
    var sub = Directory.CreateDirectory(Path.Combine(_folder, "Sub")).FullName;
    File.WriteAllText(Path.Combine(_folder, ".editorconfig"), "root = true\n[*]\nindent_style = space\nindent_size = 4\nend_of_line = crlf\n[*.cs]\ncsharp_new_line_before_open_brace = all\n");
    File.WriteAllText(Path.Combine(sub, ".editorconfig"), "[*.cs]\nindent_style = tab\ncsharp_new_line_before_open_brace = none\n");

    var style = CodeStyle.ForFile(Path.Combine(sub, "MyForm.cs"));

    Assert.Multiple(() => {
      Assert.That(style.MethodBraceOnNewLine, Is.False);
      Assert.That(style.IndentUnit, Is.EqualTo("\t"));
      Assert.That(style.NewLine, Is.EqualTo("\r\n"));
    });
  }

  // What typing a character does: the KeyPress the services hear first, then the editor's insertion.
  private static async Task Type(DesignCodeServices services, CodeTextBox editor, int caret, char c) {
    editor.Select(caret, 0);
    services.OnFormatKeyPress(editor, new KeyPressEventArgs(c));
    editor.SelectedText = c.ToString();
    await services.PendingFormat;
  }
}
