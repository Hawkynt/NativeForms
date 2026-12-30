using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class DesignSurfaceDockTargetTests {
  // The Editor form is 400×300, so the compass sits around (200,150): Fill at 188,138 and the others 28 px out.
  private static readonly Point _Fill = new(200, 150);
  private static readonly Point _Top = new(200, 122);

  private static DesignSurface Drag(Point to, KeyModifiers modifiers = KeyModifiers.None) {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.MouseDown(new(30, 30), MouseButtons.Left, modifiers);
    surface.MouseMove(new(60, 60), modifiers);
    surface.MouseMove(to, modifiers);
    return surface;
  }

  [Test]
  public void Moving_one_control_shows_five_targets_at_the_container_centre() {
    var surface = Drag(new(60, 60));
    Assert.That(surface.DockTargets.Select(t => t.Dock), Is.EquivalentTo(new[] { DockStyle.Top, DockStyle.Left, DockStyle.Fill, DockStyle.Right, DockStyle.Bottom }));
    Assert.That(surface.DockTargets.Single(t => t.Dock == DockStyle.Fill).Bounds, Is.EqualTo(new Rectangle(188, 138, 24, 24)));
    Assert.That(surface.DockTarget, Is.Null);
    Assert.That(surface.DockPreview, Is.EqualTo(Rectangle.Empty));
  }

  [Test]
  public void Over_a_target_the_control_stays_and_the_docked_result_is_previewed() {
    var surface = Drag(_Top);
    Assert.That(surface.DockTarget, Is.EqualTo(DockStyle.Top));
    Assert.That(surface.Scene.Find("button1")!.Bounds, Is.EqualTo(new Rectangle(20, 20, 75, 23)));
    Assert.That(surface.DockPreview, Is.EqualTo(new Rectangle(0, 0, 400, 23)));
    Assert.That(surface.SnapLines, Is.Empty);
  }

  [Test]
  public void Releasing_on_a_target_docks_as_one_undo_step() {
    var surface = Drag(_Fill);
    var before = SurfaceSamples.Surface(SurfaceSamples.Editor).History.Text;
    surface.MouseUp(_Fill);
    Assert.That(surface.Scene.Find("button1")!.Dock, Is.EqualTo(DockStyle.Fill));
    Assert.That(surface.History.Text, Does.Contain("DockStyle.Fill"));
    Assert.That(surface.DockTargets, Is.Empty);
    Assert.That(surface.Undo(), Is.True);
    Assert.That(surface.History.Text, Is.EqualTo(before));
  }

  [Test]
  public void Ctrl_or_a_multi_selection_moves_without_targets() {
    var surface = Drag(_Fill, KeyModifiers.Control);
    Assert.That(surface.DockTargets, Is.Empty);
    surface.MouseUp(_Fill, KeyModifiers.Control);
    Assert.That(surface.Scene.Find("button1")!.Dock, Is.EqualTo(DockStyle.None));
    Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(190, 140)));

    var group = SurfaceSamples.Surface(SurfaceSamples.Editor);
    group.Selection.Set(["button1", "label1"]);
    group.MouseDown(new(30, 30), MouseButtons.Left, KeyModifiers.None);
    group.MouseMove(_Fill);
    Assert.That(group.DockTargets, Is.Empty);
  }

  [Test]
  public void Leaving_the_targets_moves_normally_and_switching_off_hides_them() {
    var surface = Drag(_Fill);
    surface.MouseMove(new(70, 80));
    Assert.That(surface.DockTarget, Is.Null);
    surface.MouseUp(new(70, 80));
    Assert.That(surface.Scene.Find("button1")!.Location, Is.EqualTo(new Point(60, 70)));

    var off = SurfaceSamples.Surface(SurfaceSamples.Editor);
    off.ShowDockTargets = false;
    off.MouseDown(new(30, 30), MouseButtons.Left, KeyModifiers.None);
    off.MouseMove(_Fill);
    Assert.That(off.DockTargets, Is.Empty);
  }

  [Test]
  public void The_view_draws_targets_and_the_preview_frame() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    var view = new DesignSurfaceView(surface);
    surface.MouseDown(new(30, 30), MouseButtons.Left, KeyModifiers.None);
    surface.MouseMove(new(60, 60));
    Assert.That(view.Adorners.Count(a => a.Kind == AdornerKind.DockTarget), Is.EqualTo(5));
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.DockPreview), Is.False);
    surface.MouseMove(_Top);
    Assert.That(view.Adorners.Count(a => a.Kind == AdornerKind.DockPreview), Is.EqualTo(4));
    surface.MouseUp(_Top);
    Assert.That(view.Adorners.Any(a => a.Kind is AdornerKind.DockTarget or AdornerKind.DockPreview), Is.False);
  }
}
