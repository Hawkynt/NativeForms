using System.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Tests;

/// <summary>
/// #349: <see cref="ToolStripManager.SaveSettings(Form, string)"/> keeps where a form's named tool strips are — their
/// panel, location, visibility and item order — and <see cref="ToolStripManager.LoadSettings(Form, string)"/> puts a
/// new instance of the form's strips back there.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class ToolStripManagerSettingsTests {
  private string _folder = null!;

  [SetUp]
  public void UseAFolderOfItsOwn() {
    _folder = Path.Join(Path.GetTempPath(), "nf-toolstrip-settings-" + Guid.NewGuid().ToString("N"));
    ToolStripManager.SettingsFolder = _folder;
  }

  [TearDown]
  public void RemoveTheFolder() {
    ToolStripManager.SettingsFolder = null;
    if (Directory.Exists(_folder))
      Directory.Delete(_folder, recursive: true);
  }

  private sealed class Scene {
    public readonly Form Form = new() { Bounds = new(0, 0, 400, 300) };
    public readonly ToolStripContainer Container = new() { Dock = DockStyle.Fill, Name = "container" };
    public readonly ToolStrip File = new(new ToolStripButton("New") { Name = "new" }, new ToolStripButton("Open") { Name = "open" }) { Name = "file", AllowItemReorder = true };
    public readonly ToolStrip Edit = new(new ToolStripButton("Cut") { Name = "cut" }) { Name = "edit" };

    public Scene() {
      this.Form.Controls.Add(this.Container);
      this.Form.RealizeWindow(new HeadlessBackend());
      this.Container.TopToolStripPanel.Join(this.File);
      this.Container.TopToolStripPanel.Join(this.Edit, 0);
    }
  }

  [Test]
  public void Given_moved_strips_when_saved_and_loaded_into_a_new_form_then_they_are_where_they_were() {
    var before = new Scene();
    before.Container.LeftToolStripPanel.Join(before.Edit);
    before.Container.TopToolStripPanel.Join(before.File, 40, 0);
    var open = before.File.Items[1];
    before.File.Items.RemoveAt(1);
    before.File.Items.Insert(0, open);
    var location = before.File.Location;
    before.Edit.Visible = false;

    ToolStripManager.SaveSettings(before.Form, "Main");
    var after = new Scene();
    ToolStripManager.LoadSettings(after.Form, "Main");

    Assert.Multiple(() => {
      Assert.That(after.Edit.Parent, Is.SameAs(after.Container.LeftToolStripPanel));
      Assert.That(after.Edit.IsVertical, Is.True);
      Assert.That(after.Edit.Visible, Is.False);
      Assert.That(after.File.Parent, Is.SameAs(after.Container.TopToolStripPanel));
      Assert.That(after.File.Location, Is.EqualTo(location));
      Assert.That(after.File.Items.Select(i => i.Name), Is.EqualTo(new[] { "open", "new" }), "the strip lets its items be reordered");
    });
  }

  [Test]
  public void Given_nothing_saved_under_the_key_then_loading_changes_nothing() {
    var scene = new Scene();
    var location = scene.Edit.Location;

    ToolStripManager.LoadSettings(scene.Form, "Nothing");

    Assert.That(scene.Edit.Location, Is.EqualTo(location));
  }

  [Test]
  public void Without_a_key_the_form_type_names_the_settings() {
    var before = new Scene();
    before.Container.BottomToolStripPanel.Join(before.File);
    ToolStripManager.SaveSettings(before.Form);

    var after = new Scene();
    ToolStripManager.LoadSettings(after.Form);

    Assert.Multiple(() => {
      Assert.That(after.File.Parent, Is.SameAs(after.Container.BottomToolStripPanel));
      Assert.That(() => ToolStripManager.SaveSettings(before.Form, ""), Throws.ArgumentException);
      Assert.That(() => ToolStripManager.LoadSettings(null!), Throws.ArgumentNullException);
    });
  }
}
