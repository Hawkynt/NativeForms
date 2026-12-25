using System.Text.Json.Nodes;
using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>
/// #472: the self-made samples in tests/import-corpus/local, imported and opened: a derived form shows its base's
/// controls locked as in Visual Studio and its edits stay in its own file, and the converted custom controls and
/// user controls are in the toolbox with their designer attributes.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class DesignerInheritanceTests {
  private static string Sample(string name) {
    var root = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "NativeForms.sln")))
      root = root.Parent;
    return Path.Combine(root!.FullName, "tests", "import-corpus", "local", name);
  }

  private static async Task<string> Imported(ScratchFolder scratch, string sample, string project) {
    var output = scratch.File("converted");
    var result = await ProjectImporter.ImportAsync(Path.Combine(Sample(sample), project), new() { OutputDirectory = output });
    Assert.That(result.Report.Items.Where(i => i.Item.StartsWith("CS", StringComparison.Ordinal) && i.Detail.StartsWith("Check after restoring", StringComparison.Ordinal)),
      Is.Empty, result.Report.ToMarkdown());
    return output;
  }

  [Test]
  public async Task A_derived_form_opens_with_the_inherited_controls_locked_and_its_edits_round_trip_into_its_own_file() {
    using var scratch = new ScratchFolder();
    var folder = await Imported(scratch, "inherit/Editor", "Editor.csproj");
    var baseDesigner = File.ReadAllText(Path.Combine(folder, "BaseForm.Designer.cs"));
    var window = new DesignerWindow(new DesignerWindowTests.ScriptedPrompts(), ToolkitCatalog.Catalog);
    Assert.That(window.Open(Path.Combine(folder, "EditForm.Designer.cs")), Is.True);

    var surface = window.Surface!;
    var scene = surface.Scene;
    Assert.Multiple(() => {
      Assert.That(surface.History.Document.Diagnostics, Is.Empty);
      Assert.That(scene.Find("okButton")!.Text, Is.EqualTo("&Save"), "the base's button with the derived text");
      Assert.That(scene.Find("cancelButton")!.Text, Is.EqualTo("&Discard"));
      Assert.That(scene.ParentOf("okButton"), Is.EqualTo("buttonPanel"));
      Assert.That(scene.Find("nameBox"), Is.TypeOf<TextBox>());
      Assert.That(scene.Find("caption")!.Text, Is.EqualTo("Name"), "the project's CaptionLabel stands in as its toolkit Label");
      Assert.That(scene.IsLocked("buttonPanel"), Is.True, "private in BaseForm");
      Assert.That(surface.IsMovable("buttonPanel"), Is.False);
      Assert.That(surface.IsMovable("okButton"), Is.True, "protected in BaseForm: it can be moved, as in Visual Studio");
    });

    var result = surface.Commands.Execute("property.set", new JsonObject { ["component"] = "okButton", ["property"] = "Text", ["value"] = "&Store" });
    Assert.That(result.Error, Is.Null);
    var locked = surface.Commands.Execute("property.set", new JsonObject { ["component"] = "buttonPanel", ["property"] = "Visible", ["value"] = "false" });
    Assert.That((locked.Changed, locked.Error), Is.EqualTo((false, "'buttonPanel' is inherited from BaseForm as private; change it there.")));
    window.Save();

    Assert.Multiple(() => {
      Assert.That(File.ReadAllText(Path.Combine(folder, "EditForm.Designer.cs")), Does.Contain("this.okButton.Text = \"&Store\";").And.Not.Contain("okButton = new"));
      Assert.That(File.ReadAllText(Path.Combine(folder, "BaseForm.Designer.cs")), Is.EqualTo(baseDesigner), "the base form's file is not touched");
    });

    var toolbox = ToolboxView.Groups(window.Catalog).SelectMany(g => g.Types).Select(t => t.FullName);
    Assert.That(toolbox, Does.Contain("Editor.CaptionLabel"), "the project's own control is in the toolbox");
    var caption = window.Catalog.Find("Editor.CaptionLabel")!.FindProperty("Emphasized")!;
    Assert.That((caption.Category, caption.Description, caption.DefaultValue), Is.EqualTo(("Appearance", "Whether the caption is drawn in bold.", (object)true)));
  }

  [Test]
  public async Task Converted_custom_controls_are_in_the_toolbox_with_their_categories_descriptions_defaults_and_default_events() {
    using var scratch = new ScratchFolder();
    var folder = await Imported(scratch, "controls/Shapes", "Shapes.csproj");
    var catalog = ProjectCatalog.Read(Path.Combine(folder, "Shapes.csproj")).Catalog;

    var round = catalog.Find("Shapes.RoundButton");
    var gauge = catalog.Find("Shapes.Gauge");
    var hex = catalog.Find("Shapes.HexBox");
    Assert.That((round, gauge, hex), Has.No.Null);
    var radius = round!.FindProperty("CornerRadius")!;
    Assert.Multiple(() => {
      Assert.That(round.Category, Is.EqualTo("Shapes"), "grouped under the library's name");
      Assert.That(round.Type, Is.EqualTo(typeof(Button)), "stands in as the toolkit Button");
      Assert.That((radius.Category, radius.Description, radius.DefaultValue), Is.EqualTo(("Appearance", "The radius of the rounded corners, in pixels.", (object)8)));
      Assert.That(round.FindProperty("IsHovered"), Is.Null, "[Browsable(false)]");
      Assert.That(DesignInspector.DefaultEvent(round), Is.EqualTo("Click"));
      Assert.That(gauge!.Type, Is.EqualTo(typeof(Panel)), "an owner-drawn control stands in as a panel");
      Assert.That(gauge.FindProperty("Maximum")!.DefaultValue, Is.EqualTo(100));
      Assert.That(DesignInspector.DefaultEvent(gauge), Is.EqualTo("ValueChanged"));
      Assert.That(hex!.FindProperty("Value")!.Category, Is.EqualTo("Data"));
      Assert.That(DesignInspector.DefaultEvent(hex), Is.EqualTo("ValueChanged"));
    });
  }

  [Test]
  public async Task A_converted_user_control_shows_its_design_on_the_form_and_its_properties_under_their_categories() {
    using var scratch = new ScratchFolder();
    var folder = await Imported(scratch, "composite/AddressBook", "AddressBook.csproj");
    var window = new DesignerWindow(new DesignerWindowTests.ScriptedPrompts(), ToolkitCatalog.Catalog);
    Assert.That(window.Open(Path.Combine(folder, "MainForm.Designer.cs")), Is.True);

    var scene = window.Surface!.Scene;
    var box = window.Catalog.Find("AddressBook.AddressBox")!;
    Assert.Multiple(() => {
      Assert.That(scene.IsUserControl("home"), Is.True);
      Assert.That(scene.Find("home")!.Controls.Select(c => c.Text), Does.Contain("Street").And.Contain("City"));
      Assert.That(box.Category, Is.EqualTo(ProjectCatalog.UserControlCategory));
      Assert.That(box.FindProperty("Street")!.Category, Is.EqualTo("Data"), "[Category(\"Data\")] lists it under Data");
      Assert.That(box.FindProperty("IsComplete"), Is.Null);
      Assert.That(DesignInspector.DefaultEvent(box), Is.EqualTo("AddressChanged"));
    });
  }
}
