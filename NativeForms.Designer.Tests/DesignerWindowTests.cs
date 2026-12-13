using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#114: the window wires the parts, shows the dirty flag and asks before it loses changes.</summary>
[TestFixture]
internal sealed class DesignerWindowTests {
  internal sealed class ScriptedPrompts : IDesignerPrompts {
    public SaveChoice SaveAnswer { get; set; } = SaveChoice.Cancel;
    public bool ReloadAnswer { get; set; }
    public string? OpenAnswer { get; set; }
    public int SaveQuestions { get; private set; }
    public int ReloadQuestions { get; private set; }
    public List<string> Errors { get; } = [];

    public SaveChoice AskSaveChanges(string documentName) {
      ++this.SaveQuestions;
      return this.SaveAnswer;
    }

    public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) {
      ++this.ReloadQuestions;
      this.Conflicts = conflicts;
      return this.ReloadAnswer;
    }

    public string? AskOpenFile() => this.OpenAnswer;

    public NewFormRequest? NewFormAnswer { get; set; }
    public (string Folder, string Namespace)? NewFormQuestion { get; private set; }
    public string? SaveAsAnswer { get; set; }
    public IReadOnlyList<string> Conflicts { get; private set; } = [];

    public NewFormRequest? AskNewForm(string folder, string namespaceName) {
      this.NewFormQuestion = (folder, namespaceName);
      return this.NewFormAnswer;
    }

    public string? AskSaveAsFile(string current) => this.SaveAsAnswer;

    public void ShowError(string message) => this.Errors.Add(message);
  }

  private static (DesignerWindow Window, ScriptedPrompts Prompts) NewWindow() {
    var prompts = new ScriptedPrompts();
    return (new DesignerWindow(prompts, ToolkitCatalog.Catalog, loadProjectCatalogs: false), prompts);
  }

  private static void Edit(DesignerWindow window)
    => window.Surface!.History.Execute("Text", d => d.SetProperty("okButton", "Text", DesignValue.String("Save")));

  [Test]
  public void Given_ANewWindow_When_Shown_Then_ItHasAToolboxAndNoDocument() {
    var (window, _) = NewWindow();
    Assert.Multiple(() => {
      Assert.That(window.Text, Is.EqualTo(DesignerWindow.AppName));
      Assert.That(window.Session, Is.Null);
      Assert.That(window.SurfaceView, Is.Null);
      Assert.That(window.Toolbox.Nodes.Count, Is.GreaterThan(0));
      Assert.That(window.ConfirmDiscard(), Is.True);
      Assert.That(window.Save(), Is.True);
      Assert.That(window.CheckExternalChanges(), Is.False);
      Assert.That(window.AddFromToolbox("Button"), Is.Null);
    });
  }

  [Test]
  public void Given_AForm_When_Opened_Then_TheSurfaceInspectorAndOutlineShowIt() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    Assert.That(window.Open(scratch.MainForm()), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Text, Is.EqualTo("MainForm.Designer.cs - NativeForms Designer"));
      Assert.That(window.SurfaceView!.Surface, Is.SameAs(window.Surface));
      Assert.That(window.InspectorView!.Inspector.Surface, Is.SameAs(window.Surface));
      Assert.That(window.OutlineView!.Outline.Surface, Is.SameAs(window.Surface));
      Assert.That(window.OutlineView.FindNode("okButton"), Is.Not.Null);
      Assert.That(window.Surface!.Scene.Contains("panel1"), Is.True);
      Assert.That(prompts.Errors, Is.Empty);
    });
  }

  [Test]
  public void Given_AnEdit_When_Made_Then_TheTitleShowsAStarUntilSaved() {
    using var scratch = new ScratchFolder();
    var (window, _) = NewWindow();
    window.Open(scratch.MainForm());

    Edit(window);
    Assert.That(window.Text, Is.EqualTo("MainForm.Designer.cs* - NativeForms Designer"));
    Assert.That(window.Save(), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Text, Is.EqualTo("MainForm.Designer.cs - NativeForms Designer"));
      Assert.That(File.ReadAllText(scratch.File("MainForm.Designer.cs")), Does.Contain("\"Save\""));
      Assert.That(window.StatusText, Does.Contain("Saved"));
    });
  }

  [Test]
  public void Given_AnEdit_When_UndoneFromTheSurface_Then_TheStarGoes() {
    using var scratch = new ScratchFolder();
    var (window, _) = NewWindow();
    window.Open(scratch.MainForm());
    Edit(window);
    window.Surface!.Undo();
    Assert.That(window.Text, Does.Not.Contain("*"));
  }

  [Test]
  public void Given_NoChanges_When_Closing_Then_NothingIsAsked() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    window.Open(scratch.MainForm());
    Assert.Multiple(() => {
      Assert.That(window.ConfirmDiscard(), Is.True);
      Assert.That(prompts.SaveQuestions, Is.Zero);
    });
  }

  [TestCase(SaveChoice.Save, true, "\"Save\"")]
  [TestCase(SaveChoice.Discard, true, "\"OK\"")]
  [TestCase(SaveChoice.Cancel, false, "\"OK\"")]
  public void Given_UnsavedChanges_When_Closing_Then_TheAnswerDecides(SaveChoice answer, bool closes, string onDisk) {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    window.Open(scratch.MainForm());
    Edit(window);
    prompts.SaveAnswer = answer;

    Assert.That(window.ConfirmDiscard(), Is.EqualTo(closes));
    Assert.Multiple(() => {
      Assert.That(prompts.SaveQuestions, Is.EqualTo(1));
      Assert.That(File.ReadAllText(scratch.File("MainForm.Designer.cs")), Does.Contain("this.okButton.Text = " + onDisk));
    });
  }

  [Test]
  public void Given_UnsavedChangesAndASaveThatFails_When_Closing_Then_TheWindowStaysAndSaysWhy() {
    var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    window.Open(scratch.MainForm());
    Edit(window);
    scratch.Dispose();
    prompts.SaveAnswer = SaveChoice.Save;

    Assert.Multiple(() => {
      Assert.That(window.ConfirmDiscard(), Is.False);
      Assert.That(prompts.Errors, Has.Count.EqualTo(1).And.Some.Contains("cannot be written"));
      Assert.That(window.Session!.IsDirty, Is.True);
    });
  }

  [Test]
  public void Given_UnsavedChanges_When_AnotherFormIsOpenedAndCancelled_Then_TheFirstStays() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    window.Open(scratch.MainForm());
    var session = window.Session;
    Edit(window);
    prompts.SaveAnswer = SaveChoice.Cancel;

    Assert.That(window.Open(scratch.File("MainForm.cs")), Is.False);
    Assert.That(window.Session, Is.SameAs(session));
  }

  [Test]
  public void Given_AFileThatCannotBeOpened_When_Opened_Then_TheErrorIsShownAndTheOpenFormStays() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    window.Open(scratch.MainForm());
    var session = window.Session;

    Assert.That(window.Open(scratch.File("Missing.cs")), Is.False);
    Assert.Multiple(() => {
      Assert.That(prompts.Errors.Single(), Does.Contain("Missing.Designer.cs"));
      Assert.That(window.Session, Is.SameAs(session));
    });
  }

  [Test]
  public void Given_TheOpenPrompt_When_Cancelled_Then_NothingOpens() {
    var (window, prompts) = NewWindow();
    prompts.OpenAnswer = null;
    Assert.That(window.OpenWithPrompt(), Is.False);
  }

  [Test]
  public void Given_TheOpenPrompt_When_AFileIsChosen_Then_ItOpens() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    prompts.OpenAnswer = scratch.MainForm();
    Assert.That(window.OpenWithPrompt(), Is.True);
    Assert.That(window.Session, Is.Not.Null);
  }

  [Test]
  public void Given_ACleanDocument_When_AnotherProgramChangesIt_Then_ItReloadsWithoutAsking() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    var designer = scratch.MainForm();
    window.Open(designer);
    var before = window.Session;
    DesignerSamples.Write(designer, DesignerSamples.Designer.Replace("\"OK\"", "\"Go\""), DesignerSamples.Utf8Bom);

    Assert.That(window.CheckExternalChanges(), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Session, Is.Not.SameAs(before));
      Assert.That(window.Session!.History.Text, Does.Contain("\"Go\""));
      Assert.That(prompts.ReloadQuestions, Is.Zero);
      Assert.That(window.StatusText, Does.Contain("Reloaded"));
      Assert.That(window.CheckExternalChanges(), Is.False, "once");
    });
  }

  [Test]
  public void Given_ADirtyDocument_When_AnotherProgramChangesItAndTheUserKeepsTheirs_Then_ItIsAskedOnceAndKept() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    var designer = scratch.MainForm();
    window.Open(designer);
    Edit(window);
    var session = window.Session;
    DesignerSamples.Write(designer, DesignerSamples.Designer.Replace("\"OK\"", "\"Go\""), DesignerSamples.Utf8Bom);
    prompts.ReloadAnswer = false;

    Assert.That(window.CheckExternalChanges(), Is.False);
    Assert.That(window.CheckExternalChanges(), Is.False);
    Assert.Multiple(() => {
      Assert.That(prompts.ReloadQuestions, Is.EqualTo(1));
      Assert.That(window.Session, Is.SameAs(session));
      Assert.That(window.Session!.IsDirty, Is.True);
    });

    window.Save();
    Assert.That(File.ReadAllText(designer), Does.Contain("\"Save\"").And.Not.Contain("\"Go\""), "the next save writes the designer's version");
  }

  [Test]
  public void Given_ADirtyDocument_When_AnotherProgramChangesItAndTheUserReloads_Then_TheirEditsAreDropped() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    var designer = scratch.MainForm();
    window.Open(designer);
    Edit(window);
    DesignerSamples.Write(designer, DesignerSamples.Designer.Replace("\"OK\"", "\"Go\""), DesignerSamples.Utf8Bom);
    prompts.ReloadAnswer = true;

    Assert.That(window.CheckExternalChanges(), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Session!.IsDirty, Is.False);
      Assert.That(window.Session.History.Text, Does.Contain("\"Go\""));
    });
  }

  [Test]
  public void Given_AnExternalEditThatBreaksTheFile_When_Checked_Then_TheErrorIsShownOnceAndTheDocumentStays() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    var designer = scratch.MainForm();
    window.Open(designer);
    var session = window.Session;
    File.WriteAllText(designer, "partial class MainForm { private void InitializeComponent() { this.x = ; } }");

    Assert.That(window.CheckExternalChanges(), Is.False);
    Assert.That(window.CheckExternalChanges(), Is.False);
    Assert.Multiple(() => {
      Assert.That(prompts.Errors, Has.Count.EqualTo(1));
      Assert.That(window.Session, Is.SameAs(session));
    });
  }

  [Test]
  public void Given_TheFormSelected_When_AToolboxItemIsActivated_Then_ItIsAddedToTheForm() {
    using var scratch = new ScratchFolder();
    var (window, _) = NewWindow();
    window.Open(scratch.MainForm());

    Assert.That(window.AddFromToolbox("CheckBox"), Is.EqualTo("checkBox1"));
    Assert.Multiple(() => {
      Assert.That(window.Surface!.Scene.ParentOf("checkBox1"), Is.EqualTo(DesignDocument.RootName));
      Assert.That(window.Surface.Selection.Primary, Is.EqualTo("checkBox1"));
      Assert.That(window.Text, Does.Contain("*"));
    });
  }

  [Test]
  public void Given_AContainerSelected_When_AToolboxItemIsActivated_Then_ItGoesIntoTheContainer() {
    using var scratch = new ScratchFolder();
    var (window, _) = NewWindow();
    window.Open(scratch.MainForm());
    window.Surface!.Selection.Set("panel1");

    Assert.That(window.AddFromToolbox("Button"), Is.EqualTo("button1"));
    Assert.That(window.Surface.Scene.ParentOf("button1"), Is.EqualTo("panel1"));
  }

  [Test]
  public void Given_AControlThatIsNoContainerSelected_When_AToolboxItemIsActivated_Then_ItGoesIntoTheForm() {
    using var scratch = new ScratchFolder();
    var (window, _) = NewWindow();
    window.Open(scratch.MainForm());
    window.Surface!.Selection.Set("okButton");

    Assert.That(window.AddFromToolbox("Label"), Is.EqualTo("label1"));
    Assert.That(window.Surface.Scene.ParentOf("label1"), Is.EqualTo(DesignDocument.RootName));
  }

  [Test]
  public void Given_AnUnknownToolboxType_When_Activated_Then_NothingIsAdded() {
    using var scratch = new ScratchFolder();
    var (window, _) = NewWindow();
    window.Open(scratch.MainForm());
    Assert.That(window.AddFromToolbox("NoSuchControl"), Is.Null);
    Assert.That(window.Session!.IsDirty, Is.False);
  }

  [Test]
  public void Given_AComponentDoubleClicked_When_ItHasNoHandler_Then_TheStubIsCreatedAndAnnounced() {
    using var scratch = new ScratchFolder();
    var (window, _) = NewWindow();
    window.Open(scratch.MainForm());
    window.Surface!.Selection.Set("okButton");

    window.SurfaceView!.PerformComponentDoubleClick();
    Assert.Multiple(() => {
      Assert.That(window.Session!.History.CodeBehind, Does.Contain("okButton_Click"));
      Assert.That(window.StatusText, Does.Contain("okButton_Click").And.Contain("MainForm.cs"));
    });
  }

  [Test]
  public void Given_ForeignCodeInTheDesignerFile_When_Saved_Then_TheStatusLineReportsTheMove() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    DesignerSamples.Write(designer, DesignerSamples.Designer.Replace("        this.ResumeLayout(false);\r\n", "        Log();\r\n        this.ResumeLayout(false);\r\n"), DesignerSamples.Utf8Bom);
    var (window, _) = NewWindow();
    window.Open(designer);

    Assert.That(window.Save(), Is.True);
    Assert.That(window.StatusText, Is.EqualTo("Saved MainForm.Designer.cs. Moved to MainForm.cs: 1 statement into OnComponentsInitialized()."));
  }

  [Test]
  public void Given_ADirtyDocument_When_AnotherProgramChangesOtherLines_Then_TheChangesAreMergedWithoutAsking() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    var designer = scratch.MainForm();
    window.Open(designer);
    Edit(window);
    DesignerSamples.Write(designer, DesignerSamples.Designer.Replace("new Size(400, 300)", "new Size(640, 480)"), DesignerSamples.Utf8Bom);

    Assert.That(window.CheckExternalChanges(), Is.True);
    Assert.Multiple(() => {
      Assert.That(prompts.ReloadQuestions, Is.Zero);
      Assert.That(window.Session!.History.Text, Does.Contain("\"Save\"").And.Contain("640, 480"));
      Assert.That(window.Session.IsDirty, Is.True);
      Assert.That(window.Text, Does.EndWith("* - NativeForms Designer"));
      Assert.That(window.StatusText, Does.StartWith("Merged the changes"));
    });
  }

  [Test]
  public void Given_ADirtyDocument_When_AnotherProgramChangesTheSameLine_Then_TheQuestionNamesTheConflict() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    var designer = scratch.MainForm();
    window.Open(designer);
    Edit(window);
    DesignerSamples.Write(designer, DesignerSamples.Designer.Replace("\"OK\"", "\"Go\""), DesignerSamples.Utf8Bom);

    window.CheckExternalChanges();

    Assert.That(prompts.Conflicts, Is.EqualTo(new[] { "MainForm.Designer.cs: line 13 here, line 13 on disk" }));
  }

  [Test]
  public void Given_NewForm_When_Answered_Then_BothFilesAreCreatedAndOpened() {
    using var scratch = new ScratchFolder();
    File.WriteAllText(scratch.File("App.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><RootNamespace>Acme.App</RootNamespace></PropertyGroup></Project>");
    var (window, prompts) = NewWindow();
    window.Open(scratch.MainForm());
    prompts.NewFormAnswer = new(scratch.File("Forms"), "Settings", "Acme.App.Forms", "UserControl");

    Assert.That(window.NewForm(), Is.True);
    Assert.Multiple(() => {
      Assert.That(prompts.NewFormQuestion, Is.EqualTo((scratch.Path, "Acme.App")), "the folder of the open form and the project's namespace are offered");
      Assert.That(window.Session!.Paths.DesignerFile, Is.EqualTo(scratch.File("Forms/Settings.Designer.cs")));
      Assert.That(window.Session.History.Document.RootType, Is.EqualTo("UserControl"));
      Assert.That(File.ReadAllText(scratch.File("Forms/Settings.cs")), Does.Contain("namespace Acme.App.Forms;").And.Contain("public partial class Settings : UserControl"));
      Assert.That(window.StatusText, Is.EqualTo("Created Settings.Designer.cs and Settings.cs"));
    });
  }

  [Test]
  public void Given_NewForm_When_Cancelled_Then_NothingChanges() {
    var (window, prompts) = NewWindow();
    Assert.That(window.NewForm(), Is.False);
    Assert.That(window.Session, Is.Null);
  }

  [Test]
  public void Given_NewFormOverAnExistingOne_When_Answered_Then_ItIsRefused() {
    using var scratch = new ScratchFolder();
    scratch.MainForm();
    var (window, prompts) = NewWindow();
    prompts.NewFormAnswer = new(scratch.Path, "MainForm", "Sample", "Form");

    Assert.That(window.NewForm(), Is.False);
    Assert.That(prompts.Errors.Single(), Does.Contain("already exists"));
  }

  [Test]
  public void Given_SaveAs_When_Answered_Then_TheWindowEditsTheNewFiles() {
    using var scratch = new ScratchFolder();
    var (window, prompts) = NewWindow();
    window.Open(scratch.MainForm());
    prompts.SaveAsAnswer = scratch.File("Renamed.cs");

    Assert.That(window.SaveAs(), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Session!.DisplayName, Is.EqualTo("Renamed.Designer.cs"));
      Assert.That(window.Text, Is.EqualTo("Renamed.Designer.cs - NativeForms Designer"));
      Assert.That(window.StatusText, Is.EqualTo("Saved as Renamed.Designer.cs"));
      Assert.That(File.Exists(scratch.File("Renamed.cs")), Is.True);
    });
  }

  [Test]
  public void Given_AFormInAProjectWithItsOwnControl_When_Opened_Then_TheToolboxListsIt() {
    using var scratch = new ScratchFolder();
    File.WriteAllText(scratch.File("App.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");
    File.WriteAllText(scratch.File("Gauge.cs"), "namespace Acme;\n\npublic class Gauge : Hawkynt.NativeForms.Panel\n{\n    public int Value { get; set; }\n}\n");
    var prompts = new ScriptedPrompts();
    var window = new DesignerWindow(prompts, ToolkitCatalog.Catalog);

    window.Open(scratch.MainForm());

    var groups = ToolboxView.Groups(window.Catalog);
    Assert.Multiple(() => {
      Assert.That(groups.Single(g => g.Category == "App").Types.Select(t => t.FullName), Is.EqualTo(new[] { "Acme.Gauge" }));
      Assert.That(window.Toolbox.Nodes.Cast<TreeNode>().Select(n => n.Text), Does.Contain("App"));
      Assert.That(window.StatusText, Does.EndWith("; 1 control of the project in the toolbox"));
      Assert.That(window.AddFromToolbox("Acme.Gauge"), Is.EqualTo("gauge1"));
      Assert.That(window.Session!.History.Text, Does.Contain("this.gauge1 = new Acme.Gauge();"));
      Assert.That(window.Surface!.Scene.Find("gauge1"), Is.InstanceOf<Panel>());
    });
  }

  [Test]
  public void Given_AControlOutsideTheForm_Then_TheWindowShowsTheFindingAndItsFixIsOneMenuClick() {
    using var scratch = new ScratchFolder();
    var (window, _) = NewWindow();
    Assert.That(window.Open(scratch.MainForm()), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Rules!.Findings, Is.Empty);
      Assert.That(window.FindingsText, Is.Empty);
      Assert.That(window.RulesMenu.DropDownItems[0].Text, Is.EqualTo("No findings"));
    });

    window.Surface!.Commands.Execute("component.resize", """{ "changes": [ { "component": "okButton", "x": 390, "y": 12, "width": 75, "height": 23 } ] }""");
    var item = (ToolStripMenuItem)window.RulesMenu.DropDownItems[0];
    Assert.Multiple(() => {
      Assert.That(window.FindingsText, Is.EqualTo("1 warning"));
      Assert.That(item.Text, Does.StartWith("NFD2001 okButton: "));
      Assert.That(item.DropDownItems.Cast<ToolStripItem>().Select(i => i.Text), Is.EqualTo(new[] { "&Select okButton", "Move inside the form", "Shrink to fit the form" }));
      Assert.That(window.Surface.Badges.Keys, Is.EqualTo(new[] { "okButton" }));
    });

    item.DropDownItems[0].PerformClick();
    Assert.That(window.Surface.Selection.Primary, Is.EqualTo("okButton"));

    item.DropDownItems[1].PerformClick();
    Assert.Multiple(() => {
      Assert.That(window.Session!.History.Text, Does.Contain("this.okButton.Location = new Point(325, 12);"));
      Assert.That(window.Session.History.UndoDescription, Is.EqualTo("Move"));
      Assert.That(window.FindingsText, Is.Empty);
      Assert.That(window.Surface.Badges, Is.Empty);
    });
  }

  [Test]
  public void Given_AnEditorConfigNextToTheForm_Then_ItsSeveritiesApply() {
    using var scratch = new ScratchFolder();
    File.WriteAllText(scratch.File(".editorconfig"), "root = true\n\n[*.Designer.cs]\nnativeforms_designer.rule.NFD2001.severity = error\n");
    var (window, _) = NewWindow();
    Assert.That(window.Open(scratch.MainForm()), Is.True);
    window.Surface!.Commands.Execute("component.resize", """{ "changes": [ { "component": "okButton", "x": 390, "y": 12, "width": 75, "height": 23 } ] }""");

    Assert.Multiple(() => {
      Assert.That(window.Rules!.Settings.Severities["NFD2001"], Is.EqualTo(DesignRuleSeverity.Error));
      Assert.That(window.FindingsText, Is.EqualTo("1 error"));
    });
  }
}
