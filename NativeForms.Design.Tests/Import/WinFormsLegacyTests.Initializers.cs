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

  /// <summary>#1124: the type a new() creates comes from where it stands.</summary>
  [Test]
  public void Given_ATargetTypedNewOfARemovedControl_Then_ItConvertsWhereverItStands() {
    var result = ConvertCode("""
      using System;
      using System.Collections.Generic;
      using System.Linq;
      using System.Windows.Forms;
      namespace Store;
      public class Entry : MenuItem { public string Key { get; set; } = ""; }
      public class Holder {
        public MenuItem Item { get; set; }
        public List<MenuItem> Items { get; } = new();
        public Holder(MenuItem item = null) { Item = item; }
      }
      public class Shop : Form {
        private MenuItem _item;
        private readonly List<MenuItem> _items = new() { new() { MergeOrder = 1 } };
        private readonly MenuItem[] _array = { new() { MergeOrder = 2 }, new() };
        private readonly List<MenuItem> _list = [new() { MergeOrder = 3 }];
        private readonly Dictionary<string, MenuItem> _map = new() { ["x"] = new() { MergeOrder = 4 } };
        private readonly Dictionary<string, MenuItem> _pairs = new() { { "y", new() { MergeOrder = 5 } } };
        private readonly StatusBar _bar = new() { ShowPanels = true };
        public ContextMenu Popup => this.ContextMenu;
        public StatusBar Bar => _bar;
        public Entry Entry;
        public List<int> Orders = new();
        public Shop() {
          Note(_items[0]); Note(_array[0]); Note(_list[0]); Note(_map["x"]); Note(_pairs["y"]);
          _item = new() { MergeOrder = 6 }; Note(_item);
          this._item = new() { MergeOrder = 7, MenuItems = { new MenuItem("x") } }; Note(_item);
          _items.Add(new() { MergeOrder = 8 }); Note(_items[1]);
          _items[0] = new() { MergeOrder = 9 }; Note(_items[0]);
          _array[1] = new() { MergeOrder = 10 }; Note(_array[1]);
          MenuItem local;
          local = new() { MergeOrder = 11 };
          Note(local);
          Note(new() { MergeOrder = 12 });
          Note(item: new() { MergeOrder = 13 });
          Many(1, new() { MergeOrder = 14 }, new() { MergeOrder = 15 });
          var holder = new Holder(new() { MergeOrder = 16 }) { Items = { new() { MergeOrder = 17 } } };
          Note(holder.Item); Note(holder.Items[0]);
          holder.Item = new() { MergeOrder = 18 }; Note(holder.Item);
          Note(Orders.Count > 0 ? new() { MergeOrder = 19 } : local);
          var made = new[] { new MenuItem("a"), new() { MergeOrder = 20 } };
          Note(made[1]);
          Entry = new() { Key = "k", MergeOrder = 21 }; Note(Entry);
          Note((MenuItem)new() { MergeOrder = 22 });
          void Inner(MenuItem item) => Note(item);
          Inner(new() { MergeOrder = 23 });
          Note(Get()); Note(Got); Note(Each().First());
          this.ContextMenu = new() { MenuItems = { new MenuItem("&Copy") } };
          _bar.Panels.Insert(0, new() { Text = "p", AutoSize = StatusBarPanelAutoSize.Spring });
        }
        private MenuItem Get() { return new() { MergeOrder = 24 }; }
        private MenuItem Got { get { return new() { MergeOrder = 25 }; } }
        private IEnumerable<MenuItem> Each() { yield return new() { MergeOrder = 26 }; }
        private void Note(MenuItem item) => Orders.Add(item.MergeOrder);
        private void Many(int n, params MenuItem[] items) { foreach (MenuItem i in items) Note(i); }
      }
      """);
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention));

    var shop = Run(result.Files);
    T Get<T>(string name) => (T)shop.GetType().GetProperty(name)!.GetValue(shop)!;
    Assert.Multiple(() => {
      Assert.That(shop.GetType().GetField("Orders")!.GetValue(shop), Is.EqualTo(Enumerable.Range(1, 26)));
      Assert.That(Get<ContextMenuStrip>("Popup").Items[0].Text, Is.EqualTo("&Copy"));
      Assert.That(Get<StatusStrip>("Bar").Items[0], Is.TypeOf<ToolStripStatusLabel>().With.Property("Spring").True);
    });
  }

  /// <summary>#1135: a new() a lambda returns, or that depends on what a lambda is given, takes its type from the delegate.</summary>
  [Test]
  public void Given_ATargetTypedNewInALambda_Then_TheDelegateTellsItsType() {
    var result = ConvertCode("""
      using System;
      using System.Collections.Concurrent;
      using System.Collections.Generic;
      using System.Linq.Expressions;
      using System.Threading.Tasks;
      using System.Windows.Forms;
      namespace Store;
      public delegate MenuItem Maker(int order);
      public delegate T Maker<in TKey, out T>(TKey order);
      public delegate void Filler(MenuItem parent, List<MenuItem> more);
      public class Factory {
        public Maker Make { get; set; }
        public event Filler Fill;
        public Factory(Func<int, MenuItem> make = null) { if (make != null) Make = n => make(n); }
        public MenuItem Run(int order) { MenuItem item = Make(order); List<MenuItem> more = []; Fill?.Invoke(item, more); foreach (var m in more) item.MenuItems.Add(m); return item; }
      }
      public class Shop : Form {
        public Func<MenuItem> First = () => new() { MergeOrder = 1 };
        private readonly Dictionary<string, Func<int, MenuItem>> _makers = new() { ["a"] = n => new() { MergeOrder = n } };
        private readonly Lazy<MenuItem> _lazy = new(() => new() { MergeOrder = 3 });
        private readonly ConcurrentDictionary<int, MenuItem> _known = new();
        private readonly List<MenuItem> _items = new() { new MenuItem("a") };
        public List<int> Orders = new();
        public Shop() {
          Note(First());
          Note(_makers["a"](2));
          Note(_lazy.Value);
          Note(_known.GetOrAdd(4, n => new() { MergeOrder = n }));
          Maker maker = delegate(int order) { if (order < 0) return null; return new() { MergeOrder = order }; };
          Note(maker(5));
          Maker<int, MenuItem> generic = order => { return new() { MergeOrder = order }; };
          Note(generic(6));
          Note(With(() => new() { MergeOrder = 7 }));
          var factory = new Factory(n => new() { MergeOrder = n });
          factory.Fill += (parent, more) => { parent.MenuItems.Add(new() { MergeOrder = 9 }); more.Add(new() { MergeOrder = 10 }); };
          MenuItem made = factory.Run(8);
          Note(made); foreach (MenuItem child in made.MenuItems) Note(child);
          Func<Task<MenuItem>> later = async () => { await Task.Yield(); return new() { MergeOrder = 11 }; };
          Note(Task.Run(later).Result);
          _items.ForEach(i => { i.MenuItems.Add(new() { MergeOrder = 12 }); });
          MenuItem first = _items[0];
          foreach (MenuItem child in first.MenuItems) Note(child);
          Action<MenuItem> replace = i => { i = new() { MergeOrder = 13 }; Note(i); };
          replace(null);
          Expression<Func<MenuItem>> tree = () => new() { MergeOrder = 14 };
          Note(tree.Compile()());
          Note(new Func<int, Func<MenuItem>>(n => () => new() { MergeOrder = n })(15)());
          factory.Make = order => order > 0 ? new() { MergeOrder = order } : null;
          factory.Fill += delegate { };
          Note(factory.Make(16));
        }
        private MenuItem With(Func<MenuItem> make) => make();
        private void Note(MenuItem item) => Orders.Add(item.MergeOrder);
      }
      """);
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention)));
    var shop = Run(result.Files);
    Assert.That(shop.GetType().GetField("Orders")!.GetValue(shop), Is.EqualTo(Enumerable.Range(1, 16)));
  }

  /// <summary>#1124: a new() whose type the project's declarations do not tell is reported, not guessed.</summary>
  [Test]
  public void Given_ATargetTypedNewWhoseTypeIsNotDeclaredInTheProject_Then_ItIsReported() {
    var result = ConvertCode("""
      using System;
      using System.Linq;
      using System.Windows.Forms;
      namespace Store;
      public class Shop : Form {
        public MenuItem[] Make(string[] names) => names.Select<string, MenuItem>(n => new() { Text = n, MergeOrder = 3 }).ToArray();
        public Func<Button> Press = () => new() { Text = "Press", Enabled = false };
      }
      """);
    var entry = result.Report.Items.Single(i => i.Item == "new()");
    Assert.That((entry.Outcome, entry.Line), Is.EqualTo((MigrationOutcome.NeedsAttention, 6)));
    Assert.That(entry.Detail, Does.Contain("Write the type out"));
  }
}
