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
      Assert.That(designer, Does.Contain("TableLayoutPanel").And.Contain("FlowLayoutPanel").And.Contain("SetCellPosition").And.Contain("Next && More"));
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
}
