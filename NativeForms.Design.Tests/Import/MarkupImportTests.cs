namespace Hawkynt.NativeForms.Design.Tests;

[TestFixture]
internal sealed class MarkupImportTests : ImportFixture {
  [TestCase("UseWPF", "Window", "StackPanel", "Click")]
  [TestCase("UseWinUI", "Page", "StackPanel", "Click")]
  [TestCase("UseMaui", "ContentPage", "VerticalStackLayout", "Clicked")]
  public async Task Converts_nested_pages_and_wires_portable_handlers(string flag, string root, string stack, string click) {
    this.Write("Store.csproj", $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><{flag}>true</{flag}></PropertyGroup></Project>");
    var source = this.Write("Views/Home.xaml", $$"""
      <{{root}} xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" x:Class="Store.Home" Title="Orders">
        <Grid ColumnDefinitions="*,*">
          <{{stack}} Grid.Column="1">
            <Label x:Name="hello" Text="Good morning" />
            <Button x:Name="go" Content="Next &amp; More" {{click}}="Go" />
            <Entry Placeholder="Name" Text="{Binding Name}"/>
          </{{stack}}>
        </Grid>
      </{{root}}>
      """);
    this.Write("Views/Home.xaml.cs", "partial class Home { void Go(object sender, RoutedEventArgs e) { hello.Text = \"Clicked\"; } }");
    var result = await this.Import();
    var form = result.Forms.Single();
    var designer = File.ReadAllText(form);
    var doc = DesignDocument.Parse(designer);
    Assert.Multiple(() => {
      Assert.That(doc.HasErrors, Is.False);
      Assert.That(doc.HasInitializeComponent, Is.True);
      Assert.That(doc.Components.Select(c => c.Name), Does.Contain("go").And.Contain("hello"));
      Assert.That(designer, Does.Contain("TableLayoutPanel").And.Contain("SetCellPosition").And.Contain("Next && More"));
      Assert.That(designer, Does.Contain("go.Click += this.Go"));
      Assert.That(File.ReadAllText(form.Replace(".Designer.cs", ".cs")), Does.Contain("hello.Text = \"Clicked\""));
      Assert.That(result.Report.Items.Any(i => i.Detail.Contains("{Binding Name}") && i.Line == 6), Is.True);
      Assert.That(this.Read("Views/Home.xaml"), Is.EqualTo(File.ReadAllText(source)));
      Assert.That(this.Read("Store.csproj"), Does.Not.Contain(flag).And.Contain("net10.0"));
    });
    Assert.That((await ProjectImporter.ImportAsync(result.EntryPoint)).AlreadyImported, Is.True);
  }

  [Test]
  public async Task A_package_version_reaches_every_NativeForms_package_of_a_converted_view_project() {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("MainWindow.xaml", """<Window xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" x:Class="Store.MainWindow"><Grid /></Window>""");

    await this.Import(packageVersion: "0.0.0-corpus");

    Assert.That(this.Packages(), Is.EquivalentTo(new Dictionary<string, string?> {
      ["Hawkynt.NativeForms"] = "0.0.0-corpus", ["Hawkynt.NativeForms.Backends.Windows"] = "0.0.0-corpus",
      ["Hawkynt.NativeForms.Backends.Gtk"] = "0.0.0-corpus", ["Hawkynt.NativeForms.Backends.MacOS"] = "0.0.0-corpus",
    }));
  }

  [Test]
  public async Task WebForms_preserves_originals_handles_unclosed_html_and_reports_server_code() {
    this.Write("Store.csproj", "<Project><Import Project=\"Microsoft.WebApplication.targets\"/></Project>");
    this.Write("Home.aspx", """
      <%@ Page Language="C#" CodeBehind="Home.aspx.cs" Inherits="Shop.Home" %>
      <html><body><form runat="server">
      <asp:TextBox ID="query" runat="server" Text="A &amp; B" /><br>
      <asp:DropDownList ID="cities" runat="server"><asp:ListItem>Paris</asp:ListItem></asp:DropDownList>
      <asp:Button runat="server" ID="search" Text="Find" OnClick="Search" />
      <%= Request["name"] %>
      </form></body></html>
      """);
    this.Write("Home.aspx.cs", "partial class Home { void Search(object sender, EventArgs e) { Response.Redirect(\"/next\"); } }");
    var result = await this.Import();
    var text = File.ReadAllText(result.Forms.Single());
    Assert.Multiple(() => {
      Assert.That(DesignDocument.Parse(text).HasErrors, Is.False);
      Assert.That(text, Does.Contain("query.Text = \"A & B\"").And.Contain("cities.Items.Add(\"Paris\")").And.Contain("search.Text = \"Find\""));
      Assert.That(result.Report.Items.Any(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Detail.Contains("Search")), Is.True);
      Assert.That(result.Report.Items.Any(i => i.Outcome == MigrationOutcome.NeedsAttention && i.Detail.Contains("server")), Is.True);
      Assert.That(this.Read("Home.aspx.cs"), Does.Contain("Response.Redirect"));
    });
  }

  [Test]
  public async Task Out_of_order_grid_buttons_keep_their_cells_in_preview_and_leave_no_detached_layout_calls() {
    this.Write("Calculator.xaml", """
      <ContentPage><Grid ColumnDefinitions="*,*" RowDefinitions="*,*">
        <Button Name="seven" Text="7" Grid.Row="1" Grid.Column="0"/>
        <Button Name="divide" Text="÷" Grid.Row="0" Grid.Column="1"/>
      </Grid></ContentPage>
      """);
    var result = await this.Import("Calculator.xaml");
    var source = File.ReadAllText(result.Forms.Single());
    var doc = DesignDocument.Parse(source);
    var scene = DesignScene.Build(doc, ToolkitCatalog.Catalog);
    var table = (TableLayoutPanel)scene.Find("seven")!.Parent!;
    var named = DesignDocument.Parse(source.Replace("SetCellPosition(this.divide, 1, 0)", "SetCellPosition(this.divide, column: 1, row: 0)"));
    var namedScene = DesignScene.Build(named, ToolkitCatalog.Catalog);
    Assert.Multiple(() => {
      Assert.That(namedScene.BoundsOf("divide"), Is.EqualTo(scene.BoundsOf("divide")));
      Assert.That(table.GetCellPosition(scene.Find("divide")!), Is.EqualTo(new TableLayoutPanelCellPosition(1, 0)));
      Assert.That(scene.BoundsOf("divide").Top, Is.LessThan(scene.BoundsOf("seven").Top));
      Assert.That(scene.BoundsOf("divide").Left, Is.GreaterThan(scene.BoundsOf("seven").Left));
      Assert.That(doc.Write(), Is.EqualTo(source));
      Assert.That(doc.SetParent("seven", DesignDocument.RootName), Is.True);
      Assert.That(doc.RemoveComponent("divide"), Is.True);
      Assert.That(doc.Write(), Does.Not.Contain("SetCellPosition(this.seven").And.Not.Contain("SetCellPosition(this.divide"));
    });
  }

  [Test]
  public async Task Grid_alignment_keeps_labels_and_thin_decorations_from_covering_each_other() {
    this.Write("Calculator.xaml", """
      <ContentPage><Grid>
        <Label Name="details" Text="History" VerticalTextAlignment="Start" HorizontalTextAlignment="End"/>
        <Label Name="result" Text="0" FontSize="64" VerticalTextAlignment="End" HorizontalTextAlignment="End"/>
        <BoxView HeightRequest="1" VerticalOptions="End"/>
      </Grid></ContentPage>
      """);
    var result = await this.Import("Calculator.xaml");
    var designer = File.ReadAllText(result.Forms.Single());
    Assert.That(designer, Does.Contain("ContentAlignment.BottomRight").And.Contain("48F").And.Not.Contain("panel1.Dock = DockStyle.Fill"));
    Assert.That(designer, Does.Contain("SetCellPosition(this.result, 0, 1)"));
  }

  [Test]
  public async Task Multi_page_navigation_shell_has_working_page_links() {
    this.Write("Store.csproj", "<Project/>");
    this.Write("MainWindow.xaml", "<Window><MainPage /></Window>");
    this.Write("MainWindow.xaml.cs", "partial class MainWindow { void LoadIcon(HWND hwnd) {} void Portable() {} }");
    this.Write("MainPage.xaml", "<Page><NavigationView><Frame /></NavigationView></Page>");
    this.Write("Orders.xaml", "<Page><Label Content=\"Orders\"/></Page>");
    var result = await this.Import();
    Assert.That(result.Forms, Has.Count.EqualTo(3));
    Assert.That(this.Read("NativeFormsViews/MainWindow.cs"), Does.Contain("new global::Store.Orders().Show()"));
    Assert.That(this.Read("NativeFormsViews/MainWindow.cs"), Does.Contain("Portable").And.Not.Contain("HWND"));
    Assert.That(this.Read("NativeFormsViews/MainWindow.Designer.cs"), Does.Contain(".Click +="));
  }

  [Test]
  public async Task Individual_views_can_be_selected_without_a_project() {
    this.Write("Page.xaml", "<Window><Button Name=\"go\">Submit</Button></Window>");
    var result = await this.Import("Page.xaml");
    Assert.That(result.EntryPoint, Does.EndWith(".csproj"));
    Assert.That(result.Forms, Has.Count.EqualTo(1));
    Assert.That(File.Exists(result.EntryPoint), Is.True);
    Assert.That(File.Exists(Path.Combine(this.Input, "Page.csproj")), Is.False);
  }

  private const string Wpf = """xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" xmlns:d="http://schemas.microsoft.com/expression/blend/2008" """;

  private async Task<(string Designer, ProjectImportResult Result)> View(string markup) {
    this.Write("View.xaml", markup);
    var result = await this.Import("View.xaml");
    var designer = File.ReadAllText(result.Forms.Single());
    Assert.That(DesignDocument.Parse(designer).HasErrors, Is.False);
    return (designer, result);
  }

  private static IEnumerable<string> Attention(ProjectImportResult result)
    => result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention && i.File == "View.xaml").Select(i => $"{i.Line} {i.Item}");

  [Test]
  public async Task Given_PropertyElements_When_Imported_Then_TheyMeanTheSameAsAttributes() {
    var (designer, result) = await this.View($"""
      <Window {Wpf}>
        <Grid>
          <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="2*" MinHeight="40"/>
            <RowDefinition Height="1in"/>
          </Grid.RowDefinitions>
          <Button x:Name="go"><Button.Content>Go</Button.Content><Grid.Row>2</Grid.Row><Button.IsEnabled>false</Button.IsEnabled></Button>
        </Grid>
      </Window>
      """);
    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("RowStyle(SizeType.AutoSize").And.Contain("RowStyle(SizeType.Percent, 2F) { MinimumSize = 40 }").And.Contain("RowStyle(SizeType.Absolute, 96F)"));
      Assert.That(designer, Does.Contain("this.go.Text = \"Go\"").And.Contain("SetCellPosition(this.go, 0, 2)").And.Contain("this.go.Enabled = false"));
      Assert.That(Attention(result), Is.Empty);
    });
  }

  [Test]
  public async Task Given_FormattedText_When_Imported_Then_ABoxShowsItAndTheBindingIsReported() {
    var (designer, result) = await this.View($$"""
      <Window {{Wpf}}>
        <StackPanel>
          <TextBlock x:Name="hello">Hello <Bold>world</Bold>
            <LineBreak/>again <Run Text="{Binding Name}"/></TextBlock>
          <Button x:Name="go"><TextBlock Text="Go"/></Button>
        </StackPanel>
      </Window>
      """);
    Assert.Multiple(() => {
      Assert.That(designer, Does.Contain("this.hello = new Hawkynt.NativeForms.RichTextBox();").And.Contain(@"Hello {\\b world}\\par\\pard\\ql again ").And.Contain("this.go.Text = \"Go\""));
      Assert.That(Attention(result), Is.EqualTo(new[] { "4 Text" }));
      Assert.That(result.Report.Items.Single(i => i.Item == "Text").Detail, Does.Contain("{Binding Name}"));
    });
  }

  [Test]
  public async Task Given_MembersTheConversionDoesNotUse_When_Imported_Then_EachIsReportedWithItsOwnLine() {
    var (designer, result) = await this.View($$"""
      <Window {{Wpf}} d:DesignWidth="300">
        <StackPanel>
          <Button x:Name="go" Content="Go"
                  Margin="-4"
                  Width="wide"
                  FontSize="12pt"
                  ToolTip="{StaticResource tip}">
            <Button.Style><Style><Style.Triggers><Trigger/></Style.Triggers></Style></Button.Style>
          </Button>
        </StackPanel>
      </Window>
      """);
    Assert.Multiple(() => {
      Assert.That(Attention(result), Is.EquivalentTo(new[] { "4 Margin", "5 Button.Width", "7 tip", "8 Style.Triggers" }));
      Assert.That(result.Report.Items.Single(i => i.Item == "Design time").Line, Is.EqualTo(1));
      Assert.That(designer, Does.Contain("12F").And.Not.Contain("-4"));
    });
  }

  [Test]
  public async Task Given_AMauiMarginWithSpaces_When_Imported_Then_ItIsReadAsMauiReadsIt() {
    var (designer, _) = await this.View("""
      <ContentPage xmlns="http://schemas.microsoft.com/dotnet/2021/maui"><VerticalStackLayout>
        <Label Text="a" Margin="1 2 3 4" FontAttributes="Bold,Italic"/>
      </VerticalStackLayout></ContentPage>
      """);
    Assert.That(designer, Does.Contain("new Padding(4, 1, 2, 3)").And.Contain("FontStyle.Bold | Hawkynt.NativeForms.Drawing.FontStyle.Italic"));
  }

  [Test]
  public async Task Given_ValuesAFormCannotShow_When_Imported_Then_TheyAreReported() {
    var (_, result) = await this.View($"""
      <Window {Wpf}><StackPanel>
        <TextBlock Text="a" TextAlignment="Justify"
                   FontSize="400"/>
        <ToggleButton Checked="On" Content="b"/>
      </StackPanel></Window>
      """);
    Assert.That(Attention(result), Is.EquivalentTo(new[] { "2 Justify", "3 FontSize", "4 Checked" }));
  }

  [Test]
  public async Task Given_AnUnknownElement_When_Imported_Then_ItIsAPanelWithItsChildrenAndIsReported() {
    var (designer, result) = await this.View($"""
      <Window {Wpf}><StackPanel>
        <Gadget><Button x:Name="go" Content="Go"/></Gadget>
      </StackPanel></Window>
      """);
    Assert.That(designer, Does.Contain("this.panel1.Controls.Add(this.go)"));
    Assert.That(Attention(result), Does.Contain("2 Gadget"));
  }

  [Test]
  public async Task Given_AGridWithinAGrid_When_Imported_Then_ItKeepsItsCell() {
    var (designer, result) = await this.View($"""
      <Window {Wpf}><Grid>
        <Grid Grid.Row="1" Grid.Column="2"/>
      </Grid></Window>
      """);
    Assert.That(designer, Does.Contain("SetCellPosition(this.tableLayoutPanel2, 2, 1)"));
    Assert.That(Attention(result), Is.Empty);
  }

  [Test]
  public async Task Given_WhatStaysOutForGood_When_Imported_Then_TheReportSaysWhy() {
    var (_, result) = await this.View($"""
      <Window {Wpf}><StackPanel>
        <Button Content="a" SnapsToDevicePixels="True"/>
        <Button Content="b" TextOptions.TextFormattingMode="Display"/>
        <Viewport3D/>
      </StackPanel></Window>
      """);
    var left = result.Report.Items.Where(static i => i.Line > 1).Where(static i => i.Outcome is MigrationOutcome.Adjusted or MigrationOutcome.Fallback).Select(static i => (i.Line, i.Outcome, i.Detail));
    Assert.That(left, Is.EquivalentTo(new[] {
      (2, MigrationOutcome.Adjusted, "Left out: The toolkit places and draws on whole pixels."),
      (3, MigrationOutcome.Adjusted, "Left out: A hint on how WPF renders or measures, without another look."),
      (4, MigrationOutcome.Fallback, "Viewport3D → Panel. A 3-D scene; the toolkit draws in two dimensions."),
    }));
  }

  [Test]
  public async Task Given_WhatIsNotConvertedYet_When_Imported_Then_ThePlaceholderNamesTheIssue() {
    var (_, result) = await this.View($"""
      <Window {Wpf}><StackPanel>
        <MediaElement/>
        <Slider Ticks="1,2"/>
      </StackPanel></Window>
      """);
    Assert.That(result.Report.Items.Single(static i => i.Line == 2).Detail, Is.EqualTo("MediaElement → Panel. Not converted yet (#482)."));
    Assert.That(Attention(result), Does.Contain("3 Ticks"));
  }

  [Test]
  public async Task Given_ABrokenViewAmongOthers_When_Imported_Then_ItIsReportedAndTheOthersAreConverted() {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("Broken.xaml", $"<Window {Wpf}>\n<Grid></Window>");
    this.Write("MainWindow.xaml", $"<Window {Wpf}><Grid/></Window>");
    var result = await this.Import();
    Assert.That(result.Forms, Has.Count.EqualTo(1));
    Assert.That(result.Report.Items.Where(i => i.File == "Broken.xaml").Select(i => (i.Line, i.Outcome)), Is.EqualTo(new[] { (2, MigrationOutcome.NeedsAttention) }));
  }

  [TestCase("Store.csproj")]
  [TestCase("Broken.xaml")]
  public async Task Given_NothingButABrokenView_When_Imported_Then_TheReportHasItsLineAndNothingThrows(string entry) {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("Broken.xaml", $"<Window {Wpf}>\n<Grid></Window>");
    var result = await this.Import(entry);
    Assert.That(result.Forms, Is.Empty);
    Assert.That(result.Report.Items.Where(i => i.File == "Broken.xaml").Select(i => (i.Line, i.Outcome)), Is.EqualTo(new[] { (2, MigrationOutcome.NeedsAttention) }));
    Assert.That(this.Read("Broken.xaml"), Does.StartWith("<Window"));
  }

  /// <summary>#1200: a member of an enclosing namespace wins over the using directives.</summary>
  [TestCase("Store.Point", "")]
  [TestCase("Store.Point.Views", "")]
  [TestCase("Store", "namespace Store.Size; public class Helper;")]
  [TestCase("Store", "namespace Store; public class Point; public class Size; public class DockStyle;")]
  [TestCase("Store", "public class Point; public class Size;")]
  [TestCase("Store.System.Hawkynt", "")]
  public async Task Given_ANamespaceWithTheNameOfAToolkitType_When_Imported_Then_TheDesignerCodeCompilesAndCanBeEdited(string ns, string helper) {
    this.Write("Store.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><UseWPF>true</UseWPF></PropertyGroup></Project>");
    this.Write("MainWindow.xaml", $"<Window {Wpf} x:Class=\"{ns}.MainWindow\" Width=\"400\" Height=\"300\"><Canvas><Button x:Name=\"go\" Content=\"new Point(1, 2)\" Canvas.Left=\"5\" Canvas.Top=\"6\" Width=\"90\" Height=\"30\" Click=\"Go\"/></Canvas></Window>");
    this.Write("MainWindow.xaml.cs", $"namespace {ns}; public partial class MainWindow {{ public MainWindow() {{ InitializeComponent(); }} private void Go(object sender, RoutedEventArgs e) {{ }} }}");
    if (helper.Length > 0)
      this.Write("Helper.cs", helper);

    var file = (await this.Import()).Forms.Single();
    var document = DesignDocument.Parse(File.ReadAllText(file));
    Assert.That(document.HasErrors, Is.False);
    Compiles(File.ReadAllText(file));
    Assert.That(File.ReadAllText(file), Does.Contain("\"new Point(1, 2)\"").And.Contain("this.go.Click += this.Go;"));
    Assert.That(DesignScene.Build(document, ToolkitCatalog.Catalog).Find("go")!.Bounds.Size, Is.EqualTo(new System.Drawing.Size(90, 30)));

    document.SetProperty("go", "Size", DesignValue.Size(91, 31));
    Compiles(document.Write());
    Assert.That(document.Write(), Does.Contain("Size(91, 31)"));

    void Compiles(string designer) {
      var errors = WinFormsReference.Instance.Toolkit.WithOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(Microsoft.CodeAnalysis.OutputKind.DynamicallyLinkedLibrary)).AddSyntaxTrees(
        new[] { designer, File.ReadAllText(file.Replace(".Designer.cs", ".cs")), helper, "global using System;" }.Select(static t => Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(t)))
        .GetDiagnostics().Where(static d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
      Assert.That(errors, Is.Empty, designer);
    }
  }
}
