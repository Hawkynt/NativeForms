using System.Drawing;
using ContentAlignment = Hawkynt.NativeForms.Drawing.ContentAlignment;
using TextImageRelation = Hawkynt.NativeForms.Drawing.TextImageRelation;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#442: the button family's new members in the catalog, the property grid's defaults and the <c>.Designer.cs</c> round trip.</summary>
[TestFixture]
internal sealed class ButtonFamilyDesignTests {
  private const string Form = """
    namespace Sample;

    partial class Toggles
    {
        private void InitializeComponent()
        {
            this.go = new Button();
            this.bold = new CheckBox();
            this.left = new RadioButton();
            this.SuspendLayout();
            this.go.AutoEllipsis = true;
            this.go.FlatBorderColor = Color.Red;
            this.go.FlatBorderSize = 2;
            this.go.FlatMouseOverBackColor = Color.Lime;
            this.go.FlatStyle = FlatStyle.Flat;
            this.go.Name = "go";
            this.go.RepeatDelay = 250;
            this.go.RepeatInterval = 33;
            this.go.TextAlign = ContentAlignment.BottomRight;
            this.go.UseMnemonic = false;
            this.bold.Appearance = Appearance.Button;
            this.bold.AutoCheck = false;
            this.bold.CheckAlign = ContentAlignment.MiddleRight;
            this.bold.FlatCheckedBackColor = Color.Orange;
            this.bold.ImageAlign = ContentAlignment.TopLeft;
            this.bold.ImageKey = "home";
            this.bold.Name = "bold";
            this.bold.TextImageRelation = TextImageRelation.Overlay;
            this.left.Appearance = Appearance.Button;
            this.left.FlatMouseDownBackColor = Color.Blue;
            this.left.FlatStyle = FlatStyle.Popup;
            this.left.ImageIndex = 2;
            this.left.Name = "left";
            this.Controls.Add(this.go);
            this.Controls.Add(this.bold);
            this.Controls.Add(this.left);
            this.ResumeLayout(false);
        }

        private Button go;
        private CheckBox bold;
        private RadioButton left;
    }

    """;

  [TestCase("Button")]
  [TestCase("CheckBox")]
  [TestCase("RadioButton")]
  public void Given_AButtonKind_Then_TheCatalogOffersTheSharedMembersWithAFreshInstancesDefaults(string name) {
    var info = ToolkitCatalog.Catalog.Find(name)!;
    var fresh = (ButtonBase)info.CreateInstance();
    string[] properties = [
      "AutoEllipsis", "CommandParameter", "FlatBorderColor", "FlatBorderSize", "FlatCheckedBackColor", "FlatMouseDownBackColor",
      "FlatMouseOverBackColor", "FlatStyle", "ImageAlign", "ImageIndex", "ImageKey", "ImageList", "TextAlign", "TextImageRelation", "UseMnemonic",
    ];

    Assert.Multiple(() => {
      foreach (var property in properties)
        Assert.That(info.FindProperty(property), Is.Not.Null, $"{name}.{property}");
      foreach (var e in new[] { "CommandChanged", "CommandParameterChanged", "CommandCanExecuteChanged" })
        Assert.That(info.FindEvent(e), Is.Not.Null, $"{name}.{e}");
      Assert.That(info.GetDefaultValue(info.FindProperty("TextAlign")!), Is.EqualTo(fresh.TextAlign));
      Assert.That(info.GetDefaultValue(info.FindProperty("FlatBorderSize")!), Is.EqualTo(1));
      Assert.That(info.GetDefaultValue(info.FindProperty("ImageIndex")!), Is.EqualTo(-1));
    });
  }

  [TestCase("CheckBox")]
  [TestCase("RadioButton")]
  public void Given_ACheckKind_Then_TheCatalogOffersItsAppearanceAndCheckMembers(string name) {
    var info = ToolkitCatalog.Catalog.Find(name)!;

    Assert.Multiple(() => {
      Assert.That(info.FindProperty("Appearance")?.PropertyType, Is.EqualTo(typeof(Appearance)));
      Assert.That(info.GetDefaultValue(info.FindProperty("AutoCheck")!), Is.EqualTo(true));
      Assert.That(info.GetDefaultValue(info.FindProperty("CheckAlign")!), Is.EqualTo(ContentAlignment.MiddleLeft));
      Assert.That(info.GetDefaultValue(info.FindProperty("TextAlign")!), Is.EqualTo(ContentAlignment.MiddleLeft));
      Assert.That(info.FindEvent("AppearanceChanged"), Is.Not.Null);
    });
  }

  [Test]
  public void Given_TheNewMembersInDesignerCode_Then_TheFileRoundTripsAndTheSceneHasTheirValues() {
    var doc = DesignDocument.Parse(Form);
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    var go = (Button)scene.Find("go")!;
    var bold = (CheckBox)scene.Find("bold")!;
    var left = (RadioButton)scene.Find("left")!;

    Assert.Multiple(() => {
      Assert.That(doc.Diagnostics, Is.Empty);
      Assert.That(doc.Write(), Is.EqualTo(Form));
      Assert.That(go.AutoEllipsis, Is.True);
      Assert.That(go.FlatBorderColor.ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
      Assert.That(go.FlatBorderSize, Is.EqualTo(2));
      Assert.That(go.FlatMouseOverBackColor.ToArgb(), Is.EqualTo(Color.Lime.ToArgb()));
      Assert.That(go.FlatStyle, Is.EqualTo(FlatStyle.Flat));
      Assert.That(go.TextAlign, Is.EqualTo(ContentAlignment.BottomRight));
      Assert.That(go.UseMnemonic, Is.False);
      Assert.That(go.RepeatDelay, Is.EqualTo(250));
      Assert.That(go.RepeatInterval, Is.EqualTo(33));
      Assert.That(bold.Appearance, Is.EqualTo(Appearance.Button));
      Assert.That(bold.AutoCheck, Is.False);
      Assert.That(bold.CheckAlign, Is.EqualTo(ContentAlignment.MiddleRight));
      Assert.That(bold.FlatCheckedBackColor.ToArgb(), Is.EqualTo(Color.Orange.ToArgb()));
      Assert.That(bold.ImageAlign, Is.EqualTo(ContentAlignment.TopLeft));
      Assert.That(bold.ImageKey, Is.EqualTo("home"));
      Assert.That(bold.TextImageRelation, Is.EqualTo(TextImageRelation.Overlay));
      Assert.That(left.Appearance, Is.EqualTo(Appearance.Button));
      Assert.That(left.FlatMouseDownBackColor.ToArgb(), Is.EqualTo(Color.Blue.ToArgb()));
      Assert.That(left.FlatStyle, Is.EqualTo(FlatStyle.Popup));
      Assert.That(left.ImageIndex, Is.EqualTo(2));
    });
  }

  [Test]
  public void Given_AnEditInThePropertyGrid_Then_TheMemberIsWrittenAndReadBack() {
    var doc = DesignDocument.Parse(Form);

    doc.SetProperty("left", "AutoCheck", DesignValue.Bool(false));
    doc.SetProperty("left", "CheckAlign", DesignValue.Enum("ContentAlignment", "TopCenter"));
    var reopened = DesignScene.Build(DesignDocument.Parse(doc.Write()), ToolkitCatalog.Catalog);
    var left = (RadioButton)reopened.Find("left")!;

    Assert.Multiple(() => {
      Assert.That(left.AutoCheck, Is.False);
      Assert.That(left.CheckAlign, Is.EqualTo(ContentAlignment.TopCenter));
    });
  }
}
