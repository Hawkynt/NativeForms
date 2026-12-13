using Hawkynt.NativeForms.Design;

namespace Hawkynt.NativeForms.Designer.Tests;

/// <summary>#261: the project's user controls in the toolbox, shown with their own design, and refreshed when they change.</summary>
[TestFixture]
[NonParallelizable]
internal sealed class DesignerUserControlTests {
  private const string AddressBoxDesigner = """
    using System.Drawing;
    using Hawkynt.NativeForms;

    namespace Acme;

    partial class AddressBox
    {
        private void InitializeComponent()
        {
            this.street = new Label();
            this.street.Location = new Point(4, 6);
            this.street.Size = new Size(60, 20);
            this.street.Text = "Street";
            this.ClientSize = new Size(300, 60);
            this.Controls.Add(this.street);
        }

        private Label street;
    }
    """;

  private static ScratchFolder Project() {
    var scratch = new ScratchFolder();
    File.WriteAllText(scratch.File("App.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");
    File.WriteAllText(scratch.File("AddressBox.cs"), """
      using Hawkynt.NativeForms;

      namespace Acme;

      public partial class AddressBox : UserControl
      {
          public AddressBox()
          {
              InitializeComponent();
          }

          public string? Caption { get; set; }
      }
      """);
    File.WriteAllText(scratch.File("AddressBox.Designer.cs"), AddressBoxDesigner);
    return scratch;
  }

  [Test]
  public void Given_AddressBox_in_the_project_then_it_is_in_the_Project_group_drops_with_its_design_and_takes_a_Caption() {
    using var scratch = Project();
    var window = new DesignerWindow(new DesignerWindowTests.ScriptedPrompts(), ToolkitCatalog.Catalog);
    Assert.That(window.Open(scratch.MainForm()), Is.True);

    var group = ToolboxView.Groups(window.Catalog).Single(g => g.Category == ProjectCatalog.UserControlCategory);
    Assert.That(group.Types.Select(t => t.FullName), Is.EqualTo(new[] { "Acme.AddressBox" }));

    var name = window.AddFromToolbox("Acme.AddressBox");
    var box = window.Surface!.Scene.Find(name!)!;
    Assert.Multiple(() => {
      Assert.That(name, Is.EqualTo("addressBox1"));
      Assert.That(box.Controls.Select(c => c.Text).ToArray(), Is.EqualTo(new[] { "Street" }));
      Assert.That(box.Size, Is.EqualTo(new System.Drawing.Size(300, 60)));
      Assert.That(window.Surface.Scene.IsUserControl(name!), Is.True);
    });

    var result = window.Surface.Commands.Execute("property.set", new System.Text.Json.Nodes.JsonObject { ["component"] = name, ["property"] = "Caption", ["value"] = "Home" });
    Assert.Multiple(() => {
      Assert.That(result.Error, Is.Null);
      Assert.That(window.Session!.History.Text, Does.Contain("this.addressBox1.Caption = \"Home\";"));
    });
  }

  [Test]
  public void Given_the_user_control_edited_and_saved_then_the_open_form_shows_it_again() {
    using var scratch = Project();
    var window = new DesignerWindow(new DesignerWindowTests.ScriptedPrompts(), ToolkitCatalog.Catalog);
    Assert.That(window.Open(scratch.MainForm()), Is.True);
    var name = window.AddFromToolbox("Acme.AddressBox")!;
    Assert.That(window.CheckUserControlChanges(), Is.False);

    // Edited in another designer window, or by hand, and saved.
    var path = scratch.File("AddressBox.Designer.cs");
    File.WriteAllText(path, AddressBoxDesigner.Replace("\"Street\"", "\"Road\""));
    File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(5));
    Assert.Multiple(() => {
      Assert.That(window.CheckUserControlChanges(), Is.True);
      Assert.That(window.Surface!.Scene.Find(name)!.Controls.Select(c => c.Text).ToArray(), Is.EqualTo(new[] { "Road" }));
      Assert.That(window.StatusText, Does.Contain("user control"));
    });
  }

  [Test]
  public void A_new_user_control_joins_the_toolbox_of_its_project() {
    using var scratch = Project();
    var prompts = new DesignerWindowTests.ScriptedPrompts();
    var window = new DesignerWindow(prompts, ToolkitCatalog.Catalog);
    Assert.That(window.Open(scratch.MainForm()), Is.True);

    prompts.NewFormAnswer = new(scratch.Path, "Badge", "Acme", "UserControl");
    Assert.That(window.NewForm(), Is.True);
    Assert.Multiple(() => {
      Assert.That(window.Session!.History.Document.RootType, Is.EqualTo("UserControl"));
      Assert.That(ToolboxView.Groups(window.Catalog).Single(g => g.Category == ProjectCatalog.UserControlCategory).Types.Select(t => t.FullName),
        Is.EquivalentTo(new[] { "Acme.AddressBox", "Acme.Badge" }));
    });
  }
}
