namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #447: the spinners' read-only, alignment, arrow-key, border and hexadecimal members reach the
/// designer — listed by the catalog, edited in the property grid with the right editors, written into
/// <c>InitializeComponent</c> and read back into the live preview.
/// </summary>
[TestFixture]
internal sealed class DesignUpDownMembersTests {
  private const string Designer = """
    partial class Order {
      private void InitializeComponent() {
        this.amount = new NumericUpDown();
        this.size = new DomainUpDown();
        this.SuspendLayout();
        this.amount.Name = "amount";
        this.size.Name = "size";
        this.Controls.Add(this.amount);
        this.Controls.Add(this.size);
        this.ResumeLayout(false);
      }
      private NumericUpDown amount;
      private DomainUpDown size;
    }

    """;

  [TestCase("NumericUpDown", "BorderStyle", "Hexadecimal", "InterceptArrowKeys", "ReadOnly", "TextAlign", "UpDownAlign")]
  [TestCase("DomainUpDown", "BorderStyle", "InterceptArrowKeys", "ReadOnly", "TextAlign", "UpDownAlign")]
  public void The_catalog_offers_the_new_properties(string type, params string[] properties) {
    var info = ToolkitCatalog.Catalog.Find(type)!;

    Assert.That(properties.Where(p => info.FindProperty(p) is null), Is.Empty);
  }

  [Test]
  public void Numeric_spinner_edits_in_the_property_grid_are_written_and_read_back_into_the_preview() {
    var inspector = InspectorSamples.Inspector(Designer, null, "amount");
    Assert.Multiple(() => {
      Assert.That(inspector.PropertyRows.Row("UpDownAlign").Editor, Is.EqualTo(PropertyGridEditor.Choice));
      Assert.That(inspector.PropertyRows.Row("UpDownAlign").Choices, Is.EqualTo(new[] { "Left", "Right" }));
      Assert.That(inspector.PropertyRows.Row("UpDownAlign").Get(), Is.EqualTo("Right"), "the Windows Forms default");
      Assert.That(inspector.PropertyRows.Row("BorderStyle").Get(), Is.EqualTo("Fixed3D"), "the Windows Forms default");
      Assert.That(inspector.PropertyRows.Row("InterceptArrowKeys").Get(), Is.EqualTo("True"), "the Windows Forms default");
      Assert.That(inspector.PropertyRows.Row("Hexadecimal").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
      Assert.That(inspector.PropertyRows.Row("ReadOnly").Editor, Is.EqualTo(PropertyGridEditor.Boolean));
    });

    Assert.That(inspector.SetValue("Hexadecimal", "True"), Is.True);
    Assert.That(inspector.SetValue("UpDownAlign", "Left"), Is.True);
    Assert.That(inspector.SetValue("InterceptArrowKeys", "False"), Is.True);
    Assert.That(inspector.SetValue("ReadOnly", "True"), Is.True);
    Assert.That(inspector.SetValue("BorderStyle", "FixedSingle"), Is.True);
    Assert.That(inspector.SetValue("TextAlign", "MiddleRight"), Is.True);

    var written = inspector.Surface.History.Text;
    var reparsed = DesignDocument.Parse(written);
    var amount = (NumericUpDown)DesignScene.Build(reparsed, ToolkitCatalog.Catalog).Find("amount")!;
    Assert.Multiple(() => {
      Assert.That(reparsed.Write(), Is.EqualTo(written));
      Assert.That(written, Does.Contain("this.amount.UpDownAlign = LeftRightAlignment.Left;"), written);
      Assert.That((amount.Hexadecimal, amount.UpDownAlign, amount.InterceptArrowKeys, amount.ReadOnly), Is.EqualTo((true, LeftRightAlignment.Left, false, true)), written);
      Assert.That((amount.BorderStyle, amount.TextAlign), Is.EqualTo((BorderStyle.FixedSingle, Drawing.ContentAlignment.MiddleRight)));
    });
  }

  [Test]
  public void Domain_spinner_edits_round_trip_too() {
    var inspector = InspectorSamples.Inspector(Designer, null, "size");

    Assert.That(inspector.SetValue("BorderStyle", "None"), Is.True);
    Assert.That(inspector.SetValue("UpDownAlign", "Left"), Is.True);
    Assert.That(inspector.SetValue("ReadOnly", "True"), Is.True);

    var written = inspector.Surface.History.Text;
    var size = (DomainUpDown)DesignScene.Build(DesignDocument.Parse(written), ToolkitCatalog.Catalog).Find("size")!;
    Assert.That((size.BorderStyle, size.UpDownAlign, size.ReadOnly), Is.EqualTo((BorderStyle.None, LeftRightAlignment.Left, true)), written);
  }
}
