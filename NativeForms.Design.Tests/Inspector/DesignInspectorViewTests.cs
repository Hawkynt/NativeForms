namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#113: the thin hosts show the inspector's rows and the outline, and keep the selection in step.</summary>
[TestFixture]
internal sealed class DesignInspectorViewTests {
  [Test]
  public void Given_InspectorView_When_TheSelectionChanges_Then_BothGridsShowTheRows() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode);
    var view = new DesignInspectorView(inspector);
    inspector.Surface.Selection.Set("button1");
    Assert.Multiple(() => {
      Assert.That(view.TabPages.Count, Is.EqualTo(4));
      Assert.That(view.TabPages[2].Text, Is.EqualTo("Spacing"));
      Assert.That(view.TabPages[3].Text, Is.EqualTo("Anchor & Dock"));
      Assert.That(view.Properties.Rows, Is.EqualTo(inspector.PropertyRows));
      Assert.That(view.Events.Rows, Is.EqualTo(inspector.EventRows));
    });
  }

  [Test]
  public void Given_ASelectedRow_When_TheRowsAreRebuilt_Then_TheSameRowStaysSelected() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1");
    var view = new DesignInspectorView(inspector);
    view.Properties.SelectedRow = view.Properties.Rows.Row("Text");
    view.Properties.SelectedRow.Set!("Save");
    Assert.That(view.Properties.SelectedRow?.Name, Is.EqualTo("Text"));
  }

  [Test]
  public void Given_AnEventRow_When_Activated_Then_TheHandlerIsCreatedAndAnnounced() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, InspectorSamples.EditorCode, "button1");
    var view = new DesignInspectorView(inspector);
    string? announced = null;
    view.HandlerActivated += (_, name) => announced = name;

    Assert.That(view.ActivateEvent("Click"), Is.EqualTo("button1_Click"));
    Assert.That(announced, Is.EqualTo("button1_Click"));
  }

  [Test]
  public void Given_SeveralSelected_When_AnEventIsActivated_Then_NothingHappens() {
    var inspector = InspectorSamples.Inspector(InspectorSamples.Editor, null, "button1", "label1");
    var view = new DesignInspectorView(inspector);
    var announced = false;
    view.HandlerActivated += (_, _) => announced = true;
    Assert.Multiple(() => {
      Assert.That(view.ActivateEvent("Click"), Is.Null);
      Assert.That(announced, Is.False);
    });
  }

  [Test]
  public void Given_OutlineView_When_Shown_Then_TheTreeMirrorsTheOutlineAndTheSelection() {
    var outline = new DesignOutline(InspectorSamples.Surface(InspectorSamples.Editor));
    var view = new DesignOutlineView(outline);
    outline.Surface.Selection.Set("label1");
    Assert.Multiple(() => {
      Assert.That(view.Nodes.Count, Is.EqualTo(2), "the form and the timer");
      Assert.That(view.Nodes[0].Nodes.Count, Is.EqualTo(3));
      Assert.That(view.SelectedNode?.Tag, Is.EqualTo("label1"));
    });
  }

  [Test]
  public void Given_OutlineView_When_ANodeIsSelected_Then_TheSurfaceSelectsTheComponent() {
    var outline = new DesignOutline(InspectorSamples.Surface(InspectorSamples.Editor));
    var view = new DesignOutlineView(outline);
    view.SelectedNode = view.FindNode("button1");
    Assert.That(outline.Surface.Selection.Primary, Is.EqualTo("button1"));
  }

  [TestCase(TreeViewDropLocation.Onto, "panel1")]
  [TestCase(TreeViewDropLocation.Above, "this")]
  [TestCase(TreeViewDropLocation.Below, "this")]
  public void Given_ADrop_When_Resolved_Then_OntoMeansIntoTheTargetAndBesideMeansIntoItsParent(TreeViewDropLocation location, string expected) {
    var outline = new DesignOutline(InspectorSamples.Surface(InspectorSamples.Editor));
    var view = new DesignOutlineView(outline);
    var e = new TreeNodeDragEventArgs(view.FindNode("button1")!, view.FindNode("panel1"), location);
    Assert.That(view.DropParent(e), Is.EqualTo(expected));
  }

  [Test]
  public void Given_ADropPastTheLastRow_When_Resolved_Then_NoParent() {
    var view = new DesignOutlineView(new DesignOutline(InspectorSamples.Surface(InspectorSamples.Editor)));
    Assert.That(view.DropParent(new(view.FindNode("button1")!, null, TreeViewDropLocation.Below)), Is.Null);
  }

  [Test]
  public void Given_SurfaceView_When_AComponentIsDoubleClicked_Then_TheEventIsRaised() {
    var view = new DesignSurfaceView(InspectorSamples.Surface(InspectorSamples.Editor));
    var raised = 0;
    view.ComponentDoubleClick += (_, _) => ++raised;
    view.Surface.Selection.Set("button1");
    view.PerformComponentDoubleClick();
    Assert.That(raised, Is.EqualTo(1));
  }
}
