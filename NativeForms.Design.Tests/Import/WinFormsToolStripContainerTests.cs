namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>
/// #349: a form with a <c>ToolStripContainer</c> as Visual Studio writes it — strips added to the edge panels, the
/// content to the content panel, every panel suspended and resumed — converts to the toolkit's container, runs with
/// the strips in their panels, and shows the same way in the designer.
/// </summary>
[TestFixture]
internal sealed class WinFormsToolStripContainerTests {
  private const string Designer = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.toolStripContainer1 = new System.Windows.Forms.ToolStripContainer();
        this.textBox1 = new System.Windows.Forms.TextBox();
        this.menuStrip1 = new System.Windows.Forms.MenuStrip();
        this.toolStrip1 = new System.Windows.Forms.ToolStrip();
        this.newButton = new System.Windows.Forms.ToolStripButton();
        this.statusStrip1 = new System.Windows.Forms.StatusStrip();
        this.toolStripPanel1 = new System.Windows.Forms.ToolStripPanel();
        this.toolStripContainer1.BottomToolStripPanel.SuspendLayout();
        this.toolStripContainer1.ContentPanel.SuspendLayout();
        this.toolStripContainer1.TopToolStripPanel.SuspendLayout();
        this.toolStripContainer1.SuspendLayout();
        this.toolStrip1.SuspendLayout();
        this.SuspendLayout();
        //
        // toolStripContainer1
        //
        //
        // toolStripContainer1.BottomToolStripPanel
        //
        this.toolStripContainer1.BottomToolStripPanel.Controls.Add(this.statusStrip1);
        //
        // toolStripContainer1.ContentPanel
        //
        this.toolStripContainer1.ContentPanel.Controls.Add(this.textBox1);
        this.toolStripContainer1.ContentPanel.Size = new System.Drawing.Size(400, 230);
        this.toolStripContainer1.Dock = System.Windows.Forms.DockStyle.Fill;
        this.toolStripContainer1.LeftToolStripPanelVisible = false;
        this.toolStripContainer1.Location = new System.Drawing.Point(0, 0);
        this.toolStripContainer1.Name = "toolStripContainer1";
        this.toolStripContainer1.Size = new System.Drawing.Size(400, 300);
        this.toolStripContainer1.TabIndex = 0;
        this.toolStripContainer1.Text = "toolStripContainer1";
        //
        // toolStripContainer1.TopToolStripPanel
        //
        this.toolStripContainer1.TopToolStripPanel.Controls.Add(this.menuStrip1);
        this.toolStripContainer1.TopToolStripPanel.Controls.Add(this.toolStrip1);
        this.textBox1.Dock = System.Windows.Forms.DockStyle.Fill;
        this.textBox1.Multiline = true;
        this.textBox1.Name = "textBox1";
        this.menuStrip1.Dock = System.Windows.Forms.DockStyle.None;
        this.menuStrip1.Location = new System.Drawing.Point(0, 0);
        this.menuStrip1.Name = "menuStrip1";
        this.toolStrip1.Dock = System.Windows.Forms.DockStyle.None;
        this.toolStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.newButton });
        this.toolStrip1.Location = new System.Drawing.Point(3, 24);
        this.toolStrip1.Name = "toolStrip1";
        this.newButton.Name = "newButton";
        this.newButton.Text = "New";
        this.statusStrip1.Dock = System.Windows.Forms.DockStyle.None;
        this.statusStrip1.Location = new System.Drawing.Point(0, 0);
        this.statusStrip1.Name = "statusStrip1";
        this.toolStripPanel1.Dock = System.Windows.Forms.DockStyle.Bottom;
        this.toolStripPanel1.Name = "toolStripPanel1";
        this.toolStripPanel1.Orientation = System.Windows.Forms.Orientation.Horizontal;
        this.toolStripPanel1.RowMargin = new System.Windows.Forms.Padding(3, 0, 0, 0);
        this.ClientSize = new System.Drawing.Size(400, 300);
        this.Controls.Add(this.toolStripContainer1);
        this.Controls.Add(this.toolStripPanel1);
        this.Name = "Shop";
        this.toolStripContainer1.BottomToolStripPanel.ResumeLayout(false);
        this.toolStripContainer1.BottomToolStripPanel.PerformLayout();
        this.toolStripContainer1.ContentPanel.ResumeLayout(false);
        this.toolStripContainer1.ContentPanel.PerformLayout();
        this.toolStripContainer1.TopToolStripPanel.ResumeLayout(false);
        this.toolStripContainer1.TopToolStripPanel.PerformLayout();
        this.toolStripContainer1.ResumeLayout(false);
        this.toolStripContainer1.PerformLayout();
        this.toolStrip1.ResumeLayout(false);
        this.toolStrip1.PerformLayout();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.ToolStripContainer toolStripContainer1;
      private System.Windows.Forms.TextBox textBox1;
      private System.Windows.Forms.MenuStrip menuStrip1;
      private System.Windows.Forms.ToolStrip toolStrip1;
      private System.Windows.Forms.ToolStripButton newButton;
      private System.Windows.Forms.StatusStrip statusStrip1;
      private System.Windows.Forms.ToolStripPanel toolStripPanel1;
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
  public void Given_AToolStripContainer_Then_ItConvertsUnguarded() {
    var designer = Convert().Files["Shop.Designer.cs"];

    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Contain("WINFORMS_ORIGINAL"));
      Assert.That(designer, Does.Not.Contain("MigratedFrom"));
      Assert.That(designer, Does.Contain("this.toolStripContainer1.TopToolStripPanel.Controls.Add(this.toolStrip1);"));
      Assert.That(designer, Does.Contain("this.toolStripContainer1.ContentPanel.Controls.Add(this.textBox1);"));
    });
  }

  [Test]
  public void Given_AToolStripContainer_Then_TheConvertedFormHasTheStripsInTheirPanels() {
    var shop = WinFormsTierTests.Run(Convert().Files);
    var container = WinFormsTierTests.Field<ToolStripContainer>(shop, "toolStripContainer1");
    var menu = WinFormsTierTests.Field<MenuStrip>(shop, "menuStrip1");
    var strip = WinFormsTierTests.Field<ToolStrip>(shop, "toolStrip1");
    var status = WinFormsTierTests.Field<StatusStrip>(shop, "statusStrip1");
    var text = WinFormsTierTests.Field<TextBox>(shop, "textBox1");
    var panel = WinFormsTierTests.Field<ToolStripPanel>(shop, "toolStripPanel1");

    var rows = container.TopToolStripPanel.Rows;
    Assert.Multiple(() => {
      Assert.That(rows, Has.Length.EqualTo(2), "the menu and the tool strip each in a row, by their locations");
      Assert.That(rows[0].Controls, Is.EqualTo(new Control[] { menu }));
      Assert.That(rows[1].Controls, Is.EqualTo(new Control[] { strip }));
      Assert.That(status.Parent, Is.SameAs(container.BottomToolStripPanel));
      Assert.That(text.Parent, Is.SameAs(container.ContentPanel));
      Assert.That(container.LeftToolStripPanelVisible, Is.False);
      Assert.That(container.ContentPanel.Top, Is.EqualTo(container.TopToolStripPanel.Height));
      Assert.That(panel.Dock, Is.EqualTo(DockStyle.Bottom));
    });
  }

  [Test]
  public void Given_AToolStripContainer_Then_TheDesignerPutsTheChildrenIntoItsPanels() {
    var document = DesignDocument.Parse(Convert().Files["Shop.Designer.cs"]);
    var scene = DesignScene.Build(document, ToolkitCatalog.Catalog);
    var container = (ToolStripContainer)scene.Find("toolStripContainer1")!;

    Assert.Multiple(() => {
      Assert.That(scene.Find("toolStrip1")!.Parent, Is.SameAs(container.TopToolStripPanel));
      Assert.That(scene.Find("menuStrip1")!.Parent, Is.SameAs(container.TopToolStripPanel));
      Assert.That(scene.Find("statusStrip1")!.Parent, Is.SameAs(container.BottomToolStripPanel));
      Assert.That(scene.Find("textBox1")!.Parent, Is.SameAs(container.ContentPanel));
    });
  }
}
