using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#114: opening, the dirty flag, saving only what changed, and edits made by other programs.</summary>
[TestFixture]
internal sealed class DesignerSessionTests {
  private static void Rename(DesignerSession session, string text)
    => session.History.Execute("Text", d => d.SetProperty("okButton", "Text", DesignValue.String(text)));

  [Test]
  public void Given_AForm_When_Opened_Then_ItIsCleanAndReadsTheFileAsItIs() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    Assert.Multiple(() => {
      Assert.That(session.IsDirty, Is.False);
      Assert.That(session.History.Text, Is.EqualTo(DesignerSamples.Designer));
      Assert.That(session.History.CodeBehind, Is.EqualTo(DesignerSamples.Code));
      Assert.That(session.DisplayName, Is.EqualTo("MainForm.Designer.cs"));
    });
  }

  [Test]
  public void Given_TheCodeHalf_When_Opened_Then_TheSameFormOpens() {
    using var scratch = new ScratchFolder();
    scratch.MainForm();
    Assert.That(DesignerSession.Open(scratch.File("MainForm.cs")).History.Text, Is.EqualTo(DesignerSamples.Designer));
  }

  [Test]
  public void Given_AnEdit_When_Made_Then_TheSessionIsDirtyAndSaysSo() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    var changes = 0;
    session.StateChanged += (_, _) => ++changes;
    Rename(session, "Save");
    Assert.Multiple(() => {
      Assert.That(session.IsDirty, Is.True);
      Assert.That(changes, Is.EqualTo(1));
    });
  }

  [Test]
  public void Given_AnEdit_When_Undone_Then_TheSessionIsCleanAgain() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    Rename(session, "Save");
    session.History.Undo();
    Assert.That(session.IsDirty, Is.False);
  }

  [Test]
  public void Given_AnEdit_When_Saved_Then_OnlyTheChangedValueDiffersAndTheBomAndCrlfStay() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var codeBefore = File.ReadAllBytes(scratch.File("MainForm.cs"));
    var codeTime = File.GetLastWriteTimeUtc(scratch.File("MainForm.cs"));
    var session = DesignerSession.Open(designer);

    Rename(session, "Save");
    session.Save();

    var expected = DesignerSamples.Designer.Replace("this.okButton.Text = \"OK\";", "this.okButton.Text = \"Save\";");
    Assert.Multiple(() => {
      Assert.That(File.ReadAllBytes(designer), Is.EqualTo(DesignerSamples.Utf8Bom.GetPreamble().Concat(DesignerSamples.Utf8Bom.GetBytes(expected)).ToArray()));
      Assert.That(File.ReadAllBytes(scratch.File("MainForm.cs")), Is.EqualTo(codeBefore), "the code-behind did not change");
      Assert.That(File.GetLastWriteTimeUtc(scratch.File("MainForm.cs")), Is.EqualTo(codeTime), "so it is not written");
      Assert.That(session.IsDirty, Is.False);
    });
  }

  [Test]
  public void Given_NoEdit_When_Saved_Then_NothingIsWritten() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var time = File.GetLastWriteTimeUtc(designer);
    DesignerSession.Open(designer).Save();
    Assert.That(File.GetLastWriteTimeUtc(designer), Is.EqualTo(time));
  }

  [Test]
  public void Given_AHandlerStubAndNoCodeHalf_When_Saved_Then_TheCodeHalfIsCreatedInTheDesignersEncoding() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm(withCode: false));
    var inspector = new DesignInspector(new DesignSurface(session.History, ToolkitCatalog.Catalog));
    inspector.Surface.Selection.Set("okButton");

    Assert.That(inspector.CreateDefaultHandler(), Is.EqualTo("okButton_Click"));
    Assert.That(session.IsDirty, Is.True);
    session.Save();

    var bytes = File.ReadAllBytes(scratch.File("MainForm.cs"));
    var text = File.ReadAllText(scratch.File("MainForm.cs"));
    Assert.Multiple(() => {
      Assert.That(bytes.Take(3), Is.EqualTo(DesignerSamples.Utf8Bom.GetPreamble()));
      Assert.That(text, Does.Contain("private void okButton_Click(object? sender, EventArgs e)"));
      Assert.That(text, Does.Contain("\r\n"));
      Assert.That(File.ReadAllText(scratch.File("MainForm.Designer.cs")), Does.Contain("this.okButton.Click += this.okButton_Click;"));
      Assert.That(session.IsDirty, Is.False);
    });
  }

  [Test]
  public void Given_AHandlerStubInAnExistingCodeHalf_When_Saved_Then_ItKeepsItsOwnEncoding() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    var inspector = new DesignInspector(new DesignSurface(session.History, ToolkitCatalog.Catalog));
    inspector.Surface.Selection.Set("okButton");
    inspector.CreateDefaultHandler();
    session.Save();

    var bytes = File.ReadAllBytes(scratch.File("MainForm.cs"));
    Assert.Multiple(() => {
      Assert.That(bytes[0], Is.EqualTo((byte)'n'), "no BOM was added");
      Assert.That(File.ReadAllText(scratch.File("MainForm.cs")), Does.StartWith(DesignerSamples.Code[..^3]));
    });
  }

  [Test]
  public void Given_AGenericFormWithOnlyAPrivateConstructor_When_OpenedEditedAndSaved_Then_ItWorksWithoutInstantiatingIt() {
    using var scratch = new ScratchFolder();
    DesignerSamples.Write(scratch.File("Picker.Designer.cs"), DesignerSamples.GenericDesigner, DesignerSamples.Utf8);
    DesignerSamples.Write(scratch.File("Picker.cs"), DesignerSamples.GenericCode, DesignerSamples.Utf8);

    var session = DesignerSession.Open(scratch.File("Picker.cs"));
    var surface = new DesignSurface(session.History, ToolkitCatalog.Catalog);
    Assert.That(surface.Drop("Button", new(100, 100)), Is.EqualTo("button1"));
    session.Save();

    var saved = File.ReadAllText(scratch.File("Picker.Designer.cs"));
    Assert.Multiple(() => {
      Assert.That(saved, Does.StartWith("namespace Sample;\n\npartial class Picker<T>\n"));
      Assert.That(saved, Does.Contain("this.button1 = new Button();"));
      Assert.That(saved, Does.Contain("this.Controls.Add(this.button1);"));
      Assert.That(DesignDocument.Parse(saved).HasErrors, Is.False);
    });
  }

  [Test]
  public void Given_AUserControlWhoseBaseIsInTheCodeHalf_When_Opened_Then_ItIsAUserControlAlsoAfterUndo() {
    using var scratch = new ScratchFolder();
    DesignerSamples.Write(scratch.File("Pane.Designer.cs"), DesignerSamples.PaneDesigner, DesignerSamples.Utf8);
    DesignerSamples.Write(scratch.File("Pane.cs"), DesignerSamples.PaneCode, DesignerSamples.Utf8);
    var session = DesignerSession.Open(scratch.File("Pane.cs"));
    Assert.That(session.History.Document.RootType, Is.EqualTo("UserControl"));

    session.History.Execute("Add", d => d.AddComponent("button1", "Button", DesignDocument.RootName));
    session.History.Undo();
    Assert.That(session.History.Document.RootType, Is.EqualTo("UserControl"));
  }

  [Test]
  public void Given_ADesignerFileWithErrors_When_Opened_Then_ItIsRefusedWithTheErrors() {
    using var scratch = new ScratchFolder();
    DesignerSamples.Write(scratch.File("Bad.Designer.cs"), "partial class Bad { private void InitializeComponent() { this.x = ; } }", DesignerSamples.Utf8);
    Assert.That(() => DesignerSession.Open(scratch.File("Bad.Designer.cs")),
      Throws.TypeOf<DesignerException>().With.Message.Contains("cannot be designed").And.Message.Contains("error"));
  }

  [Test]
  public void Given_AFreshSession_When_Checked_Then_ThereAreNoExternalChanges() {
    using var scratch = new ScratchFolder();
    Assert.That(DesignerSession.Open(scratch.MainForm()).HasExternalChanges(), Is.False);
  }

  [Test]
  public void Given_AnotherProgramRewritesTheSameText_When_Checked_Then_ItIsNoChange() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var session = DesignerSession.Open(designer);
    File.WriteAllBytes(designer, File.ReadAllBytes(designer));
    Assert.That(session.HasExternalChanges(), Is.False);
  }

  [TestCase("MainForm.Designer.cs")]
  [TestCase("MainForm.cs")]
  public void Given_AnotherProgramChangesAFile_When_Checked_Then_ItIsAChangeUntilAcknowledged(string file) {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    File.AppendAllText(scratch.File(file), "// changed elsewhere\r\n");

    Assert.That(session.HasExternalChanges(), Is.True);
    Assert.That(session.HasExternalChanges(), Is.True, "still, until acknowledged");
    session.AcknowledgeExternalChanges();
    Assert.That(session.HasExternalChanges(), Is.False);
  }

  [Test]
  public void Given_ACodeHalfCreatedByAnotherProgram_When_Checked_Then_ItIsAChange() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm(withCode: false));
    File.WriteAllText(scratch.File("MainForm.cs"), DesignerSamples.Code);
    Assert.That(session.HasExternalChanges(), Is.True);
  }

  [Test]
  public void Given_ADeletedFile_When_Checked_Then_ItIsNoChangeAndTheNextSaveWritesItAgain() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var session = DesignerSession.Open(designer);
    File.Delete(designer);
    Assert.That(session.HasExternalChanges(), Is.False);

    Rename(session, "Save");
    session.Save();
    Assert.That(File.ReadAllText(designer), Does.Contain("\"Save\""));
  }

  [Test]
  public void Given_OwnSave_When_Checked_Then_ItIsNoExternalChange() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    Rename(session, "Save");
    session.Save();
    Assert.That(session.HasExternalChanges(), Is.False);
  }

  [Test]
  public void Given_AnExternalChange_When_Reloaded_Then_TheNewSessionHasTheNewTextAndIsClean() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var session = DesignerSession.Open(designer);
    var changed = DesignerSamples.Designer.Replace("\"OK\"", "\"Go\"");
    DesignerSamples.Write(designer, changed, DesignerSamples.Utf8Bom);

    var reloaded = session.Reload();
    Assert.Multiple(() => {
      Assert.That(reloaded.History.Text, Is.EqualTo(changed));
      Assert.That(reloaded.IsDirty, Is.False);
      Assert.That(reloaded.HasExternalChanges(), Is.False);
      Assert.That(session.History.Text, Is.EqualTo(DesignerSamples.Designer), "the old session is left alone");
    });
  }

  /// <summary><see cref="DesignerSamples.Designer"/> with a helper method and a foreign statement left in it.</summary>
  private static readonly string _Legacy = DesignerSamples.Designer
    .Replace("        this.ResumeLayout(false);\r\n", "        LoadSettings();\r\n        this.ResumeLayout(false);\r\n")
    .Replace("    private Panel panel1;\r\n", "    private Panel panel1;\r\n\r\n    private void LoadSettings() { }\r\n");

  [Test]
  public void Given_ForeignCodeInTheDesignerFile_When_Saved_Then_ItMovesToTheCodeBehindAndTheEncodingsStay() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    DesignerSamples.Write(designer, _Legacy, DesignerSamples.Utf8Bom);
    var session = DesignerSession.Open(designer);

    var report = session.Save();

    var designerBytes = File.ReadAllBytes(designer);
    var code = File.ReadAllText(scratch.File("MainForm.cs"));
    Assert.Multiple(() => {
      Assert.That(report.Summary("MainForm.cs"), Is.EqualTo("Moved to MainForm.cs: method LoadSettings(), 1 statement into OnComponentsInitialized()."));
      Assert.That(designerBytes.Take(3), Is.EqualTo(DesignerSamples.Utf8Bom.GetPreamble()), "the BOM stays");
      Assert.That(File.ReadAllText(designer), Does.Not.Contain("LoadSettings").And.Contain("this.OnComponentsInitialized();\r\n"));
      Assert.That(File.ReadAllBytes(scratch.File("MainForm.cs")).Take(3), Is.Not.EqualTo(DesignerSamples.Utf8Bom.GetPreamble()), "the code-behind stays without a BOM");
      Assert.That(code, Does.Contain("    private void LoadSettings() { }\r\n").And.Contain("        LoadSettings();\r\n"));
      Assert.That(code.Replace("\r\n", ""), Does.Not.Contain('\n'));
      Assert.That(session.IsDirty, Is.False);
      Assert.That(session.History.UndoDescription, Is.EqualTo("Move code to the code-behind"));
    });

    var second = session.Save();
    Assert.That(second.HasMoves, Is.False, "a second save moves nothing");
  }

  [Test]
  public void Given_ForeignCodeAndNoCodeBehind_When_Saved_Then_TheCodeBehindIsCreatedWithThePart() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm(withCode: false);
    DesignerSamples.Write(designer, _Legacy, DesignerSamples.Utf8Bom);
    var session = DesignerSession.Open(designer);

    session.Save();

    var code = File.ReadAllText(scratch.File("MainForm.cs"));
    Assert.That(code, Does.Contain("namespace Sample;\r\n\r\npartial class MainForm : Form\r\n{\r\n"));
  }

  [Test]
  public void Given_ARelocatingSave_When_Undone_Then_BothFilesComeBackOnTheNextSave() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    DesignerSamples.Write(designer, _Legacy, DesignerSamples.Utf8Bom);
    var session = DesignerSession.Open(designer);
    session.Save();

    session.History.Undo();
    Assert.That(session.IsDirty, Is.True);
    session.History.Execute("Text", d => d.SetProperty("okButton", "Text", DesignValue.String("Go")));
    session.Save();

    // The save moves the code again; undo is never lost data.
    Assert.That(File.ReadAllText(scratch.File("MainForm.cs")), Does.Contain("LoadSettings();"));
  }

  // ---- three-way merge of an external change -----------------------------------------------------------

  [Test]
  public void Given_ADirtySessionAndAnExternalEditElsewhere_When_Merged_Then_BothAreInOneUndoStepAndOnlyOursIsUnsaved() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var session = DesignerSession.Open(designer);
    Rename(session, "Save");
    var external = DesignerSamples.Designer.Replace("new Size(400, 300)", "new Size(640, 480)");
    DesignerSamples.Write(designer, external, DesignerSamples.Utf8Bom);

    Assert.That(session.HasExternalChanges(), Is.True);
    var conflicts = session.MergeExternalChanges();

    Assert.Multiple(() => {
      Assert.That(conflicts, Is.Empty);
      Assert.That(session.History.Text, Is.EqualTo(external.Replace("this.okButton.Text = \"OK\";", "this.okButton.Text = \"Save\";")));
      Assert.That(session.History.UndoDescription, Is.EqualTo("Merge external changes"));
      Assert.That(session.IsDirty, Is.True, "our own edit is still unsaved");
      Assert.That(session.HasExternalChanges(), Is.False);
    });

    session.History.Undo();
    Assert.That(session.History.Text, Does.Contain("\"Save\"").And.Contain("400, 300"), "one undo takes the merge back");
    session.History.Redo();
    session.Save();
    Assert.That(File.ReadAllText(designer), Does.Contain("\"Save\"").And.Contain("640, 480"));
  }

  [Test]
  public void Given_ADirtySessionAndAnExternalEditOfTheCodeBehind_When_Merged_Then_TheCodeBehindHasBoth() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var session = DesignerSession.Open(designer);
    session.History.Execute("Stub", (_, code) => code!.Replace("    }\r\n}", "    }\r\n\r\n    private void A() { }\r\n}"));
    DesignerSamples.Write(scratch.File("MainForm.cs"), "// header\r\n" + DesignerSamples.Code, DesignerSamples.Utf8);

    Assert.That(session.MergeExternalChanges(), Is.Empty);
    Assert.That(session.History.CodeBehind, Does.StartWith("// header\r\n").And.Contain("private void A() { }"));
  }

  [Test]
  public void Given_ADirtySessionAndAConflictingExternalEdit_When_Merged_Then_NothingChangesAndTheConflictIsReported() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var session = DesignerSession.Open(designer);
    Rename(session, "Save");
    var before = session.History.Text;
    DesignerSamples.Write(designer, DesignerSamples.Designer.Replace("\"OK\"", "\"Go\""), DesignerSamples.Utf8Bom);

    var conflicts = session.MergeExternalChanges();

    Assert.Multiple(() => {
      Assert.That(conflicts.Select(c => c.File), Is.EqualTo(new[] { "MainForm.Designer.cs" }));
      Assert.That(conflicts[0].Conflict.Describe(), Is.EqualTo("line 13 here, line 13 on disk"));
      Assert.That(session.History.Text, Is.SameAs(before));
      Assert.That(session.History.UndoDescription, Is.EqualTo("Text"));
    });
  }

  [Test]
  public void Given_AMergeThatBreaksTheDesignerFile_When_Merged_Then_ItIsRefused() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var session = DesignerSession.Open(designer);
    Rename(session, "Save");
    DesignerSamples.Write(designer, DesignerSamples.Designer.Replace("    private Panel panel1;", "    private Panel panel1"), DesignerSamples.Utf8Bom);

    var conflicts = session.MergeExternalChanges();

    Assert.Multiple(() => {
      Assert.That(conflicts, Has.Count.EqualTo(1));
      Assert.That(session.History.Text, Does.Contain("private Panel panel1;"));
    });
  }

  // ---- Save As --------------------------------------------------------------------------------------------

  [Test]
  public void Given_AnOpenForm_When_SavedAs_Then_BothHalvesAreWrittenUnderTheNewNameWithTheTypeRenamed() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    var oldDesigner = File.ReadAllBytes(designer);
    var session = DesignerSession.Open(designer);
    Rename(session, "Save");

    var saved = session.SaveAs(scratch.File("OtherForm.cs"));

    var newDesigner = File.ReadAllText(scratch.File("OtherForm.Designer.cs"));
    var newCode = File.ReadAllText(scratch.File("OtherForm.cs"));
    Assert.Multiple(() => {
      Assert.That(saved.Paths.DesignerFile, Is.EqualTo(scratch.File("OtherForm.Designer.cs")));
      Assert.That(saved.IsDirty, Is.False);
      Assert.That(saved.History.Document.Header.Name, Is.EqualTo("OtherForm"));
      Assert.That(newDesigner, Does.Contain("partial class OtherForm\r\n").And.Contain("\"Save\"").And.Not.Contain("MainForm"));
      Assert.That(newCode, Does.Contain("public partial class OtherForm : Form").And.Contain("public OtherForm()").And.Not.Contain("MainForm"));
      Assert.That(File.ReadAllBytes(scratch.File("OtherForm.Designer.cs")).Take(3), Is.EqualTo(DesignerSamples.Utf8Bom.GetPreamble()), "the encoding stays");
      Assert.That(File.ReadAllBytes(designer), Is.EqualTo(oldDesigner), "the old files stay as they were");
    });
  }

  [Test]
  public void Given_TheSameName_When_SavedAs_Then_ItIsAPlainSave() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    Rename(session, "Save");

    Assert.That(session.SaveAs(scratch.File("MainForm.Designer.cs")), Is.SameAs(session));
    Assert.That(session.IsDirty, Is.False);
  }

  [TestCase("Existing.cs", "already exists")]
  [TestCase("class.cs", "not a valid type name")]
  [TestCase("1st.cs", "not a valid type name")]
  public void Given_ABadTarget_When_SavedAs_Then_ItIsRefused(string target, string reason) {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    File.WriteAllText(scratch.File("Existing.Designer.cs"), "");

    var e = Assert.Throws<DesignerException>(() => session.SaveAs(scratch.File(target)));
    Assert.That(e!.Message, Does.Contain(reason));
  }

  [Test]
  public void Given_AGenericFormWithAFactory_When_SavedAs_Then_TheNewFilesCompile() {
    using var scratch = new ScratchFolder();
    DesignerSamples.Write(scratch.File("Picker.Designer.cs"), DesignerSamples.GenericDesigner, DesignerSamples.Utf8);
    var code = DesignerSamples.GenericCode.Replace("    private Picker(T seed)", "    public static Picker<T> Create(T seed) => new Picker<T>(seed);\n\n    public string Kind => nameof(Picker<T>);\n\n    private Picker(T seed)");
    DesignerSamples.Write(scratch.File("Picker.cs"), code, DesignerSamples.Utf8);
    File.WriteAllText(scratch.File("Usings.cs"), "global using Hawkynt.NativeForms;\nglobal using System.Drawing;\n");
    var session = DesignerSession.Open(scratch.File("Picker.cs"));

    session.SaveAs(scratch.File("Chooser.Designer.cs"));

    File.Delete(scratch.File("Picker.cs"));
    File.Delete(scratch.File("Picker.Designer.cs"));
    var renamed = File.ReadAllText(scratch.File("Chooser.cs"));
    Assert.That(renamed, Does.Not.Contain("Picker").And.Contain("public static Chooser<T> Create(T seed) => new Chooser<T>(seed);").And.Contain("nameof(Chooser<T>)"));
    FormTemplateTests.AssertCompiles(scratch.Path);
  }

  [Test]
  public void Given_ASave_When_CodeMoves_Then_ItRunsThroughTheCodeRelocateCommand() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    List<string> executed = [];
    session.Commands.Executed += (_, e) => executed.Add(e.Command.Name);
    session.Save();
    Assert.Multiple(() => {
      Assert.That(executed, Is.EqualTo(new[] { "code.relocate" }));
      Assert.That(session.Commands.DesignerFileName, Is.EqualTo("MainForm.Designer.cs"));
      Assert.That(session.Commands.CodeFileName, Is.EqualTo("MainForm.cs"));
    });
  }

  [Test]
  public void Given_ALocalizableForm_When_Saved_Then_TheResxFollowsTheCode_AndDeletedComponentsLoseTheirRows() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    session.History.Execute("Localizable", d => d.SetAppliesCultureResources(true));
    var german = ResxDocument.CreateEmpty();
    german.Set(ResxEntry.String("okButton.Text", "Speichern"));
    german.Set(ResxEntry.String("gone.Text", "Weg"));
    german.Save(scratch.File("MainForm.de.resx"));

    session.Save();
    var neutral = ResxDocument.Load(scratch.File("MainForm.resx"));
    var saved = ResxDocument.Load(scratch.File("MainForm.de.resx"));
    session.History.Undo();
    session.Save();

    Assert.Multiple(() => {
      Assert.That(neutral.FindMetadata("$this.Localizable")!.Value, Is.EqualTo("True"));
      Assert.That(saved.Entries.Select(e => e.Name), Is.EqualTo(new[] { "okButton.Text" }));
      Assert.That(ResxDocument.Load(scratch.File("MainForm.resx")).FindMetadata("$this.Localizable")!.Value, Is.EqualTo("False"), "undone, then saved");
    });
  }

  [Test]
  public void Given_AFormThatIsNotLocalizable_When_Saved_Then_NoResxIsCreated() {
    using var scratch = new ScratchFolder();
    var session = DesignerSession.Open(scratch.MainForm());
    Rename(session, "Save");

    session.Save();

    Assert.That(File.Exists(scratch.File("MainForm.resx")), Is.False);
  }

  [Test]
  public void Given_AValueFromAConstantOfTheProject_Then_TheWindowShowsItFollowsItAndSavesItsName() {
    using var scratch = new ScratchFolder();
    var designer = scratch.MainForm();
    File.WriteAllText(designer, File.ReadAllText(designer).Replace("this.okButton.Text = \"OK\";", "this.okButton.Text = Words.Ok;"));
    var words = scratch.File("Words.cs");
    File.WriteAllText(words, "static class Words { internal const string Ok = \"Accept\"; }");
    var window = new DesignerWindow(new DesignerWindowTests.ScriptedPrompts(), ToolkitCatalog.Catalog);
    Assert.That(window.Open(designer), Is.True);
    Assert.That(window.Surface!.Scene.Find("okButton")!.Text, Is.EqualTo("Accept"));

    File.WriteAllText(words, "static class Words { internal const string Ok = \"Take it\"; }");
    Assert.That(window.CheckUserControlChanges(), Is.True);
    Assert.That((window.Surface.Scene.Find("okButton")!.Text, window.Session!.IsDirty), Is.EqualTo(("Take it", false)));

    window.Session.History.Execute("Enabled", static d => d.SetProperty("okButton", "Enabled", DesignValue.Bool(false)));
    window.Session.Save();
    Assert.That(File.ReadAllText(designer), Does.Contain("this.okButton.Text = Words.Ok;").And.Contain("this.okButton.Enabled = false;"));
  }
}
