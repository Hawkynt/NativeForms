namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#112: undo and redo are document-level, exact to the byte, and coalesce runs of the same command.</summary>
[TestFixture]
internal sealed class DesignHistoryTests {
  private static readonly DesignValue _Moved = DesignValue.Point(30, 20);

  private static void Move(DesignDocument d) => d.SetProperty("button1", "Location", _Moved);

  [Test]
  public void Given_NewHistory_When_Read_Then_NothingToUndoOrRedo() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    Assert.Multiple(() => {
      Assert.That(history.CanUndo, Is.False);
      Assert.That(history.CanRedo, Is.False);
      Assert.That(history.UndoDescription, Is.Null);
      Assert.That(history.Text, Is.EqualTo(SurfaceSamples.Editor));
    });
  }

  [Test]
  public void Given_Command_When_UndoneAndRedone_Then_TheTextRoundTripsExactly() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    Assert.That(history.Execute("Move", Move), Is.True);
    var after = history.Document.Write();
    Assert.That(history.UndoDescription, Is.EqualTo("Move"));

    Assert.That(history.Undo(), Is.True);
    Assert.That(history.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));
    Assert.That(history.RedoDescription, Is.EqualTo("Move"));

    Assert.That(history.Redo(), Is.True);
    Assert.That(history.Document.Write(), Is.EqualTo(after));
    Assert.That(history.CanRedo, Is.False);
  }

  [Test]
  public void Given_EmptyStacks_When_UndoOrRedo_Then_FalseAndNoChangeEvent() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    var changes = 0;
    history.Changed += (_, _) => ++changes;
    Assert.Multiple(() => {
      Assert.That(history.Undo(), Is.False);
      Assert.That(history.Redo(), Is.False);
      Assert.That(changes, Is.Zero);
    });
  }

  [Test]
  public void Given_CommandThatChangesNothing_When_Executed_Then_NoEntryAndNoEvent() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    var changes = 0;
    history.Changed += (_, _) => ++changes;

    var changed = history.Execute("Same", d => d.SetProperty("button1", "Location", DesignValue.Point(20, 20)));

    Assert.Multiple(() => {
      Assert.That(changed, Is.False);
      Assert.That(history.CanUndo, Is.False);
      Assert.That(changes, Is.Zero);
    });
  }

  [Test]
  public void Given_FailingCommand_When_Executed_Then_TheDocumentIsAsBeforeAndTheErrorSurfaces() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);

    Assert.Throws<ArgumentException>(() => history.Execute("Broken", d => {
      Move(d);
      d.SetProperty("nosuch", "Text", DesignValue.String("x"));
    }));

    Assert.Multiple(() => {
      Assert.That(history.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));
      Assert.That(history.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_CommandsWithTheSameMergeKey_When_Executed_Then_OneUndoRevertsAll() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    for (var x = 21; x <= 23; ++x) {
      var location = DesignValue.Point(x, 20);
      history.Execute("Move", d => d.SetProperty("button1", "Location", location), "nudge");
    }

    history.Undo();

    Assert.Multiple(() => {
      Assert.That(history.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));
      Assert.That(history.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_MergedRunThatEndsWhereItStarted_When_Executed_Then_NoEntryRemains() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    history.Execute("Move", Move, "nudge");
    history.Execute("Move", d => d.SetProperty("button1", "Location", DesignValue.Point(20, 20)), "nudge");

    Assert.That(history.CanUndo, Is.False);
  }

  [Test]
  public void Given_DifferentMergeKeys_When_Executed_Then_TwoUndoSteps() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    history.Execute("Move", Move, "a");
    history.Execute("Text", d => d.SetProperty("button1", "Text", DesignValue.String("Go")), "b");

    history.Undo();

    Assert.That(history.Document.FindComponent("button1")!.Properties.Single(p => p.Name == "Location").Value, Is.EqualTo(_Moved));
  }

  [Test]
  public void Given_EndMerge_When_SameKeyExecutes_Then_ItIsANewStep() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    history.Execute("Move", Move, "nudge");
    history.EndMerge();
    history.Execute("Move", d => d.SetProperty("button1", "Location", DesignValue.Point(40, 20)), "nudge");

    history.Undo();

    Assert.That(history.Document.FindComponent("button1")!.Properties.Single(p => p.Name == "Location").Value, Is.EqualTo(_Moved));
  }

  [Test]
  public void Given_Undo_When_SameKeyExecutes_Then_ItDoesNotMergeIntoTheUndoneStep() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    history.Execute("Move", Move, "nudge");
    history.Undo();
    history.Redo();
    history.Execute("Text", d => d.SetProperty("button1", "Text", DesignValue.String("Stop")), "nudge");

    history.Undo();

    Assert.That(history.Document.Write(), Does.Contain("new Point(30, 20)").And.Contain("\"OK\""));
  }

  [Test]
  public void Given_UndoneCommand_When_NewCommandRuns_Then_RedoIsCleared() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    history.Execute("Move", Move);
    history.Undo();

    history.Execute("Text", d => d.SetProperty("button1", "Text", DesignValue.String("Go")));

    Assert.That(history.CanRedo, Is.False);
  }

  [Test]
  public void Given_AddAndRemove_When_Undone_Then_TheFileIsByteIdentical() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    history.Execute("Add", d => d.AddComponent("check1", "CheckBox", "panel1"));
    history.Execute("Delete", d => d.RemoveComponent("button1"));

    history.Undo();
    history.Undo();

    Assert.That(history.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));
  }

  [Test]
  public void Given_NewDocument_When_EditedAndUndone_Then_TheCanonicalTextReturns() {
    var document = DesignDocument.Create("Fresh", "Form", "App");
    var initial = document.Write();
    var history = new DesignHistory(document);

    history.Execute("Add", d => d.AddComponent("button1", "Button", DesignDocument.RootName));
    history.Undo();

    Assert.That(history.Document.Write(), Is.EqualTo(initial));
  }

  [Test]
  public void Given_DocumentWithErrors_When_HistoryStarts_Then_Refused()
    => Assert.Throws<ArgumentException>(() => _ = new DesignHistory(DesignDocument.Parse("class {")));

  [Test]
  public void Given_NullArguments_When_Executed_Then_Refused() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => history.Execute(null!, Move));
      Assert.Throws<ArgumentNullException>(() => history.Execute("x", null!));
      Assert.Throws<ArgumentNullException>(() => _ = new DesignHistory(null!));
    });
  }

  [Test]
  public void Given_AUserControlWithoutABaseList_When_UndoneAndRedone_Then_ItStaysAUserControl() {
    var history = new DesignHistory(DesignDocument.Create("Pane", "UserControl"));
    Assert.That(history.Execute("Add", d => d.AddComponent("button1", "Button", DesignDocument.RootName)), Is.True);

    Assert.That(history.Undo(), Is.True);
    Assert.That(history.Document.RootType, Is.EqualTo("UserControl"), "after undo");
    Assert.That(history.Redo(), Is.True);
    Assert.That(history.Document.RootType, Is.EqualTo("UserControl"), "after redo");
  }

  [Test]
  public void Given_AParsedUserControl_When_ReplacedAndUndone_Then_ItStaysAUserControl() {
    const string Text = "partial class Pane\n{\n    private void InitializeComponent()\n    {\n    }\n}\n";
    var history = new DesignHistory(DesignDocument.Parse(Text, rootType: "UserControl"));
    Assert.That(history.Replace("Edit", Text.Replace("Pane", "Pane2"), null), Is.True);
    Assert.That(history.Document.RootType, Is.EqualTo("UserControl"), "after replace");
    Assert.That(history.Undo(), Is.True);
    Assert.That(history.Document.RootType, Is.EqualTo("UserControl"), "after undo");
  }
  [Test]
  public void Given_ACodeViewTypingRun_When_ReplacedWithTheSameMergeKey_Then_ItIsOneUndoStep() {
    var history = SurfaceSamples.History(SurfaceSamples.Editor);
    var document = history.Document;
    Assert.That(history.Replace("Edit MainForm.cs", history.Text, "a", "code:MainForm.cs"), Is.True);
    Assert.That(history.Replace("Edit MainForm.cs", history.Text, "ab", "code:MainForm.cs"), Is.True);
    Assert.Multiple(() => {
      Assert.That(history.Document, Is.SameAs(document), "only the code-behind changed: nothing was parsed again");
      Assert.That(history.CodeBehind, Is.EqualTo("ab"));
    });

    Assert.That(history.Undo(), Is.True);
    Assert.Multiple(() => {
      Assert.That(history.CodeBehind, Is.Null);
      Assert.That(history.CanUndo, Is.False, "the run was one step");
    });
  }

  [Test]
  public void Given_ASurface_When_OnlyTheCodeBehindChanges_Then_TheSceneIsKept() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    var scene = surface.Scene;
    surface.History.Replace("Edit code", surface.History.Text, "class C { }");
    Assert.That(surface.Scene, Is.SameAs(scene));

    surface.History.Execute("Move", Move);
    Assert.That(surface.Scene, Is.Not.SameAs(scene), "a design edit builds it again");
  }
}
