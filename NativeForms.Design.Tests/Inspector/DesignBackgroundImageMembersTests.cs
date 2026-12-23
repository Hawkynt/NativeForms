namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #440: the background image members reach the designer — listed by the catalog, edited in the
/// property grid with the right editors, written into <c>InitializeComponent</c> and read back into the
/// live preview.
/// </summary>
[TestFixture]
internal sealed class DesignBackgroundImageMembersTests {
  private const string Designer = """
    partial class Banner {
      private void InitializeComponent() {
        this.header = new Panel();
        this.SuspendLayout();
        this.header.Name = "header";
        this.Controls.Add(this.header);
        this.ResumeLayout(false);
      }
      private Panel header;
    }

    """;

  [TestCase("Panel")]
  [TestCase("Form")]
  [TestCase("GroupBox")]
  [TestCase("Button")]
  [TestCase("ListView")]
  public void The_catalog_offers_the_new_members(string type) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.Multiple(() => {
      Assert.That(info.FindProperty("BackgroundImage"), Is.Not.Null);
      Assert.That(info.FindProperty("BackgroundImageLayout"), Is.Not.Null);
      Assert.That(info.FindEvent("BackgroundImageChanged"), Is.Not.Null);
      Assert.That(info.FindEvent("BackgroundImageLayoutChanged"), Is.Not.Null);
    });
  }

  [Test]
  public void The_layout_is_a_choice_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "header");
    var row = inspector.PropertyRows.Row("BackgroundImageLayout");
    Assert.Multiple(() => {
      Assert.That(row.Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(row.Choices, Is.EqualTo(new[] { "None", "Tile", "Center", "Stretch", "Zoom" }));
      Assert.That(row.Get(), Is.EqualTo("Tile"), "the Windows Forms default");
      Assert.That(inspector.PropertyRows.Select(r => r.Name), Does.Contain("BackgroundImage"));
      Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("BackgroundImageChanged").And.Contain("BackgroundImageLayoutChanged"));
    });

    Assert.That(inspector.SetValue("BackgroundImageLayout", "Zoom"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var header = (Panel)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("header")!;
    Assert.Multiple(() => {
      Assert.That(written, Does.Contain("this.header.BackgroundImageLayout = ImageLayout.Zoom;").Or.Contain("this.header.BackgroundImageLayout = global::Hawkynt.NativeForms.ImageLayout.Zoom;"), written);
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(header.BackgroundImageLayout, Is.EqualTo(ImageLayout.Zoom));
    });
  }
}
