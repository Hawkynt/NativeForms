using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class DesignSpacingTests {
  private static (DesignSurface Surface, DesignInspectorView Inspector) Edit(string name = "panel1") {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor);
    surface.Selection.Set(name);
    var inspector = new DesignInspectorView(new(surface)) { SelectedIndex = 2 };
    return (surface, inspector);
  }

  [Test]
  public void A_spacing_drag_commits_once_even_after_several_motion_events() {
    var (surface, inspector) = Edit();
    var before = surface.History.Text;
    var spacing = surface.Spacing!;
    spacing.Begin("Padding", DockStyle.Left, new(200, 80));
    spacing.Move(new(203, 80));
    spacing.Move(new(217, 83));
    Assert.That(spacing.Value, Is.EqualTo(new Padding(17, 0, 0, 0)));
    Assert.That(surface.History.Text, Is.EqualTo(before));
    spacing.End();
    Assert.That(surface.Scene.Find("panel1")!.Padding, Is.EqualTo(new Padding(17, 0, 0, 0)));
    Assert.That(inspector.Properties.Rows.Row("Padding").Get(), Does.Contain("17"));
    Assert.That(surface.Undo(), Is.True);
    Assert.That(surface.History.Text, Is.EqualTo(before));
    Assert.That(spacing.Value, Is.EqualTo(default(Padding)));
  }

  [Test]
  public void Linked_sides_presets_and_property_grid_use_the_same_source() {
    var (surface, inspector) = Edit("button1");
    var spacing = surface.Spacing!;
    spacing.Select("Margin", DockStyle.Right);
    spacing.Linked = true;
    spacing.Set(12);
    Assert.That(surface.Scene.Find("button1")!.Margin, Is.EqualTo(new Padding(12)));
    spacing.Linked = false;
    spacing.Set(5);
    Assert.That(surface.Scene.Find("button1")!.Margin, Is.EqualTo(new Padding(12, 12, 5, 12)));
    inspector.Inspector.SetValue("Margin", "1, 2, 3, 4");
    Assert.That(spacing.Value, Is.EqualTo(new Padding(1, 2, 3, 4)));
    spacing.Set(8, all: true);
    Assert.That(surface.Scene.Find("button1")!.Margin, Is.EqualTo(new Padding(8)));
  }

  [Test]
  public void Margin_extends_outward_and_padding_inward_and_cancel_never_writes() {
    var (surface, _) = Edit();
    var spacing = surface.Spacing!;
    spacing.Begin("Margin", DockStyle.Top, new(210, 20));
    spacing.Move(new(210, 10));
    Assert.That(spacing.Value.Top, Is.EqualTo(10));
    spacing.Cancel();
    Assert.That(spacing.Value.Top, Is.Zero);
    spacing.Begin("Padding", DockStyle.Bottom, new(250, 140));
    spacing.Move(new(250, 123));
    Assert.That(spacing.Value.Bottom, Is.EqualTo(17));
    surface.Selection.Set("button1");
    spacing.End();
    Assert.That(surface.History.CanUndo, Is.False);
  }

  [Test]
  public void Handles_are_contextual_and_do_not_replace_the_resize_grips_permanently() {
    var (surface, inspector) = Edit();
    var view = new DesignSurfaceView(surface);
    Assert.That(view.Adorners.Count(a => a.Kind == AdornerKind.SpacingHandle), Is.EqualTo(4));
    surface.Selection.Set(["button1", "label1"]);
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.SpacingHandle), Is.False);
    surface.Selection.Set("panel1");
    inspector.SelectedIndex = 0;
    Assert.That(view.Adorners.Any(a => a.Kind == AdornerKind.SpacingHandle), Is.False);
    Assert.That(view.Adorners.Count(a => a.Kind == AdornerKind.PrimaryGrip), Is.EqualTo(8));
  }

  [Test]
  public void A_read_only_spacing_assignment_is_never_replaced() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("this.panel1.Name", "this.panel1.Padding = Styles.Insets; this.panel1.Name"));
    var before = surface.History.Text;
    surface.Selection.Set("panel1");
    _ = new DesignInspectorView(new(surface)) { SelectedIndex = 2 };
    var spacing = surface.Spacing!;
    spacing.Select("Padding", DockStyle.Left);
    Assert.That(spacing.CanEdit, Is.False);
    Assert.That(spacing.Set(16), Is.False);
    Assert.That(surface.History.Text, Is.EqualTo(before));
  }
}
