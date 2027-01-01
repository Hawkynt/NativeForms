namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class CollectionReplayTests {
  private const string Source = """
    partial class Browse {
      TabControl tabs;
      TabPage first, second;
      MenuStrip menu;
      ToolStripMenuItem file, open, save;
      TableLayoutPanel table;
      ComboBox choices;
      ListBox other;
      void InitializeComponent() {
        this.tabs = new TabControl();
        this.first = new TabPage("Home");
        this.second = new TabPage();
        this.menu = new MenuStrip();
        this.file = new ToolStripMenuItem("&File");
        this.open = new ToolStripMenuItem();
        this.save = new ToolStripMenuItem();
        this.table = new TableLayoutPanel();
        this.choices = new ComboBox();
        this.other = new ListBox();
        this.tabs.TabPages.AddRange([this.first, this.second]);
        this.tabs.SelectedIndex = 1;
        this.open.Text = "&Open";
        this.save.Text = "&Save";
        this.save.Enabled = false;
        this.menu.Items.Add(this.file);
        this.file.DropDownItems.AddRange(new[] { this.open, this.save });
        this.table.ColumnCount = 3;
        this.table.RowCount = 2;
        this.table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 25F));
        this.table.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
        this.table.Controls.Add(this.choices, 1, 1);
        this.table.SetColumnSpan(this.choices, 2);
        this.choices.Items.AddRange(new object[] { "Small", "Large", GetValue() });
        this.choices.SelectedIndex = 1;
        this.other.Items.Add("Other");
        this.second.Controls.Add(this.table);
        this.first.Controls.Add(this.other);
        this.Controls.AddRange(new Control[] { this.tabs, this.menu });
      }
    }
    """;

  [Test]
  public void Collection_initialization_replays_without_executing_external_code() {
    var document = DesignDocument.Parse(Source);
    Assert.That(document.Write(), Is.EqualTo(Source));
    var scene = DesignScene.Build(document, ToolkitCatalog.Catalog);
    Assert.That(document.FindComponent("second")!.Parent?.Name, Is.EqualTo("tabs"));
    Assert.That(scene.Find("choices"), Is.TypeOf<ComboBox>());
    var table = (TableLayoutPanel)scene.Find("table")!;
    var choices = (ComboBox)scene.Find("choices")!;
    var tabs = (TabControl)scene.Find("tabs")!;
    var file = (ToolStripMenuItem)((MenuStrip)scene.Find("menu")!).Items.Single();
    Assert.Multiple(() => {
      Assert.That(scene.Tray, Is.Empty);
      Assert.That(tabs.TabPages.First().Text, Is.EqualTo("Home"));
      Assert.That(tabs.SelectedIndex, Is.EqualTo(1));
      Assert.That(file.Text, Is.EqualTo("&File"));
      Assert.That(file.DropDownItems.Select(i => i.Text), Is.EqualTo(new[] { "&Open", "&Save" }));
      Assert.That(file.DropDownItems.Last().Enabled, Is.False);
      Assert.That(choices.Items, Is.EqualTo(new[] { "Small", "Large" }));
      Assert.That(choices.SelectedIndex, Is.EqualTo(1));
      Assert.That(table.GetColumnSpan(choices), Is.EqualTo(2));
      Assert.That(table.GetCellPosition(choices), Is.EqualTo(new TableLayoutPanelCellPosition(1, 1)));
      Assert.That(choices.Top, Is.EqualTo(40));
      Assert.That(((ListBox)scene.Find("other")!).Items.Single(), Is.EqualTo("Other"));
    });
  }

  [Test]
  public void Tool_strip_combo_and_text_box_items_replay_with_their_entries_and_settings() {
    const string source = """
      partial class Finder {
        ToolStrip bar;
        ToolStripComboBox stage;
        ToolStripTextBox query;
        void InitializeComponent() {
          this.bar = new ToolStrip();
          this.stage = new ToolStripComboBox();
          this.query = new ToolStripTextBox();
          this.stage.Items.AddRange(new object[] { "Draft", "Final", Compute() });
          this.stage.Text = "Final";
          this.stage.HostWidth = 90;
          this.query.Text = "needle";
          this.query.PlaceholderText = "Search";
          this.query.TextBoxTextAlign = Hawkynt.NativeForms.Drawing.ContentAlignment.MiddleCenter;
          this.bar.Items.AddRange(new ToolStripItem[] { this.stage, this.query });
          this.Controls.Add(this.bar);
        }
      }
      """;
    var scene = DesignScene.Build(DesignDocument.Parse(source), ToolkitCatalog.Catalog);
    var items = ((ToolStrip)scene.Find("bar")!).Items;
    var stage = (ToolStripComboBox)items[0];
    var query = (ToolStripTextBox)items[1];
    Assert.Multiple(() => {
      Assert.That(stage.Items, Is.EqualTo(new[] { "Draft", "Final" }), "only literals replay");
      Assert.That(stage.SelectedIndex, Is.EqualTo(1), "Text selects the entry it names");
      Assert.That(stage.HostWidth, Is.EqualTo(90));
      Assert.That(query.Text, Is.EqualTo("needle"));
      Assert.That(query.PlaceholderText, Is.EqualTo("Search"));
      Assert.That(query.TextBoxTextAlign, Is.EqualTo(Drawing.ContentAlignment.MiddleCenter));
    });
  }

  [Test]
  public void Deleting_a_component_cleans_up_its_collection_references() {
    var document = DesignDocument.Parse(Source);
    document.RemoveComponent("open");
    document.RemoveComponent("choices");
    var text = document.Write();
    Assert.That(text, Does.Contain("new[] { this.save }").And.Not.Contain("this.open").And.Not.Contain("this.choices"));
    var scene = DesignScene.Build(DesignDocument.Parse(text), ToolkitCatalog.Catalog);
    var file = (ToolStripMenuItem)((MenuStrip)scene.Find("menu")!).Items.Single();
    Assert.That(file.DropDownItems.Single().Text, Is.EqualTo("&Save"));
  }

  [Test]
  public void Cyclic_or_invalid_references_do_not_break_the_preview() {
    var source = Source.Replace("this.Controls.AddRange", """
      this.save.DropDownItems.Add(this.file);
      this.table.Controls.Add(this.tabs);
      this.Controls.AddRange
      """).Replace("this.choices, 1, 1", "this.choices, -2, 1");
    var scene = DesignScene.Build(DesignDocument.Parse(source), ToolkitCatalog.Catalog);
    Assert.That(scene.Find("tabs"), Is.TypeOf<TabControl>());
    Assert.That(scene.Find("table"), Is.TypeOf<TableLayoutPanel>());
  }

  [Test]
  public void Adding_or_moving_a_page_writes_TabPages() {
    var document = DesignDocument.Parse(Source);
    document.AddComponent("last", "TabPage", "tabs");
    document.AddComponent("next", "TabPage", DesignDocument.RootName);
    document.SetParent("next", "tabs");
    var text = document.Write();
    Assert.That(text, Does.Contain("tabs.TabPages.Add(this.last)").And.Contain("tabs.TabPages.Add(this.next)"));
  }

  [Test]
  public void Given_TableStylesWithBoundsAndSharedSizeGroup_When_ParsedWrittenAndReplayed_Then_SourceIsPreservedAndLayoutMatches() {
    const string source = """
      partial class ConstrainedGrid {
        Panel scope;
        TableLayoutPanel top;
        TableLayoutPanel bottom;
        Button a;
        Button b;
        Button c;
        Button d;
        void InitializeComponent() {
          this.scope = new Panel();
          this.top = new TableLayoutPanel();
          this.bottom = new TableLayoutPanel();
          this.a = new Button();
          this.b = new Button();
          this.c = new Button();
          this.d = new Button();
          this.scope.IsSharedSizeScope = true;
          this.scope.Size = new Size(300, 200);
          this.top.Location = new Point(0, 0);
          this.top.Size = new Size(300, 100);
          this.top.ColumnCount = 2;
          this.top.RowCount = 1;
          this.top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F) { MinimumSize = 200 });
          this.top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
          this.top.RowStyles.Add(new RowStyle { SizeType = SizeType.AutoSize, MinimumSize = 30, MaximumSize = 60, SharedSizeGroup = "rows" });
          this.top.Controls.Add(this.a, 0, 0);
          this.top.Controls.Add(this.b, 1, 0);
          this.bottom.Location = new Point(0, 100);
          this.bottom.Size = new Size(300, 100);
          this.bottom.ColumnCount = 2;
          this.bottom.RowCount = 1;
          this.bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize) { SharedSizeGroup = "labels" });
          this.bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
          this.bottom.RowStyles.Add(new RowStyle(SizeType.AutoSize) { SharedSizeGroup = "rows" });
          this.c.Size = new Size(120, 50);
          this.bottom.Controls.Add(this.c, 0, 0);
          this.bottom.Controls.Add(this.d, 1, 0);
          this.scope.Controls.Add(this.top);
          this.scope.Controls.Add(this.bottom);
          this.Controls.Add(this.scope);
        }
      }
      """;
    var document = DesignDocument.Parse(source);
    Assert.That(document.HasErrors, Is.False);
    Assert.That(document.Write(), Is.EqualTo(source));
    var scene = DesignScene.Build(document, ToolkitCatalog.Catalog);
    var scope = (Panel)scene.Find("scope")!;
    var top = (TableLayoutPanel)scene.Find("top")!;
    var bottom = (TableLayoutPanel)scene.Find("bottom")!;
    Assert.Multiple(() => {
      Assert.That(scope.IsSharedSizeScope, Is.True);
      Assert.That(top.ColumnStyles[0].MinimumSize, Is.EqualTo(200));
      Assert.That(top.GetColumnWidths(), Is.EqualTo(new[] { 200, 100 }));
      Assert.That((top.RowStyles[0].MinimumSize, top.RowStyles[0].MaximumSize, top.RowStyles[0].SharedSizeGroup), Is.EqualTo((30, 60, "rows")));
      Assert.That(top.GetRowHeights()[0], Is.EqualTo(50));
      Assert.That(bottom.GetRowHeights()[0], Is.EqualTo(50));
      Assert.That(bottom.ColumnStyles[0].SharedSizeGroup, Is.EqualTo("labels"));
    });
  }
}
