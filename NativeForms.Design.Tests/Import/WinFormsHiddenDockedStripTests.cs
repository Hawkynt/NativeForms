
namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #655: dockpanelsuite's <c>DummyDoc</c> keeps a hidden merge menu. Its <c>MenuStrip</c> sets no <c>Dock</c>, so
/// the import writes WinForms' <c>Top</c> out (#546). At run time a hidden docked strip takes no room, in Windows
/// Forms and in the converted form alike; the designer shows hidden controls, so there the strip docks and the
/// filling text box starts below it.
/// </summary>
[TestFixture]
internal sealed class WinFormsHiddenDockedStripTests {
  private const string Designer = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.mainMenu = new System.Windows.Forms.MenuStrip();
        this.richTextBox1 = new System.Windows.Forms.RichTextBox();
        this.mainMenu.SuspendLayout();
        this.SuspendLayout();
        this.mainMenu.Location = new System.Drawing.Point(0, 4);
        this.mainMenu.Name = "mainMenu";
        this.mainMenu.Size = new System.Drawing.Size(448, 24);
        this.mainMenu.TabIndex = 1;
        this.mainMenu.Visible = false;
        this.richTextBox1.Dock = System.Windows.Forms.DockStyle.Fill;
        this.richTextBox1.Location = new System.Drawing.Point(0, 4);
        this.richTextBox1.Name = "richTextBox1";
        this.richTextBox1.Size = new System.Drawing.Size(448, 389);
        this.richTextBox1.TabIndex = 2;
        this.ClientSize = new System.Drawing.Size(448, 393);
        this.Controls.Add(this.richTextBox1);
        this.Controls.Add(this.mainMenu);
        this.MainMenuStrip = this.mainMenu;
        this.Name = "Shop";
        this.Padding = new System.Windows.Forms.Padding(0, 4, 0, 0);
        this.mainMenu.ResumeLayout(false);
        this.mainMenu.PerformLayout();
        this.ResumeLayout(false);
        this.PerformLayout();
      }
      private System.Windows.Forms.MenuStrip mainMenu;
      private System.Windows.Forms.RichTextBox richTextBox1;
    }
    """;

  private const string Code = """
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public Shop() { InitializeComponent(); }
    }
    """;

  private static WinFormsConversionResult Convert()
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = Designer, ["Shop.cs"] = Code },
      referenceDirectory: WinFormsReference.Instance.Folder);

  [Test]
  public void Given_AHiddenMenuStripWithoutDock_Then_TheConvertedFormDocksItTopAndTheFillTakesTheWholeClientArea() {
    var shop = WinFormsTierTests.Run(Convert().Files);
    var menu = WinFormsTierTests.Field<MenuStrip>(shop, "mainMenu");
    var text = WinFormsTierTests.Field<RichTextBox>(shop, "richTextBox1");

    shop.ClientSize = new(500, 400);
    var hidden = text.Bounds;
    menu.Visible = true;

    Assert.Multiple(() => {
      Assert.That(menu.Dock, Is.EqualTo(DockStyle.Top), "WinForms' default, written out (#546)");
      Assert.That(hidden, Is.EqualTo(new System.Drawing.Rectangle(0, 4, 500, 396)), "as in Windows Forms: a hidden strip takes no room");
      Assert.That(text.Bounds, Is.EqualTo(new System.Drawing.Rectangle(0, 4 + menu.Height, 500, 396 - menu.Height)), "a shown one does");
    });
  }

  [Test]
  public void Given_AHiddenMenuStripWithoutDock_Then_TheDesignerShowsItDockedAboveTheFill() {
    var document = DesignDocument.Parse(Convert().Files["Shop.Designer.cs"]);
    var scene = DesignScene.Build(document, ToolkitCatalog.Catalog);

    Assert.Multiple(() => {
      Assert.That(scene.Find("mainMenu")!.Bounds, Is.EqualTo(new System.Drawing.Rectangle(0, 4, 448, 24)), "hidden controls show at design time");
      Assert.That(scene.Find("richTextBox1")!.Bounds, Is.EqualTo(new System.Drawing.Rectangle(0, 28, 448, 365)));
    });
  }
}
