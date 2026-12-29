using System.Reflection;
using System.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#762: the members of the removed DataGrid the code-behind uses, translated or served by the compatibility package.</summary>
internal sealed partial class WinFormsLegacyTests {
  private const string MemberGridDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.dataGrid1 = new System.Windows.Forms.DataGrid();
        this.customerStyle = new System.Windows.Forms.DataGridTableStyle();
        this.nameColumn = new System.Windows.Forms.DataGridTextBoxColumn();
        this.cityColumn = new System.Windows.Forms.DataGridTextBoxColumn();
        ((System.ComponentModel.ISupportInitialize)(this.dataGrid1)).BeginInit();
        this.SuspendLayout();
        this.dataGrid1.BackgroundColor = System.Drawing.Color.Gray;
        this.dataGrid1.CaptionText = "Customers";
        this.dataGrid1.DataMember = "Customers";
        this.dataGrid1.GridLineColor = System.Drawing.Color.Navy;
        this.dataGrid1.HeaderBackColor = System.Drawing.Color.Khaki;
        this.dataGrid1.LinkHoverColor = System.Drawing.Color.Red;
        this.dataGrid1.Location = new System.Drawing.Point(8, 8);
        this.dataGrid1.Name = "dataGrid1";
        this.dataGrid1.SelectionBackColor = System.Drawing.Color.Teal;
        this.dataGrid1.Size = new System.Drawing.Size(300, 200);
        this.dataGrid1.TableStyles.AddRange(new System.Windows.Forms.DataGridTableStyle[] {
          this.customerStyle});
        this.dataGrid1.CaptionVisibleChanged += new System.EventHandler(this.dataGrid1_CaptionVisibleChanged);
        this.dataGrid1.Scroll += new System.EventHandler(this.dataGrid1_Scroll);
        this.dataGrid1.FlatModeChanged += new System.EventHandler(this.dataGrid1_CaptionVisibleChanged);
        this.customerStyle.BackColor = System.Drawing.Color.Ivory;
        this.customerStyle.DataGrid = this.dataGrid1;
        this.customerStyle.GridColumnStyles.AddRange(new System.Windows.Forms.DataGridColumnStyle[] {
          this.nameColumn,
          this.cityColumn});
        this.customerStyle.GridLineStyle = System.Windows.Forms.DataGridLineStyle.None;
        this.customerStyle.MappingName = "Customers";
        this.customerStyle.GridLineColorChanged += new System.EventHandler(this.customerStyle_GridLineColorChanged);
        this.nameColumn.HeaderText = "Name";
        this.nameColumn.MappingName = "Name";
        this.nameColumn.Width = 120;
        this.nameColumn.WidthChanged += new System.EventHandler(this.nameColumn_WidthChanged);
        this.cityColumn.HeaderText = "City";
        this.cityColumn.MappingName = "City";
        this.ClientSize = new System.Drawing.Size(320, 230);
        this.Controls.Add(this.dataGrid1);
        ((System.ComponentModel.ISupportInitialize)(this.dataGrid1)).EndInit();
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.DataGrid dataGrid1;
      private System.Windows.Forms.DataGridTableStyle customerStyle;
      private System.Windows.Forms.DataGridTextBoxColumn nameColumn;
      private System.Windows.Forms.DataGridTextBoxColumn cityColumn;
    }
    """;

  private const string MemberGridCode = """
    using System;
    using System.Data;
    using System.Drawing;
    using System.Windows.Forms;
    namespace Store;
    public class OrderGrid : DataGrid {
      public int Clicks;
      public OrderGrid() { this.RowHeaderClick += new EventHandler(this.Clicked); }
      private void Clicked(object sender, EventArgs e) { this.Clicks++; }
      public void Abandon() { CancelEditing(); this.ResetSelection(); }
    }
    public partial class Shop : Form {
      public string Log = "";
      public Shop() {
        InitializeComponent();
        var data = new DataSet();
        var customers = data.Tables.Add("Customers");
        customers.Columns.Add("Name", typeof(string));
        customers.Columns.Add("City", typeof(string));
        customers.Rows.Add("Ada", "London");
        customers.Rows.Add("Grace", "Arlington");
        customers.Rows.Add("Linus", "Helsinki");
        dataGrid1.SetDataBinding(data, "Customers");
        dataGrid1.Expand(-1);
        dataGrid1.NavigateTo(0, "Orders");
        dataGrid1.SubObjectsSiteChange(true);
        customerStyle.ReadOnly = true;
        dataGrid1.TableStyles[0].GridColumnStyles[1].Width = 90;
      }
      public object Cell(int row, int column) => dataGrid1[row, column];
      public void Write(int row, int column, object value) { dataGrid1[row, column] = value; }
      public object CurrentValue => dataGrid1[dataGrid1.CurrentCell];
      public void MoveTo(int row, int column) { DataGridCell cell = new DataGridCell(row, column); dataGrid1.CurrentCell = cell; }
      public DataGridCell Current => dataGrid1.CurrentCell;
      public int Column => dataGrid1.CurrentCell.ColumnNumber;
      public Rectangle CurrentBounds => dataGrid1.GetCurrentCellBounds();
      public Rectangle Bounds(DataGridCell cell) => dataGrid1.GetCellBounds(cell);
      public string Hit(int x, int y) {
        DataGrid.HitTestInfo info = dataGrid1.HitTest(new Point(x, y));
        return info.Type == DataGrid.HitTestType.Cell ? info.Row + ":" + info.Column : info.Type.ToString();
      }
      public int Rows => dataGrid1.VisibleRowCount;
      public int Columns => dataGrid1.VisibleColumnCount;
      public int FirstColumn => dataGrid1.FirstVisibleColumn;
      public bool Lines { get => dataGrid1.GridLineStyle == DataGridLineStyle.Solid; set => dataGrid1.GridLineStyle = value ? DataGridLineStyle.Solid : DataGridLineStyle.None; }
      public void Pick(int row) { dataGrid1.Select(row); }
      public bool Picked(int row) => dataGrid1.IsSelected(row);
      public void Drop(int row) { dataGrid1.UnSelect(row); }
      public bool Expanded => dataGrid1.IsExpanded(0);
      public bool Edit() => dataGrid1.BeginEdit(cityColumn, 1);
      public bool Abort() => dataGrid1.EndEdit(cityColumn, 1, true);
      public void Plain() { dataGrid1.ResetHeaderBackColor(); dataGrid1.ResetGridLineColor(); }
      public Color Header => dataGrid1.HeaderBackColor;
      private void dataGrid1_CaptionVisibleChanged(object sender, EventArgs e) { Log += "caption;"; }
      private void dataGrid1_Scroll(object sender, EventArgs e) { Log += "scroll;"; }
      private void customerStyle_GridLineColorChanged(object sender, EventArgs e) { Log += "lines;"; }
      private void nameColumn_WidthChanged(object sender, EventArgs e) { Log += "width " + ((DataGridColumnStyle)sender).Width + ";"; }
    }
    """;

  [Test]
  public void Given_CodeUsingDataGridMembers_When_Converted_Then_TheyRunOnTheDataGridView() {
    var result = Convert(MemberGridDesigner, MemberGridCode);
    Assert.That(result.UsesCompat, Is.True, "DataGridCell and the moved members come from the compatibility package");
    var code = result.Files["Shop.cs"];
    Assert.That(code, Does.Contain("\n    dataGrid1.Expand(-1);").And.Not.Match(@"#if WINFORMS_ORIGINAL\s+dataGrid1\.Expand"), "navigation is there and does nothing");
    Assert.That(result.Report.Items.Single(i => i.Item == "DataGrid.Expand").Outcome, Is.EqualTo(MigrationOutcome.NeedsAttention));
    var designer = result.Files["Shop.Designer.cs"];
    Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);

    var shop = Run(result.Files);
    var type = shop.GetType();
    var grid = Field<DataGridView>(shop, "dataGrid1");
    var caption = Field<Label>(shop, "dataGrid1Caption");
    object? Get(string name) => type.GetProperty(name)!.GetValue(shop);
    object? Call(string name, params object[] args) => type.GetMethod(name)!.Invoke(shop, args);
    Assert.Multiple(() => {
      Assert.That(grid.BackgroundColor, Is.EqualTo(Color.Gray));
      Assert.That(grid.GridColor, Is.EqualTo(Color.Navy));
      Assert.That(grid.ColumnHeaderDefaultCellStyle.BackColor, Is.EqualTo(Color.Khaki), "HeaderBackColor is the headers' cell style");
      Assert.That(grid.RowHeaderDefaultCellStyle.BackColor, Is.EqualTo(Color.Khaki));
      Assert.That(grid.DefaultCellStyle.SelectionBackColor, Is.EqualTo(Color.Teal));
      Assert.That(grid.DefaultCellStyle.BackColor, Is.EqualTo(Color.Ivory), "the table style's BackColor is the cells'");
      Assert.That(grid.ShowGridLines, Is.False, "the table style's GridLineStyle");
      Assert.That(grid.ReadOnly, Is.True, "code setting the folded table style sets the grid");
      Assert.That(grid.Columns[1].Width, Is.EqualTo(90), "TableStyles[0].GridColumnStyles[1] is the grid's column");

      Assert.That(Call("Cell", 1, 1), Is.EqualTo("Arlington"), "grid[row, column]");
      Call("Write", 2, 1, "Espoo");
      Assert.That(Call("Cell", 2, 1), Is.EqualTo("Espoo"), "assigning grid[row, column] writes the row's field");
      Call("MoveTo", 1, 1);
      Assert.That(grid.SelectedRowIndex, Is.EqualTo(1));
      Assert.That(grid.CurrentColumnIndex, Is.EqualTo(1));
      Assert.That(Get("Current")!.ToString(), Is.EqualTo("DataGridCell {RowNumber = 1, ColumnNumber = 1}"));
      Assert.That(Get("Column"), Is.EqualTo(1));
      Assert.That(Get("CurrentValue"), Is.EqualTo("Arlington"));
      Assert.That(Get("CurrentBounds"), Is.EqualTo(grid.GetCellBounds(1, 1)));
      Assert.That(Call("Bounds", Get("Current")!), Is.EqualTo(grid.GetCellBounds(1, 1)));

      var cell = grid.GetCellBounds(2, 0);
      Assert.That(Call("Hit", cell.X + 2, cell.Y + 2), Is.EqualTo("2:0"), "HitTest(Point), HitTestInfo.Row and Column, HitTestType.Cell");
      Assert.That(Get("Rows"), Is.EqualTo(grid.DisplayedRowCount(true)));
      Assert.That(Get("Columns"), Is.EqualTo(2));
      Assert.That(Get("FirstColumn"), Is.EqualTo(0));
      Assert.That(Get("Lines"), Is.False);
      type.GetProperty("Lines")!.SetValue(shop, true);
      Assert.That(grid.ShowGridLines, Is.True, "GridLineStyle in code");

      Call("Pick", 2);
      Assert.That(Call("Picked", 2), Is.True);
      Call("Drop", 2);
      Assert.That(Call("Picked", 2), Is.False);
      Assert.That(Get("Expanded"), Is.False);
      grid.ReadOnly = false;
      Assert.That(Call("Edit"), Is.True, "BeginEdit(column style, row)");
      Assert.That(grid.IsEditing, Is.True);
      Assert.That(Call("Abort"), Is.True);
      Assert.That(grid.IsEditing, Is.False);

      Assert.That(Get("Header"), Is.EqualTo(Color.Khaki));
      Call("Plain");
      Assert.That(grid.ColumnHeaderDefaultCellStyle.BackColor, Is.EqualTo(Color.Empty), "ResetHeaderBackColor: the theme's");
      Assert.That(grid.GridColor, Is.Not.EqualTo(Color.Navy));
      Assert.That(type.GetField("Log")!.GetValue(shop), Is.EqualTo("lines;"), "the table style's GridLineColorChanged is the grid's GridColorChanged");

      caption.Visible = false;
      Assert.That(type.GetField("Log")!.GetValue(shop), Is.EqualTo("lines;caption;"), "CaptionVisibleChanged is the caption label's VisibleChanged");
      grid.Columns[0].Width = 140;
      grid.Columns[1].Width = 60;
      Assert.That(type.GetField("Log")!.GetValue(shop), Is.EqualTo("lines;caption;width 140;"), "a column's WidthChanged is the grid's ColumnWidthChanged for that column");
      grid.FirstDisplayedScrollingRowIndex = 1;
    });

    var orders = (DataGridView)Activator.CreateInstance(type.Assembly.GetType("Store.OrderGrid")!)!;
    orders.Columns.Add(new DataGridViewColumn("A"));
    typeof(DataGridView).GetMethod("OnRowHeaderMouseClick", BindingFlags.Instance | BindingFlags.NonPublic)!
      .Invoke(orders, [new DataGridViewCellMouseEventArgs(-1, 0, 0, 0, MouseButtons.Left, KeyModifiers.None)]);
    orders.GetType().GetMethod("Abandon")!.Invoke(orders, null);
    Assert.That(orders.GetType().GetField("Clicks")!.GetValue(orders), Is.EqualTo(1), "a subclass's RowHeaderClick is RowHeaderMouseClick");
  }
}
