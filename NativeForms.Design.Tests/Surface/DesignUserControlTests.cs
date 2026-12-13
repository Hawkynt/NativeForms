using System.Drawing;
using System.Text.Json.Nodes;
using Hawkynt.NativeForms.ComponentModel;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#261: a project's user controls in the toolbox and shown with their own design on other forms.</summary>
[TestFixture]
internal sealed class DesignUserControlTests {
  private string _folder = null!;

  [SetUp]
  public void CreateFolder() {
    _folder = Path.Combine(Path.GetTempPath(), "nf-usercontrols-" + Guid.NewGuid().ToString("N")[..12]);
    Directory.CreateDirectory(_folder);
    this.Write("App.csproj", """
      <Project Sdk="Microsoft.NET.Sdk">
        <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
      </Project>
      """);
    this.UserControl("AddressBox", """
            this.street = new Label();
            this.streetBox = new TextBox();
            this.SuspendLayout();
            this.street.Location = new Point(4, 6);
            this.street.Size = new Size(60, 20);
            this.street.Text = "Street";
            this.streetBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            this.streetBox.Location = new Point(70, 4);
            this.streetBox.Size = new Size(220, 23);
            this.ClientSize = new Size(300, 60);
            this.Controls.Add(this.street);
            this.Controls.Add(this.streetBox);
            this.ResumeLayout(false);
      """, """
        private Label street;
        private TextBox streetBox;
      """, members: """
        public string? Caption { get; set; }
        public event EventHandler? Changed;
      """);
    this.UserControl("Self", """
            this.me = new Acme.Self();
            this.me.Location = new Point(10, 10);
            this.me.Size = new Size(100, 40);
            this.ClientSize = new Size(200, 80);
            this.Controls.Add(this.me);
      """, "    private Acme.Self me;");
    this.UserControl("Loop", """
            this.ring = new Acme.Ring();
            this.ring.Location = new Point(5, 5);
            this.ring.Size = new Size(150, 60);
            this.ClientSize = new Size(200, 80);
            this.Controls.Add(this.ring);
      """, "    private Acme.Ring ring;");
    this.UserControl("Ring", """
            this.loop = new Acme.Loop();
            this.loop.Location = new Point(5, 5);
            this.loop.Size = new Size(120, 40);
            this.ClientSize = new Size(150, 60);
            this.Controls.Add(this.loop);
      """, "    private Acme.Loop loop;");
  }

  [TearDown]
  public void DeleteFolder() {
    try {
      Directory.Delete(_folder, recursive: true);
    } catch (IOException) {
    } catch (UnauthorizedAccessException) {
    }
  }

  private string Write(string relative, string text) {
    var path = Path.Combine(_folder, relative);
    File.WriteAllText(path, text);
    return path;
  }

  private void UserControl(string name, string body, string fields, string members = "") {
    this.Write(name + ".cs", $$"""
      using Hawkynt.NativeForms;

      namespace Acme;

      public partial class {{name}} : UserControl
      {
          public {{name}}()
          {
              InitializeComponent();
          }
      {{members}}
      }
      """);
    this.Write(name + ".Designer.cs", $$"""
      using System.Drawing;
      using Hawkynt.NativeForms;

      namespace Acme;

      partial class {{name}}
      {
          private void InitializeComponent()
          {
      {{body}}
          }

      {{fields}}
      }
      """);
  }

  private static string Host(string type, Size size) => $$"""
    using System.Drawing;
    using Hawkynt.NativeForms;

    namespace Acme;

    partial class MainForm
    {
        private void InitializeComponent()
        {
            this.box = new {{type}}();
            this.box.Location = new Point(10, 10);
            this.box.Size = new Size({{size.Width}}, {{size.Height}});
            this.ClientSize = new Size(500, 300);
            this.Controls.Add(this.box);
        }

        private {{type}} box;
    }
    """;

  private (DesignerCatalog Catalog, DesignUserControls UserControls) ReadProject() {
    var project = ProjectCatalog.Read(Path.Combine(_folder, "App.csproj"));
    return (DesignerCatalog.Combine(ToolkitCatalog.Catalog, project.Catalog), new DesignUserControls(project.UserControlFiles));
  }

  private static IEnumerable<Control> Descendants(Control control) {
    foreach (var child in control.Controls) {
      yield return child;
      foreach (var inner in Descendants(child))
        yield return inner;
    }
  }

  [Test]
  public void A_user_control_with_a_designer_file_is_in_the_Project_group_with_its_own_properties_and_events() {
    var project = ProjectCatalog.Read(Path.Combine(_folder, "App.csproj"));
    var address = project.Catalog.Find("Acme.AddressBox")!;
    Assert.Multiple(() => {
      Assert.That(address.Category, Is.EqualTo(ProjectCatalog.UserControlCategory));
      Assert.That(address.Type, Is.EqualTo(typeof(UserControl)), "a toolkit UserControl stands in");
      Assert.That(address.FindProperty("Caption")?.PropertyType, Is.EqualTo(typeof(string)));
      Assert.That(address.Events.Select(e => e.Name), Has.Member("Changed"));
      Assert.That(project.UserControlFiles["Acme.AddressBox"], Is.SamePath(Path.Combine(_folder, "AddressBox.Designer.cs")));
      Assert.That(project.UserControlFiles.Keys, Is.EquivalentTo(new[] { "Acme.AddressBox", "Acme.Self", "Acme.Loop", "Acme.Ring" }));
      Assert.That(ProjectCatalog.Load(Path.Combine(_folder, "App.csproj")).Types.Select(t => t.Name), Is.EquivalentTo(project.Catalog.Types.Select(t => t.Name)));
    });
  }

  [Test]
  public void On_a_form_it_shows_its_own_controls_anchored_to_the_size_the_form_gives_it_and_is_one_component() {
    var (catalog, userControls) = this.ReadProject();
    var scene = DesignScene.Build(DesignDocument.Parse(Host("Acme.AddressBox", new(400, 60))), catalog, userControls);
    var box = scene.Find("box")!;
    var inner = box.Controls.ToList();
    Assert.Multiple(() => {
      Assert.That(inner.Select(c => c.Text).ToArray(), Is.EqualTo(new[] { "Street", "" }));
      Assert.That(inner[1].Width, Is.EqualTo(320), "the right-anchored box grows with the 100 px the form adds");
      Assert.That(scene.IsUserControl("box"), Is.True);
      Assert.That(scene.IsContainer("box"), Is.False, "nothing is dropped into a user control's design");
      Assert.That(scene.ChildrenOf("box"), Is.Empty);
      Assert.That(scene.Contains("streetBox"), Is.False, "its controls are not components of the form");
      Assert.That(scene.HitTest(new(10 + 100, 10 + 10)), Is.EqualTo("box"), "a click on its text box selects the user control");
    });

    var plain = DesignScene.Build(DesignDocument.Parse(Host("Acme.AddressBox", new(400, 60))), catalog);
    Assert.That(plain.Find("box")!.Controls, Is.Empty, "without the designs it is an empty user control");
  }

  [Test]
  public void A_user_control_that_contains_itself_is_a_placeholder_saying_so() {
    var (catalog, userControls) = this.ReadProject();
    var direct = DesignScene.Build(DesignDocument.Parse(Host("Acme.Self", new(200, 80))), catalog, userControls);
    var indirect = DesignScene.Build(DesignDocument.Parse(Host("Acme.Loop", new(200, 80))), catalog, userControls);
    var designed = DesignScene.Build(DesignDocument.Parse(File.ReadAllText(Path.Combine(_folder, "Self.Designer.cs")), rootType: "UserControl"), catalog, userControls);
    Assert.Multiple(() => {
      Assert.That(Descendants(direct.Find("box")!).OfType<DesignPlaceholder>().Single().Message, Is.EqualTo("contains itself"));
      var loop = Descendants(indirect.Find("box")!).OfType<DesignPlaceholder>().Single();
      Assert.That((loop.TypeName, loop.Message), Is.EqualTo(("Acme.Loop", "contains itself")), "Loop shows Ring, whose Loop would start over");
      Assert.That(designed.Find("me"), Is.TypeOf<DesignPlaceholder>(), "designing Self, the Self on it would show itself");
    });
  }

  [Test]
  public void Its_own_property_is_edited_in_the_file_and_a_drop_shows_its_design() {
    var (catalog, userControls) = this.ReadProject();
    var surface = new DesignSurface(new DesignHistory(DesignDocument.Parse(Host("Acme.AddressBox", new(300, 60)))), catalog) { UserControls = userControls };
    var result = surface.Commands.Execute("property.set", new JsonObject { ["component"] = "box", ["property"] = "Caption", ["value"] = "Home" });
    Assert.That(result.Error, Is.Null);
    Assert.That(surface.History.Text, Does.Contain("this.box.Caption = \"Home\";"));

    var dropped = surface.Drop("Acme.AddressBox", new(20, 120));
    Assert.Multiple(() => {
      Assert.That(dropped, Is.Not.Null, surface.LastError);
      Assert.That(surface.Scene.Find(dropped!)!.Controls.Select(c => c.Text), Has.Member("Street"));
      Assert.That(surface.Scene.Find(dropped!)!.Size, Is.EqualTo(new Size(300, 60)), "it comes at its designed size");
    });
  }

  [Test]
  public void A_changed_designer_file_shows_on_the_form_once_it_is_refreshed() {
    var (catalog, userControls) = this.ReadProject();
    var surface = new DesignSurface(new DesignHistory(DesignDocument.Parse(Host("Acme.AddressBox", new(300, 60)))), catalog) { UserControls = userControls };
    var changed = 0;
    surface.SceneChanged += (_, _) => ++changed;
    Assert.That(surface.RefreshUserControls(), Is.False, "nothing changed");

    var path = Path.Combine(_folder, "AddressBox.Designer.cs");
    File.WriteAllText(path, File.ReadAllText(path).Replace("\"Street\"", "\"Road\""));
    File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(5));
    Assert.Multiple(() => {
      Assert.That(surface.RefreshUserControls(), Is.True);
      Assert.That(changed, Is.EqualTo(1));
      Assert.That(surface.Scene.Find("box")!.Controls.Select(c => c.Text), Has.Member("Road"));
      Assert.That(surface.RefreshUserControls(), Is.False, "read once");
    });
  }

  [Test]
  public void A_designer_file_that_does_not_parse_shows_the_plain_user_control() {
    var (catalog, userControls) = this.ReadProject();
    this.Write("AddressBox.Designer.cs", "partial class AddressBox { private void InitializeComponent() { this.x = ; } }");
    var scene = DesignScene.Build(DesignDocument.Parse(Host("Acme.AddressBox", new(300, 60))), catalog, userControls);
    Assert.Multiple(() => {
      Assert.That(scene.Find("box"), Is.TypeOf<UserControl>());
      Assert.That(scene.Find("box")!.Controls, Is.Empty);
      Assert.That(scene.IsContainer("box"), Is.True, "an empty user control takes drops, as before");
    });
  }
}
