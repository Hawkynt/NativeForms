using System.Data;
using System.Drawing;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#468: the controls .NET removed (MainMenu, ContextMenu, ToolBar, StatusBar, DataGrid), converted onto their successors.</summary>
[TestFixture]
internal sealed partial class WinFormsLegacyTests : ImportFixture {
  private const string MenuDesigner = """
    namespace Store;
    partial class Shop {
      private System.ComponentModel.IContainer components;
      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.mainMenu1 = new System.Windows.Forms.MainMenu(this.components);
        this.fileMenu = new System.Windows.Forms.MenuItem();
        this.openItem = new System.Windows.Forms.MenuItem();
        this.separator = new System.Windows.Forms.MenuItem();
        this.smallItem = new System.Windows.Forms.MenuItem();
        this.largeItem = new System.Windows.Forms.MenuItem();
        this.mdiItem = new System.Windows.Forms.MenuItem();
        this.rowMenu = new System.Windows.Forms.ContextMenu();
        this.deleteItem = new System.Windows.Forms.MenuItem();
        this.list = new System.Windows.Forms.ListBox();
        this.SuspendLayout();
        this.mainMenu1.MenuItems.AddRange(new System.Windows.Forms.MenuItem[] {
          this.fileMenu});
        this.fileMenu.Index = 0;
        this.fileMenu.MenuItems.AddRange(new System.Windows.Forms.MenuItem[] {
          this.openItem,
          this.separator,
          this.smallItem,
          this.largeItem,
          this.mdiItem});
        this.fileMenu.Text = "&File";
        this.openItem.Index = 0;
        this.openItem.Shortcut = System.Windows.Forms.Shortcut.CtrlO;
        this.openItem.Text = "&Open";
        this.openItem.Click += new System.EventHandler(this.openItem_Click);
        this.separator.Index = 1;
        this.separator.Text = "-";
        this.smallItem.Index = 2;
        this.smallItem.RadioCheck = true;
        this.smallItem.Checked = true;
        this.smallItem.Text = "&Small";
        this.largeItem.Index = 3;
        this.largeItem.RadioCheck = true;
        this.largeItem.Text = "&Large";
        this.largeItem.ShowShortcut = false;
        this.largeItem.Shortcut = System.Windows.Forms.Shortcut.CtrlShiftF5;
        this.mdiItem.Index = 4;
        this.mdiItem.MdiList = true;
        this.mdiItem.Text = "&Window";
        this.rowMenu.MenuItems.AddRange(new System.Windows.Forms.MenuItem[] {
          this.deleteItem});
        this.rowMenu.Popup += new System.EventHandler(this.rowMenu_Popup);
        this.deleteItem.Index = 0;
        this.deleteItem.Text = "&Delete";
        this.list.ContextMenu = this.rowMenu;
        this.list.Location = new System.Drawing.Point(8, 8);
        this.list.Size = new System.Drawing.Size(200, 100);
        this.list.Name = "list";
        this.AutoScaleBaseSize = new System.Drawing.Size(5, 13);
        this.ClientSize = new System.Drawing.Size(292, 200);
        this.Controls.Add(this.list);
        this.Menu = this.mainMenu1;
        this.Name = "Shop";
        this.Text = "Shop";
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.MainMenu mainMenu1;
      private System.Windows.Forms.MenuItem fileMenu;
      private System.Windows.Forms.MenuItem openItem;
      private System.Windows.Forms.MenuItem separator;
      private System.Windows.Forms.MenuItem smallItem;
      private System.Windows.Forms.MenuItem largeItem;
      private System.Windows.Forms.MenuItem mdiItem;
      private System.Windows.Forms.ContextMenu rowMenu;
      private System.Windows.Forms.MenuItem deleteItem;
      private System.Windows.Forms.ListBox list;
    }
    """;

  private const string MenuCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public string Log = "";
      public Shop() {
        InitializeComponent();
        MenuItem help = new MenuItem("&Help");
        help.MenuItems.Add(new MenuItem("&About", new EventHandler(this.About), Shortcut.F1));
        help.MenuItems.Add("-");
        help.MenuItems.Add("&Contents", this.About);
        this.mainMenu1.MenuItems.Add(help);
        help.MenuItems.Add(0, new MenuItem("&Index"));
      }
      public ContextMenu Extra = new ContextMenu(new MenuItem[] { new MenuItem("&Copy"), new MenuItem("-") });
      public void ShowRowMenu() => this.rowMenu.Show(this.list, new System.Drawing.Point(4, 4));
      public bool Small => this.smallItem.RadioCheck;
      public bool IsItem(object sender) => sender is MenuItem && (sender as MenuItem) != null;
      public void Open() => this.openItem.PerformClick();
      public Keys OpenKeys => this.openItem.Shortcut;
      private void openItem_Click(object sender, EventArgs e) => Log += "open;";
      private void About(object sender, EventArgs e) => Log += "about;";
      private void rowMenu_Popup(object sender, EventArgs e) => Log += "popup;";
    }
    """;

  [Test]
  public void Given_AMainMenuWithFileOpen_Then_AMenuStripHasTheItemWithItsShortcutAndHandler() {
    var result = Convert(MenuDesigner, MenuCode);
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Match(@"(?m)^\s*#if").And.Not.Contain("System.Windows.Forms").And.Not.Contain(".Index ="));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });
    Assert.That(DesignScene.Build(DesignDocument.Parse(designer), ToolkitCatalog.Catalog).Find("mainMenu1"), Is.TypeOf<MenuStrip>(), "the designer opens the form");

    var shop = Run(result.Files);
    var menu = Field<MenuStrip>(shop, "mainMenu1");
    var file = (ToolStripMenuItem)menu.Items[0];
    var open = Field<ToolStripMenuItem>(shop, "openItem");
    shop.GetType().GetMethod("Open")!.Invoke(shop, null);
    Assert.Multiple(() => {
      Assert.That(shop.Controls, Does.Contain(menu));
      Assert.That(menu.Dock, Is.EqualTo(DockStyle.Top));
      Assert.That(shop.ClientSize.Height, Is.EqualTo(200 + WinFormsLegacy.MenuHeight), "the form keeps its client area below the menu");
      Assert.That(Field<ListBox>(shop, "list").Location, Is.EqualTo(new Point(8, 8 + WinFormsLegacy.MenuHeight)));
      Assert.That(file.Text, Is.EqualTo("&File"));
      Assert.That(file.DropDownItems[0], Is.SameAs(open));
      Assert.That(file.DropDownItems[1], Is.TypeOf<ToolStripSeparator>());
      Assert.That(open.Text, Is.EqualTo("&Open"));
      Assert.That(open.ShortcutKeys, Is.EqualTo(Keys.Control | Keys.O));
      Assert.That(shop.GetType().GetProperty("OpenKeys")!.GetValue(shop), Is.EqualTo(Keys.Control | Keys.O));
      Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo("open;"), "the original handler");
      Assert.That(Field<ToolStripMenuItem>(shop, "largeItem").ShortcutKeys, Is.EqualTo(Keys.Control | Keys.Shift | Keys.F5));
      Assert.That(Field<ToolStripMenuItem>(shop, "largeItem").ShowShortcutKeys, Is.False);
      Assert.That(Field<ToolStripMenuItem>(shop, "smallItem").CheckedGroup, Is.Not.Null.And.EqualTo(Field<ToolStripMenuItem>(shop, "largeItem").CheckedGroup));
      Assert.That(Field<ListBox>(shop, "list").ContextMenuStrip, Is.SameAs(Field<ContextMenuStrip>(shop, "rowMenu")));
    });

    var help = (ToolStripMenuItem)menu.Items[1];
    var extra = (ContextMenuStrip)shop.GetType().GetField("Extra")!.GetValue(shop)!;
    Assert.Multiple(() => {
      Assert.That(help.DropDownItems[0].Text, Is.EqualTo("&Index"), "MenuItems.Add(index, item) inserts");
      Assert.That(extra.Items, Has.Count.EqualTo(2));
      Assert.That(extra.Items[1], Is.TypeOf<ToolStripSeparator>());
      Assert.That(shop.GetType().GetProperty("Small")!.GetValue(shop), Is.True, "RadioCheck reads the CheckedGroup");
      Assert.That(shop.GetType().GetMethod("IsItem")!.Invoke(shop, [open]), Is.True, "is and as name the successor");
    });
    help.DropDownItems.RemoveAt(0);
    ((ToolStripMenuItem)help.DropDownItems[0]).PerformClick();
    Field<ToolStripMenuItem>(shop, "largeItem").Checked = true;
    Assert.Multiple(() => {
      Assert.That(help.DropDownItems, Has.Count.EqualTo(3));
      Assert.That(((ToolStripMenuItem)help.DropDownItems[0]).ShortcutKeys, Is.EqualTo(Keys.F1));
      Assert.That(help.DropDownItems[1], Is.TypeOf<ToolStripSeparator>());
      Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo("open;about;"));
      Assert.That(Field<ToolStripMenuItem>(shop, "smallItem").Checked, Is.False, "radio items between the same separators uncheck each other");
      Assert.That(result.Report.Items, Has.Some.Matches<MigrationItem>(i => i.Item.Contains("mdiItem.MdiList", StringComparison.Ordinal) && i.Line > 0));
    });
  }

  [Test]
  public void Every_Shortcut_name_parses_to_the_Keys_chord_of_its_value() {
    var reference = WinFormsReference.Instance;
    var shortcut = reference.WinForms.GetTypeByMetadataName("System.Windows.Forms.Shortcut")!;
    var keys = reference.WinForms.GetTypeByMetadataName("System.Windows.Forms.Keys")!.GetMembers().OfType<IFieldSymbol>()
      .Where(f => f.HasConstantValue).GroupBy(f => f.Name).ToDictionary(g => g.Key, g => System.Convert.ToInt64(g.First().ConstantValue));
    var members = shortcut.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).ToList();
    Assert.That(members, Has.Count.GreaterThan(100));
    Assert.Multiple(() => {
      foreach (var member in members) {
        var parsed = WinFormsLegacy.ShortcutKeys(member.Name);
        Assert.That(parsed, Is.Not.Null, member.Name);
        if (parsed is not null)
          Assert.That(parsed.Aggregate(0L, (chord, key) => chord | keys[key]), Is.EqualTo(System.Convert.ToInt64(member.ConstantValue)), member.Name);
      }
    });
  }

  private const string ToolBarDesigner = """
    namespace Store;
    partial class Shop {
      private System.ComponentModel.IContainer components;
      private void InitializeComponent() {
        this.components = new System.ComponentModel.Container();
        this.toolBar1 = new System.Windows.Forms.ToolBar();
        this.newButton = new System.Windows.Forms.ToolBarButton();
        this.openButton = new System.Windows.Forms.ToolBarButton();
        this.gap = new System.Windows.Forms.ToolBarButton();
        this.boldButton = new System.Windows.Forms.ToolBarButton();
        this.moreButton = new System.Windows.Forms.ToolBarButton();
        this.moreMenu = new System.Windows.Forms.ContextMenu();
        this.sideBar = new System.Windows.Forms.ToolBar();
        this.upButton = new System.Windows.Forms.ToolBarButton();
        this.downButton = new System.Windows.Forms.ToolBarButton();
        this.SuspendLayout();
        this.toolBar1.Appearance = System.Windows.Forms.ToolBarAppearance.Flat;
        this.toolBar1.Buttons.AddRange(new System.Windows.Forms.ToolBarButton[] {
          this.newButton,
          this.openButton,
          this.gap,
          this.boldButton,
          this.moreButton});
        this.toolBar1.DropDownArrows = true;
        this.toolBar1.ImageList = this.icons;
        this.toolBar1.Name = "toolBar1";
        this.toolBar1.ShowToolTips = true;
        this.toolBar1.Size = new System.Drawing.Size(292, 28);
        this.toolBar1.TextAlign = System.Windows.Forms.ToolBarTextAlign.Right;
        this.toolBar1.ButtonClick += new System.Windows.Forms.ToolBarButtonClickEventHandler(this.toolBar1_ButtonClick);
        this.newButton.ImageIndex = 0;
        this.newButton.Text = "New";
        this.newButton.ToolTipText = "New file";
        this.openButton.ImageIndex = 1;
        this.openButton.Text = "Open";
        this.gap.Style = System.Windows.Forms.ToolBarButtonStyle.Separator;
        this.boldButton.Style = System.Windows.Forms.ToolBarButtonStyle.ToggleButton;
        this.boldButton.Pushed = true;
        this.boldButton.Text = "Bold";
        this.moreButton.DropDownMenu = this.moreMenu;
        this.moreButton.Style = System.Windows.Forms.ToolBarButtonStyle.DropDownButton;
        this.moreButton.Text = "More";
        this.sideBar.Buttons.AddRange(new System.Windows.Forms.ToolBarButton[] {
          this.upButton,
          this.downButton});
        this.sideBar.Dock = System.Windows.Forms.DockStyle.Left;
        this.sideBar.Name = "sideBar";
        this.sideBar.ButtonClick += new System.Windows.Forms.ToolBarButtonClickEventHandler(this.sideBar_ButtonClick);
        this.upButton.Text = "Up";
        this.upButton.ToolTipText = "Move up";
        this.downButton.Text = "Down";
        this.ClientSize = new System.Drawing.Size(292, 200);
        this.Controls.Add(this.sideBar);
        this.Controls.Add(this.toolBar1);
        this.Name = "Shop";
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.ToolBar toolBar1;
      private System.Windows.Forms.ToolBarButton newButton;
      private System.Windows.Forms.ToolBarButton openButton;
      private System.Windows.Forms.ToolBarButton gap;
      private System.Windows.Forms.ToolBarButton boldButton;
      private System.Windows.Forms.ToolBarButton moreButton;
      private System.Windows.Forms.ContextMenu moreMenu;
      private System.Windows.Forms.ImageList icons;
      private System.Windows.Forms.ToolBar sideBar;
      private System.Windows.Forms.ToolBarButton upButton;
      private System.Windows.Forms.ToolBarButton downButton;
    }
    """;

  private const string ToolBarCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public string Log = "";
      // The image list comes from here, so the test does not depend on how the ImageList constructor imports.
      public Shop() {
        icons = new ImageList(16);
        InitializeComponent();
      }
      private void toolBar1_ButtonClick(object sender, ToolBarButtonClickEventArgs e) {
        switch (toolBar1.Buttons.IndexOf(e.Button)) {
          case 0:
            Log += "new;";
            break;
          case 1:
            Log += "open;";
            break;
          case 3:
            Log += "bold;";
            break;
        }
      }
      private void sideBar_ButtonClick(object sender, ToolBarButtonClickEventArgs e) {
        Log += e.Button.Text + (e.Button.Pushed ? "!" : "") + ";";
      }
      public bool BoldPushed => this.toolBar1.Buttons[3].Pushed;
    }
    """;

  [Test]
  public void Given_AButtonClickSwitchOnThreeButtons_Then_EachToolStripButtonRunsItsBranchAsItsOwnHandler() {
    var result = Convert(ToolBarDesigner, ToolBarCode);
    var designer = result.Files["Shop.Designer.cs"];
    var code = result.Files["Shop.cs"];
    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Match(@"(?m)^\s*#if").And.Not.Contain("System.Windows.Forms"));
      Assert.That(code, Does.Not.Contain("toolBar1_ButtonClick"), "the switch is split");
      Assert.That(code, Does.Contain("void newButton_Click(object sender, System.EventArgs e)"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });
    Assert.That(DesignScene.Build(DesignDocument.Parse(designer), ToolkitCatalog.Catalog).Find("toolBar1"), Is.TypeOf<ToolStrip>(), "the designer opens the form");

    var shop = Run(result.Files);
    var bar = Field<ToolStrip>(shop, "toolBar1");
    var log = () => (string)shop.GetType().GetField("Log")!.GetValue(shop)!;
    Assert.Multiple(() => {
      Assert.That(bar.Dock, Is.EqualTo(DockStyle.Top));
      Assert.That(bar.Items, Has.Count.EqualTo(5));
      Assert.That(bar.Items[2], Is.TypeOf<ToolStripSeparator>());
      Assert.That(bar.Items[4], Is.TypeOf<ToolStripSplitButton>(), "DropDownArrows gives the drop-down button an arrow of its own");
      Assert.That(((ToolStripSplitButton)bar.Items[4]).DropDown, Is.SameAs(Field<ContextMenuStrip>(shop, "moreMenu")));
      Assert.That(Field<ToolStripButton>(shop, "newButton").ImageList, Is.SameAs(Field<ImageList>(shop, "icons")));
      Assert.That(Field<ToolStripButton>(shop, "newButton").ToolTipText, Is.EqualTo("New file"));
      Assert.That(Field<ToolStripButton>(shop, "upButton").ToolTipText, Is.Empty.Or.Null, "without ShowToolTips WinForms showed none");
      Assert.That(Field<ToolStripButton>(shop, "boldButton").CheckOnClick, Is.True);
      Assert.That(Field<ToolStripButton>(shop, "boldButton").Checked, Is.True);
      Assert.That(shop.GetType().GetProperty("BoldPushed")!.GetValue(shop), Is.True);
    });

    Field<ToolStripButton>(shop, "newButton").PerformClick();
    Field<ToolStripButton>(shop, "openButton").PerformClick();
    Field<ToolStripButton>(shop, "boldButton").PerformClick();
    Field<ToolStripButton>(shop, "upButton").PerformClick();
    Assert.That(log(), Is.EqualTo("new;open;bold;Up;"), "each branch on its own button; the adapter passes the button as e.ClickedItem");
  }

  private const string StatusBarDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.statusBar1 = new System.Windows.Forms.StatusBar();
        this.statePanel = new System.Windows.Forms.StatusBarPanel();
        this.clockPanel = new System.Windows.Forms.StatusBarPanel();
        this.messageBar = new System.Windows.Forms.StatusBar();
        ((System.ComponentModel.ISupportInitialize)(this.statePanel)).BeginInit();
        ((System.ComponentModel.ISupportInitialize)(this.clockPanel)).BeginInit();
        this.SuspendLayout();
        this.statusBar1.Location = new System.Drawing.Point(0, 180);
        this.statusBar1.Name = "statusBar1";
        this.statusBar1.Panels.AddRange(new System.Windows.Forms.StatusBarPanel[] {
          this.statePanel,
          this.clockPanel});
        this.statusBar1.ShowPanels = true;
        this.statusBar1.Size = new System.Drawing.Size(292, 22);
        this.statusBar1.PanelClick += new System.Windows.Forms.StatusBarPanelClickEventHandler(this.statusBar1_PanelClick);
        this.statePanel.AutoSize = System.Windows.Forms.StatusBarPanelAutoSize.Spring;
        this.statePanel.Text = "Ready";
        this.statePanel.Width = 200;
        this.clockPanel.AutoSize = System.Windows.Forms.StatusBarPanelAutoSize.Contents;
        this.clockPanel.BorderStyle = System.Windows.Forms.StatusBarPanelBorderStyle.Raised;
        this.clockPanel.Text = "12:00";
        this.clockPanel.ToolTipText = "Time";
        this.messageBar.Name = "messageBar";
        this.messageBar.Text = "Loading";
        this.ClientSize = new System.Drawing.Size(292, 202);
        this.Controls.Add(this.messageBar);
        this.Controls.Add(this.statusBar1);
        ((System.ComponentModel.ISupportInitialize)(this.statePanel)).EndInit();
        ((System.ComponentModel.ISupportInitialize)(this.clockPanel)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.StatusBar statusBar1;
      private System.Windows.Forms.StatusBarPanel statePanel;
      private System.Windows.Forms.StatusBarPanel clockPanel;
      private System.Windows.Forms.StatusBar messageBar;
    }
    """;

  private const string StatusBarCode = """
    using System;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public string Log = "";
      public Shop() => InitializeComponent();
      public void Done() => messageBar.Text = "Done";
      public string Message => this.messageBar.Text;
      private void statusBar1_PanelClick(object sender, StatusBarPanelClickEventArgs e) => Log += e.StatusBarPanel.Text + ";";
    }
    """;

  [Test]
  public void Given_AStatusBarWithPanelsAndOneWithText_Then_StatusStripsShowTheirLabels() {
    var result = Convert(StatusBarDesigner, StatusBarCode);
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Match(@"(?m)^\s*#if").And.Not.Contain("System.Windows.Forms"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });
    Assert.That(DesignScene.Build(DesignDocument.Parse(designer), ToolkitCatalog.Catalog).Find("statusBar1"), Is.TypeOf<StatusStrip>(), "the designer opens the form");

    var shop = Run(result.Files);
    var bar = Field<StatusStrip>(shop, "statusBar1");
    var state = Field<ToolStripStatusLabel>(shop, "statePanel");
    var clock = Field<ToolStripStatusLabel>(shop, "clockPanel");
    var message = Field<StatusStrip>(shop, "messageBar");
    shop.GetType().GetMethod("Done")!.Invoke(shop, null);
    state.PerformClick();
    clock.PerformClick();
    Assert.Multiple(() => {
      Assert.That(bar.Dock, Is.EqualTo(DockStyle.Bottom));
      Assert.That(bar.Items, Is.EqualTo(new ToolStripItem[] { state, clock }));
      Assert.That(state.Spring, Is.True);
      Assert.That(state.Text, Is.EqualTo("Ready"));
      Assert.That(state.BorderSides, Is.EqualTo(ToolStripStatusLabelBorderSides.All));
      Assert.That(state.BorderStyle, Is.EqualTo(Border3DStyle.SunkenOuter), "panels are sunken unless they say otherwise");
      Assert.That(clock.BorderStyle, Is.EqualTo(Border3DStyle.RaisedInner));
      Assert.That(clock.Spring, Is.False);
      Assert.That(clock.ToolTipText, Is.EqualTo("Time"));
      Assert.That(message.Items, Has.Count.EqualTo(1));
      Assert.That(message.Items[0].Text, Is.EqualTo("Done"), "a bar without panels shows its Text in a label of its own");
      Assert.That(shop.GetType().GetProperty("Message")!.GetValue(shop), Is.EqualTo("Done"));
      Assert.That(((ToolStripStatusLabel)message.Items[0]).Spring, Is.True);
      Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo("Ready;12:00;"), "PanelClick passes the panel as e.ClickedItem");
      Assert.That(result.Report.Items, Has.Some.Matches<MigrationItem>(i => i.Item == "statePanel.Width" && i.Line > 0));
    });
  }

  private const string GridDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.dataGrid1 = new System.Windows.Forms.DataGrid();
        this.customerStyle = new System.Windows.Forms.DataGridTableStyle();
        this.nameColumn = new System.Windows.Forms.DataGridTextBoxColumn();
        this.activeColumn = new System.Windows.Forms.DataGridBoolColumn();
        this.orderStyle = new System.Windows.Forms.DataGridTableStyle();
        ((System.ComponentModel.ISupportInitialize)(this.dataGrid1)).BeginInit();
        this.SuspendLayout();
        this.dataGrid1.CaptionText = "Customers";
        this.dataGrid1.DataMember = "Customers";
        this.dataGrid1.HeaderForeColor = System.Drawing.SystemColors.ControlText;
        this.dataGrid1.Location = new System.Drawing.Point(8, 8);
        this.dataGrid1.Name = "dataGrid1";
        this.dataGrid1.Size = new System.Drawing.Size(276, 180);
        this.dataGrid1.TableStyles.AddRange(new System.Windows.Forms.DataGridTableStyle[] {
          this.customerStyle,
          this.orderStyle});
        this.dataGrid1.Navigate += new System.Windows.Forms.NavigateEventHandler(this.dataGrid1_Navigate);
        this.customerStyle.AlternatingBackColor = System.Drawing.Color.Linen;
        this.customerStyle.DataGrid = this.dataGrid1;
        this.customerStyle.GridColumnStyles.AddRange(new System.Windows.Forms.DataGridColumnStyle[] {
          this.nameColumn,
          this.activeColumn});
        this.customerStyle.HeaderForeColor = System.Drawing.SystemColors.ControlText;
        this.customerStyle.MappingName = "Customers";
        this.customerStyle.ReadOnly = true;
        this.nameColumn.Format = "";
        this.nameColumn.FormatInfo = null;
        this.nameColumn.HeaderText = "Name";
        this.nameColumn.MappingName = "Name";
        this.nameColumn.NullText = "-";
        this.nameColumn.Width = 120;
        this.activeColumn.HeaderText = "Active";
        this.activeColumn.MappingName = "Active";
        this.activeColumn.AllowNull = false;
        this.orderStyle.DataGrid = this.dataGrid1;
        this.orderStyle.MappingName = "Orders";
        this.ClientSize = new System.Drawing.Size(292, 196);
        this.Controls.Add(this.dataGrid1);
        ((System.ComponentModel.ISupportInitialize)(this.dataGrid1)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.DataGrid dataGrid1;
      private System.Windows.Forms.DataGridTableStyle customerStyle;
      private System.Windows.Forms.DataGridTextBoxColumn nameColumn;
      private System.Windows.Forms.DataGridBoolColumn activeColumn;
      private System.Windows.Forms.DataGridTableStyle orderStyle;
    }
    """;

  private const string GridCode = """
    using System;
    using System.Data;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public Shop() {
        InitializeComponent();
        var data = new DataSet();
        var customers = data.Tables.Add("Customers");
        customers.Columns.Add("Name", typeof(string));
        customers.Columns.Add("Active", typeof(bool));
        customers.Rows.Add("Ada", true);
        customers.Rows.Add(DBNull.Value, false);
        dataGrid1.SetDataBinding(data, "Customers");
        dataGrid1.CurrentCell = new DataGridCell(1, 0);
        dataGrid1.CaptionText = "All customers";
      }
      public int Row => dataGrid1.CurrentCell.RowNumber;
      private void dataGrid1_Navigate(object sender, NavigateEventArgs e) { }
    }
    """;

  [Test]
  public void Given_ADataGridWithATableStyleOfTwoColumns_Then_ADataGridViewHasTwoBoundColumns() {
    var result = Convert(GridDesigner, GridCode);
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(designer, Does.Not.Match(@"(?m)^\s*#if").And.Not.Contain("System.Windows.Forms").And.Not.Contain("customerStyle"));
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });
    var scene = DesignScene.Build(DesignDocument.Parse(designer), ToolkitCatalog.Catalog);
    Assert.That(((DataGridView)scene.Find("dataGrid1")!).Columns, Has.Count.EqualTo(2), "the designer opens the form with the columns");

    var shop = Run(result.Files);
    var grid = Field<DataGridView>(shop, "dataGrid1");
    var caption = Field<Label>(shop, "dataGrid1Caption");
    var rows = ((System.Collections.IEnumerable)grid.DataSource!).Cast<object>().ToList();
    Assert.Multiple(() => {
      Assert.That(grid.Columns.Select(c => c.HeaderText), Is.EqualTo(new[] { "Name", "Active" }));
      Assert.That(grid.Columns[0].Width, Is.EqualTo(120));
      Assert.That(grid.Columns[1].Width, Is.EqualTo(75), "DataGrid's PreferredColumnWidth");
      Assert.That(grid.Columns[1].Kind, Is.EqualTo(DataGridViewColumnKind.Check));
      Assert.That(grid.Columns[0].SortMode, Is.EqualTo(DataGridViewColumnSortMode.Automatic));
      Assert.That(rows, Has.Count.EqualTo(2));
      Assert.That(grid.Columns[0].ValueSelector(rows[0]), Is.EqualTo("Ada"));
      Assert.That(grid.Columns[0].ValueSelector(rows[1]), Is.EqualTo("-"), "NullText");
      Assert.That(grid.Columns[1].CheckedSelector!(rows[0]), Is.True);
      Assert.That(grid.Columns[1].CheckedSelector!(rows[1]), Is.False);
      Assert.That(grid.ReadOnly, Is.True, "the table style's settings apply to the grid");
      Assert.That(grid.AlternatingRows, Is.True);
      Assert.That(grid.AlternatingRowColor, Is.EqualTo(Color.Linen));
      Assert.That(grid.SelectedRowIndex, Is.EqualTo(1));
      Assert.That(shop.GetType().GetProperty("Row")!.GetValue(shop), Is.EqualTo(1));
      Assert.That(caption.Text, Is.EqualTo("All customers"));
      Assert.That(caption.Location, Is.EqualTo(new Point(8, 8)));
      Assert.That(grid.Location, Is.EqualTo(new Point(8, 8 + WinFormsLegacy.CaptionHeight)), "the caption takes the top of the grid's bounds");
      Assert.That(shop.Controls, Does.Contain(caption));
      Assert.That(result.Report.Items, Has.Some.Matches<MigrationItem>(i => i.Item == "orderStyle" && i.Outcome == MigrationOutcome.NeedsAttention && i.Line > 0));
      Assert.That(result.Report.Items, Has.Some.Matches<MigrationItem>(i => i.Item.Contains("dataGrid1.Navigate", StringComparison.Ordinal) && i.Line > 0));
    });
  }

  [Test]
  public void Given_AProjectTypeNamedLikeARemovedControl_Then_ItIsLeftAlone() {
    const string code = """
      using System.Windows.Forms;
      namespace Store;
      public class ToolBar { public int Buttons; }
      public static class Use {
        public static int Count(ToolBar bar) => new ToolBar().Buttons + bar.Buttons;
        public static Keys Open => (Keys)Shortcut.CtrlO;
      }
      """;
    var result = WinFormsConverter.Convert(new Dictionary<string, string> { ["Use.cs"] = code }, referenceDirectory: WinFormsReference.Instance.Folder);
    Assert.Multiple(() => {
      Assert.That(result.Files["Use.cs"], Does.Contain("Count(ToolBar bar) => new ToolBar().Buttons + bar.Buttons;"));
      Assert.That(result.Files["Use.cs"], Does.Contain("(Keys)(global::Hawkynt.NativeForms.Keys.Control | global::Hawkynt.NativeForms.Keys.O)"));
    });
  }

  private static WinFormsConversionResult Convert(string designer, string code)
    => WinFormsConverter.Convert(new Dictionary<string, string> { ["Shop.Designer.cs"] = designer, ["Shop.cs"] = code },
      referenceDirectory: WinFormsReference.Instance.Folder);

  /// <summary>Compiles the converted files against the toolkit and creates the form.</summary>
  private static Form Run(IReadOnlyDictionary<string, string> files) {
    WinFormsConversionTests.Compile(files);
    var compilation = WinFormsReference.Instance.Toolkit
      .AddSyntaxTrees(files.Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key)))
      .WithAssemblyName("Converted" + Guid.NewGuid().ToString("N"))
      .WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
    using var image = new MemoryStream();
    var emitted = compilation.Emit(image);
    Assert.That(emitted.Success, Is.True, string.Join("\n", emitted.Diagnostics));
    var assembly = Assembly.Load(image.ToArray());
    return (Form)Activator.CreateInstance(assembly.GetType("Store.Shop")!)!;
  }

  private static T Field<T>(object owner, string name)
    => (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
}
