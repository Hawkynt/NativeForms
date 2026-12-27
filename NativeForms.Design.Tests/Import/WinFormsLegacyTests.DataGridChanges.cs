using Hawkynt.NativeForms.Drawing;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#762: the change events of the removed DataGrid's column styles, converted, compiled and raised.</summary>
internal sealed partial class WinFormsLegacyTests {
  private const string ChangingGridDesigner = """
    namespace Store;
    partial class Shop {
      private void InitializeComponent() {
        this.dataGrid1 = new System.Windows.Forms.DataGrid();
        this.customerStyle = new System.Windows.Forms.DataGridTableStyle();
        this.nameColumn = new System.Windows.Forms.DataGridTextBoxColumn();
        this.cityColumn = new System.Windows.Forms.DataGridTextBoxColumn();
        this.SuspendLayout();
        this.dataGrid1.DataMember = "Customers";
        this.dataGrid1.Name = "dataGrid1";
        this.dataGrid1.TableStyles.AddRange(new System.Windows.Forms.DataGridTableStyle[] {
          this.customerStyle});
        this.customerStyle.DataGrid = this.dataGrid1;
        this.customerStyle.GridColumnStyles.AddRange(new System.Windows.Forms.DataGridColumnStyle[] {
          this.nameColumn,
          this.cityColumn});
        this.customerStyle.MappingName = "Customers";
        this.nameColumn.HeaderText = "Name";
        this.nameColumn.MappingName = "Name";
        this.nameColumn.HeaderTextChanged += new System.EventHandler(this.nameColumn_HeaderTextChanged);
        this.cityColumn.HeaderText = "City";
        this.cityColumn.MappingName = "City";
        this.Controls.Add(this.dataGrid1);
        this.ResumeLayout(false);
      }
      private System.Windows.Forms.DataGrid dataGrid1;
      private System.Windows.Forms.DataGridTableStyle customerStyle;
      private System.Windows.Forms.DataGridTextBoxColumn nameColumn;
      private System.Windows.Forms.DataGridTextBoxColumn cityColumn;
    }
    """;

  private const string ChangingGridCode = """
    using System;
    using System.ComponentModel;
    using System.Windows.Forms;
    namespace Store;
    public partial class Shop : Form {
      public string Log = "";
      public Shop() {
        InitializeComponent();
        this.cityColumn.AlignmentChanged += new EventHandler(this.cityColumn_AlignmentChanged);
        this.customerStyle.GridColumnStyles.CollectionChanged += new CollectionChangeEventHandler(this.Columns_CollectionChanged);
      }
      public event NavigateEventHandler Moved;
      protected void OnMoved(NavigateEventArgs e) { if (this.Moved != null) this.Moved(this, e); }
      public void Shrink() { this.customerStyle.GridColumnStyles.Remove(this.cityColumn); }
      private void nameColumn_HeaderTextChanged(object sender, EventArgs e) { this.Log += "text " + ((DataGridColumnStyle)sender).HeaderText + ";"; }
      private void cityColumn_AlignmentChanged(object sender, EventArgs e) { this.Log += "align;"; }
      private void Columns_CollectionChanged(object sender, CollectionChangeEventArgs e) { this.Log += e.Action + (e.Element == this.cityColumn ? " city;" : ";"); }
    }
    """;

  [Test]
  public void Given_HandlersOfAColumnStylesChanges_When_Converted_Then_TheGridsNotificationsRunThem() {
    var result = Convert(ChangingGridDesigner, ChangingGridCode);
    var code = result.Files["Shop.cs"];
    var designer = result.Files["Shop.Designer.cs"];
    Assert.Multiple(() => {
      Assert.That(code, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms").And.Not.Contain("Navigate").And.Contain("Columns.CollectionChanged +="), code);
      Assert.That(designer, Does.Not.Contain("#if").And.Not.Contain("System.Windows.Forms"), designer);
      Assert.That(DesignDocument.Parse(designer).Diagnostics, Is.Empty, designer);
    });

    var shop = Run(result.Files);
    var grid = Field<DataGridView>(shop, "dataGrid1");
    string Log() => (string)shop.GetType().GetField("Log")!.GetValue(shop)!;
    Assert.That(Log(), Is.Empty, "nothing changed yet");

    grid.Columns[0].HeaderText = "Who";
    grid.Columns[1].HeaderText = "Where";
    grid.Columns[0].Alignment = ContentAlignment.MiddleRight;
    grid.Columns[1].Alignment = ContentAlignment.MiddleRight;
    shop.GetType().GetMethod("Shrink")!.Invoke(shop, null);
    grid.Columns.Add(new DataGridViewColumn("Extra"));

    Assert.That(Log(), Is.EqualTo("text Who;align;Remove city;Add;"), "each column its own, and the collection's");
  }
}
