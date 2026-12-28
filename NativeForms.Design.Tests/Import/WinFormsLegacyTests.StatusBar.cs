using System.Reflection;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#762: the members of the removed StatusBar and its panels the designer and the code-behind use.</summary>
internal sealed partial class WinFormsLegacyTests {
  private const string MemberStatusDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.statusBar1 = new System.Windows.Forms.StatusBar();
        this.infoPanel = new System.Windows.Forms.StatusBarPanel();
        this.sizePanel = new System.Windows.Forms.StatusBarPanel();
        this.springPanel = new System.Windows.Forms.StatusBarPanel();
        ((System.ComponentModel.ISupportInitialize)(this.infoPanel)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.sizePanel)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.springPanel)).BeginInit();
        this.SuspendLayout();
        this.statusBar1.Name = "statusBar1";
        this.statusBar1.Panels.AddRange(new System.Windows.Forms.StatusBarPanel[] {
          this.infoPanel,
          this.sizePanel,
          this.springPanel});
        this.statusBar1.ShowPanels = true;
        this.infoPanel.Alignment = System.Windows.Forms.HorizontalAlignment.Center;
        this.infoPanel.MinWidth = 120;
        this.infoPanel.Text = "Info";
        this.infoPanel.Width = 80;
        this.sizePanel.BorderStyle = System.Windows.Forms.StatusBarPanelBorderStyle.None;
        this.sizePanel.Text = "Size";
        this.springPanel.Alignment = System.Windows.Forms.HorizontalAlignment.Right;
        this.springPanel.AutoSize = System.Windows.Forms.StatusBarPanelAutoSize.Spring;
        this.springPanel.Text = "Spring";
        this.ClientSize = new System.Drawing.Size(400, 200);
        this.Controls.Add(this.statusBar1);
        ((System.ComponentModel.ISupportInitialize)(this.infoPanel)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.sizePanel)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.springPanel)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.StatusBar statusBar1;
      private System.Windows.Forms.StatusBarPanel infoPanel;
      private System.Windows.Forms.StatusBarPanel sizePanel;
      private System.Windows.Forms.StatusBarPanel springPanel;
    }
    """;

  private const string MemberStatusCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public class CountingBar : StatusBar {
      public string Clicked = "";
      public CountingBar() => this.ShowPanels = true;
      protected override void OnPanelClick(StatusBarPanelClickEventArgs e) {
        this.Clicked += e.StatusBarPanel.Text + ";";
        base.OnPanelClick(e);
      }
    }
    public partial class Shop : Form {
      public Shop() => InitializeComponent();
      public void Configure() {
        this.sizePanel.AutoSize = StatusBarPanelAutoSize.Contents;
        this.sizePanel.BorderStyle = StatusBarPanelBorderStyle.Raised;
        this.infoPanel.MinWidth = 150;
        this.infoPanel.BeginInit();
        this.infoPanel.EndInit();
      }
      public StatusBarPanelAutoSize SpringSize => this.springPanel.AutoSize;
      public StatusBarPanelAutoSize InfoSize => this.infoPanel.AutoSize;
      public StatusBarPanelBorderStyle SizeBorder => this.sizePanel.BorderStyle;
      public StatusBarPanelBorderStyle InfoBorder => this.infoPanel.BorderStyle;
      public int InfoMin => this.infoPanel.MinWidth;
      public StatusBar InfoBar => this.infoPanel.Parent;
      public HorizontalAlignment InfoAlignment => this.infoPanel.Alignment;
      public StatusBar.StatusBarPanelCollection AllPanels => this.statusBar1.Panels;
      public StatusBarPanel Added() {
        var panel = new StatusBarPanel();
        panel.Text = "New";
        this.statusBar1.Panels.Add(panel);
        return panel;
      }
      public StatusBarPanelClickEventArgs Click(StatusBarPanel panel) => new StatusBarPanelClickEventArgs(panel, MouseButtons.Left, 1, 0, 0);
    }
    """;

  [Test]
  public void Given_CodeUsingTheRemovedStatusBarsMembers_Then_ItCompilesAndBehavesOnTheStatusStrip() {
    var result = Convert(MemberStatusDesigner, MemberStatusCode);
    var code = result.Files["Shop.cs"];
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      // Only the designer's ISupportInitialize brackets, dropped, wait in OnUnsupportedWinFormsMembers.
      Assert.That(code[..code.IndexOf("partial void OnUnsupportedWinFormsMembers", StringComparison.Ordinal)], Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
      Assert.That(designer, Does.Not.Match(@"(?m)^\s*#if").And.Not.Contain("System.Windows.Forms").And.Not.Contain("MinWidth"), designer);
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var shop = Run(result.Files);
    T Get<T>(string name) => (T)shop.GetType().GetProperty(name)!.GetValue(shop)!;
    object? Call(string name, params object?[] arguments) => shop.GetType().GetMethod(name)!.Invoke(shop, arguments);
    var bar = Field<StatusStrip>(shop, "statusBar1");
    var info = Field<ToolStripStatusLabel>(shop, "infoPanel");
    var size = Field<ToolStripStatusLabel>(shop, "sizePanel");
    var spring = Field<ToolStripStatusLabel>(shop, "springPanel");
    Assert.Multiple(() => {
      Assert.That(info.AutoSize, Is.False, "a panel is as wide as its Width unless it sizes itself");
      Assert.That(info.Width, Is.EqualTo(120), "never narrower than MinWidth");
      Assert.That(info.TextAlign, Is.EqualTo(ContentAlignment.MiddleCenter));
      Assert.That(size.AutoSize, Is.False);
      Assert.That(size.Width, Is.EqualTo(100), "the panel's default width");
      Assert.That(size.BorderSides, Is.EqualTo(ToolStripStatusLabelBorderSides.None));
      Assert.That(spring.Spring, Is.True);
      Assert.That(spring.TextAlign, Is.EqualTo(ContentAlignment.MiddleRight));
      Assert.That(Get<object>("SpringSize").ToString(), Is.EqualTo("Spring"));
      Assert.That(Get<object>("InfoSize").ToString(), Is.EqualTo("None"));
      Assert.That(Get<object>("InfoBorder").ToString(), Is.EqualTo("Sunken"));
      Assert.That(Get<StatusStrip>("InfoBar"), Is.SameAs(bar));
      Assert.That(Get<ContentAlignment>("InfoAlignment"), Is.EqualTo(ContentAlignment.MiddleCenter));
      Assert.That(Get<ToolStripItemCollection>("AllPanels"), Is.SameAs(bar.Items));
      Assert.That(Get<int>("InfoMin"), Is.EqualTo(10), "MinWidth defaults to 10");
    });

    Call("Configure");
    var added = (ToolStripStatusLabel)Call("Added")!;
    var args = (ToolStripItemClickedEventArgs)Call("Click", info)!;
    Assert.Multiple(() => {
      Assert.That(size.AutoSize, Is.True, "Contents sizes the label to its text");
      Assert.That(size.Spring, Is.False);
      Assert.That(size.BorderSides, Is.EqualTo(ToolStripStatusLabelBorderSides.All));
      Assert.That(size.BorderStyle, Is.EqualTo(Border3DStyle.RaisedInner));
      Assert.That(Get<object>("SizeBorder").ToString(), Is.EqualTo("Raised"));
      Assert.That(Get<int>("InfoMin"), Is.EqualTo(150));
      Assert.That(info.Width, Is.EqualTo(150), "raising MinWidth widens a narrower panel");
      Assert.That(added.Text, Is.EqualTo("New"));
      Assert.That(added.AutoSize, Is.False);
      Assert.That(added.Width, Is.EqualTo(100));
      Assert.That(added.BorderStyle, Is.EqualTo(Border3DStyle.SunkenOuter));
      Assert.That(added.BorderSides, Is.EqualTo(ToolStripStatusLabelBorderSides.All));
      Assert.That(bar.Items, Does.Contain(added));
      Assert.That(args.ClickedItem, Is.SameAs(info));
    });
  }

  [Test]
  public void Given_AClassDerivingFromTheStatusBar_Then_ItsPanelClickOverrideRunsForTheStripsClicks() {
    var result = Convert(MemberStatusDesigner, MemberStatusCode);
    Assert.That(result.Files["Shop.cs"], Does.Contain("override void OnItemClicked(ToolStripItemClickedEventArgs e)").And.Contain("base.OnItemClicked(e)"));

    var shop = Run(result.Files);
    var bar = (StatusStrip)Activator.CreateInstance(shop.GetType().Assembly.GetType("Store.CountingBar")!)!;
    bar.Bounds = new(0, 0, 300, 24);
    bar.Items.Add(new ToolStripStatusLabel("One") { Spring = true });
    // A click on the panel: pressed and released over it, with no ItemClicked handler subscribed.
    foreach (var hook in new[] { "OnMouseDown", "OnMouseUp" })
      typeof(StatusStrip).GetMethod(hook, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(bar, [new MouseEventArgs(MouseButtons.Left, 50, 10, 0)]);
    Assert.That(bar.GetType().GetField("Clicked")!.GetValue(bar), Is.EqualTo("One;"));
  }

  /// <summary>#1124: PanelClick subscribed in plain code.</summary>
  [Test]
  public void Given_CodeSubscribingToPanelClick_Then_ItsHandlersRunForAClickOnAPanel() {
    var result = ConvertCode("""
      using System.Windows.Forms;
      namespace Store;
      public class Shop : Form {
        public StatusBar Bar = new StatusBar();
        public string Log = "";
        public Shop() {
          Bar.ShowPanels = true;
          var panel = new StatusBarPanel { Text = "One", AutoSize = StatusBarPanelAutoSize.Spring };
          Bar.Panels.Add(panel);
          Bar.PanelClick += new StatusBarPanelClickEventHandler(this.Clicked);
          Bar.PanelClick += Again;
          Bar.PanelClick -= Again;
          Bar.PanelClick += (sender, e) => Log += "lambda " + e.StatusBarPanel.Text + ";";
          Bar.PanelClick += delegate(object sender, StatusBarPanelClickEventArgs e) { var text = e.StatusBarPanel.Text; Log += "delegate " + text + ";"; };
          this.Controls.Add(Bar);
        }
        private void Clicked(object sender, StatusBarPanelClickEventArgs e) {
          if (e.Button == MouseButtons.Left && e.Clicks == 1)
            Log += ((StatusBar)sender).Panels.IndexOf(e.StatusBarPanel) + ";";
        }
        private void Again(object sender, StatusBarPanelClickEventArgs e) { Log += "again;"; }
        private void Where(object sender, StatusBarPanelClickEventArgs e) {
          Log += e.X;
        }
      }
      """);
    Assert.Multiple(() => {
      Assert.That(result.Files["Shop.cs"], Does.Contain("Bar.ItemClicked -= Again;").And.Not.Contain("PanelClick"));
      Assert.That(result.Report.Items.Single(i => i.Item == "StatusBarPanelClickEventArgs.X"), Has.Property("Outcome").EqualTo(MigrationOutcome.NeedsAttention).And.Property("Detail").Contains("no position"));
    });

    var shop = Run(result.Files);
    var bar = (StatusStrip)shop.GetType().GetField("Bar")!.GetValue(shop)!;
    bar.Bounds = new(0, 0, 300, 24);
    foreach (var hook in new[] { "OnMouseDown", "OnMouseUp" })
      typeof(StatusStrip).GetMethod(hook, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(bar, [new MouseEventArgs(MouseButtons.Left, 50, 10, 0)]);
    Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo("0;lambda One;delegate One;"));
  }

  /// <summary>#1124: a bar of InitializeComponent without panels shows its Text on a label, which is no panel.</summary>
  [Test]
  public void Given_CodeSubscribingToPanelClickOfADesignedBar_Then_TheLabelOfItsTextRaisesNothing() {
    var result = Convert("""
      namespace Store;
      partial class Shop {
        private void InitializeComponent() {
          this.bar = new System.Windows.Forms.StatusBar();
          this.bar.Text = "Ready";
          this.Controls.Add(this.bar);
        }
        private System.Windows.Forms.StatusBar bar;
      }
      """, """
      using System.Windows.Forms;
      namespace Store;
      public partial class Shop : Form {
        public string Log = "";
        public Shop() {
          InitializeComponent();
          this.bar.PanelClick += this.Clicked;
        }
        private void Clicked(object sender, StatusBarPanelClickEventArgs e) => Log += e.StatusBarPanel.Text + ";";
      }
      """);

    var shop = Run(result.Files);
    var bar = Field<StatusStrip>(shop, "bar");
    bar.Bounds = new(0, 0, 300, 24);
    void Click() {
      foreach (var hook in new[] { "OnMouseDown", "OnMouseUp" })
        typeof(StatusStrip).GetMethod(hook, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(bar, [new MouseEventArgs(MouseButtons.Left, 50, 10, 0)]);
    }
    Click();
    Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo(""));
    bar.Items.Insert(0, new ToolStripStatusLabel("One") { AutoSize = false, Width = 100 });
    Click();
    Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo("One;"));
  }
}
