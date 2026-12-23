namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #466: the property grid's sort, visibility, glyph and colour members and its selection events reach the
/// designer — listed by the catalog, edited in the property grid, written into <c>InitializeComponent</c>
/// and read back into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignPropertyGridMembersTests {
  private const string Designer = """
    partial class Settings {
      private void InitializeComponent() {
        this.grid = new PropertyGrid();
        this.ok = new Button();
        this.SuspendLayout();
        this.grid.Name = "grid";
        this.ok.Name = "ok";
        this.Controls.Add(this.grid);
        this.Controls.Add(this.ok);
        this.ResumeLayout(false);
      }
      private PropertyGrid grid;
      private Button ok;
    }

    """;

  private static readonly string[] _Colours = [
    "CategoryForeColor", "CategorySplitterColor", "CommandsActiveLinkColor", "CommandsBackColor", "CommandsBorderColor", "CommandsDisabledLinkColor",
    "CommandsForeColor", "CommandsLinkColor", "DisabledItemForeColor", "HelpBackColor", "HelpBorderColor", "HelpForeColor", "LineColor",
    "SelectedItemWithFocusBackColor", "SelectedItemWithFocusForeColor", "ViewBackColor", "ViewBorderColor", "ViewForeColor",
  ];

  [Test]
  public void The_catalog_offers_the_new_properties_and_events() {
    var info = ToolkitCatalog.Catalog.Find("PropertyGrid")!;

    Assert.Multiple(() => {
      Assert.That(_Colours.Concat(["CanShowVisualStyleGlyphs", "CommandsVisibleIfAvailable", "HelpVisible", "LargeButtons", "PropertySort", "SelectedObject", "ToolbarVisible"])
        .Where(p => info.FindProperty(p) is null), Is.Empty);
      Assert.That(new[] { "PropertySortChanged", "SelectedObjectsChanged", "SelectedRowChanged" }.Where(e => info.FindEvent(e) is null), Is.Empty);
      Assert.That(info.FindEvent("SelectedRowChanged")!.ArgumentsTypeName, Does.EndWith("SelectedRowChangedEventArgs"));
    });
  }

  [Test]
  public void Edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "grid");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("PropertySort").Choices, Is.EqualTo(new[] { "NoSort", "Alphabetical", "Categorized", "CategorizedAlphabetical" }));
      Assert.That(inspector.PropertyRows.Row("HelpVisible").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(inspector.PropertyRows.Row("ViewBackColor").Editor, Is.EqualTo(PropertyGridEditor.Color));
    });

    Assert.That(inspector.SetValue("PropertySort", "Alphabetical"), Is.True);
    Assert.That(inspector.SetValue("HelpVisible", "False"), Is.True);
    Assert.That(inspector.SetValue("ToolbarVisible", "True"), Is.True);
    Assert.That(inspector.SetValue("LargeButtons", "True"), Is.True);
    Assert.That(inspector.SetValue("CanShowVisualStyleGlyphs", "False"), Is.True);
    Assert.That(inspector.SetValue("CommandsVisibleIfAvailable", "False"), Is.True);
    foreach (var colour in _Colours)
      Assert.That(inspector.SetValue(colour, "#336699"), Is.True, colour);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var grid = (PropertyGrid)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("grid")!;
    var info = ToolkitCatalog.Catalog.Find("PropertyGrid")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(grid.PropertySort, Is.EqualTo(PropertySort.Alphabetical), written);
      Assert.That((grid.HelpVisible, grid.ToolbarVisible, grid.LargeButtons, grid.CanShowVisualStyleGlyphs, grid.CommandsVisibleIfAvailable),
        Is.EqualTo((false, true, true, false, false)));
      Assert.That(_Colours.Select(c => info.FindProperty(c)!.GetValue(grid)), Has.All.EqualTo(System.Drawing.Color.FromArgb(0x33, 0x66, 0x99)), written);
    });
  }

  [Test]
  public void A_selected_object_round_trips_through_the_document() {
    var text = Designer.Replace("""this.grid.Name = "grid";""", """
      this.grid.Name = "grid";
            this.grid.SelectedObject = this.ok;
      """, StringComparison.Ordinal);
    var doc = DesignDocument.Parse(text);
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);

    // The preview does not resolve component references in property values, so the live grid stays empty.
    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty);
      Assert.That(scene.Find("grid"), Is.InstanceOf<PropertyGrid>());
      Assert.That(doc.FindComponent("grid")!.Properties.Single(p => p.Name == "SelectedObject").Value.Code, Is.EqualTo("this.ok"));
      Assert.That(doc.Write(), Is.EqualTo(text));
    });
  }
}
