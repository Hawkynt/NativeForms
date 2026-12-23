namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #456: <c>RightToLeftLayout</c> reaches the designer — listed by the catalog on every control that has
/// it, edited as a boolean in the property grid, written into <c>InitializeComponent</c> and read back.
/// On the form it mirrors the preview, as the running form will.
/// </summary>
[TestFixture]
internal sealed class DesignRightToLeftLayoutTests {
  private const string Designer = """
    partial class Shop {
      private void InitializeComponent() {
        this.tree = new TreeView();
        this.ok = new Button();
        this.SuspendLayout();
        this.tree.Location = new Point(10, 40);
        this.tree.Name = "tree";
        this.tree.Size = new Size(150, 100);
        this.ok.Location = new Point(12, 8);
        this.ok.Name = "ok";
        this.ok.Size = new Size(75, 23);
        this.ClientSize = new Size(400, 200);
        this.Controls.Add(this.tree);
        this.Controls.Add(this.ok);
        this.ResumeLayout(false);
      }
      private TreeView tree;
      private Button ok;
    }

    """;

  [TestCase("Form")]
  [TestCase("TabControl")]
  [TestCase("TreeView")]
  [TestCase("ListView")]
  [TestCase("ProgressBar")]
  [TestCase("TrackBar")]
  [TestCase("DateTimePicker")]
  [TestCase("MonthCalendar")]
  public void The_catalog_offers_RightToLeftLayout_and_its_event(string type) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.Multiple(() => {
      Assert.That(info.FindProperty("RightToLeftLayout"), Is.Not.Null);
      Assert.That(info.FindEvent("RightToLeftLayoutChanged"), Is.Not.Null);
    });
  }

  [Test]
  public void The_catalog_offers_the_strip_and_provider_members() {
    Assert.Multiple(() => {
      Assert.That(ToolkitCatalog.Catalog.Find("ErrorProvider")!.FindProperty("RightToLeft"), Is.Not.Null);
      Assert.That(ToolkitCatalog.Catalog.Find("ErrorProvider")!.FindEvent("RightToLeftChanged"), Is.Not.Null);
    });
  }

  [Test]
  public void A_tree_edit_in_the_property_grid_is_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "tree");
    Assert.That(inspector.PropertyRows.Row("RightToLeftLayout").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
    Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("RightToLeftLayoutChanged"));

    Assert.That(inspector.SetValue("RightToLeftLayout", "True"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var tree = (TreeView)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("tree")!;
    Assert.Multiple(() => {
      Assert.That(written, Does.Contain("this.tree.RightToLeftLayout = true;"), written);
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(tree.RightToLeftLayout, Is.True);
    });
  }

  [Test]
  public void The_forms_RightToLeftLayout_mirrors_the_preview_only_with_a_right_to_left_direction() {
    var plain = DesignScene.Build(DesignDocument.Parse(Designer.Replace("this.ClientSize", "this.RightToLeft = RightToLeft.Yes;\n        this.ClientSize", StringComparison.Ordinal)), ToolkitCatalog.Catalog);
    var mirrored = DesignScene.Build(DesignDocument.Parse(Designer.Replace("this.ClientSize", "this.RightToLeft = RightToLeft.Yes;\n        this.RightToLeftLayout = true;\n        this.ClientSize", StringComparison.Ordinal)), ToolkitCatalog.Catalog);

    Assert.Multiple(() => {
      Assert.That(plain.BoundsOf("ok").Left, Is.EqualTo(12), "RightToLeft alone keeps the layout");
      Assert.That(mirrored.BoundsOf("ok").Left, Is.EqualTo(400 - 12 - 75), "the layout mirrors with RightToLeftLayout");
      Assert.That(mirrored.Find("ok")!.Left, Is.EqualTo(12), "the logical location stays as written");
    });
  }

  [Test]
  public void The_form_root_offers_RightToLeftLayout_in_the_property_grid() {
    var inspector = InspectorSamples.Inspector(Designer, null, DesignDocument.RootName);

    Assert.That(inspector.PropertyRows.Row("RightToLeftLayout").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
    Assert.That(inspector.SetValue("RightToLeftLayout", "True"), Is.True);
    Assert.That(inspector.Surface.History.Text, Does.Contain("this.RightToLeftLayout = true;"));
  }
}
