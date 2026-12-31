namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#482: the controls of WPF with items, pages and columns, imported.</summary>
[TestFixture]
internal sealed class WpfControlImportTests : ImportFixture {
  private const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" """;

  private sealed record View(string Designer, DesignDocument Document, DesignScene Scene, MigrationItem[] Items) {
    internal string[] Attention => this.Items.Where(static i => i.Outcome is MigrationOutcome.NeedsAttention or MigrationOutcome.Fallback).Select(static i => $"{i.Line} {i.Item}").ToArray();
  }

  /// <summary>Imports a window with <paramref name="content"/>, whose first line is 2. The result compiles.</summary>
  private async Task<View> Show(string content, string code = "", string attributes = "") {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("MainWindow.xaml", $"<Window {Wpf} x:Class=\"Store.MainWindow\" Width=\"400\" Height=\"300\" {attributes}>\n{content}\n</Window>");
    this.Write("MainWindow.xaml.cs", $"namespace Store; public partial class MainWindow {{ public MainWindow() {{ InitializeComponent(); }} {code} }}");
    var result = await this.Import();
    var file = result.Forms.Single();
    var designer = File.ReadAllText(file);
    var document = DesignDocument.Parse(designer);
    var errors = WinFormsReference.Instance.Toolkit.WithOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(
      Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(designer),
      Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(File.ReadAllText(file.Replace(".Designer.cs", ".cs"))),
      Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("global using System; global using System.Drawing; global using Hawkynt.NativeForms;"))
      .GetDiagnostics().Where(static d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
    Assert.That(errors, Is.Empty, designer);
    Assert.That(document.HasErrors, Is.False);
    return new(designer, document, DesignScene.Build(document, ToolkitCatalog.Catalog), result.Report.Items.Where(static i => i.File.EndsWith(".xaml", StringComparison.Ordinal)).ToArray());
  }

  [Test]
  public async Task Given_AMenu_Then_ItsItemsHaveMnemonicsShortcutsAndHandlers() {
    var view = await this.Show("""
      <DockPanel><Menu DockPanel.Dock="Top" x:Name="menu"><MenuItem Header="_File"><MenuItem x:Name="open" Header="_Open…" InputGestureText="Ctrl+O" Click="Open_Click"/><Separator/>
        <MenuItem x:Name="wrap" Header="Snake__case &amp; more" IsCheckable="True" IsChecked="True" InputGestureText="Ctrl+Mouse wheel"/></MenuItem></Menu><TextBox/></DockPanel>
      """, "private void Open_Click(object sender, RoutedEventArgs e) { }");
    var menu = (MenuStrip)view.Scene.Find("menu")!;
    var file = (ToolStripMenuItem)menu.Items.Single();
    Assert.That(file.Text, Is.EqualTo("&File"));
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("this.open.Text = \"&Open…\"").And.Contain("this.open.ShortcutKeys = Keys.Control | Keys.O;").And.Contain("this.open.Click += this.Open_Click;"));
      Assert.That(view.Designer, Does.Contain("new Hawkynt.NativeForms.ToolStripSeparator()").And.Contain("this.wrap.Text = \"Snake_case && more\"").And.Contain("this.wrap.CheckOnClick = true;"));
      Assert.That(view.Designer, Does.Contain("this.wrap.ShortcutKeyDisplayString = \"Ctrl+Mouse wheel\";").And.Contain("this.MainMenuStrip = this.menu;"));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [TestCase("Ctrl+O", "Keys.Control | Keys.O")]
  [TestCase("ctrl + shift + s", "Keys.Control | Keys.Shift | Keys.S")]
  [TestCase("Alt+F4", "Keys.Alt | Keys.F4")]
  [TestCase("Ctrl+1", "Keys.Control | Keys.D1")]
  [TestCase("Del", "Keys.Delete")]
  [TestCase("F5", "Keys.F5")]
  [TestCase("A", null)]
  [TestCase("Shift+A", null)]
  [TestCase("Ctrl+", null)]
  [TestCase("Ctrl+K, Ctrl+C", null)]
  public void Given_AGesture_Then_ItIsAShortcutWhereItCanBeOne(string gesture, string? keys) => Assert.That(MarkupView.Shortcut(gesture), Is.EqualTo(keys));

  [Test]
  public async Task Given_AContextMenuAndAToolTip_Then_TheControlHasThem() {
    var view = await this.Show("""
      <Button x:Name="go" Content="_Go" ToolTip="Starts" IsDefault="True" AutomationProperties.Name="Start"><Button.ContextMenu><ContextMenu x:Name="more"><MenuItem Header="Later"/></ContextMenu></Button.ContextMenu></Button>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("this.go.ContextMenuStrip = this.more;").And.Contain("this.toolTip1.SetToolTip(this.go, \"Starts\");").And.Contain("this.more.Items.Add("));
      Assert.That(view.Designer, Does.Contain("this.AcceptButton = this.go;").And.Contain("this.go.AccessibleName = \"Start\";").And.Contain("this.go.Text = \"&Go\";"));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_BarsWithControls_Then_TheyBecomeItems() {
    var view = await this.Show("""
      <DockPanel><ToolBarTray DockPanel.Dock="Top"><ToolBar x:Name="bar"><Button Content="New"/><ToggleButton Content="Bold" IsChecked="True"/><Separator/><ComboBox><ComboBoxItem Content="8"/></ComboBox><Slider/></ToolBar></ToolBarTray>
        <StatusBar x:Name="status" DockPanel.Dock="Bottom"><StatusBarItem Content="Ready"/><StatusBarItem><TextBlock Text="Line 1"/></StatusBarItem><ProgressBar Value="30"/></StatusBar><TextBox/></DockPanel>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(((ToolStrip)view.Scene.Find("bar")!).Items.Select(static i => i.GetType().Name), Is.EqualTo(new[] { "ToolStripButton", "ToolStripButton", "ToolStripSeparator", "ToolStripComboBox" }));
      Assert.That(((StatusStrip)view.Scene.Find("status")!).Items.Select(static i => (i.GetType().Name, i.Text)), Is.EqualTo(new[] { ("ToolStripStatusLabel", "Ready"), ("ToolStripStatusLabel", "Line 1"), ("ToolStripProgressBarItem", "") }));
      Assert.That(view.Attention, Is.EqualTo(new[] { "2 Slider" }));
    }
  }

  [Test]
  public async Task Given_ATabControl_Then_ItsPagesHoldTheirContent() {
    var view = await this.Show("""
      <TabControl x:Name="tabs" TabStripPlacement="Bottom" SelectionChanged="Changed"><TabItem Header="_One"><Button x:Name="a"/></TabItem><TabItem Header="Two" IsSelected="True"><Grid x:Name="g"/></TabItem></TabControl>
      """, "private void Changed(object sender, SelectionChangedEventArgs e) { }");
    var tabs = (TabControl)view.Scene.Find("tabs")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That(tabs.TabPages.Select(static p => p.Text), Is.EqualTo(new[] { "One", "Two" }));
      Assert.That((tabs.Alignment, view.Scene.Find("a")!.Parent, view.Scene.Find("a")!.Dock), Is.EqualTo((TabAlignment.Bottom, tabs.TabPages[0], DockStyle.Fill)));
      Assert.That(view.Designer, Does.Contain("this.tabs.SelectedIndex = 1;").And.Contain("this.tabs.SelectedIndexChanged += this.Changed;"));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_ATree_Then_ItsNodesNest() {
    var view = await this.Show("""
      <TreeView x:Name="tree" SelectedItemChanged="Picked"><TreeViewItem x:Name="root" Header="Root" IsExpanded="True"><TreeViewItem x:Name="leaf" Header="Leaf" IsSelected="True"/></TreeViewItem></TreeView>
      """, "private void Picked(object sender, RoutedPropertyChangedEventArgs<object> e) { }");
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("this.tree.Nodes.Add(this.root);").And.Contain("this.root.Nodes.Add(this.leaf);").And.Contain("this.root.Expand();").And.Contain("this.tree.SelectedNode = this.leaf;"));
      Assert.That(view.Designer, Does.Contain("this.tree.AfterSelect += this.Picked;"));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_AListViewWithAGridView_Then_ItHasColumnsInDetails() {
    var view = await this.Show("""
      <ListView x:Name="list"><ListView.View><GridView><GridViewColumn Header="Name" Width="120" DisplayMemberBinding="{Binding Name}"/><GridViewColumn Header="Size"/></GridView></ListView.View></ListView>
      """);
    var list = (ListView)view.Scene.Find("list")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That((list.View, list.Columns.Count, list.Columns[0].Text, list.Columns[0].Width, list.Columns[1].Text), Is.EqualTo((ListViewView.Details, 2, "Name", 120, "Size")));
      Assert.That(view.Attention, Is.EqualTo(new[] { "2 DisplayMemberBinding" }));
    }

    Assert.That((await this.Again("""<ListView x:Name="list"><ListViewItem Content="a"/></ListView>""")).Scene.Find("list"), Is.InstanceOf<ListBox>());
  }

  private Task<View> Again(string content) {
    Directory.Delete(this.Output, true);
    return this.Show(content);
  }

  [Test]
  public async Task Given_ADataGrid_Then_ItsColumnsAreBound() {
    var view = await this.Show("""
      <DataGrid x:Name="grid" AutoGenerateColumns="False" CanUserAddRows="False"><DataGrid.Columns><DataGridTextColumn x:Name="name" Header="Name" Binding="{Binding Name}" Width="2*"/>
        <DataGridCheckBoxColumn Header="Paid" Binding="{Binding IsPaid, Mode=TwoWay}" Width="60" IsReadOnly="True"/><DataGridTextColumn Binding="{Binding Customer.City}"/><DataGridTemplateColumn/></DataGrid.Columns></DataGrid>
      """);
    var grid = (DataGridView)view.Scene.Find("grid")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That(grid.Columns.Select(static c => (c.HeaderText, c.Kind)).Take(2), Is.EqualTo(new[] { ("Name", DataGridViewColumnKind.Text), ("Paid", DataGridViewColumnKind.Check) }));
      Assert.That(view.Designer, Does.Contain(".DataPropertyName = \"Name\";").And.Contain(".DataPropertyName = \"IsPaid\";").And.Contain(".FillWeight = 200F;").And.Contain("this.grid.AllowUserToAddRows = false;"));
      Assert.That(view.Attention, Is.EqualTo(new[] { "3 Binding" }));
    }
  }

  [Test]
  public async Task Given_AnExpander_Then_ItIsClosedAndOpensToItsContent() {
    var view = await this.Show("""<StackPanel><Expander x:Name="more" Header="_More"><Button x:Name="a" Content="x"/></Expander><Expander x:Name="open" IsExpanded="True" Height="90"/></StackPanel>""");
    var (more, open) = ((Expander)view.Scene.Find("more")!, (Expander)view.Scene.Find("open")!);
    Assert.That((more.Expanded, more.Text, more.Height, open.Expanded, open.Height), Is.EqualTo((false, "More", more.HeaderHeight, true, 90)));
    more.Expanded = true;
    Assert.That(more.Height, Is.EqualTo(160));
    Assert.That(view.Scene.Find("a")!.Parent, Is.SameAs(more));
  }

  [Test]
  public async Task Given_ControlsWithARange_Then_TheyKeepItAndWhatIsNoWholeNumberIsReported() {
    var view = await this.Show("""
      <StackPanel><Slider x:Name="s" Minimum="-5" Maximum="50" Value="20" TickPlacement="Both" TickFrequency="5"/><ProgressBar x:Name="p" Maximum="200" Value="50"/>
        <ProgressBar x:Name="busy" IsIndeterminate="True"/><ScrollBar x:Name="h" Orientation="Horizontal" Maximum="9"/><Slider Maximum="1" Value="0.5"/></StackPanel>
      """);
    var (s, p) = ((TrackBar)view.Scene.Find("s")!, (ProgressBar)view.Scene.Find("p")!);
    using (Assert.EnterMultipleScope()) {
      Assert.That((s.Minimum, s.Maximum, s.Value, s.TickStyle, s.TickFrequency), Is.EqualTo((-5, 50, 20, TickStyle.Both, 5)));
      Assert.That((p.Maximum, p.Value, ((ProgressBar)view.Scene.Find("busy")!).Style, view.Scene.Find("h")!.GetType()), Is.EqualTo((200, 50, ProgressBarStyle.Marquee, typeof(HScrollBar))));
      Assert.That(view.Attention, Is.EqualTo(new[] { "3 Value" }));
    }
  }

  [Test]
  public async Task Given_TheOtherControls_Then_EachHasItsCounterpart() {
    var view = await this.Show("""
      <StackPanel><ToggleButton x:Name="t" Content="T"/><RepeatButton x:Name="r" Content="R"/><Separator x:Name="line"/><ComboBox x:Name="c"/><ComboBox x:Name="e" IsEditable="True"/>
        <DatePicker x:Name="d" SelectedDate="2024-02-03"/><RichTextBox x:Name="rich" IsReadOnly="True"/><WebBrowser x:Name="web" Source="https://example.com/"/><ItemsControl x:Name="items"><Button Content="a"/></ItemsControl></StackPanel>
      """, "private void Ready(object sender, RoutedEventArgs e) { }", "Loaded=\"Ready\"");
    var scene = view.Scene;
    using (Assert.EnterMultipleScope()) {
      Assert.That((((CheckBox)scene.Find("t")!).Appearance, ((ComboBox)scene.Find("c")!).DropDownStyle, ((ComboBox)scene.Find("e")!).DropDownStyle), Is.EqualTo((Appearance.Button, ComboBoxStyle.DropDownList, ComboBoxStyle.DropDown)));
      Assert.That((scene.Find("r"), scene.Find("rich"), scene.Find("items")), Is.EqualTo((scene.Find("r") as Button, scene.Find("rich") as RichTextBox, scene.Find("items") as TableLayoutPanel)));
      Assert.That((scene.Find("line")!.Height, ((Label)scene.Find("line")!).BorderStyle), Is.EqualTo((2, BorderStyle.Fixed3D)));
      Assert.That(view.Designer, Does.Contain("this.d.Value = new System.DateTime(2024, 2, 3);").And.Contain("this.web.Url = \"https://example.com/\";").And.Contain("this.Load += this.Ready;"));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [TestCase("All", true, true)]
  [TestCase("Column", true, false)]
  [TestCase("Row", false, true)]
  [TestCase("None", false, false)]
  public async Task Given_ADataGridWithHeaders_Then_ItShowsThose(string headers, bool columns, bool rows) {
    var grid = (DataGridView)(await this.Show($"""<DataGrid x:Name="grid" HeadersVisibility="{headers}"/>""")).Scene.Find("grid")!;
    Assert.That((grid.ShowColumnHeaders, grid.ShowRowHeaders), Is.EqualTo((columns, rows)));
  }

  [Test]
  public async Task Given_EveryMemberTheImportReads_Then_TheResultCompiles() {
    var view = await this.Show("""
      <StackPanel><DataGrid AutoGenerateColumns="True" IsReadOnly="True" CanUserAddRows="False" CanUserDeleteRows="False" CanUserReorderColumns="False" CanUserResizeColumns="False" CanUserResizeRows="False" SelectionMode="Single" SelectionChanged="H"><DataGrid.Columns>
        <DataGridTextColumn Width="Auto" MinWidth="9" IsReadOnly="True" Visibility="Collapsed" CanUserSort="False" CanUserResize="False"/><DataGridComboBoxColumn/><DataGridHyperlinkColumn/></DataGrid.Columns></DataGrid>
        <ListView SelectionMode="Single" SelectionChanged="H"><ListView.View><GridView/></ListView.View><ListViewItem Content="a"/></ListView><ListBox SelectionMode="Multiple"/><ListBox SelectionMode="Extended"/>
        <CheckBox IsThreeState="True" Click="H"/><TextBox MaxLength="9" TabIndex="3" IsTabStop="False" AutomationProperties.HelpText="h"/><RichTextBox AcceptsReturn="False" TextChanged="H"/>
        <DatePicker SelectedDateChanged="H"/><Calendar SelectedDate="2024-02-03" SelectedDatesChanged="H"/>
        <Slider Orientation="Vertical" SmallChange="1" LargeChange="2" TickPlacement="TopLeft" ValueChanged="H"/><Slider TickPlacement="BottomRight"/><ProgressBar Orientation="Vertical"/><ScrollBar SmallChange="1" LargeChange="2" ValueChanged="H"/>
        <TabControl TabStripPlacement="Left"><TabItem Header="a" IsEnabled="False"/></TabControl><TabControl TabStripPlacement="Right"/><Button IsCancel="True"/><RepeatButton Delay="250" Interval="40"/>
        <ToolBar><Button Content="a" IsEnabled="False" Visibility="Collapsed" ToolTip="t" Click="H"/><TextBox Text="a"/><ComboBox SelectionChanged="H"/><ProgressBar Maximum="9" Minimum="1" Value="2"/></ToolBar></StackPanel>
      """, "private void H(object sender, EventArgs e) { }");
    Assert.That(view.Attention, Is.Empty);
  }

  [Test]
  public async Task Given_APopupWithAllPropertiesAndElementNameTarget_Then_ItConvertsWithoutTakingALayoutSlot() {
    var view = await this.Show("""
      <StackPanel x:Name="stack">
        <TextBox x:Name="box"/>
        <Popup x:Name="hint" PlacementTarget="{Binding ElementName=box}" Placement="Bottom" StaysOpen="False" HorizontalOffset="6" VerticalOffset="4" IsOpen="True" Opened="Hint_Opened" Closed="Hint_Closed">
          <Border x:Name="card" Width="180" Height="60"><TextBlock Text="Pick one"/></Border>
        </Popup>
      </StackPanel>
      """, "private void Hint_Opened(object sender, EventArgs e) { } private void Hint_Closed(object sender, EventArgs e) { }");
    var stack = (TableLayoutPanel)view.Scene.Find("stack")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That(stack.Controls.Count, Is.EqualTo(1));
      Assert.That(stack.RowCount, Is.EqualTo(2)); // 1 Auto row for box + 1 trailing Star filler, none for Popup
      Assert.That(view.Designer, Does.Contain("new Hawkynt.NativeForms.Popup()"));
      Assert.That(view.Designer, Does.Contain("this.hint.Child = this.card;"));
      Assert.That(view.Designer, Does.Contain("this.hint.Placement = PopupPlacement.Bottom;"));
      Assert.That(view.Designer, Does.Contain("this.hint.PlacementTarget = this.box;"));
      Assert.That(view.Designer, Does.Contain("this.hint.StaysOpen = false;"));
      Assert.That(view.Designer, Does.Contain("this.hint.HorizontalOffset = 6;"));
      Assert.That(view.Designer, Does.Contain("this.hint.VerticalOffset = 4;"));
      Assert.That(view.Designer, Does.Contain("this.hint.IsOpen = true;"));
      Assert.That(view.Designer, Does.Contain("this.hint.Opened += this.Hint_Opened;"));
      Assert.That(view.Designer, Does.Contain("this.hint.Closed += this.Hint_Closed;"));
      Assert.That(view.Designer, Does.Not.Contain(".Controls.Add(this.hint)"));
      Assert.That(view.Designer, Does.Not.Contain("this.stack.Controls.Add(this.card)"));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_APopupWithForwardReferenceAndXReference_Then_TargetResolvesAndCustomPlacementIsReported() {
    var view = await this.Show("""
      <Grid>
        <Popup x:Name="first" PlacementTarget="{Binding ElementName=later}" Placement="Top"><Button Content="A"/></Popup>
        <Popup x:Name="second" PlacementTarget="{x:Reference later}" Placement="Custom"><Button Content="B"/></Popup>
        <TextBox x:Name="later"/>
      </Grid>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("this.first.PlacementTarget = this.later;"));
      Assert.That(view.Designer, Does.Contain("this.first.Placement = PopupPlacement.Top;"));
      Assert.That(view.Designer, Does.Contain("this.second.PlacementTarget = this.later;"));
      Assert.That(view.Attention, Is.EqualTo(new[] { "4 Placement" }));
    }
  }

  [Test]
  public async Task Given_APopupWithoutPlacementTarget_Then_TargetRelativeUsesParentAndMouseLeavesTargetUnset() {
    var view = await this.Show("""
      <Border x:Name="host">
        <Popup x:Name="beside" Placement="Right"><Button Content="Go"/></Popup>
      </Border>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(view.Designer, Does.Contain("this.beside.Placement = PopupPlacement.Right;"));
      Assert.That(view.Designer, Does.Contain("this.beside.PlacementTarget = this.host;"));
      Assert.That(view.Attention, Is.Empty);
    }

    var mouse = await this.Again("""
      <Grid>
        <Popup x:Name="atMouse" Placement="Mouse" StaysOpen="True"><Button Content="Here"/></Popup>
      </Grid>
      """);
    using (Assert.EnterMultipleScope()) {
      Assert.That(mouse.Designer, Does.Contain("this.atMouse.Placement = PopupPlacement.Mouse;"));
      Assert.That(mouse.Designer, Does.Not.Contain("this.atMouse.PlacementTarget"));
      Assert.That(mouse.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_ARepeatButtonWithDelayAndIntervalOrDefaults_Then_ItSetsRepeatDelayAndRepeatInterval() {
    var view = await this.Show("""
      <StackPanel>
        <RepeatButton x:Name="up" Delay="250" Interval="40" Content="+"/>
        <RepeatButton x:Name="step" Content="+"/>
      </StackPanel>
      """);
    var up = (Button)view.Scene.Find("up")!;
    var step = (Button)view.Scene.Find("step")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That((up.RepeatDelay, up.RepeatInterval), Is.EqualTo((250, 40)));
      Assert.That((step.RepeatDelay, step.RepeatInterval), Is.EqualTo((500, 50)));
      Assert.That(view.Designer, Does.Contain("this.up.RepeatDelay = 250;").And.Contain("this.up.RepeatInterval = 40;"));
      Assert.That(view.Designer, Does.Contain("this.step.RepeatInterval = 50;").And.Not.Contain("this.step.RepeatDelay"));
      Assert.That(view.Attention, Is.Empty);
    }
  }

  [Test]
  public async Task Given_ARepeatButtonWithOutOfRangeOrBoundTiming_Then_LiteralsClampAndBindingsAreReported() {
    var view = await this.Show("""
      <StackPanel>
        <RepeatButton x:Name="zero" Delay="0" Interval="0"/>
        <RepeatButton x:Name="neg" Delay="-50" Interval="-10"/>
        <RepeatButton x:Name="bound" Delay="{Binding D}" Interval="{Binding I}"/>
      </StackPanel>
      """);
    var zero = (Button)view.Scene.Find("zero")!;
    var neg = (Button)view.Scene.Find("neg")!;
    var bound = (Button)view.Scene.Find("bound")!;
    using (Assert.EnterMultipleScope()) {
      Assert.That((zero.RepeatDelay, zero.RepeatInterval), Is.EqualTo((0, 1)));
      Assert.That((neg.RepeatDelay, neg.RepeatInterval), Is.EqualTo((0, 1)));
      Assert.That((bound.RepeatDelay, bound.RepeatInterval), Is.EqualTo((500, 50)));
      Assert.That(view.Attention, Is.EqualTo(new[] { "5 Delay", "5 Interval" }));
    }
  }
}
