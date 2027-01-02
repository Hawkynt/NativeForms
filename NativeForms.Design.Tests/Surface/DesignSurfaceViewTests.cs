using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#112: the thin host shows the live form, places the adorners and hands drops to the surface.</summary>
[TestFixture]
internal sealed class DesignSurfaceViewTests {
  private static Rectangle InView(Rectangle surface) => new(surface.X + DesignSurfaceView.FormOffset.X, surface.Y + DesignSurfaceView.FormOffset.Y, surface.Width, surface.Height);

  [Test]
  public void Given_View_When_Shown_Then_TheLiveFormSitsAtTheOffset() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    Assert.Multiple(() => {
      Assert.That(view.Controls.Contains(view.Surface.Scene.Root), Is.True);
      Assert.That(view.Surface.Scene.Root.Location, Is.EqualTo(DesignSurfaceView.FormOffset));
    });
  }

  [Test]
  public void Design_buttons_accept_press_and_drag_before_activation_without_changing_the_form_file() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    var text = surface.History.Text;
    _ = new DesignSurfaceView(surface);
    var button = surface.Scene.Find("button1")!;
    Assert.That(button.UseNativeWidget, Is.False, "native buttons expose click but no drag start");
    Assert.That(surface.History.Text, Is.EqualTo(text));
  }

  [Test]
  public void The_surface_itself_can_keep_keyboard_focus_across_component_rebuilds() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    Assert.That(view.TabStop, Is.True);
    view.Surface.Selection.Set("button1");
    view.Surface.KeyDown(Keys.Left, KeyModifiers.Shift);
    Assert.That(view.Surface.KeyDown(Keys.Tab, KeyModifiers.None), Is.True);
    Assert.That(view.Surface.Selection.Primary, Is.EqualTo("label1"));
  }

  [Test]
  public void Given_SelectedButton_When_Arranged_Then_EightPrimaryGripsAndAFrameOverIt() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    view.Surface.Selection.Set("button1");
    var adorners = view.Adorners.ToList();
    var expected = view.Surface.GripsOf("button1").Select(g => InView(g.Bounds));

    Assert.Multiple(() => {
      Assert.That(adorners.Where(a => a.Kind == AdornerKind.PrimaryGrip).Select(a => a.Bounds), Is.EquivalentTo(expected));
      Assert.That(adorners.Count(a => a.Kind == AdornerKind.Frame), Is.EqualTo(4));
    });
  }

  [Test]
  public void Given_TwoSelected_When_Arranged_Then_TheSecondaryHasSecondaryGrips() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    view.Surface.Selection.Set(["button1", "label1"]);
    var adorners = view.Adorners.ToList();
    Assert.Multiple(() => {
      Assert.That(adorners.Count(a => a.Kind == AdornerKind.PrimaryGrip), Is.EqualTo(8));
      Assert.That(adorners.Count(a => a.Kind == AdornerKind.SecondaryGrip), Is.EqualTo(8));
      var frames = adorners.Where(a => a.Kind == AdornerKind.Frame).Select(a => Math.Min(a.Bounds.Width, a.Bounds.Height));
      Assert.That(frames, Is.EqualTo(new[] { 2, 2, 2, 2, 1, 1, 1, 1 }));
    });
  }

  [Test]
  public void Given_DockedPanel_When_Selected_Then_DisabledGripsAreShownAsSuch() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Docked));
    view.Surface.Selection.Set("top");
    var adorners = view.Adorners.ToList();
    Assert.Multiple(() => {
      Assert.That(adorners.Count(a => a.Kind == AdornerKind.PrimaryGrip), Is.EqualTo(1));
      Assert.That(adorners.Count(a => a.Kind == AdornerKind.DisabledGrip), Is.EqualTo(7));
      Assert.That(adorners.Count(a => a.Kind == AdornerKind.ContainerGlyph), Is.Zero, "a docked container cannot be moved");
    });
  }

  [Test]
  public void Given_SelectedContainer_When_Arranged_Then_ItsGlyphShows() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    view.Surface.Selection.Set("panel1");
    Assert.That(view.Adorners.Where(a => a.Kind == AdornerKind.ContainerGlyph).Select(a => a.Bounds), Is.EqualTo(new[] { InView(view.Surface.ContainerGlyph) }));
  }

  [Test]
  public void Given_DragNearASibling_When_InProgress_Then_TheSnapLineIsShownAndGoesOnRelease() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    view.Surface.MouseDown(new(50, 110), MouseButtons.Left, KeyModifiers.None);
    view.Surface.MouseMove(new(33, 110));
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.SnapLine && a.Bounds.X == 20 + DesignSurfaceView.FormOffset.X), Is.True);

    view.Surface.MouseUp(new(33, 110));
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.SnapLine), Is.False);
  }

  [Test]
  public void Given_RubberBand_When_Dragged_Then_ItsFourEdgesShow() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    view.Surface.MouseDown(new(5, 200), MouseButtons.Left, KeyModifiers.None);
    view.Surface.MouseMove(new(60, 260));
    Assert.That(view.Adorners.Count(a => a.Kind == AdornerKind.RubberBand), Is.EqualTo(4));
  }

  [Test]
  public void Given_Commit_When_TheSceneIsRebuilt_Then_TheNewFormReplacesTheOld() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    var old = view.Surface.Scene.Root;
    view.Surface.Selection.Set("button1");
    view.Surface.KeyDown(Keys.Right, KeyModifiers.None);
    Assert.Multiple(() => {
      Assert.That(view.Controls.Contains(old), Is.False);
      Assert.That(view.Controls.Contains(view.Surface.Scene.Root), Is.True);
      Assert.That(view.Adorners.Count(a => a.Kind == AdornerKind.PrimaryGrip), Is.EqualTo(8));
    });
  }

  [Test]
  public void Given_NonVisualComponents_When_Shown_Then_TheTrayListsThemBelowTheForm() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.Editor));
    Assert.Multiple(() => {
      Assert.That(view.TrayItems.Select(l => l.Text), Is.EqualTo(new[] { "timer1" }));
      Assert.That(view.TrayItems[0].Top, Is.GreaterThan(DesignSurfaceView.FormOffset.Y + 300));
    });
  }

  [Test]
  public void Given_ToolboxDrop_When_AtAViewPoint_Then_TheSurfaceGetsItInSurfaceCoordinates() {
    var view = new DesignSurfaceView(SurfaceSamples.Surface(SurfaceSamples.PanelOnly));
    var name = view.DropToolboxItem("Button", new(60 + DesignSurfaceView.FormOffset.X, 65 + DesignSurfaceView.FormOffset.Y));
    Assert.Multiple(() => {
      Assert.That(name, Is.EqualTo("button1"));
      Assert.That(view.Surface.Scene.ParentOf("button1"), Is.EqualTo("panel1"));
    });
  }

  [Test]
  public void Given_ViewPoint_When_Converted_Then_TheOffsetIsRemoved()
    => Assert.That(DesignSurfaceView.ToSurface(new(30, 40)), Is.EqualTo(new Point(30 - DesignSurfaceView.FormOffset.X, 40 - DesignSurfaceView.FormOffset.Y)));

  [Test]
  public void Given_Null_When_Constructed_Then_Refused()
    => Assert.Throws<ArgumentNullException>(() => _ = new DesignSurfaceView(null!));
}
