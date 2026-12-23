namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #464: the picture box's loading members reach the designer — listed by the catalog, edited in the
/// property grid, written into <c>InitializeComponent</c> and read back into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignPictureBoxMembersTests {
  private const string Designer = """
    partial class Viewer {
      private void InitializeComponent() {
        this.photo = new PictureBox();
        this.SuspendLayout();
        this.photo.Name = "photo";
        this.Controls.Add(this.photo);
        this.ResumeLayout(false);
      }
      private PictureBox photo;
    }

    """;

  [Test]
  public void The_catalog_offers_the_new_properties_and_events() {
    var info = ToolkitCatalog.Catalog.Find("PictureBox")!;

    Assert.Multiple(() => {
      Assert.That(new[] { "ErrorImage", "ImageLocation", "InitialImage", "WaitOnLoad" }.Where(p => info.FindProperty(p) is null), Is.Empty);
      Assert.That(new[] { "LoadCompleted", "LoadProgressChanged", "SizeModeChanged" }.Where(e => info.FindEvent(e) is null), Is.Empty);
    });
  }

  [Test]
  public void Edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "photo");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("WaitOnLoad").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(inspector.PropertyRows.Row("ImageLocation").Editor, Is.EqualTo(PropertyGridEditor.Text));
      Assert.That(inspector.PropertyRows.Row("SizeMode").Choices, Does.Contain("AutoSize"));
      Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("LoadCompleted").And.Contain("LoadProgressChanged").And.Contain("SizeModeChanged"));
    });

    Assert.That(inspector.SetValue("ImageLocation", "https://example.invalid/logo.png"), Is.True);
    Assert.That(inspector.SetValue("WaitOnLoad", "True"), Is.True);
    Assert.That(inspector.SetValue("SizeMode", "AutoSize"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var photo = (PictureBox)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("photo")!;
    Assert.Multiple(() => {
      Assert.That(written, Does.Contain("this.photo.ImageLocation = \"https://example.invalid/logo.png\";"), written);
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That((photo.ImageLocation, photo.WaitOnLoad, photo.SizeMode), Is.EqualTo(("https://example.invalid/logo.png", true, PictureBoxSizeMode.AutoSize)));
    });
  }
}
