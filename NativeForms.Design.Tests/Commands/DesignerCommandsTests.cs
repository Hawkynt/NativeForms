using System.Text.Json.Nodes;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
public sealed class DesignerCommandsTests {
  private static DesignSession Session(string? code = null)
    => DesignSession.Open(InspectorSamples.Editor, code ?? InspectorSamples.EditorCode, designerFileName: "Editor.Designer.cs");

  private static JsonObject Json(string text) => JsonNode.Parse(text)!.AsObject();

  #region Acceptance

  [Test]
  public void Given_PropertySet_When_Previewed_Then_TheDiffIsTheOneChangedLineAndNothingChanges() {
    var session = Session();
    var before = session.History.Text;
    var preview = session.Commands.Preview("property.set", Json("""{ "component": "button1", "property": "Text", "value": "Save" }"""));

    Assert.Multiple(() => {
      Assert.That(preview.Error, Is.Null);
      Assert.That(preview.Files, Has.Count.EqualTo(1));
      Assert.That(preview.Files[0].File, Is.EqualTo("Editor.Designer.cs"));
      Assert.That(preview.Files[0].RemovedLines, Is.EqualTo(1));
      Assert.That(preview.Files[0].AddedLines, Is.EqualTo(1));
      Assert.That(preview.Diff, Does.Match("""\n-\s+this\.button1\.Text = "OK";\n\+\s+this\.button1\.Text = "Save";\n"""));
      Assert.That(preview.Description, Is.EqualTo("Set Text"));
      Assert.That(session.History.Text, Is.EqualTo(before));
      Assert.That(session.History.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_PropertySet_When_Executed_Then_ItIsAppliedAsOneUndoStep() {
    var session = Session();
    var before = session.History.Text;
    var result = session.Commands.Execute("property.set", """{ "component": "button1", "property": "Text", "value": "Save" }""");

    Assert.Multiple(() => {
      Assert.That(result.Changed, Is.True);
      Assert.That(result.Error, Is.Null);
      Assert.That(session.History.Text, Does.Contain("this.button1.Text = \"Save\";"));
      Assert.That(session.History.UndoDescription, Is.EqualTo("Set Text"));
    });

    session.History.Undo();
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Is.EqualTo(before));
      Assert.That(session.History.CanUndo, Is.False);
    });
  }

  [TestCase("""{ "property": "Text", "value": "x", "component": 5 }""", "component")]
  [TestCase("""{ "component": "button1", "value": "x" }""", "property")]
  [TestCase("""{ "component": "button1", "property": "Text" }""", "value")]
  [TestCase("""{ "component": "button1", "property": "Text", "value": "x", "colour": 1 }""", "colour")]
  [TestCase("""{ "component": "nothing", "property": "Text", "value": "x" }""", "component")]
  [TestCase("""{ "component": "button1", "property": "NoSuchProperty", "value": "x" }""", "property")]
  [TestCase("""{ "component": "button1", "property": "Location", "value": "nowhere" }""", "value")]
  [TestCase("""{ "components": [ "button1", "ghost" ], "property": "Text", "value": "x" }""", "components[1]")]
  public void Given_InvalidArguments_When_Executed_Then_TheErrorNamesTheFieldAndNothingChanges(string arguments, string field) {
    var session = Session();
    var before = session.History.Text;
    var e = Assert.Throws<DesignerCommandException>(() => session.Commands.Execute("property.set", arguments))!;

    Assert.Multiple(() => {
      Assert.That(e.Field, Is.EqualTo(field));
      Assert.That(e.Message, Does.StartWith(field + ": "));
      Assert.That(session.History.Text, Is.EqualTo(before));
      Assert.That(session.History.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_InvalidArguments_When_Previewed_Then_TheSameErrorIsRaised()
    => Assert.That(Assert.Throws<DesignerCommandException>(() => Session().Commands.Preview("component.move", """{ "moves": [ { "component": "button1", "x": 1.5, "y": 2 } ] }"""))!.Field, Is.EqualTo("moves[0].x"));

  [Test]
  public void Given_FormRender_When_ExecutedHeadless_Then_APngOfTheFormIsProduced() {
    var session = Session();
    var result = session.Commands.Execute("form.render");
    var png = (byte[])result.Value!;
    var (width, height, argb) = ImageDecoder.DecodePng(png);

    Assert.Multiple(() => {
      Assert.That(result.Changed, Is.False);
      Assert.That(result.Error, Is.Null);
      Assert.That(png.AsSpan(0, 8).ToArray(), Is.EqualTo(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A }));
      Assert.That((width, height), Is.EqualTo((400, 300)));
      Assert.That(result.Result["width"]!.GetValue<int>(), Is.EqualTo(400));
      Assert.That(Convert.FromBase64String(result.Result["png"]!.GetValue<string>()), Is.EqualTo(png));
      // The button (20,20 75×23) is drawn: its face differs from the form's background next to it.
      Assert.That(argb[30 * width + 50], Is.Not.EqualTo(argb[30 * width + 150]));
      Assert.That(session.History.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_FormRenderWithScaleAndFile_When_Executed_Then_TheFileHoldsTheZoomedPicture() {
    var folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "render-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    var file = Path.Combine(folder, "editor.png");
    try {
      var result = Session().Commands.Execute("form.render", new JsonObject { ["scale"] = 0.5, ["file"] = file });
      var (width, height, _) = ImageDecoder.DecodePng(File.ReadAllBytes(file));
      Assert.Multiple(() => {
        Assert.That((width, height), Is.EqualTo((200, 150)));
        Assert.That(result.Result["file"]!.GetValue<string>(), Is.EqualTo(file));
        Assert.That(result.Result.ContainsKey("png"), Is.False);
      });
    } finally {
      File.Delete(file);
      Directory.Delete(folder);
    }
  }

  #endregion

  #region Registry

  [Test]
  public void Given_ANewRegistry_Then_EveryBuiltinIsRegisteredWithItsSchemas() {
    var commands = Session().Commands;
    var listing = commands.Describe();

    Assert.Multiple(() => {
      Assert.That(commands.All.Select(c => c.Name), Is.EqualTo(DesignerCommands.BuiltinNames));
      Assert.That(DesignerCommands.BuiltinNames, Is.SupersetOf(new[] {
        "component.add", "component.remove", "component.move", "component.resize", "component.reparent", "component.rename",
        "property.set", "property.reset", "event.wire", "handler.create", "code.relocate", "history.undo", "history.redo", "form.render",
      }));
      Assert.That(listing, Has.Count.EqualTo(DesignerCommands.BuiltinNames.Count));
      foreach (var entry in listing.Select(n => n!.AsObject())) {
        Assert.That(entry["arguments"]!["type"]!.GetValue<string>(), Is.EqualTo("object"), entry["name"]!.ToString());
        Assert.That(entry["result"]!["type"]!.GetValue<string>(), Is.EqualTo("object"), entry["name"]!.ToString());
        Assert.That(entry["description"]!.GetValue<string>(), Is.Not.Empty);
      }
    });
  }

  [Test]
  public void Given_ARegisteredCommand_When_Executed_Then_ItRunsAsOneStepAndIsReported() {
    var commands = Session().Commands;
    commands.Register(new DesignerCommand("test.caption", "Caption", "Sets the form's caption.",
      DesignerSchema.Object("The caption.", DesignerSchema.Required("text", DesignerSchema.String("The caption."))),
      DesignerSchema.Object("Nothing."),
      (c, a) => DesignerCommandPlan.Edit(c.History, "Caption", d => d.SetProperty(DesignDocument.RootName, "Text", DesignValue.String(a.String("text"))))));
    List<string> executed = [];
    commands.Executed += (_, e) => executed.Add(e.Command.Name + "=" + e.Result.Changed);

    var result = commands.Execute("test.caption", """{ "text": "Hello" }""");

    Assert.Multiple(() => {
      Assert.That(result.Changed, Is.True);
      Assert.That(commands.History.Text, Does.Contain("this.Text = \"Hello\";"));
      Assert.That(commands.History.UndoDescription, Is.EqualTo("Caption"));
      Assert.That(executed, Is.EqualTo(new[] { "test.caption=True" }));
      Assert.Throws<ArgumentException>(() => commands.Register(commands.Find("test.caption")!));
    });
  }

  [Test]
  public void Given_AnUnknownCommand_Then_ItIsRefused() {
    var e = Assert.Throws<DesignerCommandException>(() => Session().Commands.Execute("no.such"))!;
    Assert.That(e.Message, Does.Contain("no.such"));
  }

  [Test]
  public void Given_ArgumentsThatAreNotJson_Then_TheyAreRefused()
    => Assert.Throws<DesignerCommandException>(() => Session().Commands.Execute("form.render", "{ nope"));

  [Test]
  public void Given_ARefusedStep_When_Executed_Then_TheResultSaysWhyAndNothingChanges() {
    var session = DesignSession.Open(InspectorSamples.Editor.Replace("this.button1.Text = \"OK\";", "this.button1.Text = Compute();", StringComparison.Ordinal));
    var before = session.History.Text;
    var result = session.Commands.Execute("property.set", """{ "component": "button1", "property": "Text", "value": "Save" }""");
    var preview = session.Commands.Preview("property.set", """{ "component": "button1", "property": "Text", "value": "Save" }""");

    Assert.Multiple(() => {
      Assert.That(result.Changed, Is.False);
      Assert.That(result.Error, Is.Not.Null);
      Assert.That(result.Succeeded, Is.False);
      Assert.That(preview.Error, Is.EqualTo(result.Error));
      Assert.That(preview.HasChanges, Is.False);
      Assert.That(session.History.Text, Is.EqualTo(before));
    });
  }

  [Test]
  public void Given_AMergeKey_When_ExecutedTwice_Then_BothFoldIntoOneStep() {
    var commands = Session().Commands;
    commands.Execute("component.move", Json("""{ "moves": [ { "component": "button1", "x": 21, "y": 20 } ] }"""), "nudge");
    commands.Execute("component.move", Json("""{ "moves": [ { "component": "button1", "x": 22, "y": 20 } ] }"""), "nudge");
    commands.History.Undo();
    Assert.That(commands.History.CanUndo, Is.False);
  }

  #endregion

  #region Builtins

  [Test]
  public void Given_ComponentAdd_When_Executed_Then_TheControlIsCreatedNamedAndSelected() {
    var session = Session();
    var result = session.Commands.Execute("component.add", """{ "type": "Button", "parent": "panel1", "x": 5, "y": 6 }""");

    Assert.Multiple(() => {
      Assert.That(result.Result["name"]!.GetValue<string>(), Is.EqualTo("button2"));
      Assert.That(session.History.Text, Does.Contain("this.panel1.Controls.Add(this.button2);"));
      Assert.That(session.History.Text, Does.Contain("this.button2.Location = new Point(5, 6);"));
      Assert.That(session.History.Text, Does.Contain("this.button2.Size = new Size(75, 23);"));
      Assert.That(session.History.UndoDescription, Is.EqualTo("Add button2"));
      Assert.That(session.Surface.Selection.Names, Is.EqualTo(new[] { "button2" }));
    });
  }

  [Test]
  public void Given_ComponentAddOfAChart_Then_ItIsWrittenWithTheChartNamespace() {
    var session = Session();
    var name = session.Commands.Execute("component.add", """{ "type": "Chart", "parent": "panel1" }""").Result["name"]!.GetValue<string>();

    Assert.Multiple(() => {
      Assert.That(name, Is.EqualTo("chart1"));
      Assert.That(session.History.Text, Does.Contain("this.chart1 = new Hawkynt.NativeForms.Charting.Chart();"));
      Assert.That(session.History.Text, Does.Contain("private Hawkynt.NativeForms.Charting.Chart chart1;"));
      Assert.That(session.History.Text, Does.Contain("this.chart1.Size = new Size(320, 240);"), "the chart's own size");
    });
  }

  [TestCase("""{ "type": "Nope" }""", "type")]
  [TestCase("""{ "type": "Button", "name": "label1" }""", "name")]
  [TestCase("""{ "type": "Button", "name": "1x" }""", "name")]
  [TestCase("""{ "type": "Button", "parent": "button1" }""", "parent")]
  [TestCase("""{ "type": "Timer", "parent": "panel1" }""", "parent")]
  [TestCase("""{ "type": "Button", "width": 0 }""", "width")]
  public void Given_ComponentAddWithBadArguments_Then_TheFieldIsNamed(string arguments, string field)
    => Assert.That(Assert.Throws<DesignerCommandException>(() => Session().Commands.Execute("component.add", arguments))!.Field, Is.EqualTo(field));

  [Test]
  public void Given_ComponentAddOfATrayType_Then_ItGoesToTheTray() {
    var session = Session();
    var name = session.Commands.Execute("component.add", """{ "type": "Timer", "name": "clock" }""").Result["name"]!.GetValue<string>();
    Assert.Multiple(() => {
      Assert.That(name, Is.EqualTo("clock"));
      Assert.That(session.History.Document.FindComponent("clock")!.Parent, Is.Null);
    });
  }

  [Test]
  public void Given_ComponentRemove_Then_TheComponentGoesAndTheFormCannot() {
    var session = Session();
    session.Commands.Execute("component.remove", """{ "components": [ "label1" ] }""");
    Assert.Multiple(() => {
      Assert.That(session.History.Document.FindComponent("label1"), Is.Null);
      Assert.That(session.History.UndoDescription, Is.EqualTo("Delete"));
      Assert.That(Assert.Throws<DesignerCommandException>(() => session.Commands.Execute("component.remove", """{ "components": [ "this" ] }"""))!.Field, Is.EqualTo("components[0]"));
      Assert.That(Assert.Throws<DesignerCommandException>(() => session.Commands.Execute("component.remove", """{ "components": [] }"""))!.Field, Is.EqualTo("components"));
    });
  }

  [Test]
  public void Given_ComponentResize_Then_LocationAndSizeAreSetAndTheFormTakesClientSize() {
    var session = Session();
    session.Commands.Execute("component.resize", """{ "changes": [ { "component": "button1", "x": 1, "y": 2, "width": 30, "height": 40 }, { "component": "this", "width": 500, "height": 400 } ] }""");
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Does.Contain("this.button1.Location = new Point(1, 2);"));
      Assert.That(session.History.Text, Does.Contain("this.button1.Size = new Size(30, 40);"));
      Assert.That(session.History.Text, Does.Contain("this.ClientSize = new Size(500, 400);"));
      Assert.That(Assert.Throws<DesignerCommandException>(() => session.Commands.Execute("component.resize", """{ "changes": [ { "component": "button1", "x": 1 } ] }"""))!.Field, Is.EqualTo("changes[0].y"));
      Assert.That(Assert.Throws<DesignerCommandException>(() => session.Commands.Execute("component.resize", """{ "changes": [ { "component": "this", "x": 1, "y": 1 } ] }"""))!.Field, Is.EqualTo("changes[0].x"));
    });
  }

  [Test]
  public void Given_ComponentReparent_Then_TheControlMovesIntoTheContainer() {
    var session = Session();
    session.Commands.Execute("component.reparent", """{ "component": "button1", "parent": "panel1" }""");
    Assert.Multiple(() => {
      Assert.That(session.History.Document.FindComponent("button1")!.Parent!.Name, Is.EqualTo("panel1"));
      Assert.That(Assert.Throws<DesignerCommandException>(() => session.Commands.Execute("component.reparent", """{ "component": "panel1", "parent": "button1" }"""))!.Field, Is.EqualTo("parent"));
    });
  }

  [Test]
  public void Given_ComponentRename_Then_BothFilesChangeInOneStep() {
    var session = Session();
    var preview = session.Commands.Preview("component.rename", """{ "component": "button1", "name": "okButton" }""");
    session.Commands.Execute("component.rename", """{ "component": "button1", "name": "okButton" }""");
    Assert.Multiple(() => {
      Assert.That(preview.Files.Select(f => f.File), Is.EqualTo(new[] { "Editor.Designer.cs", "Editor.cs" }));
      Assert.That(session.History.CodeBehind, Does.Contain("this.okButton.Enabled = false;"));
      Assert.That(session.Surface.Selection.Primary, Is.EqualTo("okButton"));
      Assert.That(Assert.Throws<DesignerCommandException>(() => session.Commands.Execute("component.rename", """{ "component": "okButton", "name": "label1" }"""))!.Field, Is.EqualTo("name"));
    });
  }

  [Test]
  public void Given_HandlerCreate_Then_TheStubIsWrittenAndWiredAndASecondCallReusesIt() {
    var session = Session();
    var preview = session.Commands.Preview("handler.create", """{ "component": "button1" }""");
    var first = session.Commands.Execute("handler.create", """{ "component": "button1" }""");
    var second = session.Commands.Execute("handler.create", """{ "component": "button1", "event": "Click" }""");

    Assert.Multiple(() => {
      Assert.That(preview.Files.Select(f => f.File), Is.EqualTo(new[] { "Editor.Designer.cs", "Editor.cs" }));
      Assert.That(first.Result["handler"]!.GetValue<string>(), Is.EqualTo("button1_Click"));
      Assert.That(first.Result["created"]!.GetValue<bool>(), Is.True);
      Assert.That(session.History.CodeBehind, Does.Contain("private void button1_Click(object? sender, EventArgs e)"));
      Assert.That(second.Changed, Is.False);
      Assert.That(second.Result["created"]!.GetValue<bool>(), Is.False);
      Assert.That(second.Value, Is.EqualTo("button1_Click"));
    });
  }

  [Test]
  public void Given_EventWire_Then_AnExistingMethodIsWiredAndAnIncompatibleOneIsRefused() {
    var session = Session();
    session.Commands.Execute("event.wire", """{ "component": "button1", "event": "Click", "handler": "Existing_Click" }""");
    Assert.Multiple(() => {
      Assert.That(session.History.Text, Does.Contain("this.button1.Click += this.Existing_Click;"));
      Assert.That(Assert.Throws<DesignerCommandException>(() => session.Commands.Execute("event.wire", """{ "component": "button1", "event": "Click", "handler": "Shadow" }"""))!.Field, Is.EqualTo("handler"));
      Assert.That(Assert.Throws<DesignerCommandException>(() => session.Commands.Execute("event.wire", """{ "component": "button1", "event": "Nope", "handler": "x" }"""))!.Field, Is.EqualTo("event"));
    });

    session.Commands.Execute("event.wire", """{ "component": "button1", "event": "Click", "handler": "" }""");
    Assert.That(session.History.Text, Does.Not.Contain("Existing_Click"));
  }

  [Test]
  public void Given_PropertyReset_Then_TheAssignmentGoes() {
    var session = Session();
    session.Commands.Execute("property.reset", """{ "components": [ "button1" ], "property": "Text" }""");
    Assert.That(session.History.Text, Does.Not.Contain("this.button1.Text"));
  }

  [Test]
  public void Given_HistoryUndoAndRedo_Then_TheyPreviewAndStepBothWays() {
    var session = Session();
    session.Commands.Execute("property.set", """{ "component": "button1", "property": "Text", "value": "Save" }""");
    var undo = session.Commands.Preview("history.undo");
    var undone = session.Commands.Execute("history.undo");
    var redo = session.Commands.Preview("history.redo");
    session.Commands.Execute("history.redo");

    Assert.Multiple(() => {
      Assert.That(undo.Diff, Does.Match("""\n\+\s+this\.button1\.Text = "OK";"""));
      Assert.That(undone.Result["description"]!.GetValue<string>(), Is.EqualTo("Set Text"));
      Assert.That(redo.Diff, Does.Match("""\n\+\s+this\.button1\.Text = "Save";"""));
      Assert.That(session.History.Text, Does.Contain("\"Save\""));
      Assert.That(session.Commands.Execute("history.redo").Changed, Is.False);
    });
  }

  [Test]
  public void Given_CodeRelocate_Then_ForeignCodeMovesAndTheReportSaysSo() {
    var designer = InspectorSamples.Editor.Replace("this.ResumeLayout(false);", "this.ResumeLayout(false);\n            LoadSettings();", StringComparison.Ordinal);
    var session = DesignSession.Open(designer, InspectorSamples.EditorCode);
    var preview = session.Commands.Preview("code.relocate");
    var result = session.Commands.Execute("code.relocate");

    Assert.Multiple(() => {
      Assert.That(preview.Files, Has.Count.EqualTo(2));
      Assert.That(result.Changed, Is.True);
      Assert.That(result.Result["moved"]!.GetValue<bool>(), Is.True);
      Assert.That(result.Result["summary"]!.GetValue<string>(), Is.Not.Empty);
      Assert.That(result.Value, Is.InstanceOf<DesignRelocationResult>());
      Assert.That(session.History.CodeBehind, Does.Contain("LoadSettings();"));
      Assert.That(session.Commands.Execute("code.relocate").Changed, Is.False);
    });
  }

  #endregion

  #region The hosts run through the commands

  [Test]
  public void Given_TheSurfaceAndTheInspector_When_TheyEdit_Then_EveryEditIsACommand() {
    var session = Session();
    List<string> executed = [];
    session.Commands.Executed += (_, e) => executed.Add(e.Command.Name);
    session.Surface.Selection.Set("button1");
    session.Surface.MoveBy(1, 0, false);
    session.Surface.ResizeBy(1, 0, false);
    session.Inspector.SetValue("Text", "Go");
    session.Inspector.Reset("Text");
    session.Inspector.CreateDefaultHandler();
    session.Inspector.Rename("go");
    session.Outline.Reparent("go", "panel1");
    session.Surface.Drop("Label", new(10, 200));
    session.Surface.DeleteSelection();
    session.Surface.Undo();
    session.Surface.Redo();

    Assert.That(executed, Is.EqualTo(new[] {
      "component.move", "component.resize", "property.set", "property.reset", "handler.create", "component.rename",
      "component.reparent", "component.add", "component.remove", "history.undo", "history.redo",
    }));
  }

  #endregion
}
