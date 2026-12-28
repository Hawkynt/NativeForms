using System.Drawing;
using System.Reflection;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1020: the removed controls in code that is no plain statement of a block, built in code, or held in a local.</summary>
partial class WinFormsLegacyTests {
  private const string ShapesDesigner = """
    namespace Store {
      partial class Shop {
        private void InitializeComponent() {
          this.statusBar1 = new System.Windows.Forms.StatusBar();
          this.panel = new System.Windows.Forms.StatusBarPanel();
          this.messageBar = new System.Windows.Forms.StatusBar();
          this.statusBar1.Panels.AddRange(new System.Windows.Forms.StatusBarPanel[] { this.panel });
          this.statusBar1.ShowPanels = true;
          this.messageBar.Text = "Hello";
          this.Controls.Add(this.statusBar1);
          this.Controls.Add(this.messageBar);
        }
        private System.Windows.Forms.StatusBar statusBar1;
        private System.Windows.Forms.StatusBarPanel panel;
        private System.Windows.Forms.StatusBar messageBar;
      }
    }
    """;

  private const string ShapesCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public Shop() => InitializeComponent();
      public void Draw() => this.panel.Style = StatusBarPanelStyle.OwnerDraw;
      public void Contents() => panel.AutoSize = StatusBarPanelAutoSize.Contents;
      public void Begin() => this.panel.BeginInit();
      public StatusBarPanelBorderStyle Border { get => this.panel.BorderStyle; set => this.panel.BorderStyle = value; }
      public void Local(bool raised) {
        if (raised)
          this.panel.BorderStyle = StatusBarPanelBorderStyle.Raised;
        else
          this.panel.BorderStyle = StatusBarPanelBorderStyle.None;
      }
      public void Switch(int kind) {
        switch (kind) {
          case 1:
            this.panel.AutoSize = StatusBarPanelAutoSize.Spring;
            break;
          default:
            this.panel.AutoSize = StatusBarPanelAutoSize.None;
            break;
        }
      }
      public void Nested() {
        void Set(StatusBarPanel target) => target.AutoSize = StatusBarPanelAutoSize.Spring;
        Set(this.panel);
      }
      public Action Later() => () => this.panel.BorderStyle = StatusBarPanelBorderStyle.Raised;
      public Action<StatusBarPanel> Typed() => (StatusBarPanel target) => target.Style = StatusBarPanelStyle.Text;
      public void ShowMessagePanels(bool show) => this.messageBar.ShowPanels = show;
      public bool MessagePanels => this.messageBar.ShowPanels;
      public void ShowStatusPanels(bool show) => this.statusBar1.ShowPanels = show;
      public bool StatusPanels => this.statusBar1.ShowPanels;
    }
    """;

  [Test]
  public void Given_TranslatedMembersOutsideABlocksStatements_Then_TheyAreTranslatedInPlace() {
    var result = Convert(ShapesDesigner, ShapesCode);
    var code = result.Files["Shop.cs"];
    var own = code.IndexOf("partial void OnUnsupportedWinFormsMembers", StringComparison.Ordinal) is var at and >= 0 ? code[..at] : code;
    Assert.Multiple(() => {
      Assert.That(own, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
      Assert.That(code, Does.Contain("public void Draw() => this.panel.OwnerDraw = true;"), "one statement stays an expression body");
    });

    var shop = Run(result.Files);
    object? Call(string name, params object?[] arguments) => shop.GetType().GetMethod(name)!.Invoke(shop, arguments);
    var panel = Field<ToolStripStatusLabel>(shop, "panel");
    Call("Draw");
    Assert.That(panel.OwnerDraw, Is.True);
    ((Delegate)Call("Typed")!).DynamicInvoke(panel);
    Assert.That(panel.OwnerDraw, Is.False);
    Call("Contents");
    Assert.That((panel.AutoSize, panel.Spring), Is.EqualTo((true, false)));
    Call("Switch", 1);
    Assert.That(panel.Spring, Is.True);
    Call("Switch", 2);
    Assert.That((panel.AutoSize, panel.Spring), Is.EqualTo((false, false)));
    Call("Nested");
    Assert.That(panel.Spring, Is.True);
    Call("Local", false);
    Assert.That(panel.BorderSides, Is.EqualTo(ToolStripStatusLabelBorderSides.None));
    ((Action)Call("Later")!)();
    Assert.That((panel.BorderSides, panel.BorderStyle), Is.EqualTo((ToolStripStatusLabelBorderSides.All, Border3DStyle.RaisedInner)));
    var border = shop.GetType().GetProperty("Border")!;
    border.SetValue(shop, Enum.Parse(border.PropertyType, "None"));
    Assert.That(panel.BorderSides, Is.EqualTo(ToolStripStatusLabelBorderSides.None));
  }

  [Test]
  public void Given_ShowPanelsSwitchedInCode_When_TheBarIsTheDesigners_Then_ItsTextAndPanelsTakeTurns() {
    var shop = Run(Convert(ShapesDesigner, ShapesCode).Files);
    object? Call(string name, params object?[] arguments) => shop.GetType().GetMethod(name)!.Invoke(shop, arguments);
    bool Get(string name) => (bool)shop.GetType().GetProperty(name)!.GetValue(shop)!;
    var text = Field<ToolStripStatusLabel>(shop, "messageBarText");
    var message = Field<StatusStrip>(shop, "messageBar");
    var panel = Field<ToolStripStatusLabel>(shop, "panel");
    Assert.That((Get("MessagePanels"), Get("StatusPanels")), Is.EqualTo((false, true)));

    Call("ShowMessagePanels", true);
    Call("ShowStatusPanels", false);
    Assert.Multiple(() => {
      Assert.That((Get("MessagePanels"), Get("StatusPanels")), Is.EqualTo((true, false)));
      Assert.That(text.Available, Is.False, "the bar's Text gives way to its panels");
      Assert.That(panel.Available, Is.False);
    });

    Call("ShowMessagePanels", false);
    Call("ShowStatusPanels", true);
    Assert.Multiple(() => {
      Assert.That(text.Available, Is.True);
      Assert.That(text.Text, Is.EqualTo("Hello"));
      Assert.That(message.Items, Has.Count.EqualTo(1));
      Assert.That(panel.Available, Is.True);
    });
  }

  private const string LocalBarCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public class Shop : Form {
      public StatusBar Panels() {
        var bar = new StatusBar();
        bar.Text = "Ready";
        bar.ShowPanels = true;
        bar.Panels.Add(new StatusBarPanel { Text = "One" });
        return bar;
      }
      public StatusBar Message() {
        StatusBar bar = new StatusBar();
        bar.Panels.Add(new StatusBarPanel { Text = "One" });
        bar.Text = "Ready";
        return bar;
      }
      public StatusBarPanel Wide() => new StatusBarPanel { Text = "Wide", Width = 250 };
      public StatusBar Initialized() => new StatusBar { Text = "Ready", ShowPanels = true };
      public void Toggle(StatusBar bar) => bar.ShowPanels = !bar.ShowPanels;
    }
    """;

  [Test]
  public void Given_AStatusBarHeldInALocal_Then_ShowPanelsChoosesBetweenItsTextAndItsPanels() {
    var result = ConvertCode(LocalBarCode);
    var code = result.Files["Shop.cs"];
    Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
    Assert.That(result.UsesCompat, Is.True);

    var shop = Run(result.Files);
    StatusStrip Bar(string name) => (StatusStrip)shop.GetType().GetMethod(name)!.Invoke(shop, null)!;
    void Toggle(StatusStrip bar) => shop.GetType().GetMethod("Toggle")!.Invoke(shop, [bar]);
    var panels = Bar("Panels");
    var message = Bar("Message");
    Assert.Multiple(() => {
      Assert.That(panels.Items[0].Available, Is.True);
      Assert.That(message.Items[0].Available, Is.False, "a new status bar shows its Text, not its panels");
      Assert.That(message.Items, Has.Count.EqualTo(1), "the text takes no place among the panels");
      Assert.That(message.Text, Is.EqualTo("Ready"));
      Assert.That(Bar("Initialized").Text, Is.EqualTo("Ready"));
      Assert.That(((ToolStripStatusLabel)shop.GetType().GetMethod("Wide")!.Invoke(shop, null)!).Width, Is.EqualTo(250), "the initializer decides over the default");
    });

    Toggle(panels);
    Toggle(message);
    Assert.That((panels.Items[0].Available, message.Items[0].Available), Is.EqualTo((false, true)));
  }

  private const string MergeItemCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public class LoggedItem : MenuItem {
      public LoggedItem(string text, EventHandler click) : base(MenuMerge.Replace, 4, Shortcut.F5, text, click, null, null, null) { this.Tag = "logged"; }
    }
    public class Shop : Form {
      public string Log = "";
      public MenuItem Full() => new MenuItem(MenuMerge.MergeItems, 3, Shortcut.CtrlO, "&Open", new EventHandler(OnOpen), this.OnPopup, (s, e) => Log += "select;", new MenuItem[] { new MenuItem("&Recent") });
      public MenuItem Bare() => new System.Windows.Forms.MenuItem(MenuMerge.Add, 0, Shortcut.None, "&Bare", null, null, null, null);
      public object Line() => new MenuItem(MenuMerge.Add, 7, Shortcut.None, "-", null, null, null, null);
      public MenuItem Derived() => new LoggedItem("&Log", OnOpen);
      private void OnOpen(object sender, EventArgs e) => Log += "click;";
      private void OnPopup(object sender, EventArgs e) => Log += "popup;";
    }
    """;

  [Test]
  public void Given_AMenuItemBuiltWithTheEightArgumentConstructor_Then_TheItemHasTheMergeSettingsHandlersAndItems() {
    var result = ConvertCode(MergeItemCode);
    var code = result.Files["Shop.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
      Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention));
    });

    var shop = Run(result.Files);
    object Make(string name) => shop.GetType().GetMethod(name)!.Invoke(shop, null)!;
    var full = (ToolStripMenuItem)Make("Full");
    Assert.Multiple(() => {
      Assert.That(full.Text, Is.EqualTo("&Open"));
      Assert.That(full.MergeAction, Is.EqualTo(MergeAction.MatchOnly));
      Assert.That(full.MergeIndex, Is.EqualTo(3));
      Assert.That(full.ShortcutKeys, Is.EqualTo(Keys.Control | Keys.O));
      Assert.That(full.DropDownItems.Cast<ToolStripItem>().Select(i => i.Text), Is.EqualTo(new[] { "&Recent" }));
    });
    full.PerformClick();
    typeof(ToolStripDropDownItem).GetMethod("OnDropDownOpening", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(full, [EventArgs.Empty]);
    full.PerformHighlight();
    Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo("click;popup;select;"));

    var bare = (ToolStripMenuItem)Make("Bare");
    var derived = (ToolStripMenuItem)Make("Derived");
    Assert.Multiple(() => {
      Assert.That((bare.Text, bare.HasDropDownItems, bare.ShortcutKeys), Is.EqualTo(("&Bare", false, Keys.None)));
      Assert.That(bare.MergeAction, Is.EqualTo(MergeAction.Append));
      Assert.That(Make("Line"), Is.TypeOf<ToolStripSeparator>());
      Assert.That((derived.Text, derived.MergeAction, derived.MergeIndex, derived.ShortcutKeys, derived.Tag),
        Is.EqualTo(("&Log", MergeAction.Replace, 4, Keys.F5, (object)"logged")));
    });
  }

  private static WinFormsConversionResult ConvertCode(string code)
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.cs"] = code }, referenceDirectory: WinFormsReference.Instance.Folder);
}
