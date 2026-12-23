namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #453: the tab control's appearance, sizing, owner-draw, tooltip and selection members reach the
/// designer — listed by the catalog, edited in the property grid, written into
/// <c>InitializeComponent</c> and read back into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignTabControlMembersTests {
  private const string Designer = """
    partial class Wizard {
      private void InitializeComponent() {
        this.steps = new TabControl();
        this.intro = new TabPage();
        this.SuspendLayout();
        this.steps.Name = "steps";
        this.steps.TabPages.Add(this.intro);
        this.intro.Name = "intro";
        this.intro.Text = "Intro";
        this.Controls.Add(this.steps);
        this.ResumeLayout(false);
      }
      private TabControl steps;
      private TabPage intro;
    }

    """;

  [TestCase("TabControl", "Appearance", "DrawMode", "HotTrack", "ItemPadding", "ItemSize", "Multiline", "ShowToolTips", "SizeMode")]
  [TestCase("TabPage", "ToolTipText")]
  public void The_catalog_offers_the_new_properties(string type, params string[] properties) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.That(properties.Where(p => info.FindProperty(p) is null), Is.Empty);
  }

  [Test]
  public void The_catalog_offers_the_selection_and_owner_draw_events() {
    var info = ToolkitCatalog.Catalog.Find("TabControl")!;

    Assert.That(new[] { "Deselected", "Deselecting", "DrawItem", "Selected", "Selecting" }.Where(e => info.FindEvent(e) is null), Is.Empty);
  }

  [Test]
  public void Edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "steps");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("Appearance").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(inspector.PropertyRows.Row("Appearance").Choices, Is.EqualTo(new[] { "Normal", "Buttons", "FlatButtons" }));
      Assert.That(inspector.PropertyRows.Row("SizeMode").Choices, Is.EqualTo(new[] { "Normal", "FillToRight", "Fixed" }));
      Assert.That(inspector.PropertyRows.Row("Multiline").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("Selecting").And.Contain("DrawItem"));
    });

    Assert.That(inspector.SetValue("Appearance", "Buttons"), Is.True);
    Assert.That(inspector.SetValue("DrawMode", "OwnerDrawFixed"), Is.True);
    Assert.That(inspector.SetValue("SizeMode", "Fixed"), Is.True);
    Assert.That(inspector.SetValue("Multiline", "True"), Is.True);
    Assert.That(inspector.SetValue("HotTrack", "True"), Is.True);
    Assert.That(inspector.SetValue("ShowToolTips", "True"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var steps = (TabControl)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("steps")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That((steps.Appearance, steps.DrawMode, steps.SizeMode), Is.EqualTo((TabAppearance.Buttons, TabDrawMode.OwnerDrawFixed, TabSizeMode.Fixed)), written);
      Assert.That((steps.Multiline, steps.HotTrack, steps.ShowToolTips), Is.EqualTo((true, true, true)));
    });
  }

  [Test]
  public void Item_size_padding_and_page_tooltips_round_trip_through_the_document() {
    var text = Designer.Replace("""this.steps.Name = "steps";""", """
      this.steps.ItemPadding = new System.Drawing.Point(12, 4);
            this.steps.ItemSize = new System.Drawing.Size(80, 24);
            this.steps.Name = "steps";
      """, StringComparison.Ordinal).Replace("""this.intro.Text = "Intro";""", """
      this.intro.Text = "Intro";
            this.intro.ToolTipText = "Where it starts";
      """, StringComparison.Ordinal);
    var doc = DesignDocument.Parse(text);
    var steps = (TabControl)DesignScene.Build(doc, ToolkitCatalog.Catalog).Find("steps")!;

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty);
      Assert.That(steps.ItemSize, Is.EqualTo(new System.Drawing.Size(80, 24)));
      Assert.That(steps.ItemPadding, Is.EqualTo(new System.Drawing.Point(12, 4)));
      Assert.That(steps.TabPages.Single().ToolTipText, Is.EqualTo("Where it starts"));
      Assert.That(doc.Write(), Is.EqualTo(text));
    });
  }
}
