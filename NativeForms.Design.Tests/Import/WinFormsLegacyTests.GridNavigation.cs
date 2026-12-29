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

  /// <summary>A form that binds its grid with <paramref name="binding"/> to the set <c>data</c>, whose tables <paramref name="schema"/> makes.</summary>
  private static string BindingForm(string binding, string schema = "data.Tables.Add(\"Customers\").Columns.Add(\"Name\"); data.Tables.Add(\"Orders\");", string members = "") => $$"""
    using System.Collections.Generic;
    using System.Data;
    using System.IO;
    using System.Linq;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      private readonly DataSet data = new DataSet("Shop");
      public Shop() {
        InitializeComponent();
        {{schema}}
        {{binding}}
      }
      {{members}}
    }
    """;

  /// <summary>A schema with two tables and a relation, as code reads it at run time.</summary>
  private const string ReadSchema = """
    data.ReadXmlSchema(new StringReader(@"<xs:schema id='Shop' xmlns:xs='http://www.w3.org/2001/XMLSchema' xmlns:msdata='urn:schemas-microsoft-com:xml-msdata'>
      <xs:element name='Shop' msdata:IsDataSet='true' msdata:UseCurrentLocale='true'><xs:complexType><xs:choice maxOccurs='unbounded'>
        <xs:element name='Customers'><xs:complexType><xs:sequence><xs:element name='Name' type='xs:string' minOccurs='0'/></xs:sequence></xs:complexType></xs:element>
        <xs:element name='Orders'><xs:complexType><xs:sequence><xs:element name='Name' type='xs:string' minOccurs='0'/></xs:sequence></xs:complexType></xs:element>
      </xs:choice></xs:complexType></xs:element>
      <xs:annotation><xs:appinfo><msdata:Relationship name='Placed' msdata:parent='Customers' msdata:child='Orders' msdata:parentkey='Name' msdata:childkey='Name'/></xs:appinfo></xs:annotation>
    </xs:schema>"));
    data.Tables["Customers"].Rows.Add("Ada");
    """;

  private static bool KeepsGrid(WinFormsConversionResult result) => result.Files["Shop.Designer.cs"].Contains("WinForms.DataGrid grid;", StringComparison.Ordinal);

  [TestCase("grid.DataSource = data;")]
  [TestCase("grid.SetDataBinding(data, \"\");")]
  [TestCase("grid.SetDataBinding(data, null);")]
  [TestCase("grid.DataMember = string.Empty; grid.DataSource = data;")]
  [TestCase("DataSet other = data; grid.DataSource = other;")]
  [TestCase("grid.DataSource = data.DefaultViewManager;")]
  public void Given_ADataSetWithoutADataMember_When_Converted_Then_TheGridListsItsTables(string binding) {
    var result = Convert(NavigationForm(""), BindingForm(binding));
    ReportsNothing(result);
    Assert.That(KeepsGrid(result), Is.True, result.Files["Shop.Designer.cs"]);
    var grid = Field<Compat.DataGrid>(Run(result.Files), "grid");
    grid.Expand(0);
    Assert.That((grid.RowCount, grid.IsExpanded(0)), Is.EqualTo((1, true)));
    grid.NavigateTo(0, "Customers");
    Assert.That(grid.DataMember, Is.EqualTo("Customers"));
  }

  [TestCase("grid.DataSource = data; grid.DataMember = \"Customers\";")]
  [TestCase("grid.SetDataBinding(data, \"Customers\");")]
  [TestCase("grid.DataSource = data.Tables[0];")]
  [TestCase("grid.AllowNavigation = false; grid.DataSource = data;")]
  public void Given_ATableOfADataSet_When_Converted_Then_TheGridBecomesADataGridView(string binding) {
    var result = Convert(NavigationForm(""), BindingForm(binding));
    Assert.That(KeepsGrid(result), Is.False);
  }

  [Test]
  public void Given_ASchemaReadAtRunTime_When_Converted_Then_ItsRelationsShowAsLinks() {
    var result = Convert(NavigationForm(""), BindingForm("grid.SetDataBinding(data, \"Customers\");", ReadSchema));
    ReportsNothing(result);
    Assert.That(KeepsGrid(result), Is.True, result.Files["Shop.Designer.cs"]);
    var grid = Field<Compat.DataGrid>(Run(result.Files), "grid");
    grid.NavigateTo(0, "Placed");
    Assert.That(grid.DataMember, Is.EqualTo("Customers.Placed"));
  }

  [TestCase("new Settings().ReadXml(\"a\");", "class Settings { public void ReadXml(string file) { } }")]
  [TestCase("new DataTable().ReadXmlSchema(new StringReader(\"\"));", "")]
  public void Given_AnXmlReaderThatFillsNoDataSet_When_Converted_Then_TheGridBecomesADataGridView(string call, string members) {
    var result = Convert(NavigationForm(""), BindingForm("grid.DataSource = data.Tables[0];", members: "void Load2() { " + call + " } " + members));
    Assert.That(KeepsGrid(result), Is.False);
  }

  [TestCase("grid?.Expand(-1);")]
  [TestCase("foreach (var g in All()) g.Expand(-1);")]
  [TestCase("if (Controls[0] is DataGrid h) h.Collapse(0);")]
  [TestCase("Make(out var o); o.NavigateBack();")]
  [TestCase("All().First().NavigateBack();")]
  [TestCase("(grid.Visible ? grid : null).NavigateTo(0, \"Placed\");")]
  [TestCase("((dynamic)grid).NavigateBack();")]
  public void Given_NavigationOnAGridReachedInAnyWay_When_Converted_Then_TheGridIsKept(string code) {
    var result = Convert(NavigationForm(""), BindingForm("", members: "IEnumerable<DataGrid> All() { yield return grid; } void Make(out DataGrid g) { g = grid; } void Go() { " + code + " }"));
    ReportsNothing(result);
    Assert.That(KeepsGrid(result), Is.True);
  }

  [Test]
  public void Given_OtherControlsThatExpand_When_Converted_Then_TheGridBecomesADataGridView() {
    var result = Convert(NavigationForm(""), BindingForm("", members: "TreeView tree = new TreeView(); void Go() { tree.ExpandAll(); tree.Nodes[0].Expand(); tree.Nodes[0].Collapse(true); }"));
    Assert.That(KeepsGrid(result), Is.False);
  }
}
