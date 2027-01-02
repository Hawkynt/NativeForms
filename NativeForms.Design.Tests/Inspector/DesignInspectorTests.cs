using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#113: the property grid and events tab over the selection; every edit is an undoable document command.</summary>
[TestFixture]
internal sealed class DesignInspectorTests {
  private static string Text(DesignInspector i) => i.Surface.History.Text;

  #region Property rows

  [Test]
  public void Given_OneButton_When_Inspected_Then_NameRowFirstAndCatalogPropertiesWithTheirValues() {
    var rows = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1").PropertyRows;
    Assert.Multiple(() => {
      Assert.That(rows[0].Name, Is.EqualTo(DesignInspector.NameRow));
      Assert.That(rows[0].Get(), Is.EqualTo("button1"));
      Assert.That(rows.Row("Text").Get(), Is.EqualTo("OK"));
      Assert.That(rows.Row("Location").Get(), Is.EqualTo("20, 20"));
      Assert.That(rows.Row("Enabled").Get(), Is.EqualTo("True"), "an unassigned property shows the catalog default");
      Assert.That(rows.Any(r => r.Name == "Name"), Is.False, "Name is edited as (Name)");
    });
  }

  [Test]
  public void Given_PropertyTypes_When_Inspected_Then_TheMatchingEditorsAreUsed() {
    var rows = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1").PropertyRows;
    Assert.Multiple(() => {
      Assert.That(rows.Row("Enabled").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(rows.Row("Dock").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(rows.Row("Dock").Choices, Does.Contain("Fill"));
      Assert.That(rows.Row("Anchor").Editor, Is.EqualTo(PropertyGridEditor.Flags));
      Assert.That(rows.Row("Anchor").Choices, Does.Not.Contain("None"));
      Assert.That(rows.Row("BackColor").Editor, Is.EqualTo(PropertyGridEditor.Color));
      Assert.That(rows.Row("TabIndex").Editor, Is.EqualTo(PropertyGridEditor.Number));
      Assert.That(rows.Row("Text").Editor, Is.EqualTo(PropertyGridEditor.Text));
      Assert.That(rows.Row("Location").Editor, Is.EqualTo(PropertyGridEditor.Text));
    });
  }

  [Test]
  public void Given_TwoComponentsOfDifferentTypes_When_Inspected_Then_OnlyCommonPropertiesWithoutANameRow() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1", "label1");
    var both = inspector.PropertyRows.Select(r => r.Name).ToList();
    var button = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1").PropertyRows.Select(r => r.Name).ToList();
    Assert.Multiple(() => {
      Assert.That(both, Does.Not.Contain(DesignInspector.NameRow));
      Assert.That(both, Is.SubsetOf(button));
      Assert.That(both, Does.Contain("Text"));
      Assert.That(inspector.EventRows, Is.Empty, "events show for one component only");
    });
  }

  [Test]
  public void Given_MultiSelectionWithDifferentValues_When_Inspected_Then_TheValueIsEmpty_AndEqualValuesShow() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1", "label1");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("Text").Get(), Is.Empty, "OK and Hello differ");
      Assert.That(inspector.PropertyRows.Row("Enabled").Get(), Is.EqualTo("True"));
    });
  }

  [Test]
  public void Given_NothingSelected_When_Inspected_Then_NoRows() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor);
    inspector.Surface.Selection.Set([]);
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows, Is.Empty);
      Assert.That(inspector.EventRows, Is.Empty);
    });
  }

  [Test]
  public void Given_TheForm_When_Inspected_Then_ItsNameRowIsTheReadOnlyTypeName() {
    var row = InspectorSamples.Inspector(InspectorSamples.Editor).PropertyRows.Row(DesignInspector.NameRow);
    Assert.Multiple(() => {
      Assert.That(row.Get(), Is.EqualTo("Editor"));
      Assert.That(row.Set, Is.Null);
    });
  }

  [Test]
  public void Given_SelectionChanges_When_Observed_Then_RowsAreRebuilt() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor);
    var rebuilt = 0;
    inspector.RowsChanged += (_, _) => ++rebuilt;
    inspector.Surface.Selection.Set("label1");
    Assert.Multiple(() => {
      Assert.That(rebuilt, Is.EqualTo(1));
      Assert.That(inspector.PropertyRows.Row("Text").Get(), Is.EqualTo("Hello"));
    });
  }

  [Test]
  public void Given_OpaqueAssignment_When_Inspected_Then_TheRowIsReadOnlyAndShowsTheCode() {
    var designer = InspectorSamples.Editor.Replace("this.button1.Text = \"OK\";", "this.button1.Text = Strings.Ok;");
    var row = InspectorSamples.Inspector(designer, null, "button1").PropertyRows.Row("Text");
    Assert.Multiple(() => {
      Assert.That(row.Set, Is.Null);
      Assert.That(row.Get(), Is.EqualTo("this.button1.Text = Strings.Ok;"));
    });
  }

  #endregion

  #region Setting values

  [Test]
  public void Given_AText_When_Set_Then_OnlyItsValueChangesAndOneUndoRestoresTheFile() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    inspector.PropertyRows.Row("Text").Set!("Save");

    Assert.That(Text(inspector), Is.EqualTo(InspectorSamples.Editor.Replace("Text = \"OK\"", "Text = \"Save\"")));
    Assert.That(inspector.Surface.History.Undo(), Is.True);
    Assert.That(Text(inspector), Is.EqualTo(InspectorSamples.Editor));
  }

  [Test]
  public void Given_TwoSelected_When_Set_Then_BothChangeInOneUndoStep() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1", "label1");
    inspector.SetValue("Location", "5, 6");

    var document = inspector.Surface.History.Document;
    Assert.Multiple(() => {
      Assert.That(document.FindComponent("button1")!.Properties.Single(p => p.Name == "Location").Value.Code, Is.EqualTo("new Point(5, 6)"));
      Assert.That(document.FindComponent("label1")!.Properties.Single(p => p.Name == "Location").Value.Code, Is.EqualTo("new Point(5, 6)"));
    });
    inspector.Surface.History.Undo();
    Assert.That(Text(inspector), Is.EqualTo(InspectorSamples.Editor));
  }

  [TestCase("Enabled", "False", "false")]
  [TestCase("Dock", "Fill", "DockStyle.Fill")]
  [TestCase("Anchor", "Top, Right", "AnchorStyles.Top | AnchorStyles.Right")]
  [TestCase("BackColor", "#FF0000", "Color.FromArgb(255, 0, 0)")]
  [TestCase("BackColor", "#11223344", "Color.FromArgb(68, 17, 34, 51)")]
  [TestCase("BackColor", "Red", "Color.Red")]
  [TestCase("TabIndex", "7", "7")]
  [TestCase("TabIndex", "-1", "-1")]
  [TestCase("Size", "10,20", "new Size(10, 20)")]
  [TestCase("Padding", "4", "new Padding(4)")]
  [TestCase("Padding", "1, 2, 3, 4", "new Padding(1, 2, 3, 4)")]
  [TestCase("Text", "say \"hi\"", "\"say \\\"hi\\\"\"")]
  public void Given_ATypedValue_When_Set_Then_ItIsWrittenAsCode(string property, string text, string code) {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    Assert.That(inspector.SetValue(property, text), Is.True);
    Assert.That(inspector.Surface.History.Document.FindComponent("button1")!.Properties.Single(p => p.Name == property).Value.Code, Is.EqualTo(code));
  }

  [TestCase("Enabled", "maybe")]
  [TestCase("Dock", "Sideways")]
  [TestCase("Location", "1")]
  [TestCase("Location", "1, 2, 3")]
  [TestCase("Location", "a, b")]
  [TestCase("TabIndex", "seven")]
  [TestCase("TabIndex", "99999999999")]
  [TestCase("BackColor", "#12345")]
  public void Given_AnInvalidValue_When_Set_Then_FormatExceptionAndNoChange(string property, string text) {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    Assert.Throws<FormatException>(() => inspector.SetValue(property, text));
    Assert.That(inspector.Surface.History.CanUndo, Is.False);
  }

  [Test]
  public void Given_TheDefaultValue_When_Set_Then_TheAssignmentIsRemovedInsteadOfWritten() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    var button = ToolkitCatalog.Catalog.Find("Button")!;
    var text = (string)button.GetDefaultValue(button.FindProperty("Text")!)!;
    Assert.That(inspector.SetValue("Text", text), Is.True);
    Assert.That(Text(inspector), Does.Not.Contain("this.button1.Text"));
  }

  [Test]
  public void Given_TheDefaultOfAnUnassignedProperty_When_Set_Then_NothingChanges() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    Assert.That(inspector.SetValue("Enabled", "True"), Is.False);
    Assert.That(inspector.Surface.History.CanUndo, Is.False);
  }

  [Test]
  public void Given_AnAssignedProperty_When_Reset_Then_TheAssignmentGoes() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    Assert.That(inspector.CanReset("Text"), Is.True);
    Assert.That(inspector.Reset("Text"), Is.True);
    Assert.Multiple(() => {
      Assert.That(Text(inspector), Does.Not.Contain("this.button1.Text"));
      Assert.That(inspector.CanReset("Text"), Is.False);
      Assert.That(inspector.Reset("Text"), Is.False);
    });
  }

  [Test]
  public void Given_AnOpaqueAssignment_When_SetOrReset_Then_RefusedWithAReason() {
    var designer = InspectorSamples.Editor.Replace("this.button1.Text = \"OK\";", "this.button1.Text = Strings.Ok;");
    var inspector = InspectorSamples.Inspector(designer, null, "button1");
    Assert.Multiple(() => {
      Assert.That(inspector.Reset("Text"), Is.False);
      Assert.That(inspector.LastError, Does.Contain("read-only"));
      Assert.That(inspector.CanReset("Text"), Is.False);
      Assert.That(Text(inspector), Is.EqualTo(designer));
    });
  }

  [Test]
  public void Given_AnUnknownProperty_When_Set_Then_ArgumentException() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    Assert.Throws<ArgumentException>(() => inspector.SetValue("NoSuchProperty", "1"));
  }

  [Test]
  public void Given_ABadValue_When_TheRowCommitsIt_Then_TheRowThrowsSoTheGridShowsTheReason() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    var row = inspector.PropertyRows.Row("Location");
    Assert.That(Assert.Throws<FormatException>(() => row.Set!("nowhere"))!.Message, Does.Contain("x, y"));
  }

  #endregion

  #region Rename

  [Test]
  public void Given_Button1RenamedToOkButton_Then_FieldInitializeComponentAndCodeBehindAreRenamed_AndTheHandlerStays() {
    var designer = InspectorSamples.Editor.Replace("this.button1.Text = \"OK\";", "this.button1.Text = \"OK\";\n        this.button1.Click += this.button1_Click;");
    var code = InspectorSamples.EditorCode.Replace("private void Existing_Click", "private void button1_Click");
    var inspector = InspectorSamples.Inspector(designer, code, "button1");

    inspector.PropertyRows.Row(DesignInspector.NameRow).Set!("okButton");

    var history = inspector.Surface.History;
    Assert.Multiple(() => {
      Assert.That(history.Text, Does.Contain("private Button okButton;"));
      Assert.That(history.Text, Does.Contain("this.okButton.Click += this.button1_Click;"));
      Assert.That(history.Text, Does.Contain("this.okButton.Name = \"okButton\";"));
      Assert.That(history.Text, Does.Contain("// okButton"));
      Assert.That(history.CodeBehind, Does.Contain("this.okButton.Enabled = false;"));
      Assert.That(history.CodeBehind, Does.Contain("private void button1_Click"));
      Assert.That(inspector.Surface.Selection.Primary, Is.EqualTo("okButton"));
      Assert.That(history.Document.FindComponent("okButton"), Is.Not.Null);
    });

    history.Undo();
    Assert.Multiple(() => {
      Assert.That(history.Text, Is.EqualTo(designer));
      Assert.That(history.CodeBehind, Is.EqualTo(code));
    });
  }

  [TestCase("label1", TestName = "Another component")]
  [TestCase("components", TestName = "The container field")]
  [TestCase("Existing_Click", TestName = "A method of the code-behind")]
  [TestCase("Editor", TestName = "The type itself")]
  public void Given_ATakenName_When_Renaming_Then_RefusedAndNothingChanges(string taken) {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode, "button1");
    Assert.Throws<ArgumentException>(() => inspector.Rename(taken));
    Assert.That(inspector.Surface.History.CanUndo, Is.False);
  }

  [TestCase("")]
  [TestCase("ok button")]
  [TestCase("1ok")]
  public void Given_AnInvalidName_When_Renaming_Then_Refused(string name)
    => Assert.Throws<ArgumentException>(() => InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1").Rename(name));

  [Test]
  public void Given_TheFormOrSeveralSelected_When_Renaming_Then_InvalidOperation() {
    Assert.Throws<InvalidOperationException>(() => InspectorSamples.Inspector(InspectorSamples.Editor).Rename("x"));
    Assert.Throws<InvalidOperationException>(() => InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1", "label1").Rename("x"));
  }

  [Test]
  public void Given_TheSameName_When_Renaming_Then_NothingChanges()
    => Assert.That(InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1").Rename("button1"), Is.False);

  [Test]
  public void Given_NoCodeBehind_When_Renaming_Then_OnlyTheDesignerFileChanges() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    Assert.That(inspector.Rename("okButton"), Is.True);
    Assert.That(inspector.Surface.History.CodeBehind, Is.Null);
  }

  #endregion

  #region Events

  [Test]
  public void Given_AButton_When_ItsEventsAreShown_Then_EachRowOffersCompatibleMethodsAndTheDefaultName() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode, "button1");
    var click = inspector.EventRows.Row("Click");
    Assert.Multiple(() => {
      Assert.That(click.Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(click.Get(), Is.Empty);
      Assert.That(click.Choices, Is.EqualTo(new[] { "", "Existing_Click", "button1_Click" }));
    });
  }

  [Test]
  public void Given_DoubleClickOnClick_When_NoHandlerExists_Then_TheStubAndTheWiringAreOneUndoStep() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode, "button1");

    Assert.That(inspector.CreateDefaultHandler("Click"), Is.EqualTo("button1_Click"));

    var history = inspector.Surface.History;
    Assert.Multiple(() => {
      Assert.That(history.Text, Does.Contain("this.button1.Click += this.button1_Click;"));
      Assert.That(history.CodeBehind, Does.Contain("    private void button1_Click(object? sender, EventArgs e)\n    {\n    }\n}"));
      Assert.That(inspector.EventRows.Row("Click").Get(), Is.EqualTo("button1_Click"));
    });

    history.Undo();
    Assert.Multiple(() => {
      Assert.That(history.Text, Is.EqualTo(InspectorSamples.Editor));
      Assert.That(history.CodeBehind, Is.EqualTo(InspectorSamples.EditorCode));
    });
  }

  [Test]
  public void Given_DoubleClickOnClick_ForAGenericForm_Then_TheStubLandsInPickerOfT() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Generic, InspectorSamples.GenericCode, "ok");
    inspector.CreateDefaultHandler("Click");
    var code = inspector.Surface.History.CodeBehind!;
    Assert.Multiple(() => {
      Assert.That(CodeBehind.Methods(code, inspector.Surface.History.Document.Header).Select(m => m.Name), Does.Contain("ok_Click"));
      Assert.That(code, Does.Contain("      private void ok_Click(object? sender, System.EventArgs e) {\n      }\n    }\n  }\n}"));
    });
  }

  [Test]
  public void Given_NoCodeBehind_When_AHandlerIsCreated_Then_TheFileIsCreatedWithTheMatchingHeader() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Generic, null, "ok");
    inspector.CreateDefaultHandler("Click");
    var code = inspector.Surface.History.CodeBehind!;
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("namespace Sample;"));
      Assert.That(code, Does.Contain("partial class Outer"));
      Assert.That(code, Does.Contain("partial class Picker<T> : Form where T : class"));
      Assert.That(code, Does.Contain("private void ok_Click(object? sender, EventArgs e)"));
    });
  }

  [Test]
  public void Given_AHandlerThatAlreadyExists_When_DoubleClicked_Then_ItIsWiredAndNotDuplicated() {
    var code = InspectorSamples.EditorCode.Replace("private void Existing_Click", "private void button1_Click");
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, code, "button1");

    Assert.That(inspector.CreateDefaultHandler("Click"), Is.EqualTo("button1_Click"));
    Assert.Multiple(() => {
      Assert.That(inspector.Surface.History.Text, Does.Contain("this.button1.Click += this.button1_Click;"));
      Assert.That(inspector.Surface.History.CodeBehind, Is.EqualTo(code));
    });
  }

  [Test]
  public void Given_AWiredEvent_When_DoubleClickedAgain_Then_TheHandlerIsReturnedAndNothingChanges() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode, "button1");
    inspector.CreateDefaultHandler("Click");
    var text = inspector.Surface.History.Text;
    var code = inspector.Surface.History.CodeBehind;

    Assert.That(inspector.CreateDefaultHandler("Click"), Is.EqualTo("button1_Click"));
    Assert.Multiple(() => {
      Assert.That(inspector.Surface.History.Text, Is.EqualTo(text));
      Assert.That(inspector.Surface.History.CodeBehind, Is.EqualTo(code));
    });
  }

  [Test]
  public void Given_TheDefaultNameTakenByAnIncompatibleMember_When_Suggested_Then_ItIsNumbered() {
    var code = InspectorSamples.EditorCode.Replace("private void Shadow(", "private int button1_Click;\n    private void Shadow(");
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, code, "button1");
    Assert.That(inspector.DefaultHandlerName("Click"), Is.EqualTo("button1_Click_1"));
  }

  [Test]
  public void Given_TheForm_When_ItsDefaultHandlerIsCreated_Then_ItIsNamedAfterTheTypeAndHandlesLoad() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode);
    Assert.That(inspector.CreateDefaultHandler(), Is.EqualTo("Editor_Load"));
    Assert.That(inspector.Surface.History.Text, Does.Contain("this.Load += this.Editor_Load;"));
  }

  [Test]
  public void Given_AnExistingMethod_When_PickedFromTheDropDown_Then_ItReplacesTheWiredOne() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode, "button1");
    inspector.CreateDefaultHandler("Click");
    inspector.EventRows.Row("Click").Set!("Existing_Click");

    var events = inspector.Surface.History.Document.FindComponent("button1")!.Events;
    Assert.That(events, Is.EqualTo(new[] { new DesignEvent("Click", "Existing_Click") }));
  }

  [Test]
  public void Given_AWiredEvent_When_SetToEmpty_Then_ItIsUnwiredAndTheMethodStays() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode, "button1");
    inspector.WireHandler("Click", "Existing_Click");
    inspector.WireHandler("Click", "");
    Assert.Multiple(() => {
      Assert.That(inspector.Surface.History.Document.FindComponent("button1")!.Events, Is.Empty);
      Assert.That(inspector.Surface.History.CodeBehind, Is.EqualTo(InspectorSamples.EditorCode));
    });
  }

  [Test]
  public void Given_AnIncompatibleExistingMethod_When_Wired_Then_Refused() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode, "button1");
    Assert.Throws<ArgumentException>(() => inspector.WireHandler("Click", "Shadow"));
    Assert.That(inspector.Surface.History.CanUndo, Is.False);
  }

  [Test]
  public void Given_AnUnknownEvent_When_Wired_Then_Refused()
    => Assert.Throws<ArgumentException>(() => InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1").WireHandler("NoSuchEvent", "x"));

  [Test]
  public void Given_SeveralSelected_When_CreatingAHandler_Then_InvalidOperation()
    => Assert.Throws<InvalidOperationException>(() => InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1", "label1").CreateDefaultHandler());

  [Test]
  public void Given_ATypeThatNamesItsDefaultEvent_When_Asked_Then_ThatOneIsChosen() {
    var button = ToolkitCatalog.Catalog.Find("Button")!;
    var custom = new ComponentModel.DesignerTypeInfo("Shapes.RoundButton", button.Type, "Shapes", "RoundButton", true, button.Factory,
      [.. button.Properties], [.. button.Events]) { DefaultEvent = "MouseEnter" };
    var unknown = new ComponentModel.DesignerTypeInfo("Shapes.RoundButton", button.Type, "Shapes", "RoundButton", true, button.Factory,
      [.. button.Properties], [.. button.Events]) { DefaultEvent = "NoSuchEvent" };
    Assert.That((DesignInspector.DefaultEvent(custom), DesignInspector.DefaultEvent(unknown)), Is.EqualTo(("MouseEnter", "Click")));
  }

  [TestCase("Button", "Click")]
  [TestCase("CheckBox", "CheckedChanged")]
  [TestCase("TextBox", "TextChanged")]
  [TestCase("ComboBox", "SelectedIndexChanged")]
  [TestCase("Timer", "Tick")]
  [TestCase("Form", "Load")]
  public void Given_AType_When_AskedForItsDefaultEvent_Then_TheWindowsFormsOneIsChosen(string type, string expected)
    => Assert.That(DesignInspector.DefaultEvent(ToolkitCatalog.Catalog.Find(type)!), Is.EqualTo(expected));

  [Test]
  public void Given_TheForm_When_LocalizableIsTurnedOn_Then_InitializeComponentAppliesTheCultureValues_AndUndoTakesItBack() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor);
    var row = inspector.PropertyRows.Row(DesignInspector.LocalizableRow);
    var before = row.Get();

    row.Set!("True");
    var after = (inspector.PropertyRows.Row(DesignInspector.LocalizableRow).Get(), Text(inspector).Contains("this.ApplyCultureResources();"));
    inspector.Surface.History.Undo();

    Assert.Multiple(() => {
      Assert.That(before, Is.EqualTo("False"));
      Assert.That(after, Is.EqualTo(("True", true)));
      Assert.That(Text(inspector), Does.Not.Contain("ApplyCultureResources"));
      Assert.That(() => row.Set!("maybe"), Throws.InvalidOperationException);
      Assert.That(InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1").PropertyRows.Any(r => r.Name == DesignInspector.LocalizableRow), Is.False, "only the form has it");
    });
  }

  #endregion
}
