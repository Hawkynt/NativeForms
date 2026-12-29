using System.Data;
using Compat = Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1136: projects whose DataGrid navigates to related rows keep it, and it does.</summary>
partial class WinFormsLegacyTests {
  private static readonly string NavigatingGrid = NavigationForm("""
        this.grid.DataMember = "";
        this.grid.Navigate += new System.Windows.Forms.NavigateEventHandler(this.grid_Navigate);
    """);

  /// <summary>A form with a grid of these settings.</summary>
  private static string NavigationForm(string settings) => $$"""
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.grid = new System.Windows.Forms.DataGrid();
    {{settings}}
        this.grid.Location = new System.Drawing.Point(8, 8);
        this.grid.Size = new System.Drawing.Size(500, 300);
        this.Controls.Add(this.grid);
        this.ClientSize = new System.Drawing.Size(520, 320);
      }
      private System.Windows.Forms.DataGrid grid;
    }
    """;

  /// <summary>A form that relates its tables; <paramref name="members"/> are its other members.</summary>
  private static string RelatingForm(string members = "", string setup = "") => $$"""
    using System.Data;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public string Log = "";
      public Shop() {
        InitializeComponent();
        DataSet data = new DataSet();
        DataTable customers = data.Tables.Add("Customers"), orders = data.Tables.Add("Orders");
        customers.Columns.Add("Name");
        orders.Columns.Add("Name");
        orders.Columns.Add("Item");
        customers.Rows.Add("Ada");
        customers.Rows.Add("Grace");
        orders.Rows.Add("Ada", "Bolt");
        orders.Rows.Add("Grace", "Nut");
        data.Relations.Add("Placed", customers.Columns["Name"], orders.Columns["Name"]);
        grid.SetDataBinding(data, "Customers");
        {{setup}}
      }
      {{members}}
    }
    """;

  private static void ReportsNothing(WinFormsConversionResult result)
    => Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));

  [Test]
  public void Given_CodeThatNavigates_When_Converted_Then_TheGridGoesThereAndBack() {
    var result = Convert(NavigatingGrid, RelatingForm("""
      private void grid_Navigate(object sender, NavigateEventArgs ne) { Log += (ne.Forward ? "to " : "back ") + grid.DataMember + ";"; }
      public void Open(int row) { grid.NavigateTo(row, "Placed"); }
      public void Back() { grid.NavigateBack(); }
      public bool Expanded(int row) { return grid.IsExpanded(row); }
      """, "grid.Expand(-1);"));
    ReportsNothing(result);
    Assert.That(result.Files["Shop.cs"], Does.Not.Contain("WINFORMS_ORIGINAL"));

    var shop = Run(result.Files);
    var grid = Field<Compat.DataGrid>(shop, "grid");
    object? Call(string name, params object[] args) => shop.GetType().GetMethod(name)!.Invoke(shop, args);
    Assert.That(Call("Expanded", 1), Is.True);
    Call("Open", 1);
    Assert.That((grid.RowCount, grid[0, 1]), Is.EqualTo((1, (object)"Nut")));
    Call("Back");
    Assert.That(shop.GetType().GetField("Log")!.GetValue(shop), Is.EqualTo("to Customers.Placed;back Customers;"));
  }

  [Test]
  public void Given_AHandlerInTheDesignersCode_When_NothingElseNavigates_Then_TheGridIsKeptForIt() {
    var result = Convert(NavigatingGrid, """
      using System.Windows.Forms;
      namespace Store;
      public partial class Shop : Form {
        public Shop() { InitializeComponent(); }
        private void grid_Navigate(object sender, NavigateEventArgs ne) { Text = ne.Forward.ToString(); }
      }
      """);
    ReportsNothing(result);
    Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("WinForms.DataGrid grid;").And.Contain("this.grid.Navigate +="));
    Assert.That(Field<Compat.DataGrid>(Run(result.Files), "grid"), Is.Not.Null);
  }

  [Test]
  public void Given_RelatedTables_When_TheGridAllowsNavigation_Then_ItIsKeptAndShowsItsLinks() {
    var result = Convert(NavigationForm("""    this.grid.ParentRowsVisible = false;"""), RelatingForm());
    ReportsNothing(result);
    var grid = Field<Compat.DataGrid>(Run(result.Files), "grid");
    grid.Expand(0);
    Assert.That((grid.IsExpanded(0), grid.ParentRowsVisible), Is.EqualTo((true, false)));
  }

  [Test]
  public void Given_RelatedTables_When_TheGridMayNotNavigate_Then_ItBecomesADataGridView() {
    var designed = Convert(NavigationForm("""    this.grid.AllowNavigation = false;"""), RelatingForm());
    var coded = Convert(NavigationForm(""), RelatingForm(setup: "grid.AllowNavigation = false;"));
    Assert.Multiple(() => {
      foreach (var result in new[] { designed, coded }) {
        ReportsNothing(result);
        Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("DataGridView grid;"));
        Assert.That(Field<DataGridView>(Run(result.Files), "grid").RowCount, Is.EqualTo(2));
      }
    });
  }
}
