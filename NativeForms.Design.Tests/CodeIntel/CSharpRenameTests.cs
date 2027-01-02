namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#212: rename symbol, inline in the code view and semantic for the designer's components.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class CSharpRenameTests {
  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-rename-" + Guid.NewGuid().ToString("N")[..12]);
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

  private string DesignerFile => Path.Combine(_folder, "Editor.Designer.cs");

  private string CodeFile => Path.Combine(_folder, "Editor.cs");

  // The sample form's two halves on disk, the code-behind in an editor with the services attached.
  private async Task<(DesignWorkspace Workspace, DesignCodeServices Services, CodeTextBox Editor)> OpenForm(string? code = null) {
    code ??= InspectorSamples.EditorCode;
    File.WriteAllText(this.DesignerFile, InspectorSamples.Editor);
    File.WriteAllText(this.CodeFile, code);
    var toolkit = Path.Combine(AppContext.BaseDirectory, "Hawkynt.NativeForms.dll");
    var workspace = await DesignWorkspace.LoadAsync(_folder, new() { AdditionalReferences = [toolkit] });
    var editor = new CodeTextBox { Text = code };
    return (workspace, DesignCodeServices.Attach(editor, workspace, this.CodeFile), editor);
  }

  // F2 at the marker, the new name typed into every occurrence, Enter. Typing into a linked edit needs keys, which
  // the headless editor has no peer for, so the edit is applied as the session would and committed directly.
  private static async Task<DesignRenameResult?> Rename(DesignCodeServices services, CodeTextBox editor, string marker, string newName) {
    DesignRenameResult? result = null;
    services.Renamed += (_, r) => result = r;
    editor.Select(editor.Text.IndexOf(marker, StringComparison.Ordinal) + 1, 0);
    Assert.That(await services.StartRenameAsync(), Is.True, "a rename starts");
    Assert.That(editor.LinkedEditActive, Is.True);

    var ranges = services.RenameRanges!;
    var original = editor.Text.Substring(ranges[0].Offset, ranges[0].Length);
    var conflicts = services.ConflictingRanges(newName);
    editor.CancelLinkedEdit();
    editor.ApplyEdits([.. ranges.Select(r => new TextEdit(r.Offset, r.Length, newName))]);
    var moved = ranges.Select((r, i) => new LinkedRange(r.Offset + i * (newName.Length - original.Length), newName.Length)).ToList();

    services.CommitRename(new(original, newName, moved, conflicts.Count > 0));
    await services.PendingRename;
    return result;
  }

  [Test]
  public async Task Given_ALocal_When_RenamedInline_Then_EveryOccurrenceInTheFileChanges() {
    var code = InspectorSamples.EditorCode.Replace("        button1.Focus();\n", "        var count = 1;\n        count += count;\n");
    var (workspace, services, editor) = await this.OpenForm(code);
    using (workspace)
    using (services) {
      var result = await Rename(services, editor, " count = 1", "total");

      Assert.Multiple(() => {
        Assert.That(result?.Succeeded, Is.True);
        Assert.That(editor.Text, Does.Contain("var total = 1;\n        total += total;\n"));
        Assert.That(editor.LinkedEditActive, Is.False);
      });
    }
  }

  [Test]
  public async Task Given_ANameThatClashes_When_Committed_Then_TheConflictIsShownAndTheOldNameComesBack() {
    var code = InspectorSamples.EditorCode.Replace("        button1.Focus();\n", "        var count = 1;\n        var other = 2;\n        count += other;\n");
    var (workspace, services, editor) = await this.OpenForm(code);
    using (workspace)
    using (services) {
      var result = await Rename(services, editor, " count = 1", "other");

      Assert.Multiple(() => {
        Assert.That(result?.Succeeded, Is.False);
        Assert.That(result?.Conflicts, Is.Not.Empty);
        Assert.That(editor.Text, Is.EqualTo(code), "refused");
      });
    }
  }

  [Test]
  public async Task Given_AMemberName_When_TypedForAnotherMember_Then_ItsOccurrencesAreMarked() {
    var (workspace, services, editor) = await this.OpenForm();
    using (workspace)
    using (services) {
      var document = workspace.FindDocument(this.CodeFile)!;
      var model = (await document.GetSemanticModelAsync())!;
      var text = (await document.GetTextAsync()).ToString();
      var at = text.IndexOf("Existing_Click", StringComparison.Ordinal);
      var method = await DesignRename.SymbolAtAsync(document, at, CancellationToken.None);

      Assert.Multiple(() => {
        Assert.That(method?.Name, Is.EqualTo("Existing_Click"));
        Assert.That(DesignCodeServices.Clashes(model, method!, at, "Shadow"), Is.True, "another method");
        Assert.That(DesignCodeServices.Clashes(model, method!, at, "button1"), Is.True, "a field");
        Assert.That(DesignCodeServices.Clashes(model, method!, at, "class"), Is.True, "a keyword");
        Assert.That(DesignCodeServices.Clashes(model, method!, at, "1st"), Is.True, "no identifier");
        Assert.That(DesignCodeServices.Clashes(model, method!, at, "OnOk"), Is.False);
      });
    }
  }

  [Test]
  public async Task Given_AControlFieldRenamedInTheCodeBehind_Then_TheDesignerFileAndTheSurfaceFollowInOneUndoStep() {
    var (workspace, services, editor) = await this.OpenForm();
    using (workspace)
    using (services) {
      var history = new DesignHistory(DesignDocument.Parse(InspectorSamples.Editor), codeBehind: InspectorSamples.EditorCode);
      var result = await Rename(services, editor, "button1.Enabled", "okButton");
      Assert.That(result?.Succeeded, Is.True);

      var renamer = new DesignComponentRenamer(workspace, this.DesignerFile, this.CodeFile);
      Assert.That(renamer.Apply(history, result!, editor.Text), Is.True, "button1 is a component");

      Assert.Multiple(() => {
        Assert.That(history.Text, Does.Contain("private Button okButton;").And.Contain("this.okButton = new Button();"));
        Assert.That(history.Text, Does.Contain("this.okButton.Name = \"okButton\";"), "the designer's Name value");
        Assert.That(history.Document.FindComponent("okButton"), Is.Not.Null, "the surface's component");
        Assert.That(history.Document.FindComponent("button1"), Is.Null);
        Assert.That(history.CodeBehind, Is.EqualTo(editor.Text));
        Assert.That(editor.Text, Does.Contain("this.okButton.Enabled = false;").And.Contain("private void Shadow(Button button1) => button1.Focus();"),
          "the parameter of the same name is another symbol");
      });

      history.Undo();
      Assert.Multiple(() => {
        Assert.That(history.Text, Is.EqualTo(InspectorSamples.Editor));
        Assert.That(history.CodeBehind, Is.EqualTo(InspectorSamples.EditorCode));
      });
    }
  }

  [Test]
  public async Task Given_ASemanticRenamer_When_TheNameRowRenames_Then_RoslynRenamesTheFieldAndLeavesAShadowingParameter() {
    var (workspace, services, _) = await this.OpenForm();
    using (workspace)
    using (services) {
      var surface = InspectorSamples.Surface(InspectorSamples.Editor, InspectorSamples.EditorCode);
      surface.Commands.Renamer = new DesignComponentRenamer(workspace, this.DesignerFile, this.CodeFile);

      surface.Commands.Execute("component.rename", """{ "component": "button1", "name": "okButton" }""");

      Assert.Multiple(() => {
        Assert.That(surface.History.Text, Does.Contain("private Button okButton;").And.Contain("this.okButton.Name = \"okButton\";"));
        Assert.That(surface.History.CodeBehind, Does.Contain("this.okButton.Enabled = false;").And.Contain("okButton.Focus();"));
        Assert.That(surface.History.CodeBehind, Does.Contain("private void Shadow(Button button1) => button1.Focus();"));
      });

      surface.History.Undo();
      Assert.That(surface.History.CodeBehind, Is.EqualTo(InspectorSamples.EditorCode), "one step");
    }
  }

  [Test]
  public async Task Given_ASemanticRenamer_When_TheNewNameIsTaken_Then_TheRenameIsRefused() {
    var (workspace, services, _) = await this.OpenForm();
    using (workspace)
    using (services) {
      var surface = InspectorSamples.Surface(InspectorSamples.Editor, InspectorSamples.EditorCode);
      surface.Commands.Renamer = new DesignComponentRenamer(workspace, this.DesignerFile, this.CodeFile);

      Assert.Throws<DesignerCommandException>(() => surface.Commands.Execute("component.rename", """{ "component": "button1", "name": "Existing_Click" }"""));
      Assert.That(surface.History.Text, Is.EqualTo(InspectorSamples.Editor));
    }
  }

  [Test]
  public async Task Given_TheFormType_When_Renamed_Then_ItsFilesAreOfferedForRenaming() {
    var (workspace, services, editor) = await this.OpenForm();
    using (workspace)
    using (services) {
      var result = await Rename(services, editor, " Editor : Form", "MainEditor");

      Assert.Multiple(() => {
        Assert.That(result?.Succeeded, Is.True);
        Assert.That(editor.Text, Does.Contain("public partial class MainEditor : Form").And.Contain("public MainEditor()"), "the constructor too");
        Assert.That(result!.Files[this.DesignerFile], Does.Contain("partial class MainEditor"));
        Assert.That(result.FileRenames, Is.EquivalentTo(new[] {
          (this.CodeFile, Path.Combine(_folder, "MainEditor.cs")),
          (this.DesignerFile, Path.Combine(_folder, "MainEditor.Designer.cs")),
        }));
      });
    }
  }

  [Test]
  public async Task Given_RenameInComments_When_Committed_Then_TheCommentChangesToo() {
    var code = InspectorSamples.EditorCode.Replace("        button1.Focus();\n", "        // count the clicks\n        var count = 1;\n        count++;\n");
    var (workspace, services, editor) = await this.OpenForm(code);
    using (workspace)
    using (services) {
      services.RenameOptions = new() { InComments = true };
      await Rename(services, editor, " count = 1", "clicks");

      Assert.That(editor.Text, Does.Contain("// clicks the clicks\n        var clicks = 1;\n        clicks++;\n"));
    }
  }

  [Test]
  public async Task Given_NoSymbolAtTheCaret_When_F2_Then_NoRenameStarts() {
    var (workspace, services, editor) = await this.OpenForm();
    using (workspace)
    using (services) {
      editor.Select(editor.Text.IndexOf("namespace", StringComparison.Ordinal), 0);

      Assert.That(await services.StartRenameAsync(), Is.False);
    }
  }

  [Test]
  public async Task Given_AMetadataSymbol_When_F2_Then_NoRenameStarts() {
    var (workspace, services, editor) = await this.OpenForm();
    using (workspace)
    using (services) {
      editor.Select(editor.Text.IndexOf("Focus", StringComparison.Ordinal) + 1, 0);

      Assert.That(await services.StartRenameAsync(), Is.False, "Control.Focus is the toolkit's");
    }
  }
}
