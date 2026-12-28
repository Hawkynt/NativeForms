using System.Data;
using System.Drawing;
using System.Reflection;
using Hawkynt.NativeForms.WinForms;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1124: classes deriving from the removed DataGrid.</summary>
partial class WinFormsLegacyTests {
  private const string DerivedGridCode = """
    using System;
    using System.Data;
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public class BaseGrid : DataGrid {
      public string Log = "";
      public BaseGrid() {
        GridLineColor = Color.Navy;
        this.HeaderBackColor = Color.Khaki;
        PreferredRowHeight = 30;
        FlatMode = true;
        RowHeadersVisible = false;
        CaptionText = "Orders";
        CurrentCellChanged += Moved;
      }
      private void Moved(object sender, EventArgs e) { Log += "moved " + CurrentRowIndex + ";"; }
      public object At(int row, int column) => this[row, column];
      public object Current => this[CurrentCell];
      public void Go(int row) { CurrentCell = new DataGridCell(row, 1); }
      public void Pick(int row) => Select(row);
      protected override void OnRowHeaderClick(EventArgs e) { Log += "header;"; base.OnRowHeaderClick(e); }
      protected override void OnNavigate(NavigateEventArgs ne) {
        base.OnNavigate(ne);
      }
      protected override void OnMouseDown(MouseEventArgs e) {
        DataGrid.HitTestInfo hit = HitTest(e.X, e.Y);
        if (hit.Type == DataGrid.HitTestType.Cell) Log += "cell " + hit.Row + ";";
        base.OnMouseDown(e);
      }
    }
    public class OrderGrid : BaseGrid {
      public OrderGrid() {
        DataGridTableStyle style = new DataGridTableStyle { MappingName = "Orders", AlternatingBackColor = Color.Gray };
        DataGridTextBoxColumn name = new DataGridTextBoxColumn();
        name.MappingName = "Name";
        name.HeaderText = "Name";
        name.NullText = "-";
        name.Width = 90;
        style.GridColumnStyles.Add(name);
        style.GridColumnStyles.Add(new DataGridTextBoxColumn { MappingName = "City", HeaderText = "City" });
        TableStyles.Clear();
        TableStyles.Add(style);
      }
      public int FirstRow => FirstVisibleColumn + VisibleRowCount;
      public void Abandon() { ResetSelection(); this.CancelEditing(); }
    }
    public class Shop : Form {
      public OrderGrid Orders = new OrderGrid { GridLineColor = Color.Red };
      public Shop() {
        this.Orders.HeaderForeColor = Color.Teal;
        this.Orders.Select();
        this.Controls.Add(this.Orders);
      }
    }
    """;

  [Test]
  public void Given_AClassDerivingFromTheDataGrid_Then_TheMembersItInheritsRunOnTheDataGridView() {
    var result = ConvertCode(DerivedGridCode);
    var code = result.Files["Shop.cs"];
    var attention = result.Report.Items.Where(i => i.Outcome == MigrationOutcome.NeedsAttention).ToList();
    Assert.Multiple(() => {
      Assert.That(attention.Select(i => i.Item), Is.EquivalentTo(new[] { "DataGrid.CaptionText", "OnNavigate" }), "what has no counterpart is reported once, with its reason");
      Assert.That(attention.Single(i => i.Item == "OnNavigate").Detail, Does.Contain("one table"));
      Assert.That(attention.Single(i => i.Item == "DataGrid.CaptionText").Detail, Does.Contain("Label above the grid"));
      Assert.That(code, Does.Match(@"#if WINFORMS_ORIGINAL\s+protected override void OnNavigate"));
      Assert.That(code, Does.Match(@"#if WINFORMS_ORIGINAL\s+this\.CaptionText = ""Orders"";\s+#endif"));
      Assert.That(result.Report.Items.Any(i => i.Item == "DataGrid.FlatMode" && i.Outcome == MigrationOutcome.Adjusted), Is.True);
    });

    var shop = Run(result.Files);
    var grid = (DataGridView)shop.GetType().GetField("Orders")!.GetValue(shop)!;
    object? Call(string name, params object[] args) => grid.GetType().GetMethod(name)!.Invoke(grid, args);
    object? Get(string name) => grid.GetType().GetProperty(name)!.GetValue(grid);
    string Log() => (string)grid.GetType().GetField("Log")!.GetValue(grid)!;
    var orders = new DataTable("Orders");
    orders.Columns.Add("Name", typeof(string));
    orders.Columns.Add("City", typeof(string));
    orders.Rows.Add("Ada", "London");
    orders.Rows.Add("Grace", "Arlington");
    orders.Rows.Add(DBNull.Value, "Helsinki");
    grid.Bounds = new(0, 0, 300, 200);
    grid.DataSource = orders;
    Assert.Multiple(() => {
      Assert.That((grid.GridColor, grid.RowHeight, grid.ShowRowHeaders), Is.EqualTo((Color.Red, 30, false)));
      Assert.That(grid.ColumnHeaderDefaultCellStyle.BackColor, Is.EqualTo(Color.Khaki));
      Assert.That(grid.ColumnHeaderDefaultCellStyle.ForeColor, Is.EqualTo(Color.Teal), "a grid of the class, set from outside");
      Assert.That((grid.AlternatingRows, grid.AlternatingRowColor), Is.EqualTo((true, Color.Gray)), "the table style it adds is the grid");
      Assert.That(grid.Columns.Select(c => (c.HeaderText, c.MappingName)), Is.EqualTo(new[] { ("Name", "Name"), ("City", "City") }));
      Assert.That(grid.Columns[0].Width, Is.EqualTo(90));
      Assert.That(Call("At", 1, 1), Is.EqualTo("Arlington"), "this[row, column]");
      Assert.That(grid[0, 2].FormattedValue, Is.EqualTo("-"), "NullText");
      grid.Columns[1].TextSetter!(grid.Rows[0].DataBoundItem, "Paris");
      Assert.That(orders.Rows[0]["City"], Is.EqualTo("Paris"), "an edit writes the row's field");
      grid.Columns[1].TextSetter!(grid.Rows[0].DataBoundItem, "");
      Assert.That(orders.Rows[0].IsNull("City"), Is.True);
    });

    Call("Go", 1);
    Assert.Multiple(() => {
      Assert.That((grid.SelectedRowIndex, grid.CurrentColumnIndex), Is.EqualTo((1, 1)));
      Assert.That(Get("Current"), Is.EqualTo("Arlington"));
      Assert.That(Log(), Does.Contain("moved 1;"));
      Call("Pick", 2);
      Assert.That(grid.SelectedRowIndex, Is.EqualTo(2));
      Assert.That(Get("FirstRow"), Is.EqualTo(grid.DisplayedRowCount(true)));
    });

    typeof(DataGridView).GetMethod("OnRowHeaderMouseClick", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(grid, [new DataGridViewCellMouseEventArgs(-1, 0, 0, 0, MouseButtons.Left, KeyModifiers.None)]);
    var cell = grid.GetCellBounds(0, 0);
    grid.GetType().GetMethod("OnMouseDown", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(grid, [new MouseEventArgs(MouseButtons.Left, cell.X + 2, cell.Y + 2, 0)]);
    Call("Abandon");
    Assert.That(Log(), Does.Contain("header;").And.Contain("cell 0;"));
  }

  private const string DerivedGridDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.orders = new Store.OrderGrid();
        this.style = new System.Windows.Forms.DataGridTableStyle();
        this.nameColumn = new System.Windows.Forms.DataGridTextBoxColumn();
        ((System.ComponentModel.ISupportInitialize)(this.orders)).BeginInit();
        this.SuspendLayout();
        this.orders.CaptionText = "Orders";
        this.orders.DataMember = "";
        this.orders.HeaderForeColor = System.Drawing.SystemColors.ControlText;
        this.orders.ParentRowsVisible = false;
        this.orders.GridLineColor = System.Drawing.Color.Navy;
        this.orders.Location = new System.Drawing.Point(8, 8);
        this.orders.Name = "orders";
        this.orders.Size = new System.Drawing.Size(300, 200);
        this.orders.TableStyles.AddRange(new System.Windows.Forms.DataGridTableStyle[] { this.style });
        this.style.DataGrid = this.orders;
        this.style.GridColumnStyles.AddRange(new System.Windows.Forms.DataGridColumnStyle[] { this.nameColumn });
        this.style.MappingName = "Orders";
        this.nameColumn.HeaderText = "Name";
        this.nameColumn.MappingName = "Name";
        this.ClientSize = new System.Drawing.Size(320, 230);
        this.Controls.Add(this.orders);
        ((System.ComponentModel.ISupportInitialize)(this.orders)).EndInit();
        this.ResumeLayout(false);
      }
      private Store.OrderGrid orders;
      private System.Windows.Forms.DataGridTableStyle style;
      private System.Windows.Forms.DataGridTextBoxColumn nameColumn;
    }
    """;

  [Test]
  public void Given_AGridOfADerivedClassOnAForm_Then_InitializeComponentConvertsAsForADataGrid() {
    var result = Convert(DerivedGridDesigner, """
      using System.Windows.Forms;
      namespace Store;
      public class OrderGrid : DataGrid { }
      public partial class Shop : Form {
        public Shop() { InitializeComponent(); }
      }
      """);
    var designer = result.Files["Shop.Designer.cs"];
    Assert.That(designer, Does.Not.Match(@"(?m)^\s*#if").And.Not.Contain("System.Windows.Forms"), designer);

    var shop = Run(result.Files);
    var grid = Field<DataGridView>(shop, "orders");
    Assert.Multiple(() => {
      Assert.That(grid.GetType().Name, Is.EqualTo("OrderGrid"));
      Assert.That(grid.GridColor, Is.EqualTo(Color.Navy));
      Assert.That(grid.Columns.Single().HeaderText, Is.EqualTo("Name"));
      Assert.That(Field<Label>(shop, "ordersCaption").Text, Is.EqualTo("Orders"));
      Assert.That(result.Report.Items, Has.None.Matches<MigrationItem>(i => i.Outcome == MigrationOutcome.NeedsAttention), string.Join("\n", result.Report.Items));
    });
  }
}
