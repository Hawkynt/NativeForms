namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1135: whole projects whose files name the removed controls without a using of their own.</summary>
partial class WinFormsLegacyTests {
  private const string GridForm = """
    namespace Store;
    public partial class Shop : Form {
      private readonly DataGrid grid = new DataGrid();
      private readonly ContextMenu menu = new ContextMenu();
      public Shop() {
        grid.CaptionText = "Orders";
        grid.ContextMenu = menu;
        menu.MenuItems.Add(new MenuItem("&Open"));
        Controls.Add(grid);
      }
    }
    """;

  private static string UsingsProject(string properties, string items = "") => $"""
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <UseWindowsForms>true</UseWindowsForms>
        <TargetFramework>net8.0-windows</TargetFramework>
        {properties}
      </PropertyGroup>
      <ItemGroup>{items}</ItemGroup>
    </Project>
    """;

  private async Task AssertKept(string file = "Shop.cs", string entry = "Store.csproj") {
    var result = await this.Import(entry);
    var code = this.Read(file);
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
    Assert.Multiple(() => {
      Assert.That(code, Does.Contain("using Hawkynt.NativeForms.WinForms;"));
      Assert.That(code, Does.Contain("CaptionText = \"Orders\""));
      Assert.That(code, Does.Contain("ContextMenuStrip").And.Not.Contain("new MenuItem"));
      Assert.That(code, Does.Not.Contain("#if"));
    });
  }

  [Test]
  public async Task Given_AProjectWithImplicitUsings_When_Imported_Then_ItsGridsAndMenusAreFound() {
    this.Write("Store.csproj", UsingsProject("<ImplicitUsings>enable</ImplicitUsings>"));
    this.Write("Shop.cs", GridForm);
    await this.AssertKept();
  }

  [Test]
  public async Task Given_AUsingItemInTheProjectFile_When_Imported_Then_ItsGridsAndMenusAreFound() {
    this.Write("Store.csproj", UsingsProject("", """<Using Include="System.Drawing;System.Windows.Forms" /><Using Include="System.Text" />"""));
    this.Write("Shop.cs", GridForm);
    await this.AssertKept();
    Assert.That(this.Read("Store.csproj"), Does.Not.Contain("System.Windows.Forms").And.Not.Contain("System.Drawing").And.Contain("System.Text"));
  }

  [Test]
  public async Task Given_AGlobalUsingInAnotherFile_When_Imported_Then_ItsGridsAndMenusAreFound() {
    this.Write("Store.csproj", UsingsProject(""));
    this.Write("Usings.cs", "global using System;\nglobal using System.Windows.Forms;\n");
    this.Write("Shop.cs", GridForm);
    await this.AssertKept();
  }

  [Test]
  public async Task Given_APartialClassWhoseOtherHalfHasTheUsing_When_Imported_Then_BothHalvesAreConverted() {
    this.Write("Store.csproj", UsingsProject(""));
    this.Write("Shop.cs", """
      namespace Store;
      partial class Shop {
        public Shop() {
          grid.CaptionText = "Orders";
          grid.ContextMenu = menu;
          menu.MenuItems.Add("&Open");
          Controls.Add(grid);
        }
      }
      """);
    this.Write("Shop.Fields.cs", """
      using System.Windows.Forms;
      namespace Store;
      public partial class Shop : Form {
        private readonly DataGrid grid = new DataGrid();
        private readonly ContextMenu menu = new ContextMenu();
      }
      """);
    var result = await this.Import();
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
    Assert.That(this.Read("Shop.cs"), Does.Contain("CaptionText = \"Orders\"").And.Contain("ContextMenuStrip = menu").And.Not.Contain("#if"));
    Assert.That(this.Read("Shop.Fields.cs"), Does.Contain("using Hawkynt.NativeForms.WinForms;").And.Contain("DataGrid grid").And.Contain("ContextMenuStrip menu"));
  }

  [Test]
  public async Task Given_FullyQualifiedNamesWithoutAnyUsing_When_Imported_Then_ItsGridsAndMenusAreFound() {
    this.Write("Store.csproj", UsingsProject(""));
    this.Write("Shop.cs", """
      namespace Store;
      public class Shop : System.Windows.Forms.Form {
        private readonly System.Windows.Forms.DataGrid grid = new System.Windows.Forms.DataGrid();
        private readonly global::System.Windows.Forms.ContextMenu menu = new global::System.Windows.Forms.ContextMenu();
        public Shop() {
          grid.CaptionText = "Orders";
          grid.ContextMenu = menu;
          menu.MenuItems.Add(new System.Windows.Forms.MenuItem("&Open"));
          Controls.Add(grid);
        }
      }
      """);
    var result = await this.Import();
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
    Assert.That(this.Read("Shop.cs"), Does.Contain("Hawkynt.NativeForms.WinForms.DataGrid grid").And.Contain("CaptionText = \"Orders\"").And.Contain("ContextMenuStrip menu").And.Not.Contain("#if"));
  }

  /// <summary>The project that only passes a grid on keeps it as well, or the two sides would not fit.</summary>
  [Test]
  public async Task Given_AReferencedProjectWithImplicitUsings_When_ItKeepsItsGrid_Then_TheReferencingOneDoesToo() {
    this.Write("Store.slnx", """<Solution><Project Path="App/App.csproj" /><Project Path="Lib/Lib.csproj" /></Solution>""");
    this.Write("Lib/Lib.csproj", UsingsProject("<ImplicitUsings>enable</ImplicitUsings>"));
    this.Write("Lib/Shop.cs", """
      namespace Store;
      public static class Look {
        public static void Name(DataGrid grid) => grid.CaptionText = "Orders";
      }
      """);
    this.Write("App/App.csproj", UsingsProject("", """<ProjectReference Include="../Lib/Lib.csproj" />"""));
    this.Write("App/Shop.cs", """
      using System.Windows.Forms;
      namespace Store;
      public class Shop : Form {
        private readonly DataGrid grid = new DataGrid();
        public Shop() { Look.Name(grid); Controls.Add(grid); }
      }
      """);
    var result = await this.Import("Store.slnx");
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
    Assert.That(this.Read("App/Shop.cs"), Does.Contain("using Hawkynt.NativeForms.WinForms;").And.Contain("new DataGrid()"));
  }

  /// <summary>Names the project, an alias or WPF gives another meaning are not the removed controls.</summary>
  [TestCase("namespace Store; public class DataGrid { public string CaptionText = \"\"; }", "")]
  [TestCase("global using DataGrid = Store.Wide.Table;", "")]
  [TestCase("", "using DataGrid = Store.Wide.Table;\n")]
  public async Task Given_ImplicitUsingsAndAnotherDataGrid_When_Imported_Then_ItStaysAsItIs(string other, string head) {
    this.Write("Store.csproj", UsingsProject("<ImplicitUsings>enable</ImplicitUsings>"));
    this.Write("Other.cs", other);
    this.Write("Table.cs", "namespace Store.Wide; public class Table { public string CaptionText = \"\"; }");
    this.Write("Shop.cs", head + "namespace Store; public class Shop { public DataGrid Grid = new DataGrid(); public Shop() { Grid.CaptionText = \"Orders\"; } }");
    var result = await this.Import();
    Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
    Assert.That(this.Read("Shop.cs"), Does.Contain("DataGrid Grid = new DataGrid()").And.Not.Contain("NativeForms.WinForms"));
  }

  [Test]
  public async Task Given_ImplicitUsingsWithoutTheFormsNamespace_When_Imported_Then_NamesOfNoUsingStay() {
    this.Write("Store.csproj", UsingsProject("<ImplicitUsings>enable</ImplicitUsings>", """<Using Remove="System.Windows.Forms" />"""));
    this.Write("Shop.cs", "namespace Store; public class Shop { public string Read(string[] parts) => string.Join(',', parts.Select(DataGrid)); static string DataGrid(string s) => s; }");
    await this.Import();
    Assert.That(this.Read("Shop.cs"), Does.Contain("parts.Select(DataGrid)").And.Not.Contain("NativeForms.WinForms"));
  }
}
