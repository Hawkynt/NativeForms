using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#112: the acceptance scenarios of the design surface, driven headlessly through pointer and key input.</summary>
[TestFixture]
internal sealed class DesignSurfaceTests {
  private const string Root = DesignDocument.RootName;

  private static DesignValue? Property(DesignSurface surface, string component, string property)
    => surface.History.Document.FindComponent(component)!.Properties.LastOrDefault(p => p.Name == property)?.Value;

  private static void Drag(DesignSurface surface, Point from, Point to, KeyModifiers modifiers = KeyModifiers.None) {
    surface.MouseDown(from, MouseButtons.Left, modifiers);
    surface.MouseMove(new((from.X + to.X) / 2, (from.Y + to.Y) / 2));
    surface.MouseMove(to);
    surface.MouseUp(to);
  }

  // --- Given a new surface ---------------------------------------------------------------------------

  [Test]
  public void Given_NewSurface_When_Opened_Then_TheFormIsSelectedAndTheSceneShown() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    Assert.Multiple(() => {
      Assert.That(surface.Selection.Names, Is.EqualTo(new[] { Root }));
      Assert.That(surface.Scene.Find("button1"), Is.Not.Null);
      Assert.That(surface.IsDragging, Is.False);
    });
  }

  // --- Selection by pointer ----------------------------------------------------------------------------

  [Test]
  public void Given_Click_When_OnAControl_Then_ItIsSelected() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.MouseDown(new(30, 30), MouseButtons.Left, KeyModifiers.None);
    surface.MouseUp(new(30, 30));
    Assert.That(surface.Selection.Names, Is.EqualTo(new[] { "button1" }));
  }

  [Test]
  public void Given_ShiftAndCtrlClicks_When_Made_Then_TheSelectionGrowsAndShrinks() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.MouseDown(new(30, 30), MouseButtons.Left, KeyModifiers.None);
    surface.MouseUp(new(30, 30));
    surface.MouseDown(new(45, 105), MouseButtons.Left, KeyModifiers.Shift);
    surface.MouseUp(new(45, 105));
    Assert.That(surface.Selection.Names, Is.EqualTo(new[] { "label1", "button1" }));

    surface.MouseDown(new(30, 30), MouseButtons.Left, KeyModifiers.Control);
    surface.MouseUp(new(30, 30));
    Assert.That(surface.Selection.Names, Is.EqualTo(new[] { "label1" }));
  }

  [Test]
  public void Given_ClickOnTheFormsEmptyArea_When_Made_Then_TheFormIsSelected() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set("button1");
    surface.MouseDown(new(5, 5), MouseButtons.Left, KeyModifiers.None);
    surface.MouseUp(new(5, 5));
    Assert.That(surface.Selection.Names, Is.EqualTo(new[] { Root }));
  }

  [Test]
  public void Given_ClickOffTheForm_When_Made_Then_NotHandledAndTheSelectionStays() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set("button1");
    Assert.Multiple(() => {
      Assert.That(surface.MouseDown(new(-10, -10), MouseButtons.Left, KeyModifiers.None), Is.False);
      Assert.That(surface.Selection.Primary, Is.EqualTo("button1"));
    });
  }

  [Test]
  public void Given_RightClickOnAnUnselectedControl_When_Made_Then_ItIsSelectedButNothingMoves() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.MouseDown(new(30, 30), MouseButtons.Right, KeyModifiers.None);
    surface.MouseMove(new(60, 30));
    surface.MouseUp(new(60, 30));
    Assert.Multiple(() => {
      Assert.That(surface.Selection.Primary, Is.EqualTo("button1"));
      Assert.That(surface.History.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_RubberBand_When_DraggedOverControls_Then_TheyAreSelected() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.MouseDown(new(5, 5), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(100, 130));
    Assert.That(surface.RubberBand, Is.EqualTo(Rectangle.FromLTRB(5, 5, 100, 130)));

    surface.MouseUp(new(100, 130));
    Assert.Multiple(() => {
      Assert.That(surface.Selection.Names, Is.EquivalentTo(new[] { "button1", "label1" }));
      Assert.That(surface.RubberBand, Is.EqualTo(Rectangle.Empty));
      Assert.That(surface.History.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_RubberBandOverNothing_When_Released_Then_TheFormStaysSelected() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    Drag(surface, new(5, 200), new(30, 250));
    Assert.That(surface.Selection.Names, Is.EqualTo(new[] { Root }));
  }

  // --- Move ----------------------------------------------------------------------------------------------

  [Test]
  public void Given_ButtonDragged10PxRight_When_Released_Then_LocationXGrowsBy10AndOneUndoRestoresIt() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);

    Drag(surface, new(30, 30), new(40, 30));

    Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(30, 20)));
    Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(30, 20)));

    surface.Undo();

    Assert.Multiple(() => {
      Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(20, 20)));
      Assert.That(surface.History.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));
      Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(20, 20)));
      Assert.That(surface.History.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_Drag_When_InProgress_Then_TheLiveControlFollowsButTheDocumentWaitsForTheRelease() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.MouseDown(new(30, 30), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(40, 30));

    Assert.Multiple(() => {
      Assert.That(surface.IsDragging, Is.True);
      Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(30, 20)));
      Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(20, 20)));
    });
  }

  [Test]
  public void Given_DragWithManySteps_When_Released_Then_OneUndoStep() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.MouseDown(new(30, 30), MouseButtons.Left, KeyModifiers.None);
    for (var x = 31; x <= 50; ++x)
      surface.MouseMove(new(x, 30));
    surface.MouseUp(new(50, 30));

    surface.Undo();

    Assert.That(surface.History.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));
  }

  [TestCase(2)]
  [TestCase(-2)]
  public void Given_MoveBelowTheDragThreshold_When_Released_Then_NothingChanges(int dx) {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    Drag(surface, new(30, 30), new(30 + dx, 30));
    Assert.That(surface.History.CanUndo, Is.False);
  }

  [Test]
  public void Given_MoveAtTheDragThreshold_When_Released_Then_ItMoves() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.LayoutMode = DesignLayoutMode.None;
    Drag(surface, new(30, 30), new(30 + DesignSurface.DragThreshold, 30));
    Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(20 + DesignSurface.DragThreshold, 20)));
  }

  [Test]
  public void Given_TwoSelectedControls_When_OneIsDragged_Then_BothMoveInOneStep() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set(["button1", "label1"]);
    Drag(surface, new(30, 30), new(30, 40));

    Assert.Multiple(() => {
      Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(20, 30)));
      Assert.That(Property(surface, "label1", "Location"), Is.EqualTo(DesignValue.Point(40, 110)));
    });
    surface.Undo();
    Assert.That(surface.History.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));
  }

  [Test]
  public void Given_EdgeWithin4PxOfASiblingsEdge_When_Dragged_Then_ItSnapsAndASnapLineShows() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.MouseDown(new(50, 110), MouseButtons.Left, KeyModifiers.None);  // label1, left edge 40
    surface.MouseMove(new(40, 110));
    surface.MouseMove(new(33, 110));                                        // left edge would be 23; button1's is 20

    Assert.That(surface.Scene.Find("label1")!.Left, Is.EqualTo(20));
    Assert.That(surface.SnapLines, Has.Some.Matches<SnapLine>(l => l.Vertical && l.Position == 20));

    surface.MouseUp(new(33, 110));
    Assert.Multiple(() => {
      Assert.That(Property(surface, "label1", "Location"), Is.EqualTo(DesignValue.Point(20, 100)));
      Assert.That(surface.SnapLines, Is.Empty);
    });
  }

  [Test]
  public void Given_EdgeFartherThan4Px_When_Dragged_Then_NoSnap() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    Drag(surface, new(50, 110), new(35, 110));                               // left edge 25
    Assert.That(Property(surface, "label1", "Location"), Is.EqualTo(DesignValue.Point(25, 100)));
  }

  [Test]
  public void Given_SnapToGrid_When_Dragged_Then_TheLocationLandsOnTheGrid() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.LayoutMode = DesignLayoutMode.SnapToGrid;
    Drag(surface, new(30, 30), new(41, 35));                                 // 31,25 → 32,24
    Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(32, 24)));
  }

  [Test]
  public void Given_DockedControl_When_Dragged_Then_ItDoesNotMove() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Docked);
    Drag(surface, new(10, 100), new(40, 120));
    Assert.That(surface.History.CanUndo, Is.False);
  }

  [Test]
  public void Given_ChildOfASelectedContainer_When_BothAreDragged_Then_OnlyTheContainerMoves() {
    var surface = SurfaceSamples.Surface(Samples.ToLf(Samples.WinForms).Replace("this.panel1.Dock = System.Windows.Forms.DockStyle.Fill;\n", ""));
    surface.LayoutMode = DesignLayoutMode.None;
    surface.Selection.Set(["panel1", "button1"]);
    Drag(surface, new(100, 100), new(110, 100));
    Assert.Multiple(() => {
      Assert.That(Property(surface, "panel1", "Location"), Is.EqualTo(DesignValue.Point(10, 0)));
      Assert.That(Property(surface, "button1", "Location")!.Code, Is.EqualTo("new System.Drawing.Point(197, 226)"));
    });
  }

  [Test]
  public void Given_SelectedContainer_When_ItsGlyphIsDragged_Then_TheContainerMoves() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.LayoutMode = DesignLayoutMode.None;
    surface.Selection.Set("panel1");
    var glyph = surface.ContainerGlyph;
    Assert.That(glyph.IsEmpty, Is.False);

    var from = new Point(glyph.X + 2, glyph.Y + 2);
    Drag(surface, from, new(from.X, from.Y + 20));

    Assert.That(Property(surface, "panel1", "Location"), Is.EqualTo(DesignValue.Point(200, 40)));
  }

  [Test]
  public void Given_DragInProgress_When_Escaped_Then_TheLiveControlIsBackAndNothingIsWritten() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.MouseDown(new(30, 30), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(60, 30));

    Assert.That(surface.KeyDown(Keys.Escape, KeyModifiers.None), Is.True);
    surface.MouseUp(new(60, 30));

    Assert.Multiple(() => {
      Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(20, 20)));
      Assert.That(surface.History.CanUndo, Is.False);
    });
  }

  [Test]
  public void Given_LocationWrittenByOpaqueCode_When_Moved_Then_RefusedWithAReasonAndNothingChanges() {
    var text = SurfaceSamples.Editor.Replace("this.button1.Location = new Point(20, 20);", "this.button1.Location = Layout.Origin;");
    var surface = SurfaceSamples.Surface(text);
    surface.Selection.Set("button1");

    surface.KeyDown(Keys.Right, KeyModifiers.None);

    Assert.Multiple(() => {
      Assert.That(surface.LastError, Does.Contain("read-only"));
      Assert.That(surface.History.Document.Write(), Is.EqualTo(text));
    });
  }

  // --- Resize --------------------------------------------------------------------------------------------

  [Test]
  public void Given_BottomRightGrip_When_Dragged_Then_TheSizeGrowsAndTheLocationStays() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set("button1");
    Drag(surface, new(95, 43), new(105, 53));

    Assert.Multiple(() => {
      Assert.That(Property(surface, "button1", "Size"), Is.EqualTo(DesignValue.Size(85, 33)));
      Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(20, 20)));
    });
    surface.Undo();
    Assert.That(surface.History.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));
  }

  [Test]
  public void Given_LeftGrip_When_Dragged_Then_LocationAndSizeChange() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.LayoutMode = DesignLayoutMode.None;
    surface.Selection.Set("button1");
    Drag(surface, new(20, 31), new(30, 31));

    Assert.Multiple(() => {
      Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(30, 20)));
      Assert.That(Property(surface, "button1", "Size"), Is.EqualTo(DesignValue.Size(65, 23)));
    });
  }

  [Test]
  public void Given_ResizedEdgeNearASibling_When_Dragged_Then_ItSnaps() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set("label1");
    Drag(surface, new(90, 110), new(97, 110));                               // right edge 97, button1's is 95
    Assert.That(Property(surface, "label1", "Size"), Is.EqualTo(DesignValue.Size(55, 20)));
  }

  [Test]
  public void Given_FormGrip_When_Dragged_Then_TheClientSizeChanges() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    Drag(surface, new(400, 300), new(420, 310));
    Assert.That(Property(surface, Root, "ClientSize"), Is.EqualTo(DesignValue.Size(420, 310)));
    Assert.That(surface.Scene.Root.Size, Is.EqualTo(new Size(420, 310)));
  }

  [Test]
  public void Given_FormSizedBySize_When_Resized_Then_SizeIsWritten() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("this.ClientSize", "this.Size"));
    Drag(surface, new(400, 300), new(420, 300));
    Assert.That(Property(surface, Root, "Size"), Is.EqualTo(DesignValue.Size(420, 300)));
  }

  [Test]
  public void Given_DockedControl_When_Selected_Then_GripsThatWouldFightTheDockAreDisabled() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Docked);
    Assert.Multiple(() => {
      Assert.That(surface.GripsOf("top").Where(g => g.Enabled).Select(g => g.Kind), Is.EqualTo(new[] { GripKind.Bottom }));
      Assert.That(surface.GripsOf("fill").Any(g => g.Enabled), Is.False);
      Assert.That(surface.GripsOf("ok").All(g => g.Enabled), Is.True);
      Assert.That(surface.GripsOf("nosuch"), Is.Empty);
    });
  }

  [Test]
  public void Given_DockedTopPanel_When_ItsBottomGripIsDragged_Then_ItsHeightChanges() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Docked);
    surface.Selection.Set("top");
    Drag(surface, new(150, 40), new(150, 60));
    Assert.That(Property(surface, "top", "Size"), Is.EqualTo(DesignValue.Size(300, 60)));
    Assert.That(surface.Scene.Find("fill")!.Bounds, Is.EqualTo(new Rectangle(0, 60, 300, 140)));
  }

  [Test]
  public void Given_DisabledGripOfAFilledPanel_When_Pressed_Then_ItIsAMoveAttemptThatDoesNothing() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Docked);
    surface.Selection.Set("fill");
    Drag(surface, new(300, 200), new(320, 220));
    Assert.That(surface.History.CanUndo, Is.False);
  }

  // --- Keyboard --------------------------------------------------------------------------------------------

  [Test]
  public void Given_ArrowKeys_When_Pressed_Then_OnePixelStepsAndTheRunIsOneUndo() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set("button1");
    surface.KeyDown(Keys.Right, KeyModifiers.None);
    surface.KeyDown(Keys.Right, KeyModifiers.None);
    surface.KeyDown(Keys.Down, KeyModifiers.None);
    Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(22, 21)));

    surface.KeyDown(Keys.Z, KeyModifiers.Control);
    Assert.That(surface.History.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));

    surface.KeyDown(Keys.Y, KeyModifiers.Control);
    Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(22, 21)));
  }

  [Test]
  public void Given_CtrlArrow_When_Pressed_Then_TheNextGridLine() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set("button1");
    surface.KeyDown(Keys.Right, KeyModifiers.Control);
    surface.KeyDown(Keys.Up, KeyModifiers.Control);
    Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(24, 16)));
  }

  [Test]
  public void Given_ShiftArrows_When_Pressed_Then_TheSizeChanges() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set("button1");
    surface.KeyDown(Keys.Right, KeyModifiers.Shift);
    surface.KeyDown(Keys.Up, KeyModifiers.Shift);
    Assert.That(Property(surface, "button1", "Size"), Is.EqualTo(DesignValue.Size(76, 22)));

    surface.KeyDown(Keys.Right, KeyModifiers.Shift | KeyModifiers.Control);   // right edge 96 → 104
    Assert.That(Property(surface, "button1", "Size"), Is.EqualTo(DesignValue.Size(84, 22)));
  }

  [Test]
  public void Given_OnePixelWide_When_ShrunkByShiftArrow_Then_ItStaysOnePixel() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("new Size(75, 23)", "new Size(1, 23)"));
    surface.Selection.Set("button1");
    Assert.That(surface.KeyDown(Keys.Left, KeyModifiers.Shift), Is.False);
  }

  [Test]
  public void Given_TheForm_When_ArrowKeysArePressed_Then_ItDoesNotMoveButShiftArrowsResizeIt() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    Assert.That(surface.KeyDown(Keys.Right, KeyModifiers.None), Is.False);
    Assert.That(surface.KeyDown(Keys.Right, KeyModifiers.Shift), Is.True);
    Assert.That(Property(surface, Root, "ClientSize"), Is.EqualTo(DesignValue.Size(401, 300)));
  }

  [Test]
  public void Given_DockedTopPanel_When_ShiftArrowsArePressed_Then_OnlyItsHeightCanChange() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Docked);
    surface.Selection.Set("top");
    Assert.Multiple(() => {
      Assert.That(surface.KeyDown(Keys.Right, KeyModifiers.Shift), Is.False);
      Assert.That(surface.KeyDown(Keys.Down, KeyModifiers.Shift), Is.True);
      Assert.That(Property(surface, "top", "Size"), Is.EqualTo(DesignValue.Size(300, 41)));
    });
  }

  [Test]
  public void Given_Escape_When_AChildIsSelected_Then_ItsContainerIsSelected() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Docked);
    surface.Selection.Set("ok");
    Assert.That(surface.KeyDown(Keys.Escape, KeyModifiers.None), Is.True);
    Assert.That(surface.Selection.Primary, Is.EqualTo("top"));
    surface.KeyDown(Keys.Escape, KeyModifiers.None);
    Assert.That(surface.Selection.Primary, Is.EqualTo(Root));
    Assert.That(surface.KeyDown(Keys.Escape, KeyModifiers.None), Is.False);
  }

  [Test]
  public void Given_UnknownKey_When_Pressed_Then_NotHandled()
    => Assert.That(SurfaceSamples.Surface(SurfaceSamples.Editor).KeyDown(Keys.A, KeyModifiers.None), Is.False);

  [Test]
  public void Given_NothingToUndo_When_CtrlZ_Then_NotHandled()
    => Assert.That(SurfaceSamples.Surface(SurfaceSamples.Editor).KeyDown(Keys.Z, KeyModifiers.Control), Is.False);

  // --- Delete ------------------------------------------------------------------------------------------------

  [Test]
  public void Given_SelectedControls_When_Deleted_Then_GoneInOneStepAndTheFormIsSelected() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set(["button1", "label1"]);

    Assert.That(surface.KeyDown(Keys.Delete, KeyModifiers.None), Is.True);

    Assert.Multiple(() => {
      Assert.That(surface.History.Document.FindComponent("button1"), Is.Null);
      Assert.That(surface.Scene.Find("label1"), Is.Null);
      Assert.That(surface.Selection.Names, Is.EqualTo(new[] { Root }));
    });
    surface.Undo();
    Assert.That(surface.History.Document.Write(), Is.EqualTo(SurfaceSamples.Editor));
  }

  [Test]
  public void Given_OnlyTheForm_When_Deleted_Then_Nothing()
    => Assert.That(SurfaceSamples.Surface(SurfaceSamples.Editor).DeleteSelection(), Is.False);

  [Test]
  public void Given_SelectionOfARemovedComponent_When_Undone_Then_ItIsDropped() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    var name = surface.Drop("CheckBox", new(300, 200));
    Assert.That(surface.Selection.Primary, Is.EqualTo(name));
    surface.Undo();
    Assert.That(surface.Selection.Names, Is.EqualTo(new[] { Root }));
  }

  // --- Toolbox drop ---------------------------------------------------------------------------------------------

  [Test]
  public void Given_DropIntoAPanel_When_Written_Then_TheControlIsInThePanelsControls() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.PanelOnly);

    var name = surface.Drop("Button", new(60, 65));

    Assert.Multiple(() => {
      Assert.That(name, Is.EqualTo("button1"));
      Assert.That(surface.History.Document.FindComponent("button1")!.Parent!.Name, Is.EqualTo("panel1"));
      Assert.That(surface.History.Document.Write(), Does.Contain("this.panel1.Controls.Add(this.button1);"));
      Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(10, 15)));
      Assert.That(Property(surface, "button1", "Name"), Is.EqualTo(DesignValue.String("button1")));
      Assert.That(surface.Scene.ParentOf("button1"), Is.EqualTo("panel1"));
      Assert.That(surface.Selection.Names, Is.EqualTo(new[] { "button1" }));
    });
  }

  [Test]
  public void Given_DropOnTheForm_When_TheTypeHasNoSizeOfItsOwn_Then_TheFormHoldsItAtTheDropSize() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.PanelOnly);
    surface.Drop("Button", new(200, 20));

    Assert.Multiple(() => {
      Assert.That(surface.History.Document.Write(), Does.Contain("this.Controls.Add(this.button1);"));
      Assert.That(Property(surface, "button1", "Size"), Is.EqualTo(DesignValue.Size(DesignSurface.DropSize.Width, DesignSurface.DropSize.Height)));
      Assert.That(surface.Scene.Find("button1")!.Size, Is.EqualTo(DesignSurface.DropSize));
    });
  }

  [Test]
  public void Given_AProjectTypeNamedLikeAToolkitType_When_BothAreDropped_Then_TheProjectsIsWrittenWithItsNamespaceAndBothResolve() {
    var acme = new ComponentModel.DesignerTypeInfo("Acme.Button", typeof(Button), "App", "Button", true, static () => new Button(), [], []);
    var catalog = ComponentModel.DesignerCatalog.Combine(ToolkitCatalog.Catalog, new([acme], []));
    var surface = new DesignSurface(SurfaceSamples.History(SurfaceSamples.PanelOnly), catalog);

    Assert.That(surface.Drop("Acme.Button", new(200, 20)), Is.EqualTo("button1"));
    Assert.That(surface.Drop("Hawkynt.NativeForms.Button", new(200, 60)), Is.EqualTo("button2"));

    var text = surface.History.Document.Write();
    Assert.Multiple(() => {
      Assert.That(text, Does.Contain("this.button1 = new Acme.Button();"));
      Assert.That(text, Does.Contain("this.button2 = new Button();"));
      Assert.That(surface.Scene.Find("button1"), Is.TypeOf<Button>());
      Assert.That(surface.Scene.Find("button2"), Is.TypeOf<Button>(), "a simple name another catalogued type shares is still the toolkit's");
    });
  }

  [Test]
  public void Given_TwoDrops_When_Named_Then_UniqueNamesAndOneUndoEach() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.PanelOnly);
    Assert.That(surface.Drop("Button", new(200, 20)), Is.EqualTo("button1"));
    Assert.That(surface.Drop("Button", new(200, 60)), Is.EqualTo("button2"));

    surface.Undo();
    surface.Undo();

    Assert.That(surface.History.Document.Write(), Is.EqualTo(SurfaceSamples.PanelOnly));
  }

  [Test]
  public void Given_NonVisualComponent_When_Dropped_Then_ItGoesToTheTray() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.PanelOnly);
    var name = surface.Drop("Timer", new(60, 65));

    Assert.Multiple(() => {
      Assert.That(name, Is.EqualTo("timer1"));
      Assert.That(surface.History.Document.FindComponent("timer1")!.Parent, Is.Null);
      Assert.That(surface.Scene.Tray.Select(c => c.Name), Is.EqualTo(new[] { "timer1" }));
    });
  }

  [Test]
  public void Given_SnapToGrid_When_Dropped_Then_TheLocationIsOnTheGrid() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.PanelOnly);
    surface.LayoutMode = DesignLayoutMode.SnapToGrid;
    surface.Drop("Button", new(203, 21));
    Assert.That(Property(surface, "button1", "Location"), Is.EqualTo(DesignValue.Point(200, 24)));
  }

  [TestCase("NoSuchControl", 60, 65)]
  [TestCase("Button", -5, 10)]
  [TestCase("Button", 300, 10)]
  public void Given_UnknownTypeOrAPointOffTheForm_When_Dropped_Then_Refused(string type, int x, int y) {
    var surface = SurfaceSamples.Surface(SurfaceSamples.PanelOnly);
    Assert.Multiple(() => {
      Assert.That(surface.Drop(type, new(x, y)), Is.Null);
      Assert.That(surface.History.CanUndo, Is.False);
    });
  }

  // --- Events ------------------------------------------------------------------------------------------------------

  [Test]
  public void Given_Commit_When_Made_Then_TheSceneIsReplacedAndBothEventsFire() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    var scene = surface.Scene;
    int scenes = 0, adorners = 0;
    surface.SceneChanged += (_, _) => ++scenes;
    surface.AdornersChanged += (_, _) => ++adorners;
    surface.Selection.Set("button1");
    surface.KeyDown(Keys.Right, KeyModifiers.None);

    Assert.Multiple(() => {
      Assert.That(surface.Scene, Is.Not.SameAs(scene));
      Assert.That(scenes, Is.EqualTo(1));
      Assert.That(adorners, Is.GreaterThanOrEqualTo(2));
    });
  }

  [Test]
  public void Given_Null_When_Constructed_Then_Refused() {
    Assert.Multiple(() => {
      Assert.Throws<ArgumentNullException>(() => _ = new DesignSurface(null!, ToolkitCatalog.Catalog));
      Assert.Throws<ArgumentNullException>(() => _ = new DesignSurface(SurfaceSamples.History(SurfaceSamples.Editor), null!));
    });
  }
}
