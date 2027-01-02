namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#113: the document outline and drag-reparenting, as document commands.</summary>
[TestFixture]
internal sealed class DesignOutlineTests {
  private static DesignOutline Outline(string designer) => new(InspectorSamples.Surface(designer));

  [Test]
  public void Given_Editor_When_Outlined_Then_TheFormHoldsItsControlsAndTheTimerIsInTheTray() {
    var outline = Outline(InspectorSamples.Editor);
    var root = outline.Root;
    Assert.Multiple(() => {
      Assert.That(root.Name, Is.EqualTo(DesignDocument.RootName));
      Assert.That(root.Text, Is.EqualTo("Editor"));
      Assert.That(root.Children.Select(c => c.Text), Is.EqualTo(new[] { "panel1 : Panel", "button1 : Button", "label1 : Label" }));
      Assert.That(outline.Tray.Select(c => c.Name), Is.EqualTo(new[] { "timer1" }));
    });
  }

  [Test]
  public void Given_NestedControls_When_Outlined_Then_TheyNest() {
    var root = Outline(InspectorSamples.Docked).Root;
    var top = root.Children.Single(c => c.Name == "top");
    Assert.That(top.Children.Select(c => c.Name), Is.EqualTo(new[] { "ok" }));
  }

  [Test]
  public void Given_AButtonDraggedOntoAPanel_When_Reparented_Then_ItIsAddedToThePanelInOneUndoStep() {
    var outline = Outline(InspectorSamples.Editor);
    var history = outline.Surface.History;

    Assert.That(outline.Reparent("button1", "panel1"), Is.True);

    Assert.Multiple(() => {
      Assert.That(history.Text, Does.Contain("this.panel1.Controls.Add(this.button1);"));
      Assert.That(history.Text, Does.Not.Contain("this.Controls.Add(this.button1);"));
      Assert.That(outline.Root.Children.Single(c => c.Name == "panel1").Children.Select(c => c.Name), Is.EqualTo(new[] { "button1" }));
      Assert.That(outline.Surface.Selection.Primary, Is.EqualTo("button1"));
    });

    history.Undo();
    Assert.That(history.Text, Is.EqualTo(InspectorSamples.Editor));
  }

  [Test]
  public void Given_AButtonInAPanel_When_MovedBackToTheForm_Then_ItIsAddedToTheForm() {
    var outline = Outline(InspectorSamples.Docked);
    Assert.That(outline.Reparent("ok", DesignDocument.RootName), Is.True);
    Assert.That(outline.Surface.History.Text, Does.Contain("this.Controls.Add(this.ok);"));
    Assert.That(outline.Surface.History.Text, Does.Not.Contain("this.top.Controls.Add(this.ok);"));
  }

  [TestCase("button1", "button1", TestName = "Into itself")]
  [TestCase("top", "ok", TestName = "Into a non-container")]
  [TestCase("button1", "label1", TestName = "Into a label")]
  [TestCase("timer1", "panel1", TestName = "A tray component")]
  [TestCase("this", "panel1", TestName = "The form")]
  [TestCase("nosuch", "panel1", TestName = "An unknown component")]
  [TestCase("button1", "nosuch", TestName = "An unknown container")]
  public void Given_AnInvalidTarget_When_Reparenting_Then_RefusedAndNothingChanges(string name, string parent) {
    var outline = Outline(name is "top" ? InspectorSamples.Docked : InspectorSamples.Editor);
    Assert.Multiple(() => {
      Assert.That(outline.CanReparent(name, parent), Is.False);
      Assert.That(outline.Reparent(name, parent), Is.False);
      Assert.That(outline.Surface.History.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_APanelInAPanel_When_TheOuterIsDroppedIntoTheInner_Then_Refused() {
    var outline = Outline(InspectorSamples.Editor);
    outline.Surface.History.Execute("Add", d => d.AddComponent("inner", "Panel", "panel1"));
    Assert.That(outline.CanReparent("panel1", "inner"), Is.False);
  }

  [Test]
  public void Given_TheCurrentParent_When_Reparenting_Then_NothingChanges() {
    var outline = Outline(InspectorSamples.Editor);
    Assert.That(outline.Reparent("button1", DesignDocument.RootName), Is.False);
    Assert.That(outline.Surface.History.CanUndo, Is.False);
  }
}
