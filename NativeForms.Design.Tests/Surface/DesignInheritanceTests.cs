using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#472: visual inheritance. A form derived from another of the project's forms shows the base's controls, locked as in Visual Studio.</summary>
[TestFixture]
internal sealed class DesignInheritanceTests {
  private const string BaseDesigner = """
    namespace Editor;

    partial class BaseForm {
      private void InitializeComponent() {
        this.buttons = new Panel();
        this.okButton = new Button();
        this.cancelButton = new Button();
        this.SuspendLayout();
        //
        // buttons
        //
        this.buttons.Controls.Add(this.okButton);
        this.buttons.Controls.Add(this.cancelButton);
        this.buttons.Dock = DockStyle.Bottom;
        this.buttons.Size = new System.Drawing.Size(320, 40);
        //
        // okButton
        //
        this.okButton.Location = new System.Drawing.Point(160, 8);
        this.okButton.Size = new System.Drawing.Size(75, 23);
        this.okButton.Text = "OK";
        //
        // cancelButton
        //
        this.cancelButton.Location = new System.Drawing.Point(240, 8);
        this.cancelButton.Size = new System.Drawing.Size(75, 23);
        this.cancelButton.Text = "Cancel";
        //
        // BaseForm
        //
        this.ClientSize = new System.Drawing.Size(320, 160);
        this.Controls.Add(this.buttons);
        this.Text = "Dialog";
        this.ResumeLayout(false);
      }

      private Panel buttons;
      protected internal Button okButton;
      protected Button cancelButton;
    }
    """;

  private const string DerivedDesigner = """
    namespace Editor;

    partial class EditForm {
      private void InitializeComponent() {
        this.nameBox = new TextBox();
        this.SuspendLayout();
        //
        // okButton
        //
        this.okButton.Text = "&Save";
        //
        // nameBox
        //
        this.nameBox.Location = new System.Drawing.Point(12, 12);
        this.nameBox.Size = new System.Drawing.Size(200, 23);
        //
        // EditForm
        //
        this.Controls.Add(this.nameBox);
        this.Text = "Edit name";
        this.ResumeLayout(false);
      }

      private TextBox nameBox;
    }
    """;

  private static DesignDocument Base => DesignDocument.Parse(BaseDesigner);

  private static DesignDocument Derived => DesignDocument.Parse(DerivedDesigner, baseDesign: Base);

  [Test]
  public void The_base_forms_controls_are_inherited_and_a_private_one_is_locked() {
    var document = Derived;
    Assert.Multiple(() => {
      Assert.That(document.Components.Select(c => c.Name), Is.EqualTo(new[] { "nameBox" }), "only its own controls are created here");
      Assert.That(document.InheritedComponents.Select(c => (c.Name, c.IsInherited, c.IsLocked)),
        Is.EqualTo(new[] { ("buttons", true, true), ("okButton", true, false), ("cancelButton", true, false) }));
      Assert.That(document.FindComponent("okButton")!.Properties.Select(p => (p.Name, p.Value.Code)), Is.EqualTo(new[] { ("Text", "\"&Save\"") }),
        "the derived file's settings on the inherited button");
      Assert.That(document.RootComponent.Properties.Select(p => p.Name), Is.EqualTo(new[] { "Text" }));
      Assert.That(document.IsNameInUse("okButton"), Is.True, "an inherited name is taken");
    });
  }

  [Test]
  public void The_scene_shows_the_base_design_with_the_derived_settings_on_top() {
    var scene = DesignScene.Build(Derived, ToolkitCatalog.Catalog);
    var ok = scene.Find("okButton");

    Assert.Multiple(() => {
      Assert.That(ok, Is.TypeOf<Button>());
      Assert.That(ok!.Text, Is.EqualTo("&Save"));
      Assert.That(scene.ParentOf("okButton"), Is.EqualTo("buttons"));
      Assert.That(scene.Find("cancelButton")!.Text, Is.EqualTo("Cancel"));
      Assert.That(scene.Find("nameBox"), Is.TypeOf<TextBox>());
      Assert.That(scene.Root.Size, Is.EqualTo(new Size(320, 160)), "the base's size, as the derived file sets none");
      Assert.That(scene.RootText, Is.EqualTo("Edit name"));
      Assert.That(scene.BoundsOf("buttons"), Is.EqualTo(new Rectangle(0, 120, 320, 40)), "docked by the base");
      Assert.That((scene.IsLocked("buttons"), scene.IsLocked("okButton")), Is.EqualTo((true, false)));
      Assert.That(scene.IsContainer("buttons"), Is.False, "nothing can be dropped into a locked control");
    });
  }

  [Test]
  public void Editing_an_inherited_control_writes_into_the_derived_file_only() {
    var document = Derived;
    document.SetProperty("okButton", "Location", DesignValue.Point(150, 8));
    document.SetProperty("okButton", "Text", DesignValue.String("&Store"));
    document.SetProperty("cancelButton", "Text", DesignValue.String("&Discard"));
    var written = document.Write();

    Assert.Multiple(() => {
      Assert.That(written.ReplaceLineEndings("\n"), Does.Contain("""
            // okButton
            //
            this.okButton.Text = "&Store";
            this.okButton.Location = new Point(150, 8);
        """.ReplaceLineEndings("\n")), written);
      Assert.That(written, Does.Contain("this.cancelButton.Text = \"&Discard\";"));
      Assert.That(written, Does.Not.Contain("okButton = new").And.Not.Contain("Button okButton").And.Not.Contain("cancelButton;"), "never created or declared here");
      Assert.That(DesignDocument.Parse(written, baseDesign: Base).FindComponent("okButton")!.Properties.Select(p => p.Name),
        Is.EqualTo(new[] { "Text", "Location" }), "the edit reads back");
    });
  }

  [Test]
  public void An_inherited_control_cannot_be_removed_renamed_or_moved_elsewhere_and_a_locked_one_not_changed() {
    var document = Derived;
    Assert.Multiple(() => {
      Assert.Throws<InvalidOperationException>(() => document.RemoveComponent("okButton"));
      Assert.Throws<InvalidOperationException>(() => document.SetParent("okButton", DesignDocument.RootName));
      Assert.Throws<InvalidOperationException>(() => document.SetProperty("buttons", "Visible", DesignValue.Bool(false)));
      Assert.Throws<InvalidOperationException>(() => document.AddComponent("extra", "Button", "buttons"));
      Assert.Throws<InvalidOperationException>(() => document.AddEventHandler("buttons", "Click", "Clicked"));
    });

    var surface = new DesignSurface(new DesignHistory(Derived), ToolkitCatalog.Catalog);
    surface.Selection.Set("okButton");
    Assert.Multiple(() => {
      Assert.That(surface.DeleteSelection(), Is.False);
      Assert.That(surface.LastError, Does.Contain("inherited from BaseForm"));
      Assert.That(() => surface.Commands.Execute("component.rename", """{ "component": "okButton", "name": "saveButton" }"""),
        Throws.TypeOf<DesignerCommandException>().With.Message.Contains("rename it there"));
      Assert.That((surface.IsMovable("okButton"), surface.IsMovable("buttons")), Is.EqualTo((true, false)), "a protected control moves, a private one is locked");
    });
  }

  [Test]
  public void Undo_and_redo_keep_the_base_design() {
    var history = new DesignHistory(Derived);
    history.Execute("Text", d => d.SetProperty("okButton", "Text", DesignValue.String("Go")));
    history.Undo();
    Assert.Multiple(() => {
      Assert.That(history.Document.BaseDesign, Is.Not.Null);
      Assert.That(history.Document.FindComponent("okButton")!.Properties.Single().Value.Code, Is.EqualTo("\"&Save\""));
    });
    history.Redo();
    Assert.That(history.Document.FindComponent("okButton") is { IsInherited: true } ok ? ok.Properties.Single().Value.Code : null, Is.EqualTo("\"Go\""));
  }

  [Test]
  public void The_base_is_found_in_the_project_by_the_code_behinds_base_list_through_every_level() {
    var folder = Directory.CreateTempSubdirectory("nf-inherit-").FullName;
    try {
      File.WriteAllText(Path.Combine(folder, "Editor.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");
      File.WriteAllText(Path.Combine(folder, "BaseForm.Designer.cs"), BaseDesigner);
      File.WriteAllText(Path.Combine(folder, "BaseForm.cs"), "namespace Editor; public partial class BaseForm : Form { }");
      Directory.CreateDirectory(Path.Combine(folder, "Dialogs"));
      File.WriteAllText(Path.Combine(folder, "Dialogs", "EditForm.Designer.cs"), DerivedDesigner);
      File.WriteAllText(Path.Combine(folder, "Dialogs", "EditForm.cs"), "namespace Editor; public partial class EditForm : BaseForm { }");
      var third = Path.Combine(folder, "RenameForm.Designer.cs");
      File.WriteAllText(third, "namespace Editor; partial class RenameForm { private void InitializeComponent() { this.okButton.Text = \"Rename\"; } }");

      var found = DesignInheritance.FindBase(third, "namespace Editor; public partial class RenameForm : Editor.EditForm { }", Path.Combine(folder, "Editor.csproj"));
      var document = DesignDocument.Parse(File.ReadAllText(third), baseDesign: found);
      var scene = DesignScene.Build(document, ToolkitCatalog.Catalog);

      Assert.Multiple(() => {
        Assert.That(found?.Header.Name, Is.EqualTo("EditForm"));
        Assert.That(found?.BaseDesign?.Header.Name, Is.EqualTo("BaseForm"));
        Assert.That(document.InheritedComponents.Select(c => c.Name), Is.EquivalentTo(new[] { "nameBox", "buttons", "okButton", "cancelButton" }));
        Assert.That(document.FindComponent("nameBox")!.IsLocked, Is.True, "EditForm's nameBox is private");
        Assert.That(scene.Find("okButton")!.Text, Is.EqualTo("Rename"), "each level's settings apply in order");
        Assert.That(scene.Find("nameBox"), Is.TypeOf<TextBox>());
        Assert.That(DesignInheritance.FindBase(Path.Combine(folder, "BaseForm.Designer.cs"), "namespace Editor; public partial class BaseForm : Form { }"), Is.Null,
          "a form that derives from Form has no designed base");
      });
    } finally {
      Directory.Delete(folder, recursive: true);
    }
  }
}
