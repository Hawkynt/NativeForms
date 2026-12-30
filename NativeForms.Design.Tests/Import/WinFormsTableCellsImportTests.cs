using System.Drawing;
using System.Reflection;

namespace Hawkynt.NativeForms.Design.Tests;

/// <summary>#1083: a converted <c>TableLayoutPanel</c> looks as Windows Forms showed it, wherever it is created and filled.</summary>
[TestFixture]
internal sealed class WinFormsTableCellsImportTests {
  private static WinFormsConversionResult Convert(params (string File, string Code)[] files) {
    var result = WinFormsConverter.Convert(files.ToDictionary(f => f.File, f => f.Code), WinFormsReference.Instance.Folder);
    Assert.That(result.Files.Values, Has.None.Contains("#if"), string.Join("\n", result.Files.Values));
    return result;
  }

  [Test]
  public void Given_ADesignedTable_When_CodeAddsChildrenAndStyles_Then_TheCellsAreThoseOfWindowsForms() {
    var result = Convert(("Shop.Designer.cs", """
      namespace Store {
        partial class Shop {
          private void InitializeComponent() {
            this.table = new System.Windows.Forms.TableLayoutPanel();
            this.ok = new System.Windows.Forms.Button();
            this.table.SuspendLayout();
            this.SuspendLayout();
            this.table.ColumnCount = 2;
            this.table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.table.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            this.table.Controls.Add(this.ok, 1, 0);
            this.table.Location = new System.Drawing.Point(0, 0);
            this.table.Name = "table";
            this.table.RowCount = 1;
            this.table.Size = new System.Drawing.Size(200, 100);
            this.ok.Location = new System.Drawing.Point(103, 3);
            this.ok.Name = "ok";
            this.ok.Size = new System.Drawing.Size(75, 23);
            this.Controls.Add(this.table);
            this.table.ResumeLayout(false);
            this.ResumeLayout(false);
          }
          private System.Windows.Forms.TableLayoutPanel table;
          private System.Windows.Forms.Button ok;
        }
      }
      """), ("Shop.cs", """
      using System.Windows.Forms;
      namespace Store {
        public partial class Shop : Form {
          public Button Added = new Button { Width = 40, Height = 20 }, Hidden = new Button { Visible = false };
          public Shop() {
            InitializeComponent();
            table.RowStyles.Add(new RowStyle());
            table.Controls.Add(Hidden);
            table.Controls.Add(Added);
          }
        }
      }
      """));
    Assert.That(result.Files["Shop.Designer.cs"], Does.Contain("this.table.CellLayout = global::Hawkynt.NativeForms.TableLayoutPanelCellLayout.WindowsForms;"));

    var shop = WinFormsLegacyTests.Run(result.Files);
    var ok = (Button)shop.GetType().GetField("ok", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(shop)!;
    var added = (Button)shop.GetType().GetField("Added")!.GetValue(shop)!;
    Assert.That((ok.Bounds, added.Bounds), Is.EqualTo((new Rectangle(103, 3, 75, 23), new Rectangle(3, 3, 40, 20))));
  }

  [Test]
  public void Given_TablesCreatedInCode_When_Converted_Then_EachKeepsTheCellsOfWindowsForms() {
    var result = Convert(("Shop.cs", """
      using System.Windows.Forms;
      namespace Store {
        public class Shop : Form {
          public TableLayoutPanel Field = new TableLayoutPanel();
          public TableLayoutPanel Short = new() { ColumnCount = 2 };
          public Grid Own = new Grid();
          public Tight Second = new Tight();
          public Shop() {
            var local = new TableLayoutPanel { Dock = DockStyle.Fill };
            local.Controls.Add(new Button());
            Controls.Add(local);
            Controls.Add(new TableLayoutPanel());
          }
        }
        public class Grid : TableLayoutPanel {
          public Grid() { RowCount++; }
        }
        public class Tight : TableLayoutPanel { }
      }
      """));
    var shop = WinFormsLegacyTests.Run(result.Files);
    var tables = new[] { "Field", "Short", "Own", "Second" }.Select(f => shop.GetType().GetField(f)!.GetValue(shop)).Concat(shop.Controls).Cast<TableLayoutPanel>().ToArray();
    Assert.That(tables.Select(t => t.CellLayout), Is.All.EqualTo(TableLayoutPanelCellLayout.WindowsForms));
    Assert.That((tables[1].ColumnCount, tables[2].RowCount), Is.EqualTo((2, 1)));
  }
}
