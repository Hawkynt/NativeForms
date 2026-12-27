using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#762: the removed menus' owner draw, highlight events, columns and text direction, converted, compiled and run.</summary>
internal sealed partial class WinFormsLegacyTests {
  private const string DrawnMenuDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.colors = new System.Windows.Forms.ContextMenu();
        this.red = new System.Windows.Forms.MenuItem();
        this.green = new System.Windows.Forms.MenuItem();
        this.blue = new System.Windows.Forms.MenuItem();
        this.SuspendLayout();
        this.colors.MenuItems.AddRange(new System.Windows.Forms.MenuItem[] {
          this.red,
          this.green,
          this.blue});
        this.colors.RightToLeft = System.Windows.Forms.RightToLeft.Yes;
        this.red.OwnerDraw = true;
        this.red.Text = "Red";
        this.red.DrawItem += new System.Windows.Forms.DrawItemEventHandler(this.color_DrawItem);
        this.red.MeasureItem += new System.Windows.Forms.MeasureItemEventHandler(this.color_MeasureItem);
        this.red.Select += new System.EventHandler(this.color_Select);
        this.green.BarBreak = true;
        this.green.Text = "Green";
        this.green.Select += new System.EventHandler(this.color_Select);
        this.blue.Break = true;
        this.blue.Text = "Blue";
        this.ClientSize = new System.Drawing.Size(292, 200);
        this.ContextMenu = this.colors;
        this.Name = "Shop";
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.ContextMenu colors;
      private System.Windows.Forms.MenuItem red;
      private System.Windows.Forms.MenuItem green;
      private System.Windows.Forms.MenuItem blue;
    }
    """;

  private const string DrawnMenuCode = """
    using System;
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public class IconItem : MenuItem {
      public string Log = "";
      public IconItem() { this.OwnerDraw = true; this.Text = "Icon"; }
      protected override void OnMeasureItem(MeasureItemEventArgs e) { base.OnMeasureItem(e); e.ItemHeight = 30; e.ItemWidth = 90; }
      protected override void OnDrawItem(DrawItemEventArgs e) {
        base.OnDrawItem(e);
        this.Log += "draw" + e.Bounds.Height + ";";
        e.Graphics.FillRectangle(Brushes.Navy, e.Bounds);
      }
      protected override void OnSelect(EventArgs e) { this.Log += "select;"; base.OnSelect(e); }
    }
    public partial class Shop : Form {
      public string Log = "";
      public IconItem Icon0 = new IconItem();
      public Shop() {
        InitializeComponent();
        this.colors.MenuItems.Add(this.Icon0);
      }
      public bool Drawn => this.red.OwnerDraw && this.green.BarBreak && this.blue.Break;
      public void Hint() => this.green.PerformSelect();
      public void Unhook() => this.red.Select -= new EventHandler(this.color_Select);
      private void color_Select(object sender, EventArgs e) { this.Log += "select " + ((MenuItem)sender).Text + ";"; }
      private void color_MeasureItem(object sender, MeasureItemEventArgs e) {
        SizeF size = e.Graphics.MeasureString("Red", this.Font);
        e.ItemHeight = 44;
        e.ItemWidth = (int)size.Width + 20;
      }
      private void color_DrawItem(object sender, DrawItemEventArgs e) {
        e.DrawBackground();
        using (SolidBrush brush = new SolidBrush(Color.Red))
          e.Graphics.FillRectangle(brush, e.Bounds.X + 2, e.Bounds.Y + 2, 16, 16);
        this.Log += "draw " + e.Index + " " + e.Bounds.Height + " " + ((e.State & DrawItemState.Selected) != 0) + ";";
      }
    }
    """;

  [Test]
  public void Given_OwnerDrawnAndColumnedMenus_Then_TheyCompileAndTheMenuRunsTheirCode() {
    var result = Convert(DrawnMenuDesigner, DrawnMenuCode);
    var code = result.Files["Shop.cs"];
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
      Assert.That(designer, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), designer);
      Assert.That(designer, Does.Contain("this.red.Highlighted +="));
      Assert.That(code, Does.Contain("protected override void OnHighlighted(EventArgs e)"));
    });

    var form = (Form)Run(result.Files);
    string Log() => (string)form.GetType().GetField("Log")!.GetValue(form)!;
    void Call(string name) => form.GetType().GetMethod(name)!.Invoke(form, null);
    var menu = Field<ContextMenuStrip>(form, "colors");
    var icon = (ToolStripMenuItem)menu.Items[3];
    string IconLog() => (string)icon.GetType().GetField("Log")!.GetValue(icon)!;

    Call("Hint");
    Assert.That(Log(), Is.EqualTo("select Green;"), "PerformSelect raises Select without a menu");

    var backend = new HeadlessBackend();
    Application.Run(form, backend);
    menu.Show(form, new System.Drawing.Point(150, 10));
    var popup = backend.Created.OfType<HeadlessPopupPeer>().Single();
    var size = popup.ShowCalls.Single().Size;
    popup.RaisePaint();
    popup.RaiseMouseMove(size.Width - 10, 20); // right to left: the first column is the right one
    popup.RaisePaint();
    Call("Unhook");
    popup.RaiseKeyDown(Keys.Left);
    popup.RaiseKeyDown(Keys.Right);
    icon.Select();
    Assert.Multiple(() => {
      Assert.That(form.GetType().GetProperty("Drawn")!.GetValue(form), Is.True);
      Assert.That(menu.RightToLeft, Is.EqualTo(RightToLeft.Yes));
      Assert.That(size.Height, Is.EqualTo(2 + Math.Max(44, backend.Theme.RowHeight + 30)), "three columns, the last with two rows");
      Assert.That(Log(), Is.EqualTo("select Green;draw 0 44 False;select Red;draw 0 44 True;select Green;"));
      Assert.That(IconLog(), Is.EqualTo("draw30;draw30;select;"));
    });
  }
}
