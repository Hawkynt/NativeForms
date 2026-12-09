namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#113: the history keeps the code-behind with the designer file, so stubs and renames undo exactly.</summary>
[TestFixture]
internal sealed class DesignHistoryCodeBehindTests {
  private static DesignHistory History(string? code) => new(DesignDocument.Parse(InspectorSamples.Editor), codeBehind: code);

  [Test]
  public void Given_ACodeBehind_When_Started_Then_ItIsExposedUnchanged()
    => Assert.That(History(InspectorSamples.EditorCode).CodeBehind, Is.SameAs(InspectorSamples.EditorCode));

  [Test]
  public void Given_ACommandOnBothFiles_When_UndoneAndRedone_Then_BothRoundTrip() {
    var history = History(null);
    Assert.That(history.Execute("Stub", (d, code) => {
      d.AddEventHandler("button1", "Click", "button1_Click");
      return "// created";
    }), Is.True);
    var after = history.Text;

    history.Undo();
    Assert.Multiple(() => {
      Assert.That(history.Text, Is.EqualTo(InspectorSamples.Editor));
      Assert.That(history.CodeBehind, Is.Null);
    });

    history.Redo();
    Assert.Multiple(() => {
      Assert.That(history.Text, Is.EqualTo(after));
      Assert.That(history.CodeBehind, Is.EqualTo("// created"));
    });
  }

  [Test]
  public void Given_OnlyTheCodeBehindChanges_When_Executed_Then_ItIsAnUndoStep() {
    var history = History("a");
    Assert.That(history.Execute("Code", (_, code) => code + "b"), Is.True);
    history.Undo();
    Assert.That(history.CodeBehind, Is.EqualTo("a"));
  }

  [Test]
  public void Given_NothingChanges_When_Executed_Then_NoStep()
    => Assert.That(History("a").Execute("None", (_, code) => code), Is.False);

  [Test]
  public void Given_AFailingCommand_When_Executed_Then_BothFilesStayAsTheyWere() {
    var history = History("a");
    Assert.Throws<InvalidOperationException>(() => history.Execute("Broken", (d, _) => {
      d.SetProperty("button1", "Text", DesignValue.String("x"));
      throw new InvalidOperationException("no");
    }));
    Assert.Multiple(() => {
      Assert.That(history.Text, Is.EqualTo(InspectorSamples.Editor));
      Assert.That(history.CodeBehind, Is.EqualTo("a"));
      Assert.That(history.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_NewTexts_When_Replaced_Then_TheDocumentIsReReadAndOneUndoRestoresBoth() {
    var history = History("a");
    var renamed = InspectorSamples.Editor.Replace("label1", "caption");
    Assert.That(history.Replace("Rename", renamed, "b"), Is.True);
    Assert.Multiple(() => {
      Assert.That(history.Document.FindComponent("caption"), Is.Not.Null);
      Assert.That(history.CodeBehind, Is.EqualTo("b"));
    });

    history.Undo();
    Assert.Multiple(() => {
      Assert.That(history.Text, Is.EqualTo(InspectorSamples.Editor));
      Assert.That(history.Document.FindComponent("label1"), Is.Not.Null);
      Assert.That(history.CodeBehind, Is.EqualTo("a"));
    });
  }

  [Test]
  public void Given_TheSameTexts_When_Replaced_Then_NoStep()
    => Assert.That(History("a").Replace("Same", InspectorSamples.Editor, "a"), Is.False);

  [Test]
  public void Given_ABrokenDesignerText_When_Replaced_Then_RefusedAndNothingChanges() {
    var history = History("a");
    Assert.Throws<ArgumentException>(() => history.Replace("Broken", "class {", "b"));
    Assert.Multiple(() => {
      Assert.That(history.Text, Is.EqualTo(InspectorSamples.Editor));
      Assert.That(history.CanUndo, Is.False);
    });
  }
}
