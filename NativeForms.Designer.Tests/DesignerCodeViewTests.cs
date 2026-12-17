using System.Drawing;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#204: the code view beside the design: F7 / Shift+F7, the Design|Code switch, one undo history over both files, parse errors that keep the design, and saving in the files' own encoding.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class DesignerCodeViewTests {
  private sealed class Prompts : IDesignerPrompts {
    public List<string> Errors { get; } = [];
    public int SaveQuestions { get; private set; }

    public SaveChoice AskSaveChanges(string documentName) {
      ++this.SaveQuestions;
      return SaveChoice.Discard;
    }

    public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) => false;
    public string? AskOpenFile() => null;
    public NewFormRequest? AskNewForm(string folder, string namespaceName) => null;
    public string? AskSaveAsFile(string current) => null;
    public void ShowError(string message) => this.Errors.Add(message);
  }

  private static (DesignerWindow Window, Prompts Prompts) Open(ScratchFolder scratch) {
    var prompts = new Prompts();
    var window = new DesignerWindow(prompts, ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    Assert.That(window.Open(scratch.MainForm()), Is.True);
    return (window, prompts);
  }

  /// <summary>Types into an editor the way a user does: replacing a range, as one edit.</summary>
  private static void Type(CodeTextBox editor, string find, string replacement) {
    var at = editor.Text.IndexOf(find, StringComparison.Ordinal);
    Assert.That(at, Is.GreaterThanOrEqualTo(0), $"'{find}' is in the editor");
    editor.Select(at, find.Length);
    editor.SelectedText = replacement;
  }

  private static Point LocationOf(DesignerWindow window, string name) => window.Surface!.Scene.BoundsOf(name).Location;

  private static void MoveOk(DesignerWindow window, int x)
    => window.Surface!.History.Execute("Move", d => d.SetProperty("okButton", "Location", DesignValue.Point(x, 12)));

  private static async Task Rename(DesignerWindow window, CodeDocument code, string name, string replacement, Action? meanwhile = null) {
    code.Editor.Select(code.Editor.Text.IndexOf(name, StringComparison.Ordinal) + 1, 0);
    Assert.That(await window.StartCodeRenameAsync(code), Is.True);
    var services = code.RenameServices!;
    Assert.That(code.Editor.LinkedEditActive, Is.True);
    // The headless editor has no keyboard peer. End its selection and commit the same Roslyn session.
    code.Editor.CancelLinkedEdit();
    meanwhile?.Invoke();
    services.CommitRename(new(name, replacement, [], false));
    await services.PendingRename;
  }

  [Test]
  public async Task Code_rename_moves_both_halves_and_updates_project_references_as_one_undo_step() {
    using var scratch = new ScratchFolder();
    var project = scratch.File("Sample.csproj");
    File.WriteAllText(project, """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><Compile Include="MainForm.cs" /><Compile Include="MainForm.Designer.cs"><DependentUpon>MainForm.cs</DependentUpon></Compile></ItemGroup></Project>""");
    var factory = scratch.File("Factory.cs");
    File.WriteAllText(factory, "namespace Sample;\r\nclass Factory { MainForm Create() => new MainForm(); }\r\n", System.Text.Encoding.Unicode);
    File.WriteAllText(scratch.File("MainForm.fr.resx"), "<root />");
    var (window, prompts) = Open(scratch);
    var originals = Directory.GetFiles(scratch.Path).ToDictionary(p => p, File.ReadAllBytes);
    var designer = window.ViewDesignerFile()!;
    var code = window.ViewCode()!;
    MoveOk(window, 44);
    await Rename(window, code, "MainForm", "Home");
    Assert.That(prompts.Errors, Is.Empty);
    Assert.Multiple(() => {
      Assert.That(designer.FilePath, Is.EqualTo(scratch.File("Home.Designer.cs")));
      Assert.That(code.FilePath, Is.EqualTo(scratch.File("Home.cs")));
      Assert.That(window.Session!.Paths.CodeFile, Is.EqualTo(code.FilePath));
      Assert.That(code.Editor.Text, Does.Contain("public Home()"));
      Assert.That(File.ReadAllText(code.FilePath), Does.Contain("class Home").And.Contain("\r\n"));
      Assert.That(File.ReadAllText(designer.FilePath), Does.Contain("class Home").And.Contain("44"));
      Assert.That(File.ReadAllText(designer.FilePath), Does.Contain("// Home"));
      Assert.That(File.ReadAllText(factory), Does.Contain("Home Create() => new Home()"));
      Assert.That(File.ReadAllText(project), Does.Contain("Home.Designer.cs").And.Contain(">Home.cs<"));
      Assert.That(File.Exists(scratch.File("MainForm.cs")), Is.False);
      Assert.That(File.Exists(scratch.File("Home.fr.resx")), Is.True);
      Assert.That(window.Session.IsDirty, Is.False);
      Assert.That(window.Session.HasExternalChanges(), Is.False);
    });

    Assert.That(window.Surface!.Undo(), Is.True);
    foreach (var (path, bytes) in originals)
      Assert.That(File.ReadAllBytes(path), Is.EqualTo(bytes), path);
    Assert.That(File.Exists(scratch.File("Home.cs")), Is.False);
    Assert.That(code.FilePath, Is.EqualTo(scratch.File("MainForm.cs")));
    Assert.That(LocationOf(window, "okButton").X, Is.EqualTo(44));
    Assert.That(window.Session!.IsDirty, Is.True);
    Assert.That(window.Surface.Redo(), Is.True);
    Assert.That(code.Editor.Text, Does.Contain("class Home"));
    Assert.That(File.ReadAllText(factory), Does.Contain("new Home()"));
    File.AppendAllText(factory, "// external", System.Text.Encoding.Unicode);
    Assert.That(window.Surface.Undo(), Is.False);
    Assert.That(File.ReadAllText(factory), Does.Contain("// external"));
    Assert.That(code.FilePath, Is.EqualTo(scratch.File("Home.cs")));
    Assert.That(prompts.Errors, Is.Not.Empty);
  }

  [TestCase(true)]
  [TestCase(false)]
  public async Task Code_rename_refuses_occupied_destinations_and_concurrent_changes_without_partial_writes(bool collision) {
    using var scratch = new ScratchFolder();
    var factory = scratch.File("Factory.cs");
    File.WriteAllText(factory, "namespace Sample; class Factory { MainForm Create() => new MainForm(); }");
    var (window, prompts) = Open(scratch);
    var code = window.ViewCode()!;
    var occupied = collision ? scratch.File("Home.Designer.cs") : factory;
    await Rename(window, code, "MainForm", "Home", () => File.WriteAllText(occupied, "// keep"));
    Assert.That(prompts.Errors, Is.Not.Empty);
    Assert.That(File.ReadAllText(occupied), Is.EqualTo("// keep"));
    Assert.That(File.ReadAllText(code.FilePath), Is.EqualTo(DesignerSamples.Code));
    Assert.That(code.Editor.Text, Does.Contain("class MainForm"));
    Assert.That(File.Exists(scratch.File("Home.cs")), Is.False);
    Assert.That(window.Session!.History.CanUndo, Is.False);
  }

  [Test]
  public async Task Code_rename_preserves_a_shadowing_local_and_updates_the_component_name_and_banner() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = Open(scratch);
    var code = window.ViewCode()!;
    Type(code.Editor, "InitializeComponent();", "InitializeComponent();\n        this.okButton.Focus();\n        int okButton = 1;");
    await Rename(window, code, "okButton", "applyButton");
    Assert.That(prompts.Errors, Is.Empty);
    Assert.That(code.Editor.Text, Does.Contain("this.applyButton.Focus()").And.Contain("int okButton = 1"));
    var designer = File.ReadAllText(window.Session!.Paths.DesignerFile);
    Assert.That(designer, Does.Contain("//   applyButton").And.Contain("this.applyButton.Name = \"applyButton\""));
    Assert.That(window.Surface!.Undo(), Is.True);
    Assert.That(code.Editor.Text, Does.Contain("this.okButton.Focus()"));
    Assert.That(File.ReadAllText(code.FilePath), Is.EqualTo(DesignerSamples.Code));
  }

  [Test]
  public void Double_clicking_a_button_creates_the_stub_and_opens_the_code_view_with_the_caret_inside_it() {
    using var scratch = new ScratchFolder();
    var (window, _) = Open(scratch);
    window.Surface!.Selection.Set("okButton");

    window.SurfaceView!.PerformComponentDoubleClick();

    var document = window.CodeDocuments.Single();
    var text = document.Editor.Text;
    var caret = document.Editor.SelectionStart;
    var body = text.IndexOf('{', text.IndexOf("okButton_Click", StringComparison.Ordinal));
    var end = text.IndexOf('}', body);
    Assert.Multiple(() => {
      Assert.That(document.Kind, Is.EqualTo(CodeDocumentKind.CodeBehind));
      Assert.That(window.Panes.ActiveContent, Is.SameAs(document.Pane));
      Assert.That(text, Does.Contain("okButton_Click"));
      Assert.That(caret, Is.GreaterThan(body).And.LessThanOrEqualTo(end), "the caret is inside the handler's braces");
      Assert.That(document.Editor.ReadOnly, Is.False);
    });
  }

  [Test]
  public void A_code_edit_is_undone_through_the_surface_in_order_with_the_design_edits() {
    using var scratch = new ScratchFolder();
    var (window, _) = Open(scratch);
    MoveOk(window, 40);
    var code = window.ViewCode()!;
    Type(code.Editor, "InitializeComponent();", "InitializeComponent();\n        Text = \"Hello\";");
    code.Editor.SelectedText = " ";
    var edited = window.Session!.History.CodeBehind!;
    Assert.That(edited, Does.Contain("Text = \"Hello\"; ").And.Contain("\r\n        Text"), "the edit reaches the history in the file's CRLF");

    // The typing run is one step: one undo takes all of it back, and the move stays.
    var undo = new KeyEventArgs(Keys.Z, KeyModifiers.Control);
    window.OnCodeKeyDown(undo);
    Assert.That(undo.Handled, Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Session.History.CodeBehind, Is.EqualTo(DesignerSamples.Code));
      Assert.That(code.Editor.Text, Does.Not.Contain("Hello"));
      Assert.That(LocationOf(window, "okButton").X, Is.EqualTo(40));
    });

    window.Surface!.Undo();
    Assert.That(LocationOf(window, "okButton").X, Is.EqualTo(12), "the next undo is the move");

    window.OnCodeKeyDown(new KeyEventArgs(Keys.Y, KeyModifiers.Control));
    window.Commands["edit.redo"].Execute();
    Assert.Multiple(() => {
      Assert.That(LocationOf(window, "okButton").X, Is.EqualTo(40));
      Assert.That(window.Session.History.CodeBehind, Is.EqualTo(edited));
      Assert.That(code.Editor.Text, Does.Contain("Hello"), "a redo shows in the editor");
    });
  }

  [Test]
  public void A_syntax_error_in_the_designer_file_keeps_the_design_shows_the_bar_and_blocks_saving_until_fixed() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = Open(scratch);
    var designer = window.ViewDesignerFile()!;
    Assert.Multiple(() => {
      Assert.That(designer.Editor.ReadOnly, Is.True);
      Assert.That(designer.Bar.Visible, Is.True);
      Assert.That(designer.Bar.ActionText, Is.EqualTo("Edit anyway"));
    });

    designer.AllowEditing();
    Assert.That(designer.Bar.Visible, Is.False);
    Type(designer.Editor, "this.okButton.Text = \"OK\";", "this.okButton.Text = \"OK\"");

    Assert.Multiple(() => {
      Assert.That(designer.Error?.Message, Does.StartWith("Line 13: ; expected"));
      Assert.That(designer.Bar.Title, Is.EqualTo(designer.Error?.Message));
      Assert.That(window.Commands["file.save"].Enabled, Is.True, "Ctrl+S says why it cannot save");
      Assert.That(designer.Bar.Visible, Is.True);
      Assert.That(designer.Bar.Severity, Is.EqualTo(InfoBarSeverity.Error));
      Assert.That(window.Surface!.Scene.Contains("okButton"), Is.True, "the design keeps the last text that parsed");
      Assert.That(window.Session!.History.Text, Is.EqualTo(DesignerSamples.Designer));
      Assert.That(window.ErrorList.Items.Cast<ListViewItem>().Select(i => i.Tag), Has.Member(designer));
      Assert.That(designer.Pane.Title, Does.EndWith("*"));
    });

    Assert.That(window.Save(), Is.False);
    Assert.That(prompts.Errors.Single(), Does.Contain("does not parse"));

    window.ShowCode(designer.FilePath, designer.Error!.Value.Start, designer.Error.Value.Length);
    Assert.That(window.Panes.ActiveContent, Is.SameAs(designer.Pane));

    Type(designer.Editor, "this.okButton.Text = \"OK\"\n", "this.okButton.Text = \"Go\";\n");
    Assert.Multiple(() => {
      Assert.That(designer.Error, Is.Null);
      Assert.That(designer.Bar.Visible, Is.False);
      Assert.That(window.ErrorList.Items.Cast<ListViewItem>().Select(i => i.Tag), Has.No.Member(designer));
      Assert.That(window.Session!.History.Text, Does.Contain("this.okButton.Text = \"Go\";\r\n"));
      Assert.That(window.Surface!.Scene.Find("okButton")!.Text, Is.EqualTo("Go"));
    });
    Assert.That(window.Save(), Is.True);
  }

  [Test]
  public void A_crlf_file_with_a_byte_order_mark_round_trips_through_an_edit_in_the_code_view() {
    using var scratch = new ScratchFolder();
    var (window, _) = Open(scratch);
    var designer = window.ViewDesignerFile()!;
    designer.AllowEditing();
    Type(designer.Editor, "\"OK\"", "\"Go\"");
    var code = window.ViewCode()!;
    Type(code.Editor, "InitializeComponent();", "InitializeComponent();\n        Text = \"Hi\";");
    Assert.That(window.Save(), Is.True);

    var designerBytes = File.ReadAllBytes(window.Session!.Paths.DesignerFile);
    var codeBytes = File.ReadAllBytes(window.Session.Paths.CodeFile);
    Assert.Multiple(() => {
      Assert.That(designerBytes.Take(3), Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "the designer file keeps its BOM");
      Assert.That(codeBytes.Take(3), Is.Not.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }), "the code-behind stays without one");
      var designerText = DesignerSamples.Utf8.GetString(designerBytes, 3, designerBytes.Length - 3);
      var codeText = DesignerSamples.Utf8.GetString(codeBytes);
      Assert.That(designerText, Is.EqualTo(DesignerSamples.Designer.Replace("\"OK\"", "\"Go\"")));
      Assert.That(codeText.Replace("\r\n", ""), Does.Not.Contain('\n'), "every line break is CRLF");
      Assert.That(codeText, Does.Contain("InitializeComponent();\r\n        Text = \"Hi\";\r\n"));
      Assert.That(window.DocumentInfo.Text, Is.EqualTo("UTF-8 · CRLF"));
    });

    window.ViewDesignerFile();
    Assert.That(window.DocumentInfo.Text, Is.EqualTo("UTF-8 BOM · CRLF"));
  }

  [Test]
  public void F7_and_Shift_F7_and_the_switch_go_between_the_design_and_the_code() {
    using var scratch = new ScratchFolder();
    var (window, _) = Open(scratch);
    Assert.Multiple(() => {
      Assert.That(window.Commands["view.code"].ShortcutKeys, Is.EqualTo(Keys.F7));
      Assert.That(window.Commands["view.designer"].ShortcutKeys, Is.EqualTo(Keys.Shift | Keys.F7));
      Assert.That(window.Commands["file.reopenClosed"].ShortcutKeys, Is.EqualTo(Keys.Control | Keys.Shift | Keys.T));
    });

    window.Commands["view.code"].Execute();
    var code = window.CodeDocuments.Single();
    Assert.That(window.Panes.ActiveContent, Is.SameAs(code.Pane));
    Assert.That(code.Editor.Text, Is.EqualTo(DesignerSamples.Code.Replace("\r\n", "\n")));

    window.Commands["view.designer"].Execute();
    Assert.That(window.Panes.ActiveContent, Is.SameAs(window.DocumentPane));

    code.Switch.SelectedIndex = 0;
    Assert.That(window.Panes.ActiveContent, Is.SameAs(window.DocumentPane));
    Assert.That(code.Switch.SelectedIndex, Is.EqualTo(1), "the switch shows its own document's view again");

    window.DesignSwitch.SelectedIndex = 1;
    Assert.Multiple(() => {
      Assert.That(window.Panes.ActiveContent, Is.SameAs(code.Pane));
      Assert.That(window.CodeDocuments, Has.Count.EqualTo(1), "F7 again shows the open document");
      Assert.That(window.DesignSwitch.SelectedIndex, Is.EqualTo(0));
    });
  }

  [Test]
  public void A_closed_code_document_can_be_reopened_and_tool_panes_still_only_hide() {
    using var scratch = new ScratchFolder();
    var (window, _) = Open(scratch);
    var code = window.ViewCode()!;
    window.ViewDesignerFile();
    Assert.That(window.Commands["file.reopenClosed"].Enabled, Is.False);

    Assert.That(window.Panes.Close(code.Pane), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.CodeDocuments.Select(d => d.Kind), Is.EqualTo(new[] { CodeDocumentKind.Designer }));
      Assert.That(window.Panes.Contents, Has.No.Member(code.Pane));
      Assert.That(window.Commands["file.reopenClosed"].Enabled, Is.True);
    });

    window.Commands["file.reopenClosed"].Execute();
    Assert.Multiple(() => {
      Assert.That(window.CodeDocuments.Select(d => d.Kind), Is.EqualTo(new[] { CodeDocumentKind.Designer, CodeDocumentKind.CodeBehind }));
      Assert.That(window.ReopenClosedDocument(), Is.False, "nothing else was closed");
      Assert.That(window.Panes.Close(window.DocumentPane), Is.False, "the design stays");
    });

    Assert.That(window.Panes.Close(window.ErrorsPane), Is.False, "a tool pane hides instead");
    Assert.That(window.ErrorsPane.DockState, Is.EqualTo(DockState.Hidden));
  }

  [Test]
  public void Design_edits_show_in_an_open_designer_file_and_the_tabs_mark_unsaved_changes() {
    using var scratch = new ScratchFolder();
    var (window, _) = Open(scratch);
    var designer = window.ViewDesignerFile()!;
    var code = window.ViewCode()!;
    Assert.That(designer.Pane.Title, Is.EqualTo("MainForm.Designer.cs"));

    MoveOk(window, 64);
    Assert.Multiple(() => {
      Assert.That(designer.Editor.Text, Does.Contain("new Point(64, 12)"));
      Assert.That(designer.Pane.Title, Is.EqualTo("MainForm.Designer.cs *"));
      Assert.That(code.Pane.Title, Is.EqualTo("MainForm.cs"), "only the designer file changed");
      Assert.That(window.DocumentPane.Title, Does.EndWith(" *"));
    });

    window.Save();
    Assert.Multiple(() => {
      Assert.That(designer.Pane.Title, Is.EqualTo("MainForm.Designer.cs"));
      Assert.That(window.DocumentPane.Title, Does.Not.EndWith("*"));
    });
  }

  [Test]
  public void ShowCode_selects_a_file_range_given_in_the_files_own_line_breaks() {
    using var scratch = new ScratchFolder();
    var (window, _) = Open(scratch);
    var at = DesignerSamples.Code.IndexOf("InitializeComponent", StringComparison.Ordinal);
    var document = window.ShowCode(window.Session!.Paths.CodeFile, at, "InitializeComponent".Length)!;
    Assert.Multiple(() => {
      Assert.That(document.Editor.SelectedText, Is.EqualTo("InitializeComponent"));
      Assert.That(window.ShowCode(scratch.File("Other.cs"), 0), Is.Null);
    });
  }

  [Test]
  public void The_handler_offset_is_the_first_line_of_the_body_or_inside_empty_braces() {
    const string code = "class A\n{\n    void Full()\n    {\n        Go();\n    }\n\n    void Empty()\n    {\n    }\n}\n";
    Assert.Multiple(() => {
      Assert.That(code[DesignerWindow.HandlerBodyOffset(code, "Full")..], Does.StartWith("Go();"));
      var empty = DesignerWindow.HandlerBodyOffset(code, "Empty");
      Assert.That(code[..empty], Does.EndWith("void Empty()\n    {"));
      Assert.That(DesignerWindow.HandlerBodyOffset(code, "Missing"), Is.EqualTo(-1));
    });
  }

  [Test]
  public void The_Code_tab_has_the_view_commands_and_opening_a_document_raises_the_event() {
    using var scratch = new ScratchFolder();
    var (window, _) = Open(scratch);
    var groups = window.Ribbon.Tabs.Single(t => t.Text == "Code").Groups.Select(g => (g.Text, Items: g.Items.Cast<ToolStripItem>().Select(i => i.Text.Replace("&", "")).ToList())).ToList();
    Assert.That(groups.Single(g => g.Text == "View").Items, Is.EqualTo(new[] { "Code", "Design" }));
    Assert.That(groups.Single(g => g.Text == "Files").Items, Is.EqualTo(new[] { "Designer file", "Reopen closed" }));

    var opened = new List<CodeDocument>();
    window.CodeDocumentOpened += (_, d) => opened.Add(d);
    var code = window.ViewCode();
    window.ViewCode();
    Assert.That(opened, Is.EqualTo(new[] { code }));
  }

  [Test]
  public void Opening_another_form_closes_the_code_documents_of_the_old_one() {
    using var scratch = new ScratchFolder();
    using var other = new ScratchFolder();
    var (window, _) = Open(scratch);
    var code = window.ViewCode()!;

    Assert.That(window.Open(other.MainForm()), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.CodeDocuments, Is.Empty);
      Assert.That(window.Panes.Contents, Has.No.Member(code.Pane));
      Assert.That(window.Commands["file.reopenClosed"].Enabled, Is.False);
    });
  }

  [Test]
  public void Undo_first_drops_a_designer_edit_that_does_not_parse_and_closing_asks_before_losing_it() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = Open(scratch);
    MoveOk(window, 40);
    var designer = window.ViewDesignerFile()!;
    designer.AllowEditing();
    Type(designer.Editor, "this.okButton.Text = \"OK\";", "this.okButton.Text = \"OK\"");
    Assert.That(designer.Error, Is.Not.Null);
    window.Session!.Save();
    Assert.That(window.Session.IsDirty, Is.False);
    Assert.That(window.ConfirmDiscard(), Is.True, "the prompts discard");
    Assert.That(prompts.SaveQuestions, Is.EqualTo(1), "the unparsed edit is asked about");

    window.OnCodeKeyDown(new KeyEventArgs(Keys.Z, KeyModifiers.Control));
    Assert.Multiple(() => {
      Assert.That(designer.Error, Is.Null);
      Assert.That(designer.Editor.Text, Does.Contain("this.okButton.Text = \"OK\";"), "the editor is back on the history's text");
      Assert.That(LocationOf(window, "okButton").X, Is.EqualTo(40), "the move is still there");
    });

    window.OnCodeKeyDown(new KeyEventArgs(Keys.Z, KeyModifiers.Control));
    Assert.That(LocationOf(window, "okButton").X, Is.EqualTo(12));
  }
}
