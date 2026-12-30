using System.Reflection;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#762: the members of the removed ToolBar and its buttons the designer and the code-behind use.</summary>
internal sealed partial class WinFormsLegacyTests {
  private const string MemberToolBarDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.toolBar1 = new System.Windows.Forms.ToolBar();
        this.printButton = new System.Windows.Forms.ToolBarButton();
        this.sep = new System.Windows.Forms.ToolBarButton();
        this.viewButton = new System.Windows.Forms.ToolBarButton();
        this.SuspendLayout();
        this.toolBar1.Appearance = System.Windows.Forms.ToolBarAppearance.Flat;
        this.toolBar1.Buttons.AddRange(new System.Windows.Forms.ToolBarButton[] {
          this.printButton,
          this.sep,
          this.viewButton});
        this.toolBar1.ButtonSize = new System.Drawing.Size(40, 36);
        this.toolBar1.ImageList = this.icons;
        this.toolBar1.Name = "toolBar1";
        this.printButton.ImageIndex = 0;
        this.printButton.Text = "Print";
        this.sep.Style = System.Windows.Forms.ToolBarButtonStyle.Separator;
        this.viewButton.Style = System.Windows.Forms.ToolBarButtonStyle.ToggleButton;
        this.viewButton.Text = "View";
        this.ClientSize = new System.Drawing.Size(292, 200);
        this.Controls.Add(this.toolBar1);
        this.Name = "Shop";
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.ToolBar toolBar1;
      private System.Windows.Forms.ToolBarButton printButton;
      private System.Windows.Forms.ToolBarButton sep;
      private System.Windows.Forms.ToolBarButton viewButton;
      private System.Windows.Forms.ImageList icons;
    }
    """;

  private const string MemberToolBarCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public class ClickBar : ToolBar {
      public string Clicked = "";
      protected override void OnButtonClick(ToolBarButtonClickEventArgs e) {
        this.Clicked += e.Button.Text + ";";
        base.OnButtonClick(e);
      }
    }
    public partial class Shop : Form {
      public Shop() {
        icons = new ImageList(16);
        InitializeComponent();
      }
      public System.Drawing.Size Images => this.toolBar1.ImageSize;
      public System.Drawing.Size Buttons => this.toolBar1.ButtonSize;
      public void Restyle() {
        this.toolBar1.ButtonSize = new System.Drawing.Size(50, 40);
        this.toolBar1.TextAlign = ToolBarTextAlign.Right;
        this.toolBar1.Appearance = ToolBarAppearance.Normal;
        this.viewButton.Style = ToolBarButtonStyle.PushButton;
      }
      public ToolBarTextAlign Align => this.toolBar1.TextAlign;
      public ToolBarAppearance Look => this.toolBar1.Appearance;
      public ToolBarButtonStyle PrintStyle => this.printButton.Style;
      public ToolBarButtonStyle SepStyle => this.sep.Style;
      public ToolBarButtonStyle ViewStyle => this.viewButton.Style;
      public System.Drawing.Rectangle PrintBounds => this.printButton.Rectangle;
      public ToolBar PrintBar => this.printButton.Parent;
      public ToolBar.ToolBarButtonCollection All => this.toolBar1.Buttons;
      public ToolBarButtonClickEventArgs Click(ToolBarButton button) => new ToolBarButtonClickEventArgs(button);
      public bool AutoSized;
      public void Watch() => this.toolBar1.AutoSizeChanged += new EventHandler(this.OnBarAutoSize);
      private void OnBarAutoSize(object sender, EventArgs e) => this.AutoSized = true;
    }
    """;

  [Test]
  public void Given_CodeUsingTheRemovedToolBarsMembers_Then_ItCompilesAndBehavesOnTheToolStrip() {
    var result = Convert(MemberToolBarDesigner, MemberToolBarCode);
    var code = result.Files["Shop.cs"];
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
      Assert.That(designer, Does.Not.Match(@"(?m)^\s*#if").And.Not.Contain("System.Windows.Forms").And.Not.Contain("ButtonSize").And.Not.Contain("Appearance"), designer);
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
      Assert.That(result.UsesCompat, Is.True);
    });

    var shop = Run(result.Files);
    T Get<T>(string name) => (T)shop.GetType().GetProperty(name)!.GetValue(shop)!;
    object? Call(string name, params object?[] arguments) => shop.GetType().GetMethod(name)!.Invoke(shop, arguments);
    var bar = Field<ToolStrip>(shop, "toolBar1");
    var print = Field<ToolStripButton>(shop, "printButton");
    var view = Field<ToolStripButton>(shop, "viewButton");
    var sep = Field<ToolStripSeparator>(shop, "sep");
    Assert.Multiple(() => {
      Assert.That(print.TextImageRelation, Is.EqualTo(TextImageRelation.ImageAboveText), "the text goes under the image unless TextAlign is Right");
      Assert.That(view.TextImageRelation, Is.EqualTo(TextImageRelation.ImageBeforeText), "a button without an image keeps the default");
      Assert.That(print.AutoSize, Is.False);
      Assert.That(print.Size, Is.EqualTo(new System.Drawing.Size(40, 36)), "every button is ButtonSize");
      Assert.That(view.Size, Is.EqualTo(new System.Drawing.Size(40, 36)));
      Assert.That(view.CheckOnClick, Is.True);
      Assert.That(Get<System.Drawing.Size>("Images"), Is.EqualTo(bar.ImageScalingSize));
      Assert.That(Get<System.Drawing.Size>("Buttons"), Is.EqualTo(new System.Drawing.Size(40, 36)));
      Assert.That(Get<object>("Align").ToString(), Is.EqualTo("Underneath"));
      Assert.That(Get<object>("PrintStyle").ToString(), Is.EqualTo("PushButton"));
      Assert.That(Get<object>("SepStyle").ToString(), Is.EqualTo("Separator"));
      Assert.That(Get<object>("ViewStyle").ToString(), Is.EqualTo("ToggleButton"));
      Assert.That(Get<System.Drawing.Rectangle>("PrintBounds"), Is.EqualTo(print.Bounds));
      Assert.That(Get<ToolStrip>("PrintBar"), Is.SameAs(bar));
      Assert.That(Get<ToolStripItemCollection>("All"), Is.SameAs(bar.Items));
      Assert.That(((ToolStripItemClickedEventArgs)Call("Click", print)!).ClickedItem, Is.SameAs(print));
      Assert.That(sep.AutoSize, Is.True, "a separator keeps its own size");
    });

    Call("Restyle");
    Call("Watch");
    bar.AutoSize = !bar.AutoSize;
    Assert.Multiple(() => {
      Assert.That(print.Size, Is.EqualTo(new System.Drawing.Size(50, 40)));
      Assert.That(print.TextImageRelation, Is.EqualTo(TextImageRelation.ImageBeforeText));
      Assert.That(Get<object>("Align").ToString(), Is.EqualTo("Right"));
      Assert.That(Get<object>("Look").ToString(), Is.EqualTo("Normal"));
      Assert.That(view.CheckOnClick, Is.False, "PushButton");
      Assert.That(shop.GetType().GetField("AutoSized")!.GetValue(shop), Is.True);
    });
  }

  [Test]
  public void Given_AClassDerivingFromTheToolBar_Then_ItsButtonClickOverrideRunsForTheStripsClicks() {
    var result = Convert(MemberToolBarDesigner, MemberToolBarCode);
    Assert.That(result.Files["Shop.cs"], Does.Contain("override void OnItemClicked(").And.Contain("base.OnItemClicked(e)"));

    var shop = Run(result.Files);
    var bar = (ToolStrip)Activator.CreateInstance(shop.GetType().Assembly.GetType("Store.ClickBar")!)!;
    var button = new ToolStripButton("One");
    bar.Items.Add(button);
    typeof(ToolStripBase).GetMethod("OnItemClicked", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(bar, [new ToolStripItemClickedEventArgs(button)]);
    Assert.That(bar.GetType().GetField("Clicked")!.GetValue(bar), Is.EqualTo("One;"));
  }
}
