using Hawkynt.NativeForms.Drawing;
using Hawkynt.NativeForms.Tests.Fakes;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#762: the removed StatusBar's owner-drawn panels, converted, compiled and painted.</summary>
internal sealed partial class WinFormsLegacyTests {
  private const string DrawnStatusDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.statusBar1 = new System.Windows.Forms.StatusBar();
        this.textPanel = new System.Windows.Forms.StatusBarPanel();
        this.ledPanel = new System.Windows.Forms.StatusBarPanel();
        this.SuspendLayout();
        this.statusBar1.Name = "statusBar1";
        this.statusBar1.Panels.AddRange(new System.Windows.Forms.StatusBarPanel[] {
          this.textPanel,
          this.ledPanel});
        this.statusBar1.ShowPanels = true;
        this.statusBar1.DrawItem += new System.Windows.Forms.StatusBarDrawItemEventHandler(this.statusBar1_DrawItem);
        this.textPanel.Text = "Ready";
        this.ledPanel.Style = System.Windows.Forms.StatusBarPanelStyle.OwnerDraw;
        this.ledPanel.Text = "Led";
        this.ledPanel.Width = 60;
        this.ClientSize = new System.Drawing.Size(400, 200);
        this.Controls.Add(this.statusBar1);
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.StatusBar statusBar1;
      private System.Windows.Forms.StatusBarPanel textPanel;
      private System.Windows.Forms.StatusBarPanel ledPanel;
    }
    """;

  private const string DrawnStatusCode = """
    using System;
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public class LoggingBar : StatusBar {
      public string Drawn = "";
      public LoggingBar() => this.ShowPanels = true;
      protected override void OnDrawItem(StatusBarDrawItemEventArgs e) {
        this.Drawn += e.Panel.Text + e.Index + ";";
        base.OnDrawItem(e);
      }
    }
    public partial class Shop : Form {
      public string Log = "";
      private readonly LoggingBar logging = new LoggingBar();
      public Shop() {
        InitializeComponent();
        StatusBar bar = this.logging;
        var panel = new StatusBarPanel();
        panel.Text = "Own";
        panel.Style = StatusBarPanelStyle.OwnerDraw;
        bar.Panels.Add(panel);
        this.Controls.Add(bar);
      }
      public StatusBarPanelStyle LedStyle => this.ledPanel.Style;
      public StatusBarPanelStyle TextStyle => this.textPanel.Style;
      public string Drawn => this.logging.Drawn;
      public void Toggle(bool drawn) {
        this.textPanel.Style = drawn ? StatusBarPanelStyle.OwnerDraw : StatusBarPanelStyle.Text;
      }
      private void statusBar1_DrawItem(object sender, StatusBarDrawItemEventArgs e) {
        this.Log += (e.Panel == this.ledPanel) + " " + e.Bounds.Width + ";";
        e.Graphics.FillEllipse(Brushes.Lime, e.Bounds.X + 2, e.Bounds.Y + 2, 10, 10);
        var copy = new StatusBarDrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index, e.State, e.Panel, Color.Red, Color.Blue);
        copy.DrawBackground();
      }
    }
    """;

  [Test]
  public void Given_AnOwnerDrawnPanel_Then_ItCompilesAndTheStripRunsItsDrawing() {
    var result = Convert(DrawnStatusDesigner, DrawnStatusCode);
    var code = result.Files["Shop.cs"];
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
      Assert.That(designer, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms").And.Contain("this.ledPanel.OwnerDraw = true;"), designer);
    });

    var shop = Run(result.Files);
    T Get<T>(string name) => (T)shop.GetType().GetProperty(name)!.GetValue(shop)!;
    var backend = new HeadlessBackend();
    Application.Run(shop, backend);
    var bars = backend.Created.OfType<HeadlessCanvasPeer>().ToList();
    var graphics = bars[0].RaisePaint();
    bars[1].RaisePaint();
    Assert.Multiple(() => {
      Assert.That(Get<object>("LedStyle").ToString(), Is.EqualTo("OwnerDraw"));
      Assert.That(Get<object>("TextStyle").ToString(), Is.EqualTo("Text"));
      Assert.That(Get<string>("Drawn"), Is.EqualTo("Own0;"), "an override runs too");
      Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo("True 58;"), "inside the sunken border");
      Assert.That(graphics.DrewText("Ready"), Is.True);
      Assert.That(graphics.DrewText("Led"), Is.False);
      Assert.That(graphics.Operations.Exists(static o => o.StartsWith("fill #FF0000FF")), Is.True, "the handler's own arguments draw");
    });

    shop.GetType().GetMethod("Toggle")!.Invoke(shop, [true]);
    Assert.That(Field<ToolStripStatusLabel>(shop, "textPanel").OwnerDraw, Is.True);
  }
}
