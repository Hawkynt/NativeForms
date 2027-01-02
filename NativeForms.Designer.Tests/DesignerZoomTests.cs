using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#203: the shell's rulers, grid, guides and zoom: View and Layout tab commands, the status bar and saved settings.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class DesignerZoomTests {
  private sealed class Prompts : IDesignerPrompts {
    public SaveChoice AskSaveChanges(string documentName) => SaveChoice.Discard;
    public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) => false;
    public string? AskOpenFile() => null;
    public NewFormRequest? AskNewForm(string folder, string namespaceName) => null;
    public string? AskSaveAsFile(string current) => null;
    public void ShowError(string message) { }
  }

  [TearDown]
  public void Restore() {
    Application.StopFollowingSystemTheme();
    Application.Theme = null;
  }

  private static DesignerWindow Window(DesignerSettings? settings = null, string? path = null)
    => new(new Prompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false, settings, path);

  [Test]
  public void An_opened_form_sits_in_a_ruler_frame_with_the_view_inside() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    Assert.Multiple(() => {
      Assert.That(window.SurfaceFrame, Is.Not.Null);
      Assert.That(window.SurfaceFrame!.View, Is.SameAs(window.SurfaceView));
      Assert.That(window.SurfaceFrame.ShowRulers, Is.True);
      Assert.That(window.DocumentPane.Controls.Cast<Control>().SelectMany(c => c.Controls.Cast<Control>()), Has.Member(window.SurfaceFrame));
    });
  }

  [Test]
  public void The_zoom_commands_and_the_status_bar_follow_each_other() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    Assert.That(window.ZoomButton.Text, Is.EqualTo("100%"));

    window.Commands["view.zoomIn"].Execute();
    Assert.Multiple(() => {
      Assert.That(window.SurfaceView!.Zoom, Is.EqualTo(1.25));
      Assert.That(window.ZoomButton.Text, Is.EqualTo("125%"));
      Assert.That(window.ZoomButton.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Checked).Text, Is.EqualTo("125%"));
    });

    window.ZoomButton.DropDownItems.OfType<ToolStripMenuItem>().Single(i => i.Text == "400%").PerformClick();
    Assert.Multiple(() => {
      Assert.That(window.SurfaceView!.Zoom, Is.EqualTo(4));
      Assert.That(window.Commands["view.zoomIn"].Enabled, Is.False, "400% is the most");
      Assert.That(window.SurfaceFrame!.HorizontalRuler.Zoom, Is.EqualTo(4));
    });

    window.Commands["view.zoom100"].Execute();
    Assert.That(window.ZoomButton.Text, Is.EqualTo("100%"));
  }

  [Test]
  public void The_View_tab_has_zoom_and_show_groups_and_the_Layout_tab_the_snap_options() {
    var window = Window();
    var groups = window.Ribbon.Tabs.SelectMany(t => t.Groups.Select(g => (Tab: t.Text, Group: g.Text, Items: g.Items.Cast<ToolStripItem>().Select(i => i.Text.Replace("&", "")).ToList()))).ToList();
    Assert.Multiple(() => {
      Assert.That(groups.Single(g => g.Group == "Zoom").Items, Is.EqualTo(new[] { "Zoom in", "Zoom out", "100%", "Zoom" }));
      Assert.That(groups.Single(g => g.Group == "Show").Items, Is.EqualTo(new[] { "Rulers", "Grid", "Box model", "Clear guides" }));
      Assert.That(groups.Single(g => g.Group == "Snap to").Items, Is.EqualTo(new[] { "Baselines", "Spacing", "Grid size" }));
    });
  }

  [Test]
  public void Rulers_grid_and_grid_size_toggle_the_surface_and_are_saved() {
    using var scratch = new ScratchFolder();
    var path = scratch.File("settings.json");
    var window = Window(DesignerSettings.Load(path), path);
    window.Open(scratch.MainForm());

    window.Commands["view.rulers"].Execute();
    window.Commands["view.grid"].Execute();
    window.Commands["view.boxModel"].Execute();
    window.Commands["layout.gridSize"].Views.OfType<RibbonButton>().First().DropDownMenu!.Items.OfType<ToolStripMenuItem>().Single(i => i.Text == "16 px").PerformClick();
    Assert.Multiple(() => {
      Assert.That(window.SurfaceFrame!.ShowRulers, Is.False);
      Assert.That(window.SurfaceView!.ShowGrid, Is.True);
      Assert.That(window.Surface!.ShowBoxModel, Is.False);
      Assert.That(window.Surface!.GridSize, Is.EqualTo(new System.Drawing.Size(16, 16)));
    });

    var saved = DesignerSettings.Load(path);
    Assert.Multiple(() => {
      Assert.That(saved.ShowRulers, Is.False);
      Assert.That(saved.ShowGrid, Is.True);
      Assert.That(saved.ShowBoxModel, Is.False);
      Assert.That(saved.GridSize, Is.EqualTo(16));
    });

    var next = Window(saved, path);
    next.Open(scratch.MainForm());
    Assert.Multiple(() => {
      Assert.That(next.SurfaceFrame!.ShowRulers, Is.False);
      Assert.That(next.SurfaceView!.ShowGrid, Is.True);
      Assert.That(next.Surface!.ShowBoxModel, Is.False);
      Assert.That(next.Surface!.GridSize.Width, Is.EqualTo(16));
    });
  }

  [Test]
  public void The_snap_options_reach_the_surface_and_the_next_document() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    window.Commands["snap.baselines"].Execute();
    window.Commands["snap.spacing"].Execute();
    Assert.Multiple(() => {
      Assert.That(window.Surface!.SnapBaselines, Is.False);
      Assert.That(window.Surface.SnapSpacing, Is.False);
    });

    window.Open(scratch.MainForm());
    Assert.That(window.Surface!.SnapBaselines || window.Surface.SnapSpacing, Is.False);
  }

  [Test]
  public void Clear_guides_removes_them_and_is_only_enabled_with_guides() {
    using var scratch = new ScratchFolder();
    var window = Window();
    window.Open(scratch.MainForm());
    Assert.That(window.Commands["view.clearGuides"].Enabled, Is.False);

    window.Surface!.VerticalGuides.Add(120);
    window.Surface.HorizontalGuides.Add(40);
    Assert.That(window.Commands["view.clearGuides"].Enabled, Is.True);

    window.Commands["view.clearGuides"].Execute();
    Assert.Multiple(() => {
      Assert.That(window.Surface.VerticalGuides, Is.Empty);
      Assert.That(window.SurfaceFrame!.HorizontalRuler.Markers, Is.Empty);
    });
  }

  [Test]
  public void Settings_with_a_bad_grid_size_fall_back_to_8() {
    using var scratch = new ScratchFolder();
    var path = scratch.File("settings.json");
    File.WriteAllText(path, """{ "gridSize": 1000, "rulers": "yes" }""");
    var settings = DesignerSettings.Load(path);
    Assert.Multiple(() => {
      Assert.That(settings.GridSize, Is.EqualTo(8));
      Assert.That(settings.ShowRulers, Is.True);
    });
  }
}
