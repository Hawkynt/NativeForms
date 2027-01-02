using System.Reflection;
using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#762: the members of the removed menus the code-behind uses, translated or served by the compatibility package.</summary>
internal sealed partial class WinFormsLegacyTests {
  private const string MemberMenuDesigner = """
    namespace Store;
    partial class Shop {
      private System.ComponentModel.IContainer components;
      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.mainMenu1 = new System.Windows.Forms.MainMenu(this.components);
        this.fileMenu = new System.Windows.Forms.MenuItem();
        this.openItem = new System.Windows.Forms.MenuItem();
        this.line = new System.Windows.Forms.MenuItem();
        this.exitItem = new System.Windows.Forms.MenuItem();
        this.windowMenu = new System.Windows.Forms.MenuItem();
        this.rowMenu = new System.Windows.Forms.ContextMenu();
        this.copyItem = new System.Windows.Forms.MenuItem();
        this.SuspendLayout();
        this.mainMenu1.MenuItems.AddRange(new System.Windows.Forms.MenuItem[] {
          this.fileMenu,
          this.windowMenu});
        this.fileMenu.MenuItems.AddRange(new System.Windows.Forms.MenuItem[] {
          this.openItem,
          this.line,
          this.exitItem});
        this.fileMenu.Text = "&File";
        this.openItem.DefaultItem = true;
        this.openItem.Text = "&Open";
        this.openItem.MergeType = System.Windows.Forms.MenuMerge.Replace;
        this.openItem.MergeOrder = 1;
        this.line.Text = "-";
        this.exitItem.Text = "E&xit";
        this.windowMenu.MdiList = true;
        this.windowMenu.Text = "&Window";
        this.rowMenu.MenuItems.AddRange(new System.Windows.Forms.MenuItem[] {
          this.copyItem});
        this.copyItem.Text = "&Copy";
        this.ClientSize = new System.Drawing.Size(292, 200);
        this.Menu = this.mainMenu1;
        this.Name = "Shop";
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.MainMenu mainMenu1;
      private System.Windows.Forms.MenuItem fileMenu;
      private System.Windows.Forms.MenuItem openItem;
      private System.Windows.Forms.MenuItem line;
      private System.Windows.Forms.MenuItem exitItem;
      private System.Windows.Forms.MenuItem windowMenu;
      private System.Windows.Forms.ContextMenu rowMenu;
      private System.Windows.Forms.MenuItem copyItem;
    }
    """;

  private const string MemberMenuCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public class RecentItem : MenuItem {
      public int Popups;
      protected override void OnPopup(EventArgs e) { this.Popups++; base.OnPopup(e); }
    }
    public class RowMenu : ContextMenu {
      public int Popups;
      protected override void OnPopup(EventArgs e) { this.Popups++; base.OnPopup(e); }
    }
    public partial class Shop : Form {
      public string Log = "";
      public Shop() {
        InitializeComponent();
        this.rowMenu.Name = "rows";
      }
      public bool FileIsParent => this.fileMenu.IsParent;
      public bool ExitIsParent => this.exitItem.IsParent;
      public bool MainIsParent => this.mainMenu1.IsParent;
      public char ExitKey => this.exitItem.Mnemonic;
      public object OpenParent => this.openItem.Parent;
      public int FileCount => this.fileMenu.MenuItems.Count;
      public MenuItem FirstFileItem => this.fileMenu.MenuItems[0];
      public string Texts() {
        var texts = "";
        foreach (MenuItem item in this.fileMenu.MenuItems)
          texts += item.Text + ";";
        return texts;
      }
      public Form MenuForm => this.mainMenu1.GetForm();
      public MainMenu OpenMain => this.openItem.GetMainMenu();
      public ContextMenu CopyContext => this.copyItem.GetContextMenu();
      public MenuItem WindowList => this.mainMenu1.MdiListItem;
      public bool OpenIsDefault => this.openItem.DefaultItem;
      public string RowMenuName => this.rowMenu.Name;
      public MenuMerge OpenMerge => this.openItem.MergeType;
      public MenuItem Copy() => this.fileMenu.CloneMenu();
      public void AddRecent(MenuItem[] items) => this.fileMenu.MenuItems.Add("&Recent", items);
      public void Merge(MainMenu other) => this.mainMenu1.MergeMenu(other);
      public int Position(int order) => this.fileMenu.FindMergePosition(order);
    }
    """;

  [Test]
  public void Given_CodeUsingTheRemovedMenusMembers_Then_ItCompilesAndBehavesOnTheSuccessors() {
    var result = Convert(MemberMenuDesigner, MemberMenuCode);
    var code = result.Files["Shop.cs"];
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), code);
      Assert.That(designer, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), designer);
      Assert.That(code, Does.Contain("using Hawkynt.NativeForms.WinForms;"));
      Assert.That(designer, Does.Contain("this.mainMenu1.MdiWindowListItem = this.windowMenu;"));
      Assert.That(result.UsesCompat, Is.True, "the project references the compatibility package");
    });

    var shop = Run(result.Files);
    T Get<T>(string name) => (T)shop.GetType().GetProperty(name)!.GetValue(shop)!;
    object? Call(string name, params object?[] arguments) => shop.GetType().GetMethod(name)!.Invoke(shop, arguments);
    var menu = Field<MenuStrip>(shop, "mainMenu1");
    var file = Field<ToolStripMenuItem>(shop, "fileMenu");
    var open = Field<ToolStripMenuItem>(shop, "openItem");
    var window = Field<ToolStripMenuItem>(shop, "windowMenu");
    var rows = Field<ContextMenuStrip>(shop, "rowMenu");
    Assert.Multiple(() => {
      Assert.That(Get<bool>("FileIsParent"), Is.True);
      Assert.That(Get<bool>("ExitIsParent"), Is.False);
      Assert.That(Get<bool>("MainIsParent"), Is.True);
      Assert.That(Get<char>("ExitKey"), Is.EqualTo('X'));
      Assert.That(Get<object>("OpenParent"), Is.SameAs(file));
      Assert.That(Get<int>("FileCount"), Is.EqualTo(3));
      Assert.That(Get<ToolStripMenuItem>("FirstFileItem"), Is.SameAs(open));
      Assert.That(Call("Texts"), Is.EqualTo("&Open;E&xit;"), "the separator is no menu item");
      Assert.That(Get<Form>("MenuForm"), Is.SameAs(shop));
      Assert.That(Get<MenuStrip>("OpenMain"), Is.SameAs(menu));
      Assert.That(Get<ContextMenuStrip>("CopyContext"), Is.SameAs(rows));
      Assert.That(menu.MdiWindowListItem, Is.SameAs(window));
      Assert.That(Get<ToolStripMenuItem>("WindowList"), Is.SameAs(window));
      Assert.That(Get<bool>("OpenIsDefault"), Is.True);
      Assert.That(open.Font!.Value.Style & FontStyle.Bold, Is.EqualTo(FontStyle.Bold), "the default item is bold");
      Assert.That(Get<string>("RowMenuName"), Is.EqualTo("rows"));
      Assert.That(open.MergeAction, Is.EqualTo(MergeAction.Replace));
      Assert.That(open.MergeIndex, Is.EqualTo(1));
      Assert.That(Get<MergeAction>("OpenMerge"), Is.EqualTo(MergeAction.Replace));
    });

    var copy = (ToolStripMenuItem)Call("Copy")!;
    Call("AddRecent", new object[] { new[] { new ToolStripMenuItem("a.txt") } });
    Assert.Multiple(() => {
      Assert.That(copy, Is.Not.SameAs(file));
      Assert.That(copy.Text, Is.EqualTo("&File"));
      Assert.That(copy.DropDownItems, Has.Count.EqualTo(3));
      Assert.That(copy.DropDownItems[1], Is.TypeOf<ToolStripSeparator>());
      Assert.That(((ToolStripMenuItem)file.DropDownItems[3]).Text, Is.EqualTo("&Recent"));
      Assert.That(((ToolStripMenuItem)file.DropDownItems[3]).DropDownItems[0].Text, Is.EqualTo("a.txt"));
      Assert.That(Call("Position", 0), Is.EqualTo(0), "the open item has order 1");
      Assert.That(Call("Position", 1), Is.EqualTo(4), "after every item of that order or lower");
    });

    // A child form's menu replaces the item of the same order and adds the rest by order; an added item stays.
    file.MergeAction = MergeAction.Replace;
    var other = new MenuStrip();
    var replacement = new ToolStripMenuItem("&Edit") { MergeAction = MergeAction.Replace, MergeIndex = 0 };
    var help = new ToolStripMenuItem("&Help") { MergeIndex = 5 };
    other.Items.AddRange(new ToolStripItem[] { replacement, help });
    Call("Merge", other);
    Assert.Multiple(() => {
      Assert.That(menu.Items.Cast<ToolStripItem>().Select(i => i.Text), Is.EqualTo(new[] { "&Edit", "&Window", "&Help" }));
      Assert.That(other.Items, Has.Count.EqualTo(2), "merging copies the items");
    });
  }

  [Test]
  public void Given_ClassesDerivingFromTheRemovedMenus_Then_TheirOverridesRunOnTheSuccessorsHooks() {
    var result = Convert(MemberMenuDesigner, MemberMenuCode);
    var code = result.Files["Shop.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("protected override void OnDropDownOpening(EventArgs e) { this.Popups++; base.OnDropDownOpening(e); }"));
      Assert.That(code, Does.Contain("protected override void OnOpening(System.ComponentModel.CancelEventArgs e)"));
    });

    var shop = Run(result.Files);
    var assembly = shop.GetType().Assembly;
    var recent = (ToolStripMenuItem)Activator.CreateInstance(assembly.GetType("Store.RecentItem")!)!;
    var rowMenu = (ContextMenuStrip)Activator.CreateInstance(assembly.GetType("Store.RowMenu")!)!;
    var opening = 0;
    recent.DropDownOpening += (_, _) => ++opening;
    // The toolkit raises these hooks as the drop-down opens; the overrides run in their place.
    Raise(recent, typeof(ToolStripDropDownItem), "OnDropDownOpening", EventArgs.Empty);
    Raise(rowMenu, typeof(ToolStripDropDown), "OnOpening", new System.ComponentModel.CancelEventArgs());
    Assert.Multiple(() => {
      Assert.That(recent.GetType().GetField("Popups")!.GetValue(recent), Is.EqualTo(1));
      Assert.That(opening, Is.EqualTo(1), "base.OnPopup became base.OnDropDownOpening, which raises the event");
      Assert.That(rowMenu.GetType().GetField("Popups")!.GetValue(rowMenu), Is.EqualTo(1));
    });

    static void Raise(object target, Type declaring, string hook, EventArgs e)
      => declaring.GetMethod(hook, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, [e]);
  }
}
