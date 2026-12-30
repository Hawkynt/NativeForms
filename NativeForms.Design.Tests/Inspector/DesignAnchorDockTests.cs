using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class DesignAnchorDockTests {
  private static (DesignSurface Surface, DesignAnchorDock Model) Edit(string name = "button1", string source = SurfaceSamples.Editor) {
    var surface = SurfaceSamples.Surface(source);
    surface.Selection.Set(name);
    var view = new DesignInspectorView(new(surface)) { SelectedIndex = 3 };
    return (surface, view.AnchorDock!);
  }

  [Test]
  public void Toggling_an_edge_writes_the_anchor_as_one_undo_step() {
    var (surface, model) = Edit();
    var before = surface.History.Text;
    Assert.That(model.Toggle(AnchorStyles.Right), Is.True);
    Assert.That(surface.Scene.Find("button1")!.Anchor, Is.EqualTo(AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right));
    Assert.That(surface.History.Text, Does.Contain("AnchorStyles.Right"));
    Assert.That(surface.Undo(), Is.True);
    Assert.That(surface.History.Text, Is.EqualTo(before));
  }

  [TestCase(AnchorStyles.Left | AnchorStyles.Right, 20, 175)]
  [TestCase(AnchorStyles.Right, 120, 75)]
  [TestCase(AnchorStyles.Left, 20, 75)]
  [TestCase(AnchorStyles.None, 70, 75)]
  public void The_resize_preview_follows_the_layout_engine(AnchorStyles horizontal, int x, int width) {
    var (surface, model) = Edit();
    var before = surface.History.Text;
    model.Toggle(AnchorStyles.Left);
    model.Toggle(AnchorStyles.Top);
    foreach (var edge in DesignAnchorDock.Edges)
      if ((horizontal & edge) != 0)
        model.Toggle(edge);
    model.ParentSize = new Size(500, 300);
    var (display, children, index) = model.Preview();
    Assert.Multiple(() => {
      Assert.That(display.Size, Is.EqualTo(new Size(500, 300)));
      Assert.That(children[index].Bounds.X, Is.EqualTo(x));
      Assert.That(children[index].Bounds.Width, Is.EqualTo(width));
      Assert.That(surface.Scene.Find("button1")!.Width, Is.EqualTo(75), "a preview never touches the scene");
      Assert.That(DesignLayoutPreview.Describe(horizontal, horizontal: true), Is.Not.Empty);
    });
    Assert.That(surface.History.Text, Is.Not.EqualTo(before));
  }

  [Test]
  public void The_preview_matches_a_real_container_resizing() {
    var host = new Panel { Bounds = new(0, 0, 200, 100) };
    var top = new Panel { Dock = DockStyle.Top, Height = 20 };
    var left = new Panel { Dock = DockStyle.Left, Width = 30 };
    var both = new Button { Bounds = new(50, 40, 60, 20), Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
    var none = new Button { Bounds = new(120, 30, 40, 20), Anchor = AnchorStyles.None };
    host.Controls.AddRange(top, left, both, none);
    host.PerformLayout();
    var children = host.Controls.Cast<Control>().Select(c => new LayoutChild(c.Bounds, c.Dock, c.Anchor)).ToArray();
    var previous = host.DisplayRectangle;
    host.Size = new(260, 150);
    host.PerformLayout();
    DesignLayoutPreview.Arrange(previous, host.DisplayRectangle, children);
    Assert.That(children.Select(c => c.Bounds), Is.EqualTo(host.Controls.Cast<Control>().Select(c => c.Bounds)));
  }

  [Test]
  public void Fill_width_sets_dock_anchor_and_bounds_in_one_undo_step() {
    var (surface, model) = Edit();
    var before = surface.History.Text;
    Assert.That(model.Apply(DockPreset.FillWidth), Is.True);
    var button = surface.Scene.Find("button1")!;
    Assert.Multiple(() => {
      Assert.That(button.Bounds, Is.EqualTo(new Rectangle(0, 20, 400, 23)));
      Assert.That(button.Anchor, Is.EqualTo(AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right));
      Assert.That(model.Current, Is.EqualTo(DockPreset.FillWidth));
    });
    Assert.That(surface.Undo(), Is.True);
    Assert.That(surface.History.Text, Is.EqualTo(before));
    Assert.That(surface.History.CanUndo, Is.False);
  }

  [Test]
  public void Center_undocks_and_centres_in_the_display_area() {
    var (surface, model) = Edit("top", SurfaceSamples.Docked);
    Assert.That(model.Current, Is.EqualTo(DockPreset.Top));
    Assert.That(model.CanAnchor, Is.False);
    Assert.That(model.Apply(DockPreset.Center), Is.True, () => $"{model.CanApply(DockPreset.Center)} {model.Error}");
    var top = surface.Scene.Find("top")!;
    Assert.Multiple(() => {
      Assert.That(top.Dock, Is.EqualTo(DockStyle.None));
      Assert.That(top.Anchor, Is.EqualTo(AnchorStyles.None));
      Assert.That(top.Bounds, Is.EqualTo(new Rectangle(0, 80, 300, 40)));
      Assert.That(model.Current, Is.EqualTo(DockPreset.Center));
    });
    surface.Undo();
    Assert.That(surface.Scene.Find("top")!.Dock, Is.EqualTo(DockStyle.Top));
  }

  [Test]
  public void Hovering_a_dock_cell_previews_the_layout_without_editing() {
    var (surface, model) = Edit("button1");
    var before = surface.History.Text;
    model.Hover = DockPreset.Bottom;
    var (_, children, index) = model.Preview();
    Assert.That(children[index].Bounds, Is.EqualTo(new Rectangle(0, 277, 400, 23)));
    Assert.That(surface.History.Text, Is.EqualTo(before));
    Assert.That(model.Apply(DockPreset.Bottom), Is.True);
    Assert.That(surface.Scene.Find("button1")!.Dock, Is.EqualTo(DockStyle.Bottom));
    Assert.That(model.Current, Is.EqualTo(DockPreset.Bottom));
  }

  [Test]
  public void Docked_siblings_reflow_in_the_preview() {
    var (_, model) = Edit("fill", SurfaceSamples.Docked);
    model.ParentSize = new Size(300, 300);
    var (_, children, index) = model.Preview();
    Assert.That(children[index].Bounds, Is.EqualTo(new Rectangle(0, 40, 300, 260)));
  }

  [Test]
  public void A_read_only_anchor_is_never_replaced() {
    var surface = SurfaceSamples.Surface(SurfaceSamples.Editor.Replace("this.button1.Name", "this.button1.Anchor = Styles.Edges; this.button1.Name"));
    surface.Selection.Set("button1");
    var model = new DesignInspectorView(new(surface)) { SelectedIndex = 3 }.AnchorDock!;
    var before = surface.History.Text;
    Assert.That(model.CanAnchor, Is.False);
    Assert.That(model.Toggle(AnchorStyles.Right), Is.False);
    Assert.That(model.CanApply(DockPreset.FillWidth), Is.False);
    Assert.That(model.Apply(DockPreset.FillWidth), Is.False);
    Assert.That(surface.History.Text, Is.EqualTo(before));
  }

  [Test]
  public void The_form_and_multi_selections_have_no_target() {
    var (surface, model) = Edit();
    surface.Selection.Set(["button1", "label1"]);
    Assert.That(model.Target, Is.Null);
    Assert.That(model.Apply(DockPreset.Fill), Is.False);
    surface.Selection.Set(DesignDocument.RootName);
    Assert.That(model.Target, Is.Null);
  }

  [Test]
  public void The_panel_shows_the_picker_and_reacts_to_the_selection() {
    var (surface, model) = Edit();
    var panel = new AnchorDockPanel(model) { Bounds = new(0, 0, 260, 600) };
    var picker = panel.Controls.OfType<DockPicker>().Single();
    Assert.That(picker.PresetAt(picker.CellBounds(DockPreset.Fill).Location + new Size(2, 2)), Is.EqualTo(DockPreset.Fill));
    var right = panel.Controls.OfType<CheckBox>().Single(c => c.Text == "Right");
    right.Checked = true;
    Assert.That(surface.Scene.Find("button1")!.Anchor & AnchorStyles.Right, Is.EqualTo(AnchorStyles.Right));
    Assert.That(panel.Controls.OfType<Label>().Any(l => l.Text.Contains("Stretches", StringComparison.Ordinal)), Is.True);
  }
}
