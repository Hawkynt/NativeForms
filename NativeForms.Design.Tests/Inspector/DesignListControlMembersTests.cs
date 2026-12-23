namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #446: the list controls' owner-draw, column, scrolling, sorting and drop-down members reach the
/// designer — listed by the catalog, edited in the property grid with the right editors, written into
/// <c>InitializeComponent</c> and read back into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignListControlMembersTests {
  private const string Designer = """
    partial class Picker {
      private void InitializeComponent() {
        this.colors = new ListBox();
        this.sizes = new ComboBox();
        this.SuspendLayout();
        this.colors.Name = "colors";
        this.sizes.Name = "sizes";
        this.Controls.Add(this.colors);
        this.Controls.Add(this.sizes);
        this.ResumeLayout(false);
      }
      private ListBox colors;
      private ComboBox sizes;
    }

    """;

  [TestCase("ListBox", "DrawMode", "BorderStyle", "ColumnWidth", "HorizontalExtent", "HorizontalScrollbar", "IntegralHeight", "MultiColumn", "ScrollAlwaysVisible", "Sorted", "UseTabStops")]
  [TestCase("CheckedListBox", "ThreeDCheckBoxes", "Sorted")]
  [TestCase("ComboBox", "DrawMode", "AutoCompleteSource", "DropDownHeight", "DropDownWidth", "FlatStyle", "IntegralHeight", "ItemHeight", "MaxLength", "Sorted")]
  [TestCase("DomainUpDown", "Sorted")]
  public void The_catalog_offers_the_new_properties(string type, params string[] properties) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.That(properties.Where(p => info.FindProperty(p) is null), Is.Empty);
  }

  [TestCase("ListBox", "DrawItem", "MeasureItem")]
  [TestCase("ComboBox", "DrawItem", "MeasureItem", "SelectionChangeCommitted", "TextUpdate", "DropDownStyleChanged")]
  public void The_catalog_offers_the_new_events(string type, params string[] events) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.That(events.Where(e => info.FindEvent(e) is null), Is.Empty);
  }

  [Test]
  public void Edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "colors");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("DrawMode").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(inspector.PropertyRows.Row("DrawMode").Choices, Is.EqualTo(new[] { "Normal", "OwnerDrawFixed", "OwnerDrawVariable" }));
      Assert.That(inspector.PropertyRows.Row("MultiColumn").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(inspector.PropertyRows.Row("IntegralHeight").Get(), Is.EqualTo("True"), "the Windows Forms default");
      Assert.That(inspector.EventRows.Select(r => r.Name), Does.Contain("DrawItem").And.Contain("MeasureItem"));
    });

    Assert.That(inspector.SetValue("DrawMode", "OwnerDrawFixed"), Is.True);
    Assert.That(inspector.SetValue("ColumnWidth", "80"), Is.True);
    Assert.That(inspector.SetValue("MultiColumn", "True"), Is.True);
    Assert.That(inspector.SetValue("Sorted", "True"), Is.True);
    Assert.That(inspector.SetValue("IntegralHeight", "False"), Is.True);

    var written = inspector.Surface.History.Text;
    var colors = (ListBox)DesignScene.Build(DesignDocument.Parse(written), ToolkitCatalog.Catalog).Find("colors")!;
    Assert.Multiple(() => {
      Assert.That(written, Does.Contain("this.colors.DrawMode = DrawMode.OwnerDrawFixed;").Or.Contain("this.colors.DrawMode = global::Hawkynt.NativeForms.DrawMode.OwnerDrawFixed;"), written);
      Assert.That((colors.DrawMode, colors.ColumnWidth, colors.MultiColumn, colors.Sorted, colors.IntegralHeight), Is.EqualTo((DrawMode.OwnerDrawFixed, 80, true, true, false)));
    });
  }

  [Test]
  public void Combo_settings_round_trip_through_the_document() {
    var inspector = InspectorSamples.Inspector(Designer, null, "sizes");
    Assert.That(inspector.SetValue("FlatStyle", "Popup"), Is.True);
    Assert.That(inspector.SetValue("DropDownWidth", "200"), Is.True);
    Assert.That(inspector.SetValue("AutoCompleteSource", "CustomSource"), Is.True);
    Assert.That(inspector.SetValue("MaxLength", "12"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var sizes = (ComboBox)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("sizes")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That((sizes.FlatStyle, sizes.DropDownWidth, sizes.AutoCompleteSource, sizes.MaxLength), Is.EqualTo((FlatStyle.Popup, 200, AutoCompleteSource.CustomSource, 12)));
    });
  }

  [Test]
  public void A_custom_completion_list_is_replayed_into_the_preview() {
    var text = Designer.Replace("""this.sizes.Name = "sizes";""", """
      this.sizes.Name = "sizes";
            this.sizes.AutoCompleteCustomSource.AddRange(new string[] { "Small", "Large" });
      """, StringComparison.Ordinal);
    var doc = DesignDocument.Parse(text);
    var sizes = (ComboBox)DesignScene.Build(doc, ToolkitCatalog.Catalog).Find("sizes")!;

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty);
      Assert.That(sizes.AutoCompleteCustomSource, Is.EqualTo(new[] { "Small", "Large" }));
      Assert.That(doc.Write(), Is.EqualTo(text));
    });
  }
}
