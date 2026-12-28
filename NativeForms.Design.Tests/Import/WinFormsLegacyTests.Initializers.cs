using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1054: the removed controls in object initializers, and classes deriving from them.</summary>
partial class WinFormsLegacyTests {
  private const string InitializerCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public class Shop : Form {
      private readonly StatusBarPanel _held = new() { Style = StatusBarPanelStyle.OwnerDraw, Alignment = HorizontalAlignment.Right };
      public int Clicks;
      public StatusBarPanel Held => _held;
      public MenuItem Open() => new MenuItem { Text = "&Open", MergeOrder = 3, MergeType = MenuMerge.Replace, Shortcut = Shortcut.CtrlO, ShowShortcut = false, RadioCheck = true, Index = 4 };
      public MenuItem Clicked() => new MenuItem("&Click", OnClicked) { MergeOrder = 5 };
      public MenuItem Bar() => new MenuItem { Text = "&File", MenuItems = { new MenuItem { Text = "&New", Shortcut = Shortcut.CtrlN }, "&Recent", new MenuItem { Text = "-" }, { "&Exit", OnClicked } } };
      public MainMenu Main() => new MainMenu { MenuItems = { new MenuItem("&File") } };
      public ContextMenu Context() => new ContextMenu { MenuItems = { "&Copy" } };
      public StatusBarPanel Spring() => new StatusBarPanel { Text = "Spring", AutoSize = StatusBarPanelAutoSize.Spring, BorderStyle = StatusBarPanelBorderStyle.Raised };
      public StatusBarPanel Contents() => new StatusBarPanel { AutoSize = StatusBarPanelAutoSize.Contents, BorderStyle = StatusBarPanelBorderStyle.None };
      public StatusBarPanel Sized(StatusBarPanelAutoSize size) => new StatusBarPanel { AutoSize = size, Width = 40, MinWidth = 60 };
      public StatusBarPanel Iconed(System.Drawing.Icon icon) => new StatusBarPanel { Icon = icon };
      public StatusBar Status() {
        var bar = new StatusBar { ShowPanels = true, Panels = { new StatusBarPanel { Text = "One" }, "Two" } };
        return bar;
      }
      public StatusBar Hidden() => new StatusBar { Text = "Ready", Panels = { new StatusBarPanel { Text = "One" } } };
      public ToolBar Tools() => new ToolBar {
        TextAlign = ToolBarTextAlign.Right,
        Wrappable = false,
        Buttons = {
          new ToolBarButton { Text = "Bold", Style = ToolBarButtonStyle.ToggleButton, Pushed = true },
          new ToolBarButton { Style = ToolBarButtonStyle.Separator },
          new ToolBarButton { Text = "Mixed", PartialPush = true },
        },
      };
      private void OnClicked(object sender, EventArgs e) => ++Clicks;
    }
    """;

  [Test]
  public void Given_RemovedControlsBuiltWithObjectInitializers_Then_TheirMembersAreTranslatedInPlace() {
    var result = ConvertCode(InitializerCode);
    var code = result.Files["Shop.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
      Assert.That(code, Does.Contain("Spring = true"), "a constant translates to constants");
      Assert.That(code, Does.Match(@"\bImage = .*icon"));
      Assert.That(result.Report.Items.Any(i => i.Item == "MenuItem.Index" && i.Detail.StartsWith("Left out", StringComparison.Ordinal)), Is.True, "what has no counterpart is reported");
      Assert.That(result.Report.Items.Any(i => i.Item == "ToolBar.Wrappable"), Is.True);
      Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention));
    });

    var shop = Run(result.Files);
    T Make<T>(string name, params object?[] arguments) => (T)shop.GetType().GetMethod(name)!.Invoke(shop, arguments)!;
    object Size(string name) => Enum.Parse(shop.GetType().GetMethod("Sized")!.GetParameters()[0].ParameterType, name);

    var open = Make<ToolStripMenuItem>("Open");
    var clicked = Make<ToolStripMenuItem>("Clicked");
    clicked.PerformClick();
    var bar = Make<ToolStripMenuItem>("Bar");
    var fileItems = bar.DropDownItems.Cast<ToolStripItem>().ToList();
    fileItems[3].PerformClick();
    Assert.Multiple(() => {
      Assert.That((open.Text, open.MergeIndex, open.MergeAction, open.ShortcutKeys, open.ShowShortcutKeys, open.CheckedGroup is not null),
        Is.EqualTo(("&Open", 3, MergeAction.Replace, Keys.Control | Keys.O, false, true)));
      Assert.That((clicked.Text, clicked.MergeIndex), Is.EqualTo(("&Click", 5)));
      Assert.That(fileItems.Select(i => i.GetType()), Is.EqualTo(new[] { typeof(ToolStripMenuItem), typeof(ToolStripMenuItem), typeof(ToolStripSeparator), typeof(ToolStripMenuItem) }));
      Assert.That(((ToolStripMenuItem)fileItems[0]).ShortcutKeys, Is.EqualTo(Keys.Control | Keys.N));
      Assert.That(shop.GetType().GetField("Clicks")!.GetValue(shop), Is.EqualTo(2));
      Assert.That(Make<MenuStrip>("Main").Items[0].Text, Is.EqualTo("&File"));
      Assert.That(Make<ContextMenuStrip>("Context").Items[0].Text, Is.EqualTo("&Copy"));
    });

    var held = (ToolStripStatusLabel)shop.GetType().GetProperty("Held")!.GetValue(shop)!;
    var spring = Make<ToolStripStatusLabel>("Spring");
    var contents = Make<ToolStripStatusLabel>("Contents");
    var fixedWidth = Make<ToolStripStatusLabel>("Sized", Size("None"));
    var status = Make<StatusStrip>("Status");
    var hidden = Make<StatusStrip>("Hidden");
    Assert.Multiple(() => {
      Assert.That((held.OwnerDraw, held.AutoSize, held.Width), Is.EqualTo((true, false, 100)), "new() is a new panel too");
      Assert.That((spring.Spring, spring.BorderSides, spring.BorderStyle), Is.EqualTo((true, ToolStripStatusLabelBorderSides.All, Border3DStyle.RaisedInner)));
      Assert.That((contents.Spring, contents.AutoSize, contents.BorderSides), Is.EqualTo((false, true, ToolStripStatusLabelBorderSides.None)));
      Assert.That((fixedWidth.AutoSize, fixedWidth.Width), Is.EqualTo((false, 60)));
      Assert.That(Make<ToolStripStatusLabel>("Sized", Size("Spring")).Spring, Is.True);
      Assert.That(status.Items.Select(i => (i.Text, i.Available, i.AutoSize)), Is.EqualTo(new[] { ("One", true, false), ("Two", true, false) }));
      Assert.That((hidden.Text, hidden.Items[0].Available), Is.EqualTo(("Ready", false)), "a new bar shows its Text");
    });

    var tools = Make<ToolStrip>("Tools");
    Assert.Multiple(() => {
      Assert.That(tools.Items.Select(i => i.GetType()), Is.EqualTo(new[] { typeof(ToolStripButton), typeof(ToolStripSeparator), typeof(ToolStripButton) }));
      Assert.That((((ToolStripButton)tools.Items[0]).CheckOnClick, ((ToolStripButton)tools.Items[0]).Checked), Is.EqualTo((true, true)));
      Assert.That(((ToolStripButton)tools.Items[2]).CheckState, Is.EqualTo(CheckState.Indeterminate));
    });
  }

  private const string DerivedCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public class ActionItem : MenuItem {
      public int Own;
      public ActionItem(string text, EventHandler onClick) : base(text, onClick) { MergeOrder = 7; Shortcut = Shortcut.F2; }
      public ActionItem(string text, EventHandler onClick, Shortcut shortcut) : base(text, onClick, shortcut) => Own = MenuItems.Count;
      public ActionItem(string text, MenuItem[] items) : base(text, items) {
        foreach (MenuItem item in MenuItems)
          item.MergeOrder = MergeOrder + 1;
      }
      public ActionItem(string text) : this(text, delegate { }) { }
      public bool Radio { get => RadioCheck; set => RadioCheck = value; }
      public int Order(int MergeOrder) => MergeOrder;
    }
    public class DeepItem : ActionItem {
      public DeepItem() : base("Deep") => MergeOrder = 9;
    }
    public class OwnOrder : MenuItem {
      public new int MergeOrder = 1;
      public int Read() => MergeOrder + this.MergeOrder;
    }
    public class PanelBar : StatusBar {
      public PanelBar() {
        ShowPanels = true;
        Panels.Add(new StatusBarPanel { Text = "One" });
      }
    }
    public class TextBar : StatusBar {
      public TextBar(string text) { Text = text; Panels.Add(new StatusBarPanel { Text = "One" }); }
      public void Toggle() { if (!ShowPanels) ShowPanels = true; else { ShowPanels = false; } }
    }
    public class PlainBar : StatusBar { }
    public class Shop : Form {
      public string Log = "";
      public ActionItem Click() => new ActionItem("&Click", (s, e) => Log += "click;");
      public ActionItem Keyed() => new ActionItem("&Keyed", (s, e) => Log += "keyed;", Shortcut.CtrlK);
      public ActionItem Parent() => new ActionItem("&Parent", new MenuItem[] { new MenuItem("&Child") });
      public DeepItem Deep() => new DeepItem { MergeType = MenuMerge.Remove };
      public OwnOrder Own() => new OwnOrder();
      public PanelBar Panels() => new PanelBar();
      public TextBar Message() => new TextBar("Ready");
      public PlainBar Plain() => new PlainBar();
      private readonly PlainBar _shown = new PlainBar();
      public PlainBar Shown() {
        _shown.ShowPanels = true;
        _shown.Panels.Add(new StatusBarPanel { Text = "One" });
        return _shown;
      }
    }
    """;

  [Test]
  public void Given_ClassesDerivingFromRemovedControls_Then_BaseCallsAndUnqualifiedMembersAreTranslated() {
    var result = ConvertCode(DerivedCode);
    var code = result.Files["Shop.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
      Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention));
    });

    var shop = Run(result.Files);
    object Make(string name) => shop.GetType().GetMethod(name)!.Invoke(shop, null)!;
    object? Call(object target, string name, params object?[] arguments) => target.GetType().GetMethod(name)!.Invoke(target, arguments);
    var click = (ToolStripMenuItem)Make("Click");
    var keyed = (ToolStripMenuItem)Make("Keyed");
    var parent = (ToolStripMenuItem)Make("Parent");
    var deep = (ToolStripMenuItem)Make("Deep");
    click.PerformClick();
    keyed.PerformClick();
    Assert.Multiple(() => {
      Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo("click;keyed;"));
      Assert.That((click.Text, click.MergeIndex, click.ShortcutKeys), Is.EqualTo(("&Click", 7, Keys.F2)));
      Assert.That((keyed.Text, keyed.ShortcutKeys), Is.EqualTo(("&Keyed", Keys.Control | Keys.K)));
      Assert.That((parent.Text, parent.DropDownItems[0].Text, parent.DropDownItems[0].MergeIndex), Is.EqualTo(("&Parent", "&Child", parent.MergeIndex + 1)));
      Assert.That((deep.Text, deep.MergeIndex, deep.MergeAction), Is.EqualTo(("Deep", 9, MergeAction.Remove)));
      Assert.That(Call(click, "Order", 42), Is.EqualTo(42), "a parameter hides the member");
      Assert.That(Call(Make("Own"), "Read"), Is.EqualTo(2), "a member of the class hides the control's");
    });
    var radio = click.GetType().GetProperty("Radio")!;
    radio.SetValue(click, true);
    Assert.That((radio.GetValue(click), click.CheckedGroup is not null), Is.EqualTo((true, true)));
  }

  [Test]
  public void Given_AClassDerivingFromStatusBar_Then_ItShowsItsTextUntilShowPanelsIsSet() {
    var shop = Run(ConvertCode(DerivedCode).Files);
    StatusStrip Make(string name) => (StatusStrip)shop.GetType().GetMethod(name)!.Invoke(shop, null)!;
    var panels = Make("Panels");
    var message = Make("Message");
    var plain = Make("Plain");
    plain.Items.Add(new ToolStripStatusLabel("One"));
    Assert.Multiple(() => {
      Assert.That(panels.Items[0].Available, Is.True);
      Assert.That((message.Text, message.Items[0].Available), Is.EqualTo(("Ready", false)));
      Assert.That(Make("Shown").Items[0].Available, Is.True, "the class is a StatusBar where it is used");
      Assert.That(plain.Items[0].Available, Is.False, "a class without a constructor gets the default too");
    });
    message.GetType().GetMethod("Toggle")!.Invoke(message, null);
    Assert.That(message.Items[0].Available, Is.True);
    message.GetType().GetMethod("Toggle")!.Invoke(message, null);
    Assert.That(message.Items[0].Available, Is.False);
  }
}
