namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #443: the label's ellipsis, image-list and flat-style members and the link label's link area,
/// behaviour and colours reach the designer — listed by the catalog, edited in the property grid with the
/// right editors, written into <c>InitializeComponent</c> and read back into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignLabelMembersTests {
  private const string Designer = """
    partial class About {
      private void InitializeComponent() {
        this.caption = new Label();
        this.link = new LinkLabel();
        this.SuspendLayout();
        this.caption.Name = "caption";
        this.caption.Text = "A caption";
        this.link.Name = "link";
        this.link.Text = "Read the notes";
        this.Controls.Add(this.caption);
        this.Controls.Add(this.link);
        this.ResumeLayout(false);
      }
      private Label caption;
      private LinkLabel link;
    }

    """;

  [TestCase("Label", "AutoEllipsis", "FlatStyle", "ImageIndex", "ImageKey", "ImageList")]
  [TestCase("LinkLabel", "ActiveLinkColor", "AutoEllipsis", "DisabledLinkColor", "LinkArea", "LinkBehavior", "LinkColor", "LinkVisited", "VisitedLinkColor", "TextAlign", "BorderStyle", "UseMnemonic", "Image")]
  public void The_catalog_offers_the_new_properties(string type, params string[] properties) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.That(properties.Where(p => info.FindProperty(p) is null), Is.Empty);
  }

  [Test]
  public void Label_edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "caption");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("AutoEllipsis").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(inspector.PropertyRows.Row("FlatStyle").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(inspector.PropertyRows.Row("FlatStyle").Get(), Is.EqualTo("Standard"), "the Windows Forms default");
      Assert.That(inspector.PropertyRows.Row("ImageIndex").Get(), Is.EqualTo("-1"), "the Windows Forms default");
    });

    Assert.That(inspector.SetValue("AutoEllipsis", "True"), Is.True);
    Assert.That(inspector.SetValue("FlatStyle", "Flat"), Is.True);
    Assert.That(inspector.SetValue("ImageKey", "info"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var caption = (Label)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("caption")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(written, Does.Contain("this.caption.FlatStyle = FlatStyle.Flat;"), written);
      Assert.That((caption.AutoEllipsis, caption.FlatStyle, caption.ImageKey), Is.EqualTo((true, FlatStyle.Flat, "info")), written);
    });
  }

  [Test]
  public void LinkLabel_edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "link");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("LinkBehavior").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(inspector.PropertyRows.Row("LinkBehavior").Choices, Is.EqualTo(new[] { "SystemDefault", "AlwaysUnderline", "HoverUnderline", "NeverUnderline" }));
      Assert.That(inspector.PropertyRows.Row("LinkColor").Editor, Is.EqualTo(PropertyGridEditor.Color));
      Assert.That(inspector.PropertyRows.Row("LinkArea").Editor, Is.EqualTo(PropertyGridEditor.Text));
    });

    Assert.That(inspector.SetValue("LinkArea", "9, 5"), Is.True);
    Assert.That(inspector.SetValue("LinkBehavior", "HoverUnderline"), Is.True);
    Assert.That(inspector.SetValue("LinkColor", "#008000"), Is.True);
    Assert.That(inspector.SetValue("VisitedLinkColor", "Purple"), Is.True);
    Assert.That(inspector.SetValue("TextAlign", "MiddleLeft"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var link = (LinkLabel)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("link")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(written, Does.Contain("this.link.LinkArea = new LinkArea(9, 5);"), written);
      Assert.That(written, Does.Contain("this.link.LinkBehavior = LinkBehavior.HoverUnderline;"), written);
      Assert.That((link.LinkArea, link.LinkBehavior), Is.EqualTo((new LinkArea(9, 5), LinkBehavior.HoverUnderline)), written);
      Assert.That((link.LinkColor.ToArgb(), link.VisitedLinkColor), Is.EqualTo((System.Drawing.Color.FromArgb(0, 128, 0).ToArgb(), System.Drawing.Color.Purple)));
      Assert.That(link.TextAlign, Is.EqualTo(Drawing.ContentAlignment.MiddleLeft));
    });
  }
}
