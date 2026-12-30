using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#762: the removed ToolBar's border and its OnButtonDropDown override, converted, compiled and run.</summary>
internal sealed partial class WinFormsLegacyTests {
  private const string BorderToolBarDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.toolBar1 = new System.Windows.Forms.ToolBar();
        this.printButton = new System.Windows.Forms.ToolBarButton();
        this.SuspendLayout();
        this.toolBar1.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
        this.toolBar1.Buttons.AddRange(new System.Windows.Forms.ToolBarButton[] {
          this.printButton});
        this.toolBar1.Name = "toolBar1";
        this.printButton.Text = "Print";
        this.ClientSize = new System.Drawing.Size(292, 200);
        this.Controls.Add(this.toolBar1);
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.ToolBar toolBar1;
      private System.Windows.Forms.ToolBarButton printButton;
    }
    """;

  private const string BorderToolBarCode = """
    using System.Windows.Forms;
    namespace Store;
    public class ViewBar : ToolBar {
      public string Opened = "";
      protected override void OnButtonDropDown(ToolBarButtonClickEventArgs e) {
        this.Opened += e.Button.Text + ";";
        base.OnButtonDropDown(e);
      }
    }
    public partial class Shop : Form {
      public ViewBar Views = new ViewBar();
      public Shop() {
        InitializeComponent();
        this.Controls.Add(this.Views);
      }
      public BorderStyle Border => this.toolBar1.BorderStyle;
      public void Sink() => this.toolBar1.BorderStyle = BorderStyle.Fixed3D;
    }
    """;

  [Test]
  public void Given_AToolBarWithABorderAndADropDownOverride_Then_TheStripHasBoth() {
    var result = Convert(BorderToolBarDesigner, BorderToolBarCode);
    var code = result.Files["Shop.cs"];
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms").And.Contain("override void OnItemDropDownOpening(").And.Contain("base.OnItemDropDownOpening(e)"), code);
      Assert.That(designer, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms").And.Contain("BorderStyle.FixedSingle"), designer);
    });

    var shop = Run(result.Files);
    var bar = Field<ToolStrip>(shop, "toolBar1");
    var views = (ToolStrip)shop.GetType().GetField("Views")!.GetValue(shop)!;
    var view = new ToolStripDropDownButton("View");
    view.DropDownItems.Add(new ToolStripMenuItem("Zoom"));
    views.Items.Add(view);
    var backend = new HeadlessBackend();
    Application.Run((Form)shop, backend);

    Assert.That(shop.GetType().GetProperty("Border")!.GetValue(shop), Is.EqualTo(BorderStyle.FixedSingle));
    Assert.That(Field<ToolStripButton>(shop, "printButton").Bounds.Location, Is.EqualTo(new System.Drawing.Point(1, 1)), "inside the line");
    shop.GetType().GetMethod("Sink")!.Invoke(shop, null);
    Assert.That(bar.BorderStyle, Is.EqualTo(BorderStyle.Fixed3D));

    view.ShowDropDown();
    Assert.That(views.GetType().GetField("Opened")!.GetValue(views), Is.EqualTo("View;"));
  }
}
