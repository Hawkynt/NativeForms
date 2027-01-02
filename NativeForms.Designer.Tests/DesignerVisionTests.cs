using Hawkynt.NativeForms.Design;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#273: the vision simulation tab.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class DesignerVisionTests {
  private sealed class Prompts : IDesignerPrompts {
    public string? ImageFile { get; set; }
    public List<(string Folder, string FileName)> AskedImage { get; } = [];
    public SaveChoice AskSaveChanges(string documentName) => SaveChoice.Discard;
    public bool AskReloadChangedFile(string documentName, IReadOnlyList<string> conflicts) => false;
    public string? AskOpenFile() => null;
    public NewFormRequest? AskNewForm(string folder, string namespaceName) => null;
    public string? AskSaveAsFile(string current) => null;

    public string? AskSaveImageFile(string folder, string fileName) {
      this.AskedImage.Add((folder, fileName));
      return this.ImageFile;
    }

    public void ShowError(string message) => Assert.Fail(message);
  }

  private static DesignerWindow Open(ScratchFolder scratch, Prompts? prompts = null) {
    var window = new DesignerWindow(prompts ?? new Prompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    Assert.That(window.Open(scratch.MainForm()), Is.True);
    return window;
  }

  [Test]
  public void The_View_tab_has_an_accessibility_group_that_needs_a_form() {
    var window = new DesignerWindow(new Prompts(), ToolkitCatalog.Catalog, loadProjectCatalogs: false);
    var group = window.Ribbon.Tabs.Single(t => t.Text == "View").Groups.Single(g => g.Text == "Accessibility");
    Assert.Multiple(() => {
      Assert.That(group.Items.Cast<ToolStripItem>().Select(i => i.Text.Replace("&", "")), Is.EqualTo(new[] { "Vision simulation" }));
      Assert.That(window.Commands["view.vision"].Enabled, Is.False);
    });
  }

  [Test]
  public void The_tab_shows_the_form_and_its_deuteranopia_simulation_side_by_side() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    window.Commands["view.vision"].Execute();
    var vision = window.Vision!;
    var size = window.Surface!.Scene.Root.Size;
    Assert.Multiple(() => {
      Assert.That(window.Panes.Contents, Has.Member(vision.Pane));
      Assert.That(vision.Mode, Is.EqualTo(VisionMode.Deuteranopia));
      Assert.That(vision.SeveritySlider.Enabled, Is.False, "a dichromacy has no severity");
      Assert.That((vision.Normal!.Width, vision.Normal.Height), Is.EqualTo((size.Width, size.Height)));
      Assert.That(vision.Simulated!.Argb, Is.EqualTo(VisionSimulation.Apply(vision.Normal.Argb, size.Width, size.Height, VisionMode.Deuteranopia)));
      Assert.That(vision.Picture!.Width, Is.EqualTo((2 * size.Width) + 8), "both, with a gap");
    });

    vision.CompareBox.Checked = false;
    Assert.That(vision.Picture, Is.SameAs(vision.Simulated));
  }

  [Test]
  public void A_mode_with_a_severity_enables_the_slider_and_the_slider_changes_the_picture() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    var vision = window.ShowVisionPreview();
    vision.Mode = VisionMode.ReducedContrast;
    var mild = vision.Simulated!.Argb;
    vision.Severity = 1;
    Assert.Multiple(() => {
      Assert.That(vision.SeveritySlider.Enabled, Is.True);
      Assert.That(vision.Severity, Is.EqualTo(1));
      Assert.That(vision.Simulated!.Argb, Is.Not.EqualTo(mild));
      Assert.That(vision.Simulated.Argb, Is.EqualTo(VisionSimulation.Apply(vision.Normal!.Argb, vision.Normal.Width, vision.Normal.Height, VisionMode.ReducedContrast, 1)));
    });
  }

  [Test]
  public void An_edit_and_another_preview_theme_render_it_again() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    var vision = window.ShowVisionPreview();
    var before = vision.Normal!;

    window.AddFromToolbox("Button");
    var afterEdit = vision.Normal!;
    Assert.That(afterEdit.Argb, Is.Not.EqualTo(before.Argb), "the new button shows");

    window.SelectPreview(window.PreviewChoices.Single(c => c.Label == "Dark"));
    Assert.That(vision.Normal!.Argb, Is.Not.EqualTo(afterEdit.Argb), "the form in the dark theme");
  }

  [Test]
  public void Rendering_a_background_document_keeps_nested_controls_and_respects_hidden_children() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    var root = window.Surface!.Scene.Root;
    var group = new Panel { Bounds = new(0, 0, 64, 64) };
    var color = new Panel { Dock = DockStyle.Fill, BackColor = System.Drawing.Color.Magenta };
    group.Controls.Add(color);
    root.Controls.Add(group);
    byte[] Render() => (byte[])window.Surface.Commands.Execute("form.render").Value!;

    var shown = Render();
    color.Visible = false;
    var hidden = Render();
    Assert.That(shown, Is.Not.EqualTo(hidden));
    window.Commands["view.code"].Execute();
    Assert.That(root.Visible, Is.False);
    Assert.That(Render(), Is.EqualTo(hidden));
    color.Visible = true;
    Assert.That(Render(), Is.EqualTo(shown));
    Assert.That(root.Visible, Is.False, "rendering must not switch tabs");
    Assert.That(window.Surface.Scene.HitTest(new(20, 70)), Is.EqualTo("panel1"));

    var split = new SplitContainer { Bounds = new(0, 0, 160, 100), Panel1Collapsed = true };
    root.Controls.Add(split);
    var collapsed = Render();
    split.Panel1.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = System.Drawing.Color.Cyan });
    Assert.That(Render(), Is.EqualTo(collapsed), "a collapsed panel still vetoes its children");
    split.Panel1Collapsed = false;
    Assert.That(Render(), Is.Not.EqualTo(collapsed));
  }

  [Test]
  public void A_preview_theme_chosen_while_the_code_view_hides_the_form_updates_the_simulation_immediately() {
    using var scratch = new ScratchFolder();
    var window = Open(scratch);
    var vision = window.ShowVisionPreview();
    var before = vision.Normal!;

    window.Commands["view.code"].Execute();
    Assert.That(window.Surface!.Scene.Root.Visible, Is.False, "the design is behind the code tab");
    window.SelectPreview(window.PreviewChoices.Single(c => c.Label == "Dark"));
    var background = vision.Normal!;
    Assert.That(background.Argb, Is.Not.EqualTo(before.Argb), "the dark form");

    window.Commands["view.designer"].Execute();
    var (_, _, now) = ImageDecoder.DecodePng((byte[])window.Surface.Commands.Execute("form.render").Value!);
    Assert.That(background.Argb, Is.EqualTo(now));
  }

  [Test]
  public void Export_writes_the_picture_where_the_user_chose() {
    using var scratch = new ScratchFolder();
    var prompts = new Prompts { ImageFile = scratch.File("seen.png") };
    var window = Open(scratch, prompts);
    var vision = window.ShowVisionPreview();
    vision.ExportButton.PerformClick();

    var (width, height, argb) = ImageDecoder.DecodePng(File.ReadAllBytes(prompts.ImageFile));
    Assert.Multiple(() => {
      Assert.That(prompts.AskedImage.Single(), Is.EqualTo((scratch.Path, "MainForm-deuteranopia.png")));
      Assert.That((width, height), Is.EqualTo((vision.Picture!.Width, vision.Picture.Height)));
      Assert.That(argb, Is.EqualTo(vision.Picture.Argb));
      Assert.That(window.StatusText, Does.Contain("seen.png"));
    });
  }
}
