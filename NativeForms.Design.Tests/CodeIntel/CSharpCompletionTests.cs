using Hawkynt.NativeForms.Text;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#207: IntelliSense completion from Roslyn in the code view.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class CSharpCompletionTests {
  private string _folder = null!;
  private string _toolkit = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-complete-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(_folder);
    _toolkit = CopyToolkitWithDocumentation(Path.Combine(_folder, "lib"));
  }

  [TearDown]
  public void DeleteFolder() {
    try {
      Directory.Delete(_folder, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }

  // The toolkit as a package would bring it: the assembly with its XML documentation beside it, taken from
  // the Core project's own output (the copy next to the tests has no documentation file).
  private static string CopyToolkitWithDocumentation(string folder) {
    var bin = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar));
    var root = bin;
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;

    var built = Path.Combine(root!.FullName, "NativeForms.Core", "bin", bin.Parent!.Name, bin.Name);
    Directory.CreateDirectory(folder);
    foreach (var extension in new[] { ".dll", ".xml" })
      File.Copy(Path.Combine(built, "Hawkynt.NativeForms" + extension), Path.Combine(folder, "Hawkynt.NativeForms" + extension));

    return Path.Combine(folder, "Hawkynt.NativeForms.dll");
  }

  private async Task<(DesignWorkspace Workspace, DesignCodeServices Services, CodeTextBox Editor)> Open(string code) {
    var file = Path.Combine(_folder, "MyForm.cs");
    File.WriteAllText(file, code);
    var workspace = await DesignWorkspace.LoadAsync(_folder, new() { AdditionalReferences = [_toolkit] });
    var editor = new CodeTextBox { Text = code };
    return (workspace, DesignCodeServices.Attach(editor, workspace, file), editor);
  }

  private static async Task<IReadOnlyList<CodeCompletionItem>> Complete(DesignCodeServices services, CodeTextBox editor, string marker,
      CompletionTriggerKind kind = CompletionTriggerKind.Invoked, char trigger = '\0') {
    var text = editor.Text;
    var caret = text.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
    var wordStart = caret;
    while (wordStart > 0 && (char.IsLetterOrDigit(text[wordStart - 1]) || text[wordStart - 1] == '_'))
      --wordStart;

    var result = await services.CompleteAsync(editor.CurrentSnapshot, caret, wordStart, kind, trigger, CancellationToken.None);
    return [.. result.Items.OfType<CodeCompletionItem>()];
  }

  // What the editor does with an accepted item's change: its edits as one batch, the caret where it says.
  private static async Task Accept(DesignCodeServices services, CodeTextBox editor, CodeCompletionItem item, int caret) {
    var change = await services.CommitAsync(item, editor.CurrentSnapshot, caret);
    Assert.That(change, Is.Not.Null, "Roslyn's change for the item");
    editor.ApplyEdits(change!.Edits);
    if (change.CaretOffset is { } offset)
      editor.Select(offset, 0);
  }

  // Line endings as the editor keeps them, whatever the checkout gave this file.
  private static readonly string Form = """
    using Hawkynt.NativeForms;

    namespace App;

    public partial class MyForm : Form {
      private readonly Button button1 = new();

      public MyForm() {
        button1.
      }
    }
    """.ReplaceLineEndings("\n");

  [Test]
  public async Task Given_AMemberAccessOnAButton_When_Completed_Then_TextAndClickAreListedWithTheirDocumentation() {
    var (workspace, services, editor) = await this.Open(Form);
    using (workspace)
    using (services) {
      var items = await Complete(services, editor, "button1.", CompletionTriggerKind.TriggerCharacter, '.');
      var text = items.SingleOrDefault(i => i.Text == "Text");
      var click = items.SingleOrDefault(i => i.Text == "Click");

      Assert.Multiple(() => {
        Assert.That(text?.Kind, Is.EqualTo(CodeCompletionKind.Property));
        Assert.That(text?.Detail, Does.Contain("string").And.Contain("Text"));
        Assert.That(text?.Documentation, Is.Not.Null.And.Not.Empty, "from the toolkit's XML documentation");
        Assert.That(click?.Kind, Is.EqualTo(CodeCompletionKind.Event));
        Assert.That(click?.Detail, Does.Contain("EventHandler").And.Contain("Click"));
        Assert.That(click?.Documentation, Is.Not.Null.And.Not.Empty);
        Assert.That(items.Select(i => i.Text), Is.Unique.And.Contain("Visible").And.Contain("Width"), "the whole list, not only its start");
      });
    }
  }

  [Test]
  public async Task Given_StrAndAnUnimportedType_When_AcceptedFromCtrlSpace_Then_TheUsingIsAddedAtTheTop() {
    var code = Form.Replace("    button1.", "    var builder = new StrBu");
    var (workspace, services, editor) = await this.Open(code);
    using (workspace)
    using (services) {
      var items = await Complete(services, editor, "new StrBu");
      var builder = items.FirstOrDefault(i => i.Text == "StringBuilder");
      Assert.That(builder, Is.Not.Null, string.Join(", ", items.Take(20).Select(i => i.Text)));
      Assert.That(builder!.Detail, Does.Contain("System.Text"), "its namespace is shown");

      await Accept(services, editor, builder, code.IndexOf("StrBu", StringComparison.Ordinal) + 5);

      Assert.Multiple(() => {
        Assert.That(editor.Text, Does.StartWith("using System.Text;\nusing Hawkynt.NativeForms;\n"), "System first, as Roslyn sorts");
        Assert.That(editor.Text, Does.Contain("var builder = new StringBuilder"));
      });
    }
  }

  [Test]
  public async Task Given_OverrideInAForm_When_Completed_Then_OverridableMembersAreListedAndAcceptingInsertsTheSignature() {
    var code = Form.Replace("  public MyForm() {\n    button1.\n  }\n", "  protected override \n");
    var (workspace, services, editor) = await this.Open(code);
    using (workspace)
    using (services) {
      var items = await Complete(services, editor, "override ", CompletionTriggerKind.TriggerCharacter, ' ');
      var onLoad = items.FirstOrDefault(i => i.Text.StartsWith("OnLoad(", StringComparison.Ordinal));
      Assert.That(onLoad, Is.Not.Null, string.Join(", ", items.Select(i => i.Text)));
      Assert.That(items.Select(i => i.Text), Has.Some.StartsWith("OnFormClosing(").And.Some.StartsWith("OnClick("), "the form's and its bases' members");

      await Accept(services, editor, onLoad!, code.IndexOf("override ", StringComparison.Ordinal) + 9);

      Assert.Multiple(() => {
        Assert.That(editor.Text, Does.Contain("protected override void OnLoad(EventArgs e)"));
        Assert.That(editor.Text, Does.Contain("base.OnLoad(e);"));
        Assert.That(editor.Text, Does.Not.Contain("override \n"), "the typed modifiers are part of the signature");
      });
    }
  }

  [Test]
  public async Task Given_ATypedPrefix_When_Refiltered_Then_CamelHumpsMatchAndTheListIsNotAskedAgain() {
    var code = Form.Replace("    button1.", "    var sb = new System.Text.StringBuilder();\n    sb.");
    var (workspace, services, editor) = await this.Open(code);
    using (workspace)
    using (services) {
      await Complete(services, editor, "sb.", CompletionTriggerKind.TriggerCharacter, '.');

      editor.Text = code.Replace("sb.\n", "sb.AL\n");
      var items = await Complete(services, editor, "sb.AL", CompletionTriggerKind.Typing, 'L');

      Assert.Multiple(() => {
        Assert.That(items[0].Text, Is.EqualTo("AppendLine"));
        Assert.That(items[0].CommitCharacters, Does.Contain("(").And.Contain(".").And.Not.Contain(" "));
      });

      var caret = editor.Text.IndexOf("sb.AL", StringComparison.Ordinal) + 5;
      await Accept(services, editor, items[0], caret);
      Assert.That(editor.Text, Does.Contain("sb.AppendLine\n"), "the typed humps are replaced");
    }
  }

  [Test]
  public async Task Given_ALocalBeingTyped_When_Completed_Then_ItComesFirstAsAVariable() {
    var code = Form.Replace("    button1.", "    var counter = 1;\n    cou");
    var (workspace, services, editor) = await this.Open(code);
    using (workspace)
    using (services) {
      var items = await Complete(services, editor, "    cou", CompletionTriggerKind.Typing, 'u');

      Assert.Multiple(() => {
        Assert.That(items[0].Text, Is.EqualTo("counter"));
        Assert.That(items[0].Kind, Is.EqualTo(CodeCompletionKind.Variable));
      });
    }
  }

  [Test]
  public async Task Given_ASpaceAfterAnOrdinaryWord_When_Typed_Then_NoListIsAskedFor() {
    var code = Form.Replace("    button1.", "    var x ");
    var (workspace, services, editor) = await this.Open(code);
    using (workspace)
    using (services) {
      var items = await Complete(services, editor, "var x ", CompletionTriggerKind.TriggerCharacter, ' ');

      Assert.That(items, Is.Empty);
    }
  }

  [Test]
  public async Task Given_AttachedServices_Then_TheEditorAsksRoslynOnMemberAccessAndSpace() {
    var (workspace, services, editor) = await this.Open(Form);
    using (workspace) {
      var attached = editor.CompletionSource is not null;
      var triggers = editor.CompletionTriggerCharacters;
      services.Dispose();

      Assert.Multiple(() => {
        Assert.That(attached, Is.True);
        Assert.That(triggers, Does.Contain(".").And.Contain(" "));
        Assert.That(editor.CompletionSource, Is.Null);
      });
    }
  }

  [TestCase("AppendLine", "AL", ExpectedResult = true)]
  [TestCase("AppendLine", "ApLi", ExpectedResult = true)]
  [TestCase("StringBuilder", "sb", ExpectedResult = true)]
  [TestCase("StringBuilder", "SB", ExpectedResult = true)]
  [TestCase("AppendLine", "AX", ExpectedResult = false)]
  [TestCase("m_value", "mv", ExpectedResult = true)]
  public bool Given_CamelHumps_When_Scored_Then_HumpStartsMatch(string candidate, string filter) => CompletionMatcher.Score(candidate, filter) is not null;

  [Test]
  public void Given_SeveralMatches_When_Scored_Then_ExactBeatsPrefixBeatsHumpsBeatsSubstring() {
    var exact = CompletionMatcher.Score("Text", "Text");
    var prefix = CompletionMatcher.Score("TextAlign", "Text");
    var humps = CompletionMatcher.Score("TabIndex", "TI");
    var substring = CompletionMatcher.Score("ContextMenu", "text");

    Assert.That(new[] { exact, prefix, humps, substring }, Is.Ordered);
  }
}
